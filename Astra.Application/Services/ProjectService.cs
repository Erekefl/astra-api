using System.Net.Http.Headers;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Astra.Core;
using Astra.Core.Entities;
using Microsoft.AspNetCore.Http;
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

    private async Task<string> CreateVectorStoreAsync(HttpClient client, Project project)
    {
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", project.OpenAiApiKey);

        var safeName = project.Name.Replace(" ", "_");
        var payload = new { name = safeName };

        var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        var response = await client.PostAsync("https://api.openai.com/v1/vector_stores", content);
        response.EnsureSuccessStatusCode();

        var responseString = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(responseString);

        return json.RootElement.GetProperty("id").GetString()!;
    }

    public async Task<Project> AddProjectContextWithVectorStoreAsync(Project project)
    {
        if (project.OpenAiApiKey == null)
        {
            throw new InvalidOperationException("Project OpenAI API key is missing.");
        }
        using var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", project.OpenAiApiKey);

        if (string.IsNullOrEmpty(project.StoregeId))
        {
            project.StoregeId = await CreateVectorStoreAsync(client, project);
        }

        var fileId = await UploadContextToOpenAIAsync(client, project.Context, project.Name);

        if (project.OpenAIFileId != fileId)
        {
            project.OpenAIFileId = fileId;
            await BindVectorStoreIdWithFileId(client, project.StoregeId, fileId);
        }

        _context.Update(project);
        await _context.SaveChangesAsync();
        return project;
    }

    public async Task<Project> AddProjectContextFileWithVectorStoreAsync(Project project, IFormFile file)
    {
        if (project.OpenAiApiKey == null)
        {
            throw new InvalidOperationException("Project OpenAI API key is missing.");
        }
        using var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", project.OpenAiApiKey);

        if (string.IsNullOrEmpty(project.StoregeId))
        {
            project.StoregeId = await CreateVectorStoreAsync(client, project);
        }

        var fileId = await UploadContextFileToOpenAIAsync(client, file);
        await BindVectorStoreIdWithFileId(client, project.StoregeId, fileId);
        
        _context.Update(project);
        await _context.SaveChangesAsync();
        return project;
    }
    
    public async Task<string> UploadContextFileToOpenAIAsync(HttpClient client, IFormFile file)
    {
        using var stream = file.OpenReadStream();
        using var content = new MultipartFormDataContent
        {
            { new StreamContent(stream), "file", file.FileName },
            { new StringContent("user_data"), "purpose" }
        };

        var response = await client.PostAsync("https://api.openai.com/v1/files", content);
        response.EnsureSuccessStatusCode();
        var responseString = await response.Content.ReadAsStringAsync();

        var json = JsonDocument.Parse(responseString);
        return json.RootElement.GetProperty("id").GetString()!;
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

    private async Task DeleteVectorStoreAsync(Guid projectId, string vectorStoreId)
    {
        var project = await GetByIdAsync(projectId); 
        var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", project.OpenAiApiKey);
        var filesResponse = await client.GetAsync(
            $"https://api.openai.com/v1/vector_stores/{vectorStoreId}/files?limit=100");
        
        if (filesResponse.IsSuccessStatusCode)
        {
            var filesJson = await JsonDocument.ParseAsync(await filesResponse.Content.ReadAsStreamAsync());
            var files = filesJson.RootElement.GetProperty("data");
            
            foreach (var file in files.EnumerateArray())
            {
                var fileId = file.GetProperty("id").GetString();
                var deleteResponse = await client.DeleteAsync(
                    $"https://api.openai.com/v1/files/{fileId}");
                
                if (!deleteResponse.IsSuccessStatusCode)
                {
                    var error = await deleteResponse.Content.ReadAsStringAsync();
                    Console.WriteLine($"Failed to delete file {fileId}: {error}");
                }
                await Task.Delay(200); 
            }
        }

        var response = await client.DeleteAsync(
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

    
    public async Task DeleteFileFromVectorStoreAsync(Guid projectId, string vectorStoreId, string fileId)
    {
        var project = await GetByIdAsync(projectId);

        using var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", project.OpenAiApiKey);

        var response = await client.DeleteAsync(
            $"https://api.openai.com/v1/vector_stores/{vectorStoreId}/files/{fileId}");

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            throw new Exception($"Failed to delete file {fileId} from vector store {vectorStoreId}: {errorContent}");
        }
    }
    
    public async Task<string> GetAllFilesByVectorStoreAsync(Guid projectId, string vectorStoreId)
    {
        var project = await GetByIdAsync(projectId); 

        using var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", project.OpenAiApiKey);

        var response = await client.GetAsync(
            $"https://api.openai.com/v1/vector_stores/{vectorStoreId}/files");
        
        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            throw new Exception($"Failed to get files for vector store {vectorStoreId}: {errorContent}");
        }

        return await response.Content.ReadAsStringAsync(); 
    }
    
    public async Task<string> GetFileByVectorStoreAndFileIdAsync(Guid projectId, string fileId)
    {
        var project = await GetByIdAsync(projectId); 

        using var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", project.OpenAiApiKey);

        var response = await client.GetAsync(
            $"https://api.openai.com/v1/files/{fileId}");

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            throw new Exception($"Failed to get file {fileId}: {errorContent}");
        }

        return await response.Content.ReadAsStringAsync(); 
    }
    
    public async Task<bool> IsValidApiKeyForProjectAsync(Guid projectId, string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return false;

        var project = await _context.Projects.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project == null || string.IsNullOrEmpty(project.ProjectApiKey))
            return false;

        return string.Equals(project.ProjectApiKey, apiKey, StringComparison.Ordinal);
    }

    public Task<List<Project>> GetAllByUserId(Guid userId)
    {
        return _context.Projects.Where(x => x.OwnerId == userId && x.IsDeleted == false).ToListAsync();
    }
}

public interface IProjectService : IBaseService<Project>
{
    Task<Project> AddProjectContextWithVectorStoreAsync(Project project);
    Task<Project> AddProjectContextFileWithVectorStoreAsync(Project project, IFormFile file);

    Task<List<Project>> GetAllByUserId(Guid userId);
    Task<bool> IsValidApiKeyForProjectAsync(Guid projectId, string apiKey);

    Task<string> GetFileByVectorStoreAndFileIdAsync(Guid projectId, string fileId);
    Task<string> GetAllFilesByVectorStoreAsync(Guid projectId, string vectorStoreId);
    Task DeleteFileFromVectorStoreAsync(Guid projectId, string vectorStoreId, string fileId);
}