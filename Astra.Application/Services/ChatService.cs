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
    private readonly ITelegramService _telegramService;

    public ChatService(ApplicationDbContext context, IConfiguration configuration,ITelegramService telegramService)
    {
        _context = context;
        _configuration = configuration;
        _telegramService = telegramService;
    }

    public async Task<string> AskQuestionAsync(Guid projectId, string question, string model, string from)
    {

        var project = await _context.Projects.FindAsync(projectId);
        if (project == null)
            throw new ArgumentException("Project not found");


        var isChatLocked = await IsChatLockedAsync(projectId, from);
        if (isChatLocked)
        {
            return "Ваш аккаунт заблокирован и вы не можете задавать вопросы.";
        }
        var apiKey = _configuration["GPTConnection:OpenAI:ApiKey"];

        var history = await GetHistoryAsync(projectId, from);

        if (history == null) history = new List<object> { };

        if (!string.IsNullOrEmpty(project.SystemPrompt))
            history.Insert(0, new { role = "system", content = project.SystemPrompt });

        /*
        if (!string.IsNullOrEmpty(project.Context))
            messages.Add(new { role = "system", content = $"Context: {project.Context}" });
        */

        history.Add(new { role = "user", content = question });


        var requestBody = new
        {
            model = model,
            tools = new object[]
            {
                new {
                    type = "file_search",
                    vector_store_ids = new[] { project.StoregeId },
                    max_num_results = 20
                }
            },
            input = history
        };

        var message = new Message();
        message.ProjectId = projectId;
        message.Content = question;
        message.To = "system";
        message.From = from;

        await _context.Messages.AddAsync(message);


        var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        var json = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await client.PostAsync("https://api.openai.com/v1/responses", content);
        response.EnsureSuccessStatusCode();

        var responseString = await response.Content.ReadAsStringAsync();

        var answer = ExtractAnswerFromJson(responseString);
        var confident = IsConfident(answer);
        
        if (!confident)
        {
            if (project != null && !string.IsNullOrEmpty(project.TelegramBotToken) && !string.IsNullOrEmpty(project.TelegramSupportChatId))
            {
                var supportMessage = $"Project: {project.Name}\n" +
                                     $"Time: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC\n" +
                                     $"UserId: {from}\n" +
                                     $"Username: @{from}\n" +
                                     $"Question: {question}\n" +
                                     $"Как ответить: /ans {from} ваш_текст_ответа";
                
                                    await _telegramService.SendMessageAsync(
                                    project.TelegramBotToken,
                                    project.TelegramSupportChatId,
                                    supportMessage
                );
            }
        }


        var result = answer ?? string.Empty;

        var message2 = new Message();
        message2.ProjectId = projectId;
        message2.Content = result;
        message2.To = from;
        message2.From = "system";
        await _context.Messages.AddAsync(message2);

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

    public async Task<List<object>> GetChatHistoryAsync(Guid projectId, string chatName)
    {
        var messages = await _context.Messages
            .Where(m => !m.IsDeleted &&
                        m.ProjectId == projectId &&
                        (m.To == chatName || m.From == chatName))
            .OrderBy(m => m.CreatedAt)
            .ToListAsync();

        var history = messages.Select(m => new
        {
            role = m.From == "system" ? "system" : "user",
            content = m.Content
        }).Cast<object>().ToList();

        return history;
    }

    public async Task<List<string>> GetChatNamesByProjectId(Guid projectId)
    {
        return await _context.Messages
            .Where(m => !m.IsDeleted && m.ProjectId == projectId && m.From != "system")
            .OrderByDescending(m => m.CreatedAt)
            .Select(x => x.From)
            .Distinct()
            .ToListAsync();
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

    public async Task<bool> IsChatLockedAsync(Guid projectId, string chatName)
    {
        var lockedChats = await _context.LockedUsers
            .FirstOrDefaultAsync(lu => lu.ProjectId == projectId);
        if (lockedChats == null)
            return false;
        
        return lockedChats.Ids.Contains(chatName);
    }

    public async Task<bool> ToggleChatLockAsync(Guid projectId, string chatName)
    {
        var lockedChats = await _context.LockedUsers
            .FirstOrDefaultAsync(lu => lu.ProjectId == projectId);
    
        if (lockedChats == null)
        {
            lockedChats = new LockedChats
            {
                ProjectId = projectId,
                Ids = new List<string> { chatName }
            };
            _context.LockedUsers.Add(lockedChats);
            await _context.SaveChangesAsync();
            return true; 
        }
        else
        {
            if (lockedChats.Ids.Contains(chatName))
            {
                lockedChats.Ids.Remove(chatName);
            
                if (!lockedChats.Ids.Any())
                {
                    _context.LockedUsers.Remove(lockedChats);
                }
            
                await _context.SaveChangesAsync();
                return false; 
            }
            else
            {
                lockedChats.Ids.Add(chatName);
                await _context.SaveChangesAsync();
                return true; 
            }
        }
        
    }

    public bool IsConfident(string answer)
    {
        if (string.IsNullOrWhiteSpace(answer)) return false;
        if (answer.Length < 20) return false;

        var lower = answer.ToLowerInvariant();
        if (lower.Contains("не знаю") || lower.Contains("не могу") || 
            lower.Contains("как модель") || lower.Contains("не уверен") ||
            lower.Contains("возможно") || lower.Contains("вероятно") ||
            lower.Contains("не могу точно") || lower.Contains("не найду") ||
            lower.Contains("не содержит") || lower.Contains("не найдено") ||
            lower.Contains("не удалось найти") || lower.Contains(" нет информации") ||
            lower.Contains("не хватает информации") || lower.Contains("недостаточно данных"))
            return false;
        
        return true;
    }
}

public interface IChatService
{
    Task<string> AskQuestionAsync(Guid projectId, string question, string model, string from);
    Task<List<string>> GetChatNamesByProjectId(Guid projectId);
    Task<List<object>> GetChatHistoryAsync(Guid projectId, string userChatName);
    public bool IsConfident(string answer);
    Task<bool> IsChatLockedAsync(Guid projectId, string chatId);
    Task<bool> ToggleChatLockAsync(Guid projectId, string chatId);
}
