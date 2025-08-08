using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Astra.Core;
using Microsoft.Extensions.Configuration;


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

    public async Task<string> AskQuestionAsync(Guid projectId, string question, string model)
    {
        
        var project = await _context.Projects.FindAsync(projectId);
        if (project == null)
            throw new ArgumentException("Project not found");

        
        var apiKey = _configuration["GPTConnection:OpenAI:ApiKey"];

        // 3. Формируем сообщения для OpenAI
        var messages = new List<object>();
        if (!string.IsNullOrEmpty(project.SystemPrompt))
            messages.Add(new { role = "system", content = project.SystemPrompt });
        if (!string.IsNullOrEmpty(project.Context))
            messages.Add(new { role = "system", content = $"Context: {project.Context}" });
        messages.Add(new { role = "user", content = question });

        var requestBody = new
        {
            model = model,
            messages = messages,
            max_tokens = 1000,
            temperature = 0.7
        };

        var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        var json = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        // 4. Отправляем запрос в OpenAI
        var response = await client.PostAsync("https://api.openai.com/v1/chat/completions", content);
        response.EnsureSuccessStatusCode();

        var responseString = await response.Content.ReadAsStringAsync();
        var responseJson = JsonDocument.Parse(responseString);

        // 5. Извлекаем ответ
        var answer = responseJson.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        return answer ?? string.Empty;
    }
}