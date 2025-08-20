using System.Text.Json;
using System.Text.RegularExpressions;
using Astra.Application.Services;
using Astra.Core;
using Astra.Core.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
			await _db.Messages.AddAsync(new Message
			{
				ProjectId = projectId,
				From = "user",
				To = "assistant",
				Content = text
			});
			await _db.SaveChangesAsync();

			
			var fromLabel = !string.IsNullOrWhiteSpace(username) ? username! : userId;
			var answer = await _chatService.AskQuestionAsync(projectId, text, "gpt-4.1", fromLabel);

			
			var confident = IsConfident(answer);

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
					var ticketLine = $"Ticket: proj={projectId}; user={userId}";
					var payload = $"[Project] {project.Name} | {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC\n" +
					              $"User: {(username != null ? "@"+username : userId)}\n" +
					              $"Question:\n{text}\n\n{ticketLine}";
					await _telegram.SendMessageAsync(project.TelegramBotToken!, project.TelegramSupportChatId!, payload);
				}
			}
		}
		else if (chatType == "group" || chatType == "supergroup")
		{
			
			if (message.TryGetProperty("reply_to_message", out var reply) &&
			    reply.TryGetProperty("text", out var replyTextJson))
			{
				var replyText = replyTextJson.GetString() ?? "";
				var m = Regex.Match(replyText, @"Ticket:\s*proj=(?<proj>[0-9a-fA-F\-]+);\s*user=(?<user>\-?\d+)");
				if (m.Success && Guid.TryParse(m.Groups["proj"].Value, out var projFromTicket) && projFromTicket == projectId)
				{
					var targetUserId = m.Groups["user"].Value;

					
					await _telegram.SendMessageAsync(project.TelegramBotToken!, targetUserId, text);

					
					await _db.Messages.AddAsync(new Message
					{
						ProjectId = projectId,
						From = "agent",
						To = "user",
						Content = text
					});
					await _db.SaveChangesAsync();
				}
			}
		}

		return Ok();
	}

	private static bool IsConfident(string answer)
	{
		if (string.IsNullOrWhiteSpace(answer)) return false;
		if (answer.Length < 20) return false;

		var lower = answer.ToLowerInvariant();
		if (lower.Contains("не знаю") || lower.Contains("не могу") || lower.Contains("как модель")) return false;

		return true;
	}
}