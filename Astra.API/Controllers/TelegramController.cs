using System.Text.Json;
using System.Text.RegularExpressions;
using Astra.Application.Services;
using Astra.Core;
using Astra.Core.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Astra.API.Controllers;

[ApiController]
[Route("telegram")]
public class TelegramController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IChatService _chatService;
    private readonly ITelegramService _telegramService;

    public TelegramController(
        ApplicationDbContext db,
        IChatService chatService,
        ITelegramService telegramService)
    {
        _db = db;
        _chatService = chatService;
        _telegramService = telegramService;
    }

    [HttpPost("send")]
    public async Task<IActionResult> Send([FromBody] string message)
    {

        string token = "8020446513:AAHvhKoVAIzOnVt4XwDmUmxLhShwDfQup1c";
        string chatId = "-4687620773";

        await _telegramService.SendMessageAsync(token, chatId, message);

        return NoContent();
    }



}