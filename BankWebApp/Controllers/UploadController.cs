using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System.Threading.Tasks;
using System.IO;
using System;

namespace BankWebApp.Controllers
{
    [Route("upload")]
    public class UploadController : Controller
    {
        private readonly IWebHostEnvironment _environment;

        public UploadController(IWebHostEnvironment environment)
        {
            _environment = environment;
        }

        [HttpPost("profile-picture")]
        public async Task<IActionResult> UploadProfilePicture(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                Response.ContentType = "application/json";
                return BadRequest(new { message = "No file uploaded." });
            }

            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif" };
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(extension))
            {
                Response.ContentType = "application/json";
                return BadRequest(new { message = "Invalid file type. Only JPG, JPEG, PNG, and GIF are allowed." });
            }

            if (file.Length > 10 * 1024 * 1024)
            {
                Response.ContentType = "application/json";
                return BadRequest(new { message = "File size exceeds 10MB limit." });
            }

            string filePath = null;
            try
            {
                var uploadsPath = Path.Combine(_environment.WebRootPath, "Uploads");
                if (!Directory.Exists(uploadsPath))
                {
                    Directory.CreateDirectory(uploadsPath);
                }

                var fileName = $"{Guid.NewGuid()}{extension}";
                filePath = Path.Combine(uploadsPath, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                var url = $"/Uploads/{fileName}";
                Response.ContentType = "application/json";
                return Ok(new { url });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Upload Error: {ex.Message}\n{ex.StackTrace}");
                if (!string.IsNullOrEmpty(filePath) && System.IO.File.Exists(filePath))
                {
                    try { System.IO.File.Delete(filePath); } catch { }
                }
                Response.ContentType = "application/json";
                return StatusCode(500, new { message = "Upload failed. Please try again." });
            }
        }
    }
}