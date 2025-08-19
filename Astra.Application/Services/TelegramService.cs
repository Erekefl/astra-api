namespace Astra.Application.Services
{
    public interface ITelegramService
    {
        Task SendMessageAsync(string botToken, string chatId, string text, string? replyToMessageId = null);
    }

    public class TelegramService : ITelegramService
    {
        public async Task SendMessageAsync(string botToken, string chatId, string text, string? replyToMessageId = null)
        {
            using var client = new HttpClient();
            var url = $"https://api.telegram.org/bot{botToken}/sendMessage";

            var payload = new Dictionary<string, string>
            {
                ["chat_id"] = chatId,
                ["text"] = text
            };

            if (!string.IsNullOrWhiteSpace(replyToMessageId))
            {
                payload["reply_to_message_id"] = replyToMessageId;
            }

            var resp = await client.PostAsync(url, new FormUrlEncodedContent(payload));
            resp.EnsureSuccessStatusCode();
        }
    }
}