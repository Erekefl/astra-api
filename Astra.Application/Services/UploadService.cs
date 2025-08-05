using Astra.Core;
using Astra.Core.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Astra.Application.Services
{
    public class UploadService : BaseService<Upload>, IUploadService
    {
        public UploadService(ApplicationDbContext context) : base(context)
        {

        }
    }

    public interface IUploadService : IBaseService<Upload>
    {

    }
}
