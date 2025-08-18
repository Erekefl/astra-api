using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Astra.Core;
using Astra.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Astra.Application.Services;

public class ProjectService : BaseService<Project>, IProjectService
{
    private readonly IConfiguration _configuration;
    private readonly HttpClient _httpClient;

    public ProjectService(ApplicationDbContext context, IConfiguration configuration) : base(context)
    {
        _configuration = configuration;
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Authorization = 
            new AuthenticationHeaderValue("Bearer", _configuration["GPTConnection:OpenAI:ApiKey"]);
    }

    public async Task<Project> AddProjectWithVectorStoreAsync(Project project)
    {
        var createPayload = new { name = $"{project.Name}_{DateTime.Now:yyyyMMdd_HHmmss}" };
        var createContent = new StringContent(JsonSerializer.Serialize(createPayload), Encoding.UTF8, "application/json");

        var createResponse = await _httpClient.PostAsync("https://api.openai.com/v1/vector_stores", createContent);
        createResponse.EnsureSuccessStatusCode();
        var createResponseString = await createResponse.Content.ReadAsStringAsync();

        if (!string.IsNullOrEmpty(project.StoregeId))
        {
            await DeleteVectorStoreAsync(project.StoregeId);
        }

        var createJson = JsonDocument.Parse(createResponseString);
        var storeId = createJson.RootElement.GetProperty("id").GetString();
        project.StoregeId = storeId;
        var fileId = await UploadContextToOpenAIAsync(_httpClient, project.Context, project.Name);
        project.OpenAIFileId = fileId;
        await BindVectorStoreIdWithFileId(_httpClient, storeId, fileId);
        _context.Update(project);
        await _context.SaveChangesAsync();
        return project;
    }

    public async Task<string> UploadContextToOpenAIAsync(HttpClient client, string contextText, string fileName)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(contextText));
        using var content = new MultipartFormDataContent
            {
                { new StreamContent(stream), "file", $"{fileName}_{DateTime.Now:yyyyMMdd_HHmmss}.txt"  },
                { new StringContent("user_data"), "purpose" }
            };

        var response = await client.PostAsync("https://api.openai.com/v1/files", content);
        var responseString = await response.Content.ReadAsStringAsync();

        var json = JsonDocument.Parse(responseString);
        return json.RootElement.GetProperty("id").GetString()!;
    }

    private async Task<string> BindVectorStoreIdWithFileId(HttpClient client, string vectorStoreId, string fileId)
    {
        var payload = new { file_id = fileId };
        var json = JsonSerializer.Serialize(payload);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await client.PostAsync($"https://api.openai.com/v1/vector_stores/{vectorStoreId}/files", content);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsStringAsync();
    }

public async Task DeleteVectorStoreAsync(string vectorStoreId)
{
    try
    {
        var filesResponse = await _httpClient.GetAsync(
            $"https://api.openai.com/v1/vector_stores/{vectorStoreId}/files?limit=100");
        
        if (filesResponse.IsSuccessStatusCode)
        {
            var filesJson = await JsonDocument.ParseAsync(await filesResponse.Content.ReadAsStreamAsync());
            var files = filesJson.RootElement.GetProperty("data");
            
            foreach (var file in files.EnumerateArray())
            {
                var fileId = file.GetProperty("id").GetString();
                var deleteResponse = await _httpClient.DeleteAsync(
                    $"https://api.openai.com/v1/files/{fileId}");
                
                if (!deleteResponse.IsSuccessStatusCode)
                {
                    var error = await deleteResponse.Content.ReadAsStringAsync();
                    Console.WriteLine($"Failed to delete file {fileId}: {error}");
                }
                await Task.Delay(200); 
            }
        }

        var response = await _httpClient.DeleteAsync(
            $"https://api.openai.com/v1/vector_stores/{vectorStoreId}");

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            if (errorContent.Contains("No vector store found"))
            {
                Console.WriteLine($"Vector store {vectorStoreId} not found (already deleted?)");
                return;
            }
            throw new Exception($"Failed to delete vector store: {errorContent}");
        }
        
        Console.WriteLine($"Successfully deleted vector store {vectorStoreId}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error deleting vector store {vectorStoreId}: {ex.Message}");
        throw;
    }
}
    
    public async Task<bool> IsValidApiKeyForProjectAsync(Guid projectId, string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return false;

        var project = await _context.Projects.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project == null || string.IsNullOrEmpty(project.ApiKey))
            return false;

        return string.Equals(project.ApiKey, apiKey, StringComparison.Ordinal);
    }

    public Task<List<Project>> GetAllByUserId(Guid userId)
    {
        return _context.Projects.Where(x => x.OwnerId == userId && x.IsDeleted == false).ToListAsync();
    }
}

public interface IProjectService : IBaseService<Project>
{
    Task<Project> AddProjectWithVectorStoreAsync(Project project);
    Task<List<Project>> GetAllByUserId(Guid userId);
    Task<bool> IsValidApiKeyForProjectAsync(Guid projectId, string apiKey);
}