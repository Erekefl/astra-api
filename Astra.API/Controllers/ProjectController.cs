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
        var userId = GetCurrentUserId().Result;
        var project = new Project
        {
            Name = dto.Name,
            OwnerId = userId,
        };
        
        var createdProject = await _projectService.AddAsync(project);
        createdProject.ApiKey = GenerateApiKey(createdProject.Id);
        await _projectService.UpdateAsync(createdProject);
        
        return CreatedAtAction(nameof(GetProjectById), new { id = createdProject.Id }, createdProject);
    }

    private string GenerateApiKey(Guid projectId)
    {
        string projectIdFormatted = projectId.ToString("N");
        
        string randomUuid = Guid.NewGuid().ToString("N").Substring(0, 16);
        
        return $"{projectIdFormatted}_{randomUuid}";
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<Project>> UpdateProject(Guid id, [FromBody] UpdateProjectDto dto)
    {
        var userId = GetCurrentUserId().Result;
        var project = await _projectService.GetByIdAsync(id);
        if (project == null || project.OwnerId != userId)
        {
            return Forbid();
        }

        project.Name = dto.Name;
        project.Context = dto.Context;
        project.StoregeId = dto.StoregeId;
        project.OpenAIFileId = dto.OpenAIFileId;
        project.SystemPrompt = dto.SystemPrompt;
        project.TelegramBotToken = dto.TelegramBotToken;
        project.TelegramSupportChatId = dto.TelegramSupportChatId;

        if (project.ApiKey == null)
        {
            project.ApiKey = GenerateApiKey(project.Id);
        }
        
        await _projectService.UpdateAsync(project);
        return Ok(project);
    }

    [HttpPut("{id}/context")]
    public async Task<ActionResult<Project>> CreateContext(Guid id, [FromBody] CreateProjectDto dto)
    {
        var userId = GetCurrentUserId().Result;
        var project = await _projectService.GetByIdAsync(id);
        if (project == null || project.OwnerId != userId)
        {
            return Forbid();
        }

        project.Name = dto.Name;
        project.Context = dto.Context;
        var createdProject = await _projectService.AddProjectWithVectorStoreAsync(project);
        return Ok(createdProject);
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteProject(Guid id)
    {
        await _projectService.DeleteAsync(id);
        return NoContent();
    }
    
}