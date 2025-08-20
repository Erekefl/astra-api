using System;
using System.Text.Json;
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
		return Ok();

	
	if (!update.TryGetProperty("message", out var message))
		return Ok();

	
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
		await _db.Messages.AddAsync(new Message { ProjectId = projectId, From = "user", To = "assistant", Content = text });
		await _db.SaveChangesAsync();

		var fromLabel = !string.IsNullOrWhiteSpace(username) ? username! : userId;
		var answer = await _chatService.AskQuestionAsync(projectId, text, "gpt-4.1", fromLabel);

		if (IsConfident(answer))
		{
			await _telegram.SendMessageAsync(project.TelegramBotToken!, chatId, answer);
			await _db.Messages.AddAsync(new Message { ProjectId = projectId, From = "assistant", To = "user", Content = answer });
			await _db.SaveChangesAsync();
		}
		else
		{
			await SendToSupportAsync(project, userId, username, text);
		}

		return Ok();
	}

	if (string.Equals(chatId, project.TelegramSupportChatId, StringComparison.Ordinal))
	{
		

		
		if (message.TryGetProperty("reply_to_message", out var reply) &&
		    reply.TryGetProperty("text", out var replyTextJson))
		{
			var replyText = replyTextJson.GetString() ?? "";
			if (TryExtractUserIdFromEscalation(replyText, out var targetUserId))
			{
				await _telegram.SendMessageAsync(project.TelegramBotToken!, targetUserId, text);
				await _db.Messages.AddAsync(new Message { ProjectId = projectId, From = "agent", To = "user", Content = text });
				await _db.SaveChangesAsync();
				return Ok();
			}
		}

		
		if (!text.StartsWith("/ans ", StringComparison.OrdinalIgnoreCase))
			return Ok();

		var parts = text.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length < 3)
		{
			await _telegram.SendMessageAsync(project.TelegramBotToken!, chatId, "Формат: /ans <userId> <текст ответа>");
			return Ok();
		}

		var targetUser = parts[1];
		var agentText = parts[2];
		if (string.IsNullOrWhiteSpace(targetUser) || string.IsNullOrWhiteSpace(agentText))
		{
			await _telegram.SendMessageAsync(project.TelegramBotToken!, chatId, "Формат: /ans <userId> <текст ответа>");
			return Ok();
		}

		await _telegram.SendMessageAsync(project.TelegramBotToken!, targetUser, agentText);
		await _db.Messages.AddAsync(new Message { ProjectId = projectId, From = "agent", To = "user", Content = agentText });
		await _db.SaveChangesAsync();
		return Ok();
	}

	return Ok();
}

    private async Task SendToSupportAsync(Project project, string userId, string? username, string questionText)
	{
	if (string.IsNullOrWhiteSpace(project.TelegramSupportChatId))
		return;

	var who = string.IsNullOrWhiteSpace(username) ? userId : "@" + username;
	var payload =
		$"Project: {project.Name}\n" +
		$"Time: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC\n" +
		$"UserId: {userId}\n" +
		$"Username: {who}\n" +
		$"Question: {questionText}\n" +
		$"Как ответить: /ans {userId} ваш_текст_ответа";

	await _telegram.SendMessageAsync(project.TelegramBotToken!, project.TelegramSupportChatId!, payload);
	}

	private static bool IsConfident(string answer)
	{
	if (string.IsNullOrWhiteSpace(answer)) return false;
	if (answer.Length < 20) return false;

	var lower = answer.ToLowerInvariant();
	if (lower.Contains("не знаю") || lower.Contains("не могу") || lower.Contains("как модель"))
		return false;

	return true;	
	}

	private static bool TryExtractUserIdFromEscalation(string escalationText, out string userId)
	{
	userId = "";
	if (string.IsNullOrWhiteSpace(escalationText)) return false;

	var lines = escalationText.Split('\n');
	foreach (var line in lines)
	{
		var trimmed = line.Trim();
		if (trimmed.StartsWith("UserId:", StringComparison.OrdinalIgnoreCase))
		{
			var value = trimmed.Substring("UserId:".Length).Trim();
			if (!string.IsNullOrWhiteSpace(value))
			{
				userId = value;
				return true;
			}
		}
	}
	return false;
	}
	}