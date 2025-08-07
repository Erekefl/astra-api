namespace Astra.API.Controllers.Dtos;

public class AskQuestionDto
{
    public string Question { get; set; } = string.Empty;
    
    public string Model { get; set; } = "gpt-3.5-turbo";
}