namespace Astra.Application.Services;

public interface IChatService
{
    Task<string> AskQuestionAsync(Guid projectId, string question, string model);
}
