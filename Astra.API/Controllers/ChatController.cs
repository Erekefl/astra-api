using Astra.Application.Services;
using Astra.Core.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Astra.API.Controllers.Dtos;
[Route("api/projects")]
[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme + ",ApiKeyScheme")]
public class ChatController : ControllerBase
{

    private readonly IChatService _chatService;
    private readonly UserManager<AspNetUser> _userManager;


    public ChatController(IChatService chatService, UserManager<AspNetUser> userManager)
    {
        _chatService = chatService;
        _userManager = userManager;
    }


    [HttpPost("{projectId}/contacts/{chatName}/toggle-lock")]
    public async Task<IActionResult> ToggleContactLock(Guid projectId, string chatName)
    {
        var isLocked = await _chatService.ToggleUserLockAsync(projectId, chatName);
        return Ok(new { isLocked });
    }
    
    [HttpGet("{projectId}/contacts/{chatName}/status")]
    public async Task<IActionResult> GetContactStatus(Guid projectId, string chatName)
    {
        var isLocked = await _chatService.IsUserLockedAsync(projectId, chatName);
        return Ok(new { isLocked });
    }
    
    [HttpPost("{projectId}/ask")]
    public async Task<ActionResult<AskQuestionResponseDto>> AskQuestion(Guid projectId, [FromBody] AskQuestionDto dto)
    {
        try
        {
            AspNetUser user = null;
            if (User.Identity.AuthenticationType != "ApiKeyScheme")
            {
                user = await _userManager.FindByNameAsync(User.Identity.Name);
                if (user == null)
                {
                    return Unauthorized("User is not authenticated.");
                }
            }
            if (string.IsNullOrWhiteSpace(dto.From))
            {
                return BadRequest("Chat name (From) is required.");
            }

            var fromUser = user?.UserName ?? "telegram_user";
            
            
            var chatName = dto.From;                 


            var answer = await _chatService.AskQuestionAsync(projectId, dto.Question, dto.Model, dto.From);

            var response = new AskQuestionResponseDto
            {
                Answer = answer,
                Model = dto.Model,
                Timestamp = DateTime.UtcNow
            };

            return Ok(response);
        }
        catch (Exception ex)
        {
            return StatusCode(500, "Internal server error");
        }
    }
    
    [HttpGet("{projectId}/chats")]
    public async Task<ActionResult<List<string>>> GetProjectChats(Guid projectId)
    {
        try
        {
            var user = await _userManager.FindByNameAsync(User.Identity.Name);
            if (user == null)
            {
                return Unauthorized("User is not authenticated.");
            }

            var chats = await _chatService.GetChatNamesByProjectId(projectId);
            return Ok(chats);
        }
        catch (Exception ex)
        {
            return StatusCode(500, "Internal server error");
        }
    }
    
    [HttpGet("{projectId}/chats/{chatName}/history")]
    public async Task<ActionResult<List<object>>> GetChatHistory(Guid projectId, string chatName)
    {
        try
        {
            var user = await _userManager.FindByNameAsync(User.Identity.Name);
            if (user == null)
            {
                return Unauthorized("User is not authenticated.");
            }

            var history = await _chatService.GetChatHistoryAsync(projectId, chatName);
            return Ok(history);
        }
        catch (Exception ex)
        {
            return StatusCode(500, "Internal server error");
        }
    }


}