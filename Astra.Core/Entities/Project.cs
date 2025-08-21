using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Astra.Core.Entities;

public class Project : BaseEntity
{
    [Required]
    [StringLength(100)]
    public String Name { get; set; }
    
    [ForeignKey("User")]
    public Guid OwnerId { get; set; }

    public AspNetUser? Owner { get; set; }
    
    public string? OpenAIFileId { get; set; }
    
    public string? StoregeId { get; set; }
    
    [Column(TypeName = "text")] 
    public string? Context { get; set; }
    
    [Column(TypeName = "text")] 
    public string? SystemPrompt { get; set; }
    
    public string? ApiKey { get; set; }
    
    public string? TelegramBotToken { get; set; }
    public string? TelegramSupportChatId { get; set; } 
    public string? ProjectApiKey { get; set; }
    
    public string? OpenAiApiKey { get; set; }
}