namespace Astra.API.Controllers.Dtos;

public class TelegramSettingsDto
{
    public string TelegramBotToken { get; set; } = string.Empty;
    public string TelegramSupportChatId { get; set; } = string.Empty;
}