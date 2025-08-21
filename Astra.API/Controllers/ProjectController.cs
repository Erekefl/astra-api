using System.Text.Json;
using Astra.API.Controllers.Dtos;
using Astra.Application.Services;
using Astra.Core.Entities;
using AutoMapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NuGet.Protocol;

namespace Astra.API.Controllers;

[Route("api/projects")]
[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class ProjectController : ControllerBase
{
    private readonly IProjectService _projectService;
    private readonly UserManager<AspNetUser> _userManager;

    public ProjectController(IProjectService projectService, UserManager<AspNetUser> userManager)
    {
        _projectService = projectService;
        _userManager = userManager;
    }

    private async Task<Guid> GetCurrentUserId()
    {
        var user = await _userManager.FindByNameAsync(User.Identity.Name);
        if (user == null)
        {
            throw new UnauthorizedAccessException("User is not authenticated.");
        }
        return user.Id;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Project>>> GetProjects()
    {
        var projects = await _projectService.GetAllAsync();
        return Ok(projects);
    }

    [HttpGet("my")]
    public async Task<ActionResult<IEnumerable<Project>>> GetMyProjects()
    {
        var userId = await GetCurrentUserId();
        var projects = await _projectService.GetAllByUserId(userId);

        return Ok(projects);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Project>> GetProjectById(Guid id)
    {
        var project = await _projectService.GetByIdAsync(id);
        return Ok(project);
    }

    [HttpPost]
    public async Task<ActionResult<Project>> CreateProject([FromBody] CreateProjectDto dto)
    {
        var userId = await GetCurrentUserId();
        var project = new Project
        {
            Name = dto.Name,
            OwnerId = userId,
        };
        
        var createdProject = await _projectService.AddAsync(project);
        createdProject.ProjectApiKey = GenerateApiKey(createdProject.Id);
        await _projectService.UpdateAsync(createdProject);
        
        return CreatedAtAction(nameof(GetProjectById), new { id = createdProject.Id }, createdProject);
    }

    private string GenerateApiKey(Guid projectId)
    {
        string randomUuid = Guid.NewGuid().ToString();
        
        return $"{projectId}_{randomUuid}";
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<Project>> UpdateProject(Guid id, [FromBody] UpdateProjectDto dto)
    {
        var userId = await GetCurrentUserId();
        var project = await _projectService.GetByIdAsync(id);
        if (project == null || project.OwnerId != userId)
        {
            return Forbid();
        }

        project.Name = dto.Name;
        project.StoregeId = dto.StoregeId;
        project.OpenAIFileId = dto.OpenAIFileId;
        project.SystemPrompt = dto.SystemPrompt;
        project.TelegramBotToken = dto.TelegramBotToken;
        project.TelegramSupportChatId = dto.TelegramSupportChatId;

        if (project.ApiKey == null)
        project.OpenAiApiKey = dto.OpenAiApiKey;
        project.ProjectApiKey = dto.ProjectApiKey;
        
        if (string.IsNullOrEmpty(project.ProjectApiKey))
        {
            project.ProjectApiKey = GenerateApiKey(project.Id);
        }
        
        await _projectService.UpdateAsync(project);
        return Ok(project);
    }

    [HttpPut("{id}/context")]
    public async Task<ActionResult<Project>> AddContext(Guid id, [FromBody] CreateProjectDto dto)
    {
        var userId = await GetCurrentUserId();
        var project = await _projectService.GetByIdAsync(id);
        if (project == null || project.OwnerId != userId)
        {
            return Forbid();
        }
        
        if (string.IsNullOrWhiteSpace(dto.Context) || project.Context == dto.Context)
            return NoContent();

        project.Context = dto.Context;
        var updatedProject = await _projectService.AddProjectContextWithVectorStoreAsync(project);
        return Ok(updatedProject);
    }
    
    [HttpPut("{id}/context-file")]
    public async Task<ActionResult<Project>> AttachContextFile(Guid id, IFormFile file)
    {
        var userId = await GetCurrentUserId();
        var project = await _projectService.GetByIdAsync(id);
        if (project == null || project.OwnerId != userId)
        {
            return Forbid();
        }

        var createdProject = await _projectService.AddProjectContextFileWithVectorStoreAsync(project, file);
        return Ok(createdProject);
    }

    [HttpGet("{projectId}/vector-store/{vectorStoreId}/files")]
    public async Task<ActionResult> GetProjectFilesByVectorStore(Guid projectId, string vectorStoreId)
    {
        var filesJson = await _projectService.GetAllFilesByVectorStoreAsync(projectId, vectorStoreId);
        var files = JsonDocument.Parse(filesJson).RootElement;
        return Ok(files);
    }

    [HttpGet("{projectId}/file-id/{fileId}")]
    public async Task<ActionResult> GetProjectFileByVectorStore(Guid projectId, string fileId)
    {
        var filesJson = await _projectService.GetFileByVectorStoreAndFileIdAsync(projectId, fileId);
        var files = JsonDocument.Parse(filesJson).RootElement;
        return Ok(files);
    }

    [HttpDelete("{projectId}/vector-store/{vectorStoreId}/file-id/{fileId}")]
    public async Task<ActionResult> DeleteProjectFileByVectorStore(Guid projectId, string vectorStoreId, string fileId)
    {
        await _projectService.DeleteFileFromVectorStoreAsync(projectId, vectorStoreId, fileId);
        return NoContent();
    }
    
    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteProject(Guid id)
    {
        await _projectService.DeleteAsync(id);
        return NoContent();
    }


    
}