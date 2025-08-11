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

    public async Task<string> AskQuestionAsync(Guid projectId, string question, string model, string from)
    {

        var project = await _context.Projects.FindAsync(projectId);
        if (project == null)
            throw new ArgumentException("Project not found");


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

    public async Task<string> AskQuestionAsync2(Guid projectId, string question, string model, string from)
    {

        var project = await _context.Projects.FindAsync(projectId);
        if (project == null)
            throw new ArgumentException("Project not found");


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

        /*
        var requestBody = new
        {
            model = model,
            input = history,
            tools = new object[]
            {
                new {
                    type = "file_search",
                    vector_store_ids = new[] { project.StoregeId },
                    max_num_results = 20
                }
            }
        };
        */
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
            input = question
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
        var responseJson = JsonDocument.Parse(responseString);

        var answer = responseJson.RootElement
            .GetProperty("output")[0]
            .GetProperty("content")[0]
            .GetProperty("text")
            .GetString();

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
    Task<string> AskQuestionAsync(Guid projectId, string question, string model, string from);
    Task<string> AskQuestionAsync2(Guid projectId, string question, string model, string from);
}
