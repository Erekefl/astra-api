using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Astra.Core.Entities
{
    public class Message : BaseEntity
    {
        public string From { get; set; }
        public string To { get; set; }
        public string Content { get; set; }
        
        [ForeignKey("Project")]
        public Guid ProjectId { get; set; }

        public Project? Project { get; set; } = null;
    }
}
