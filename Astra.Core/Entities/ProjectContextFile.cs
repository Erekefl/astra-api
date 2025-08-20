using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Astra.Core.Entities;

public class ProjectContextFile : BaseEntity
{
    [ForeignKey("Project")]
    public Guid ProjectId { get; set; }

    public Project? Project { get; set; } = null;
    
    public string OpenAiFileId { get; set; }
    
    public string? OpenAiFileName { get; set; }
    
    public string Status { get; set; }
}