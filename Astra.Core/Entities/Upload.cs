using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Astra.Core.Entities
{
    public class Upload : BaseEntity
    {
        public string Name { get; set; }

        public double Size { get; set; }

        public string FilePath { get; set; }

        public string ContentType { get; set; }

        public string Extension { get; set; }

        public Guid? UploaderId { get; set; }

    }
}
