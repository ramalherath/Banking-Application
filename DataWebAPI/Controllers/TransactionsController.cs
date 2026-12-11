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
using System.ComponentModel.DataAnnotations;

namespace DataWebAPI.Controllers
{
    [ApiController]
    [Route("api/transactions")]
    public class TransactionsController : ControllerBase
    {
        private readonly BankDbContext _db;
        private readonly ILogger<TransactionsController> _logger;

        public TransactionsController(BankDbContext db, ILogger<TransactionsController> logger)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<TransactionResponse>>> GetAll()
        {
            try
            {
                var list = await _db.Transactions
                    .Include(t => t.Account)
                        .ThenInclude(a => a.User)
                    .OrderByDescending(t => t.CreatedAtUtc)
                    .Select(t => new TransactionResponse
                    {
                        Id = t.Id,
                        AccountId = t.AccountId,
                        Type = t.Type,
                        Amount = t.Amount,
                        CreatedAtUtc = t.CreatedAtUtc,
                        Description = t.Description,
                        AccountNumber = t.Account.AccountNumber,
                        UserName = t.Account.User.Name
                    })
                    .ToListAsync();

                return Ok(list);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load transactions.");
                return Problem(detail: "An error occurred while retrieving transactions.", title: "Error retrieving transactions", statusCode: 500);
            }
        }

        [HttpPost("deposit/by-number/{accountNumber}")]
        public async Task<ActionResult<TransactionResponse>> DepositByNumber(string accountNumber, [FromBody] AmountRequest req)
        {
            if (string.IsNullOrWhiteSpace(accountNumber))
                return BadRequest(new { message = "accountNumber is required in the route." });

            if (req == null)
                return BadRequest(new { message = "Request body is required." });

            if (!TryValidateModel(req))
                return ValidationProblem(ModelState);

            if (req.Amount <= 0)
                return BadRequest(new { message = "Amount must be greater than 0." });

            try
            {
                await using var dbTransaction = await _db.Database.BeginTransactionAsync();

                var account = await _db.Accounts
                    .FirstOrDefaultAsync(a => a.AccountNumber == accountNumber);

                if (account == null)
                    return NotFound(new { message = "Account not found." });

                account.Balance += req.Amount;

                var tx = new Transaction
                {
                    AccountId = account.Id,
                    Type = TransactionType.Deposit,
                    Amount = req.Amount,
                    CreatedAtUtc = DateTime.UtcNow,
                    Description = "Deposit"
                };

                _db.Transactions.Add(tx);

                await _db.SaveChangesAsync();
                await dbTransaction.CommitAsync();

                var response = new TransactionResponse
                {
                    Id = tx.Id,
                    AccountId = tx.AccountId,
                    Type = tx.Type,
                    Amount = tx.Amount,
                    CreatedAtUtc = tx.CreatedAtUtc,
                    Description = tx.Description,
                };

                return Ok(response);
            }
            catch (DbUpdateConcurrencyException concurrencyEx)
            {
                _logger.LogWarning(concurrencyEx, "Concurrency error during deposit to account {AccountNumber}", accountNumber);
                return Conflict(new { message = "A concurrency conflict occurred. Please retry the operation." });
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database update error during deposit to account {AccountNumber}", accountNumber);
                return Problem(detail: "Database error while saving the deposit.", title: "Database error", statusCode: 500);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled error during deposit to account {AccountNumber}", accountNumber);
                return Problem(detail: "An unexpected error occurred while performing the deposit.", title: "Unexpected error", statusCode: 500);
            }
        }

        [HttpPost("withdraw/by-number/{accountNumber}")]
        public async Task<ActionResult<TransactionResponse>> WithdrawByNumber(string accountNumber, [FromBody] AmountRequest req)
        {
            if (string.IsNullOrWhiteSpace(accountNumber))
                return BadRequest(new { message = "accountNumber is required in the route." });

            if (req == null)
                return BadRequest(new { message = "Request body is required." });

            if (!TryValidateModel(req))
                return ValidationProblem(ModelState);

            if (req.Amount <= 0)
                return BadRequest(new { message = "Amount must be greater than 0." });

            try
            {
                await using var dbTransaction = await _db.Database.BeginTransactionAsync();

                var account = await _db.Accounts
                    .FirstOrDefaultAsync(a => a.AccountNumber == accountNumber);

                if (account == null)
                    return NotFound(new { message = "Account not found." });

                if (account.Balance - req.Amount < 0)
                    return BadRequest(new { message = "Insufficient funds." });

                account.Balance -= req.Amount;

                var tx = new Transaction
                {
                    AccountId = account.Id,
                    Type = TransactionType.Withdrawal,
                    Amount = req.Amount,
                    CreatedAtUtc = DateTime.UtcNow,
                    Description = "Withdrawal"
                };

                _db.Transactions.Add(tx);

                await _db.SaveChangesAsync();
                await dbTransaction.CommitAsync();

                var response = new TransactionResponse
                {
                    Id = tx.Id,
                    AccountId = tx.AccountId,
                    Type = tx.Type,
                    Amount = tx.Amount,
                    CreatedAtUtc = tx.CreatedAtUtc,
                    Description = tx.Description,
                };

                return Ok(response);
            }
            catch (DbUpdateConcurrencyException concurrencyEx)
            {
                _logger.LogWarning(concurrencyEx, "Concurrency error during withdrawal from account {AccountNumber}", accountNumber);
                return Conflict(new { message = "A concurrency conflict occurred. Please retry the operation." });
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database update error during withdrawal from account {AccountNumber}", accountNumber);
                return Problem(detail: "Database error while saving the withdrawal.", title: "Database error", statusCode: 500);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled error during withdrawal from account {AccountNumber}", accountNumber);
                return Problem(detail: "An unexpected error occurred while performing the withdrawal.", title: "Unexpected error", statusCode: 500);
            }
        }
    }
}
