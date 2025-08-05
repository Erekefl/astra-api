using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Astra.Core.Entities
{
    public class AspNetUser : IdentityUser<Guid>
    {
        public int Bonus { get; set; }
    }
}
