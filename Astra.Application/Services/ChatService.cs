using System;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Astra.Core;
using Astra.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using OpenAI.Responses;


namespace Astra.Application.Services;

public class ChatService : IChatService
{

    private readonly ApplicationDbContext _context;
    private readonly IConfiguration _configuration;

    public ChatService(ApplicationDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

  public async Task<string> AskQuestionAsync(Guid projectId, string question, string model, string from, string chatName = null)
{
    var project = await _context.Projects.FindAsync(projectId);
    if (project == null) throw new ArgumentException("Project not found");

    var history = chatName != null 
        ? await GetChatHistoryAsync(projectId, chatName)
        : await GetHistoryAsync(projectId, from);

    history ??= new List<object>();
    if (!string.IsNullOrEmpty(project.SystemPrompt))
        history.Insert(0, new { role = "system", content = project.SystemPrompt });
    history.Add(new { role = "user", content = question });

    
    await _context.Messages.AddAsync(new Message
    {
        ProjectId = projectId,
        Content = question,
        To = chatName ?? "system",
        From = from
    });

   
    var body = new Dictionary<string, object>
    {
        ["model"] = model,
        ["input"] = history
    };
    if (!string.IsNullOrWhiteSpace(project.StoregeId))
    {
        body["tools"] = new object[]
        {
            new {
                type = "file_search",
                vector_store_ids = new[] { project.StoregeId },
                max_num_results = 20
            }
        };
    }

    var apiKey = _configuration["GPTConnection:OpenAI:ApiKey"];
    var client = new HttpClient();
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
    var json = JsonSerializer.Serialize(body);
    var content = new StringContent(json, Encoding.UTF8, "application/json");

    string result;
    try
    {
        var response = await client.PostAsync("https://api.openai.com/v1/responses", content);
        var responseString = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            result = $"AI недоступен ({(int)response.StatusCode}). Сообщение сохранено.";
        }
        else
        {
            var answer = ExtractAnswerFromJson(responseString);
            result = answer ?? string.Empty;
        }
    }
    catch
    {
        result = "AI недоступен (ошибка соединения). Сообщение сохранено.";
    }

    // сохраняем ответ системы
    await _context.Messages.AddAsync(new Message
    {
        ProjectId = projectId,
        Content = result,
        To = chatName ?? from,
        From = "system"
    });

    await _context.SaveChangesAsync();
    return result;
}

    private string ExtractAnswerFromJson(string jsonResponse)
    {
        try
        {
            var jsonDocument = JsonDocument.Parse(jsonResponse);
            var root = jsonDocument.RootElement;

            if (root.TryGetProperty("status", out var status) &&
                status.GetString() != "completed")
            {
                return "Response is not completed";
            }

            if (root.TryGetProperty("error", out var error) &&
                error.ValueKind != JsonValueKind.Null)
            {
                return $"Error in response: {error}";
            }

            if (root.TryGetProperty("output", out var output) &&
                output.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in output.EnumerateArray())
                {
                    if (item.TryGetProperty("type", out var type) &&
                        type.GetString() == "message" &&
                        item.TryGetProperty("content", out var content) &&
                        content.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var contentItem in content.EnumerateArray())
                        {
                            if (contentItem.TryGetProperty("type", out var contentType) &&
                                contentType.GetString() == "output_text" &&
                                contentItem.TryGetProperty("text", out var text))
                            {
                                return text.GetString();
                            }
                        }
                    }
                }
            }

            return "";
        }
        catch (JsonException ex)
        {
            return $"JSON parsing error: {ex.Message}";
        }
        catch (Exception ex)
        {
            return $"Error processing response: {ex.Message}";
        }
    }
    
    public async Task<string> CreateChatAsync(Guid projectId, string userChatName, string createdBy)
    {
        var project = await _context.Projects.FindAsync(projectId);
        if (project == null)
            throw new ArgumentException("Project not found");

        var chatId = $"{projectId}_{userChatName}";
    
        var chatInitMessage = new Message
        {
            ProjectId = projectId,
            From = "system",
            To = userChatName,
            Content = $"[CHAT_CREATED] {userChatName}",
            CreatedAt = DateTime.UtcNow
        };

        await _context.Messages.AddAsync(chatInitMessage);
        await _context.SaveChangesAsync();

        return chatId;
    }
    
    public async Task<List<object>> GetProjectChatsAsync(Guid projectId)
    {
        var chatGroups = await _context.Messages
            .Where(m => !m.IsDeleted && m.ProjectId == projectId)
            .GroupBy(m => m.To)
            .Where(g => g.Key != "system" && g.Key != "")  // Исключаем системные и пустые
            .Select(g => new
            {
                ChatId = $"{projectId}_{g.Key}",
                ChatName = g.Key,
                LastMessage = g.OrderByDescending(m => m.CreatedAt).First().Content,
                LastMessageTime = g.OrderByDescending(m => m.CreatedAt).First().CreatedAt,
                MessageCount = g.Count()
            })
            .Cast<object>()
            .ToListAsync();

        return chatGroups;
    }
    
    public async Task<List<object>> GetChatHistoryAsync(Guid projectId, string chatName)
    {
        var messages = await _context.Messages
            .Where(m => !m.IsDeleted &&
                        m.ProjectId == projectId &&
                        m.To == chatName)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync();

        return messages.Select(m => new
        {
            role = m.From == "system" ? "system" : "user",
            content = m.Content
        }).Cast<object>().ToList();
    }

    private async Task<List<object>> GetHistoryAsync(Guid projectId, string from)
    {
        var messages = await _context.Messages
            .Where(m => !m.IsDeleted && m.ProjectId == projectId && (m.From == from || m.To == from))
            .OrderByDescending(m => m.CreatedAt)
            .Take(50)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync();

        var history = messages.Select(m => new
        {
            role = m.From == "system" ? "system" : "user",
            content = m.Content
        }).Cast<object>().ToList();

        return history;
    }

}

public interface IChatService
{
    Task<string> AskQuestionAsync(Guid projectId, string question, string model, string from, string chatName = null);
    Task<string> CreateChatAsync(Guid projectId, string userChatName, string createdBy);
    Task<List<object>> GetProjectChatsAsync(Guid projectId);
    Task<List<object>> GetChatHistoryAsync(Guid projectId, string userChatName);
}
