namespace Astra.API.Controllers.Dtos;

public class UpdateProjectDto
{
    public string Name { get; set; }
    public string? OpenAIFileId { get; set; }
    public string? StoregeId { get; set; }
    public string? SystemPrompt { get; set; }
    
    public string? TelegramBotToken { get; set; }
    
    public string? TelegramSupportChatId { get; set; }
    
    public string? ProjectApiKey { get; set; }
    public string? OpenAiApiKey { get; set; }
}