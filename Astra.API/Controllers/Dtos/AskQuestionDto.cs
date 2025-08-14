namespace Astra.API.Controllers.Dtos;

public class AskQuestionDto
{
    public string Question { get; set; } = string.Empty;
    public string From { get; set; }
    
    public string? UserChatName { get; set; } = null;
    
    public string Model { get; set; } = "gpt-4.1";
}