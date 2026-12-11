using Microsoft.AspNetCore.Mvc;
using API_Classes;
using DataWebAPI.Data;
using DataWebAPI.Models;
using DataWebAPI.Services;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;

namespace DataWebAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UsersController : ControllerBase
    {
        private readonly BankDbContext _context;
        private readonly ILogger<UsersController> _logger;

        public UsersController(BankDbContext context, ILogger<UsersController> logger)
        {
            _context = context;
            _logger = logger;
        }


        [HttpGet]
        public async Task<ActionResult<IEnumerable<SafeUserResponse>>> GetUsers()
        {
            try
            {
                var users = await _context.Users
                    .Select(u => new SafeUserResponse
                    {
                        Id = u.Id,
                        Name = u.Name,
                        Email = u.Email,
                        Address = u.Address,
                        Phone = u.Phone,
                        PictureUrl = u.PictureUrl,
                        IsActive = u.IsActive,
                        IsAdmin = u.IsAdmin
                    }).ToListAsync();

                return Ok(users);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching users.");
                return Problem(title: "An error occurred while fetching users.",
                               statusCode: 500,
                               detail: "Internal server error.");
            }
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<SafeUserResponse>> GetUser(int id)
        {
            try
            {
                var user = await _context.Users.FindAsync(id);
                if (user == null)
                    return NotFound(new { message = $"User with id {id} not found." });

                return Ok(new SafeUserResponse
                {
                    Id = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Address = user.Address,
                    Phone = user.Phone,
                    PictureUrl = user.PictureUrl,
                    IsActive = user.IsActive,
                    IsAdmin = user.IsAdmin
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching user id {UserId}.", id);
                return Problem(title: "An error occurred while fetching the user.",
                               statusCode: 500,
                               detail: "Internal server error.");
            }
        }

        [HttpGet("by-email")]
        public async Task<ActionResult<SafeUserResponse>> GetUserByEmail([FromQuery] string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return BadRequest(new { message = "Email query parameter is required." });

            try
            {
                var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
                if (user == null) return NotFound(new { message = $"User with email '{email}' not found." });

                return Ok(new SafeUserResponse
                {
                    Id = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Address = user.Address,
                    Phone = user.Phone,
                    PictureUrl = user.PictureUrl,
                    IsActive = user.IsActive,
                    IsAdmin = user.IsAdmin
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching user by email {Email}.", email);
                return Problem(title: "An error occurred while fetching the user.",
                               statusCode: 500,
                               detail: "Internal server error.");
            }
        }

        [HttpPost]
        public async Task<ActionResult<SafeUserResponse>> CreateUser([FromBody] CreateUserRequest request)
        {
            if (request == null) return BadRequest(new { message = "Request body is required." });
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            try
            {
                if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
                    return BadRequest(new { message = "Email and password are required." });

                if (await _context.Users.AnyAsync(u => u.Email == request.Email))
                    return Conflict(new { message = "Email already exists." });

                var hash = PasswordHasher.Hash(request.Password);
                var user = new User
                {
                    Name = request.Name,
                    Email = request.Email,
                    Address = request.Address,
                    Phone = request.Phone,
                    PictureUrl = request.PictureUrl,
                    PasswordHash = hash.Item1,
                    PasswordSalt = hash.Item2,
                    IsAdmin = request.IsAdmin,
                    IsActive = true
                };

                _context.Users.Add(user);
                await _context.SaveChangesAsync();

                var response = new SafeUserResponse
                {
                    Id = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Address = user.Address,
                    Phone = user.Phone,
                    PictureUrl = user.PictureUrl,
                    IsActive = user.IsActive,
                    IsAdmin = user.IsAdmin
                };

                return CreatedAtAction(nameof(GetUser), new { id = user.Id }, response);
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database update error while creating user with email {Email}.", request?.Email);
                return Problem(title: "Database error creating user.",
                               statusCode: 500,
                               detail: "An error occurred while saving the user.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while creating user.");
                return Problem(title: "Unexpected error creating user.",
                               statusCode: 500,
                               detail: "Internal server error.");
            }
        }

        [HttpPost("login")]
        public async Task<ActionResult<SafeUserResponse>> Login([FromBody] LoginRequest request)
        {
            if (request == null) return BadRequest(new { message = "Request body is required." });
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            try
            {
                var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == request.Email && u.IsActive);
                if (user == null || !PasswordHasher.Verify(request.Password, user.PasswordHash, user.PasswordSalt))
                    return Unauthorized(new { message = "Invalid credentials or inactive user." });

                return Ok(new SafeUserResponse
                {
                    Id = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Address = user.Address,
                    Phone = user.Phone,
                    PictureUrl = user.PictureUrl,
                    IsActive = user.IsActive,
                    IsAdmin = user.IsAdmin
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during login for email {Email}.", request?.Email);
                return Problem(title: "Login error.",
                               statusCode: 500,
                               detail: "Internal server error.");
            }
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserRequest request)
        {
            if (request == null) return BadRequest(new { message = "Request body is required." });
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            try
            {
                var user = await _context.Users.FindAsync(id);
                if (user == null) return NotFound(new { message = $"User with id {id} not found." });

                if (!string.IsNullOrEmpty(request.Name)) user.Name = request.Name;
                if (!string.IsNullOrEmpty(request.Email))
                {
                    if (await _context.Users.AnyAsync(u => u.Email == request.Email && u.Id != id))
                        return Conflict(new { message = "Email already exists." });
                    user.Email = request.Email;
                }
                if (!string.IsNullOrEmpty(request.Address)) user.Address = request.Address;
                if (!string.IsNullOrEmpty(request.Phone)) user.Phone = request.Phone;
                if (!string.IsNullOrEmpty(request.PictureUrl)) user.PictureUrl = request.PictureUrl;
                if (!string.IsNullOrEmpty(request.NewPassword))
                {
                    var hash = PasswordHasher.Hash(request.NewPassword);
                    user.PasswordHash = hash.Item1;
                    user.PasswordSalt = hash.Item2;
                }
                if (request.IsActive.HasValue) user.IsActive = request.IsActive.Value;
                if (request.IsAdmin.HasValue) user.IsAdmin = request.IsAdmin.Value;

                await _context.SaveChangesAsync();
                return NoContent();
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database update error while updating user id {UserId}.", id);
                return Problem(title: "Database error updating user.",
                               statusCode: 500,
                               detail: "An error occurred while saving changes.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while updating user id {UserId}.", id);
                return Problem(title: "Unexpected error updating user.",
                               statusCode: 500,
                               detail: "Internal server error.");
            }
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            try
            {
                var user = await _context.Users.FindAsync(id);
                if (user == null) return NotFound(new { message = $"User with id {id} not found." });

                _context.Users.Remove(user);
                await _context.SaveChangesAsync();
                return NoContent();
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database update error while deleting user id {UserId}.", id);
                return Problem(title: "Database error deleting user.",
                               statusCode: 500,
                               detail: "An error occurred while deleting the user.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while deleting user id {UserId}.", id);
                return Problem(title: "Unexpected error deleting user.",
                               statusCode: 500,
                               detail: "Internal server error.");
            }
        }
    }
}
