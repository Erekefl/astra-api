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
            return NotFound(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, "Internal server error");
        }
    }


}