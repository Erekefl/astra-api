using System.Text.Json;
using System.Text.RegularExpressions;
using Astra.Application.Services;
using Astra.Core;
using Astra.Core.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Astra.API.Controllers;

[ApiController]
[Route("integrations/telegram")]
public class TelegramWebhookController : ControllerBase
{
	private readonly ApplicationDbContext _db;
	private readonly IChatService _chatService;
	private readonly ITelegramService _telegram;

	public TelegramWebhookController(
		ApplicationDbContext db,
		IChatService chatService,
		ITelegramService telegram)
	{
		_db = db;
		_chatService = chatService;
		_telegram = telegram;
	}

	[AllowAnonymous]
	[HttpPost("webhook/{projectId}")]
	public async Task<IActionResult> Webhook(Guid projectId, [FromBody] JsonElement update)
	{
		var project = await _db.Projects.FindAsync(projectId);
		if (project == null || project.IsDeleted || string.IsNullOrWhiteSpace(project.TelegramBotToken))
		{
			return Ok();
		}

		if (!update.TryGetProperty("message", out var message))
		{
			if (!update.TryGetProperty("edited_message", out message))
				return Ok();
		}

		var chat = message.GetProperty("chat");
		var chatType = chat.GetProperty("type").GetString() ?? "";
		var chatId = chat.GetProperty("id").GetRawText(); 
		var text = message.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "";
		
		if (string.IsNullOrWhiteSpace(text))
			return Ok();

		var from = message.GetProperty("from");
		var userId = from.GetProperty("id").GetRawText();
		var username = from.TryGetProperty("username", out var un) ? un.GetString() : null;

		if (chatType == "private")
		{
			var fromLabel = !string.IsNullOrWhiteSpace(username) ? username! : userId;
			var answer = await _chatService.AskQuestionAsync(projectId, text, "gpt-4.1", fromLabel);

			
			var confident = _chatService.IsConfident(answer);

			if (confident)
			{
				
				await _telegram.SendMessageAsync(project.TelegramBotToken!, chatId, answer);

				await _db.Messages.AddAsync(new Message
				{
					ProjectId = projectId,
					From = "assistant",
					To = "user",
					Content = answer
				});
				await _db.SaveChangesAsync();
			}
			else
			{
				
				if (!string.IsNullOrWhiteSpace(project.TelegramSupportChatId))
				{

					var payload = $"[Project] {project.Name} | {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC\n" +
					              $"User: {(username != null ? "@" + username : userId)}\n" +
					              $"Question:\n{text}\n\n";
					await _telegram.SendMessageAsync(project.TelegramBotToken!, project.TelegramSupportChatId!, payload);
				}
			}
		}

		return Ok();
	}
	
}