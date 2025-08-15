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

    public ProjectService(ApplicationDbContext context, IConfiguration configuration) : base(context)
    {
        _configuration = configuration;
    }

    public async Task<Project> AddProjectWithVectorStoreAsync(Project project)
    {
        var apiKey = _configuration["GPTConnection:OpenAI:ApiKey"];
        var client = new HttpClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", apiKey);

        var createPayload = new { name = "context_store_" + DateTime.UtcNow.Ticks };
        var createContent = new StringContent(JsonSerializer.Serialize(createPayload), Encoding.UTF8, "application/json");

        var createResponse = await client.PostAsync("https://api.openai.com/v1/vector_stores", createContent);
        createResponse.EnsureSuccessStatusCode();
        var createResponseString = await createResponse.Content.ReadAsStringAsync();

        if (!string.IsNullOrEmpty(project.StoregeId))
        {
            await DeleteVectorStoreAsync(project.StoregeId, apiKey);
        }

        var createJson = JsonDocument.Parse(createResponseString);
        var storeId = createJson.RootElement.GetProperty("id").GetString();
        project.StoregeId = storeId;
        var fileId = await UploadContextToOpenAIAsync(client, project.Context);
        project.OpenAIFileId = fileId;
        await BindVectorStoreIdWithFileId(client, storeId, fileId);
        _context.Update(project);
        await _context.SaveChangesAsync();
        return project;
    }

    public async Task<string> UploadContextToOpenAIAsync(HttpClient client, string contextText)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(contextText));
        using var content = new MultipartFormDataContent
            {
                { new StreamContent(stream), "file", "context.txt" },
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

    private async Task DeleteVectorStoreAsync(string vectorStoreId, string apiKey)
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", apiKey);

        var response = await client.DeleteAsync($"https://api.openai.com/v1/vector_stores/{vectorStoreId}");

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            throw new Exception($"Failed to delete vector store: {errorContent}");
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