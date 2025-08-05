using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Astra.API.Services;
using Astra.Application.Services;
using Astra.Core.Entities;
using System.Security.Claims;

namespace Astra.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class UploadController : ControllerBase
    {
        private readonly IUploadService _uploadService;
        private readonly IOptions<FileUploadSettings> _fileUploadSettings;

        public UploadController(IUploadService uploadService, IOptions<FileUploadSettings> fileUploadSettings)
        {
            _uploadService = uploadService;
            _fileUploadSettings = fileUploadSettings;
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Upload>> GetUploadById(Guid id)
        {
            var upload = await _uploadService.GetByIdAsync(id);
            if (upload == null)
            {
                return NotFound();
            }
            return Ok(upload);
        }

        [HttpPost]
        public async Task<IActionResult> UploadFile(IFormFile file)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (file == null || file.Length == 0)
                return BadRequest("No file uploaded.");

            var upload = FileUtil.Upload(file, _fileUploadSettings);

            var createdUpload = await _uploadService.AddAsync(upload);

            return CreatedAtAction(nameof(GetUploadById), new { id = createdUpload.Id }, createdUpload);
        }

        [HttpGet("{id}/download")]
        public async Task<IActionResult> Download(Guid id)
        {
            var upload = await _uploadService.GetByIdAsync(id);

            if (upload == null)
                return NotFound();

            var filePath = Path.Combine(Directory.GetCurrentDirectory(), upload.FilePath);

            if (!System.IO.File.Exists(filePath))
                return NotFound("File not found on server.");

            var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
            return File(stream, upload.ContentType ?? "application/octet-stream", upload.Name);
        }

        [HttpGet("{id}/stream")]
        public async Task<IActionResult> Stream(Guid id)
        {

            var upload = await _uploadService.GetByIdAsync(id);

            if (upload == null)
            {
                return NotFound();
            }

            var filePath = Path.Combine(Directory.GetCurrentDirectory(), upload.FilePath);


            if (!System.IO.File.Exists(filePath))
            {
                return NotFound();
            }

            var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read);

            return File(fileStream, "*/*");
        }

    }
}
