using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using API_Classes;
using DataWebAPI.Data;
using DataWebAPI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DataWebAPI.Controllers
{
    [ApiController]
    [Route("api/audit-logs")]
    public class AuditLogsController : ControllerBase
    {
        private readonly BankDbContext _db;
        private readonly ILogger<AuditLogsController> _logger;

        public AuditLogsController(BankDbContext db, ILogger<AuditLogsController> logger)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }


        [HttpGet]
        public async Task<ActionResult<IEnumerable<AuditLogResponse>>> GetAll()
        {
            try
            {
                var logs = await _db.AuditLogs
                    .OrderByDescending(l => l.Timestamp)
                    .Select(l => new AuditLogResponse
                    {
                        Id = l.Id,
                        AdminId = l.AdminId,
                        Action = l.Action,
                        Timestamp = l.Timestamp,
                        Details = l.Details
                    })
                    .ToListAsync();

                return Ok(logs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get audit logs.");
                var pd = new ProblemDetails
                {
                    Title = "An error occurred while fetching audit logs.",
                    Detail = "The server encountered an unexpected condition. Check server logs for details.",
                    Status = 500
                };
                return StatusCode(500, pd);
            }
        }

        [HttpPost]
        public async Task<ActionResult<AuditLogResponse>> Create([FromBody] CreateAuditRequest req)
        {

            if (req == null)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Invalid request body.",
                    Detail = "Request body is required.",
                    Status = 400
                });
            }

            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(req.Action))
                errors.Add("Action is required and cannot be empty.");

            if (!string.IsNullOrEmpty(req.Action) && req.Action.Length > 200)
                errors.Add("Action must be 200 characters or fewer.");

            if (!string.IsNullOrEmpty(req.Details) && req.Details.Length > 2000)
                errors.Add("Details must be 2000 characters or fewer.");

            if (req.AdminId <= 0)
                errors.Add("AdminId must be a positive integer.");

            if (errors.Any())
            {
                return BadRequest(new ValidationProblemDetails(
                    errors.Select((e, i) => new KeyValuePair<string, string[]>($"error{i}", new[] { e }))
                        .ToDictionary(k => k.Key, v => v.Value))
                {
                    Title = "Validation failed for the audit log request.",
                    Status = 400
                });
            }

            try
            {
                try
                {
                    var usersProperty = _db.GetType().GetProperty("Users");
                    if (usersProperty != null)
                    {
                        var usersQueryable = usersProperty.GetValue(_db) as IQueryable<object>;
                        if (usersQueryable != null)
                        {
                            var adminExists = await _db.Users.AnyAsync(u => u.Id == req.AdminId);
                            if (!adminExists)
                            {
                                return NotFound(new ProblemDetails
                                {
                                    Title = "Admin not found.",
                                    Detail = $"No admin/user record with id {req.AdminId} was found.",
                                    Status = 404
                                });
                            }
                        }
                    }
                }
                catch (Exception checkEx)
                {
                    _logger.LogWarning(checkEx, "Admin existence check failed or not applicable. Continuing without it.");
                }

                var log = new AuditLog
                {
                    AdminId = req.AdminId,
                    Action = req.Action.Trim(),
                    Details = (req.Details ?? string.Empty).Trim(),
                    Timestamp = DateTime.UtcNow
                };

                _db.AuditLogs.Add(log);
                await _db.SaveChangesAsync();

                var resp = new AuditLogResponse
                {
                    Id = log.Id,
                    AdminId = log.AdminId,
                    Action = log.Action,
                    Timestamp = log.Timestamp,
                    Details = log.Details
                };

                return Created(string.Empty, resp);
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database update error while creating audit log. Request: {@Request}", req);
                var pd = new ProblemDetails
                {
                    Title = "Database error",
                    Detail = "Failed to save audit log to the database. See server logs for details.",
                    Status = 500
                };
                return StatusCode(500, pd);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while creating audit log. Request: {@Request}", req);
                var pd = new ProblemDetails
                {
                    Title = "An unexpected error occurred",
                    Detail = "The server encountered an unexpected error while processing the request. See server logs for details.",
                    Status = 500
                };
                return StatusCode(500, pd);
            }
        }
    }
}
