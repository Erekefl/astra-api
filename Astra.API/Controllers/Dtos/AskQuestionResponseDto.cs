namespace Astra.API.Controllers.Dtos;

public class AskQuestionResponseDto
{
    public string Answer { get; set; } = string.Empty;
    
    public string Model { get; set; } = string.Empty;
    
    public DateTime Timestamp { get; set; }
    
}