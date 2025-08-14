using Astra.Application.Services;
using Astra.Core.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Astra.API.Controllers.Dtos;
[Route("api/projects")]
[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class ChatController : ControllerBase
{

    private readonly IChatService _chatService;
    private readonly UserManager<AspNetUser> _userManager;


    public ChatController(IChatService chatService, UserManager<AspNetUser> userManager)
    {
        _chatService = chatService;
        _userManager = userManager;
    }


    [HttpPost("{projectId}/ask")]
    public async Task<ActionResult<AskQuestionResponseDto>> AskQuestion(Guid projectId, [FromBody] AskQuestionDto dto)
    {
        try
        {
            var user = await _userManager.FindByNameAsync(User.Identity.Name);
            if (user == null)
            {
                return Unauthorized("User is not authenticated.");
            }
            if (string.IsNullOrWhiteSpace(dto.From))
            {
                return BadRequest("Chat name (From) is required.");
            }
            
            var fromUser = user.UserName;             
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
        catch (ArgumentException ex)
        {
            return NotFound(ex.Message); // Project not found
        }
        catch (Exception ex)
        {
            return StatusCode(500, "Internal server error");
        }
    }
    [HttpPost("{projectId}/chats")]
    public async Task<IActionResult> CreateChat(Guid projectId, [FromBody] string chatName)
    {
        var user = await _userManager.FindByNameAsync(User?.Identity?.Name ?? string.Empty);
        if (user == null) return Unauthorized("User is not authenticated.");
        if (string.IsNullOrWhiteSpace(chatName)) return BadRequest("Chat name is required.");

        var chatId = await _chatService.CreateChatAsync(projectId, chatName, user.UserName!);
        return Ok(new { ChatId = chatId, ChatName = chatName });
    }
    
    [HttpGet("{projectId}/chats")]
    public async Task<ActionResult<List<object>>> GetProjectChats(Guid projectId)
    {
        try
        {
            var user = await _userManager.FindByNameAsync(User.Identity.Name);
            if (user == null)
            {
                return Unauthorized("User is not authenticated.");
            }

            var chats = await _chatService.GetProjectChatsAsync(projectId);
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