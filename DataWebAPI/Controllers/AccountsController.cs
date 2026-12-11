using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using API_Classes;
using DataWebAPI.Data;
using DataWebAPI.Models;
using DataWebAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DataWebAPI.Controllers
{
    [ApiController]
    [Route("api/accounts")]
    public class AccountsController : ControllerBase
    {
        private readonly BankDbContext _db;
        private readonly ILogger<AccountsController> _logger;
        private const int UNIQUE_NUMBER_MAX_ATTEMPTS = 50;

        public AccountsController(BankDbContext db, ILogger<AccountsController> logger)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        [HttpPost]
        public async Task<ActionResult<AccountResponse>> Create([FromBody] CreateAccountRequest req)
        {
            if (req == null) return BadRequest(new { message = "Request body is required." });
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            if (req.OpeningBalance < 0m)
                return BadRequest(new { message = "OpeningBalance cannot be negative." });

            try
            {
                var user = await _db.Users.FindAsync(req.UserId);
                if (user == null || !user.IsActive)
                    return BadRequest(new { message = "User not found or inactive." });

                var accNo = !string.IsNullOrWhiteSpace(req.AccountNumber) ? req.AccountNumber.Trim() : await UniqueNumber();

                if (await _db.Accounts.AnyAsync(x => x.AccountNumber == accNo))
                    return Conflict(new { message = "AccountNumber already exists." });

                var a = new Account
                {
                    UserId = req.UserId,
                    AccountNumber = accNo,
                    Balance = 0m,
                    Transactions = new List<Transaction>()
                };

                if (req.OpeningBalance > 0m)
                {
                    a.Balance = req.OpeningBalance;
                    a.Transactions.Add(new Transaction
                    {
                        Type = TransactionType.Deposit,
                        Amount = req.OpeningBalance,
                        CreatedAtUtc = DateTime.UtcNow,
                        Description = "Opening deposit"
                    });
                }

                _db.Accounts.Add(a);
                await _db.SaveChangesAsync();

                var resp = new AccountResponse
                {
                    Id = a.Id,
                    AccountNumber = a.AccountNumber,
                    Balance = a.Balance,
                    UserId = a.UserId
                };

                return CreatedAtAction(nameof(GetByNumber), new { no = a.AccountNumber }, resp);
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "DB error while creating account for user {UserId}", req.UserId);
                return StatusCode(500, new { message = "Database error while creating account." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while creating account for user {UserId}", req.UserId);
                return Problem(detail: "Unexpected error while creating account.", statusCode: 500);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<AccountResponse>> Get(int id)
        {
            try
            {
                var a = await _db.Accounts.FindAsync(id);
                if (a == null) return NotFound(new { message = "Account not found." });
                return new AccountResponse { Id = a.Id, AccountNumber = a.AccountNumber, Balance = a.Balance, UserId = a.UserId };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching account id {AccountId}", id);
                return Problem(detail: "Failed to fetch account.", statusCode: 500);
            }
        }

        [HttpGet("by-number/{no}")]
        public async Task<ActionResult<AccountResponse>> GetByNumber(string no)
        {
            if (string.IsNullOrWhiteSpace(no)) return BadRequest(new { message = "Account number is required." });

            try
            {
                var a = await _db.Accounts.FirstOrDefaultAsync(x => x.AccountNumber == no);
                if (a == null) return NotFound(new { message = "Account not found." });
                return new AccountResponse { Id = a.Id, AccountNumber = a.AccountNumber, Balance = a.Balance, UserId = a.UserId };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching account by number {AccountNumber}", no);
                return Problem(detail: "Failed to fetch account.", statusCode: 500);
            }
        }

        [HttpGet("by-user/{userId:int}")]
        public async Task<ActionResult<IEnumerable<AccountResponse>>> GetByUser(int userId)
        {
            try
            {
                if (!await _db.Users.AnyAsync(u => u.Id == userId && u.IsActive))
                    return NotFound(new { message = "User not found or inactive." });

                var list = await _db.Accounts
                    .Where(a => a.UserId == userId)
                    .Select(a => new AccountResponse { Id = a.Id, AccountNumber = a.AccountNumber, Balance = a.Balance, UserId = a.UserId })
                    .ToListAsync();

                return list;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching accounts for user {UserId}", userId);
                return Problem(detail: "Failed to fetch accounts for user.", statusCode: 500);
            }
        }

        [HttpPut("by-number/{no}")]
        public async Task<IActionResult> UpdateByNumber(string no, [FromBody] UpdateAccountByNumberRequest req)
        {
            if (string.IsNullOrWhiteSpace(no)) return BadRequest(new { message = "Account number is required in path." });
            if (req == null) return BadRequest(new { message = "Request body is required." });
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            try
            {
                var a = await _db.Accounts.FirstOrDefaultAsync(x => x.AccountNumber == no);
                if (a == null) return NotFound(new { message = "Account not found." });

                if (!string.IsNullOrWhiteSpace(req.AccountNumber) && req.AccountNumber != a.AccountNumber)
                {
                    var exists = await _db.Accounts.AnyAsync(x => x.AccountNumber == req.AccountNumber && x.Id != a.Id);
                    if (exists) return Conflict(new { message = "AccountNumber already in use." });
                    a.AccountNumber = req.AccountNumber.Trim();
                }

                if (req.NewBalance.HasValue)
                {
                    if (req.NewBalance.Value < 0m) return BadRequest(new { message = "NewBalance cannot be negative." });

                    var delta = req.NewBalance.Value - a.Balance;
                    if (delta != 0m)
                    {
                        a.Balance = req.NewBalance.Value;
                        _db.Transactions.Add(new Transaction
                        {
                            AccountId = a.Id,
                            Type = delta > 0m ? TransactionType.Deposit : TransactionType.Withdrawal,
                            Amount = Math.Abs(delta),
                            CreatedAtUtc = DateTime.UtcNow,
                            Description = delta > 0m ? "Balance adjustment deposit" : "Balance adjustment withdrawal"
                        });
                    }
                }

                if (req.Holder != null)
                {
                    var u = await _db.Users.FirstOrDefaultAsync(x => x.Id == a.UserId);
                    if (u == null) return BadRequest(new { message = "Account has no holder." });

                    if (!string.IsNullOrWhiteSpace(req.Holder.Email) && req.Holder.Email != u.Email)
                    {
                        var emailAttr = new EmailAddressAttribute();
                        if (!emailAttr.IsValid(req.Holder.Email))
                            return BadRequest(new { message = "Holder.Email is not a valid email address." });

                        var emailInUse = await _db.Users.AnyAsync(x => x.Email == req.Holder.Email && x.Id != u.Id);
                        if (emailInUse) return Conflict(new { message = "Email already exists." });

                        u.Email = req.Holder.Email.Trim();
                    }

                    if (!string.IsNullOrWhiteSpace(req.Holder.Name)) u.Name = req.Holder.Name.Trim();
                    if (!string.IsNullOrWhiteSpace(req.Holder.Address)) u.Address = req.Holder.Address.Trim();
                    if (!string.IsNullOrWhiteSpace(req.Holder.Phone)) u.Phone = req.Holder.Phone.Trim();
                    if (!string.IsNullOrWhiteSpace(req.Holder.PictureUrl)) u.PictureUrl = req.Holder.PictureUrl.Trim();

                    if (!string.IsNullOrWhiteSpace(req.Holder.NewPassword))
                    {
                        var hs = PasswordHasher.Hash(req.Holder.NewPassword);
                        u.PasswordHash = hs.Item1;
                        u.PasswordSalt = hs.Item2;
                    }

                    if (req.Holder.IsActive.HasValue) u.IsActive = req.Holder.IsActive.Value;
                    if (req.Holder.IsAdmin.HasValue) u.IsAdmin = req.Holder.IsAdmin.Value;
                }

                await _db.SaveChangesAsync();
                return NoContent();
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "DB error while updating account {AccountNumber}", no);
                return StatusCode(500, new { message = "Database error while updating account." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while updating account {AccountNumber}", no);
                return Problem(detail: "Unexpected error while updating account.", statusCode: 500);
            }
        }

        [HttpDelete("by-number/{no}")]
        public async Task<IActionResult> DeleteByNumber(string no)
        {
            if (string.IsNullOrWhiteSpace(no)) return BadRequest(new { message = "Account number is required." });

            try
            {
                var a = await _db.Accounts.FirstOrDefaultAsync(x => x.AccountNumber == no);
                if (a == null) return NotFound(new { message = "Account not found." });

                _db.Accounts.Remove(a);
                await _db.SaveChangesAsync();
                return NoContent();
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "DB error while deleting account {AccountNumber}", no);
                return StatusCode(500, new { message = "Database error while deleting account." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while deleting account {AccountNumber}", no);
                return Problem(detail: "Unexpected error while deleting account.", statusCode: 500);
            }
        }

        [HttpGet("{id:int}/transactions")]
        public async Task<ActionResult<IEnumerable<TransactionResponse>>> History(
            int id,
            [FromQuery] DateTime? start,
            [FromQuery] DateTime? end)
        {
            try
            {
                if (!await _db.Accounts.AnyAsync(x => x.Id == id)) return NotFound(new { message = "Account not found." });

                var query = _db.Transactions.Where(t => t.AccountId == id);

                if (start.HasValue)
                {
                    var startDate = start.Value.Date;
                    query = query.Where(t => t.CreatedAtUtc >= startDate);
                }

                if (end.HasValue)
                {
                    var nextDay = end.Value.Date.AddDays(1);
                    query = query.Where(t => t.CreatedAtUtc < nextDay);
                }

                var list = await query
                    .OrderByDescending(t => t.CreatedAtUtc)
                    .Select(t => new TransactionResponse
                    {
                        Id = t.Id,
                        AccountId = t.AccountId,
                        Type = t.Type,
                        Amount = t.Amount,
                        CreatedAtUtc = t.CreatedAtUtc,
                        Description = t.Description
                    })
                    .ToListAsync();

                return list;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching transaction history for account {AccountId}", id);
                return Problem(detail: "Failed to fetch transaction history.", statusCode: 500);
            }
        }

        [HttpPost("transfer")]
        public async Task<IActionResult> Transfer([FromBody] TransferRequest request)
        {
            if (request == null) return BadRequest(new { message = "Request body is required." });
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            if (request.Amount <= 0m)
                return BadRequest(new { message = "Amount must be greater than zero." });

            if (string.IsNullOrWhiteSpace(request.FromAccountNumber) || string.IsNullOrWhiteSpace(request.ToAccountNumber))
                return BadRequest(new { message = "FromAccountNumber and ToAccountNumber are required." });

            if (request.FromAccountNumber == request.ToAccountNumber)
                return BadRequest(new { message = "Source and destination accounts must be different." });

            using (var tx = await _db.Database.BeginTransactionAsync())
            {
                try
                {
                    var fromAccount = await _db.Accounts
                        .Include(a => a.Transactions)
                        .FirstOrDefaultAsync(a => a.AccountNumber == request.FromAccountNumber);
                    var toAccount = await _db.Accounts
                        .Include(a => a.Transactions)
                        .FirstOrDefaultAsync(a => a.AccountNumber == request.ToAccountNumber);

                    if (fromAccount == null || toAccount == null)
                        return NotFound(new { message = "Account not found." });

                    if (fromAccount.Balance < request.Amount)
                        return BadRequest(new { message = "Insufficient funds." });

                    fromAccount.Balance -= request.Amount;
                    toAccount.Balance += request.Amount;

                    var utcNow = DateTime.UtcNow;

                    var fromTx = new Transaction
                    {
                        AccountId = fromAccount.Id,
                        Type = TransactionType.Transfer,
                        Amount = request.Amount,
                        CreatedAtUtc = utcNow,
                        Description = $"Transfer to {request.ToAccountNumber}: {request.Description}"
                    };
                    _db.Transactions.Add(fromTx);

                    var toTx = new Transaction
                    {
                        AccountId = toAccount.Id,
                        Type = TransactionType.Deposit,
                        Amount = request.Amount,
                        CreatedAtUtc = utcNow,
                        Description = $"Transfer from {request.FromAccountNumber}: {request.Description}"
                    };
                    _db.Transactions.Add(toTx);

                    await _db.SaveChangesAsync();
                    await tx.CommitAsync();

                    return Ok(new { message = "Transfer successful." });
                }
                catch (DbUpdateException dbEx)
                {
                    _logger.LogError(dbEx, "DB error during transfer from {From} to {To}", request.FromAccountNumber, request.ToAccountNumber);
                    try { await tx.RollbackAsync(); } catch { }
                    return StatusCode(500, new { message = "Database error during transfer." });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Unexpected error during transfer from {From} to {To}", request.FromAccountNumber, request.ToAccountNumber);
                    try { await tx.RollbackAsync(); } catch { }
                    return Problem(detail: "Unexpected error during transfer.", statusCode: 500);
                }
            }
        }

        [HttpGet("unique-number")]
        public async Task<IActionResult> GetUniqueNumber()
        {
            try
            {
                var num = await UniqueNumber();
                return Ok(new { number = num });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to generate unique account number.");
                return StatusCode(500, new { message = "Failed to generate unique account number." });
            }
        }

        private async Task<string> UniqueNumber()
        {
            for (int attempt = 0; attempt < UNIQUE_NUMBER_MAX_ATTEMPTS; attempt++)
            {
                var n = "ACC-" + System.Random.Shared.Next(0, 999999).ToString("D6");
                if (!await _db.Accounts.AnyAsync(a => a.AccountNumber == n)) return n;
            }

            _logger.LogError("Failed to generate unique account number after {Attempts} attempts", UNIQUE_NUMBER_MAX_ATTEMPTS);
            throw new InvalidOperationException("Unable to generate unique account number; please try again later.");
        }
    }
}
