using System.Threading.Tasks;
using API_Classes;
using BusinessWebAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace BusinessWebAPI.Controllers
{
    [ApiController]
    [Route("api/transactions")]
    public class TransactionsController : ControllerBase
    {
        private readonly DataClient _data;

        public TransactionsController(DataClient data) { _data = data; }

        [HttpGet] public async Task<IActionResult> GetAll() => await DataClient.ProxyBack(await _data.GetAllTransactions());

        [HttpPost("deposit/by-number/{accountNumber}")]
        public async Task<IActionResult> DepositByNumber(string accountNumber, [FromBody] AmountRequest r)
        {
            if (r == null || r.Amount <= 0) return BadRequest(new { message = "Amount must be > 0." });
            return await DataClient.ProxyBack(await _data.DepositByNumber(accountNumber, r));
        }

        [HttpPost("withdraw/by-number/{accountNumber}")]
        public async Task<IActionResult> WithdrawByNumber(string accountNumber, [FromBody] AmountRequest r)
        {
            if (r == null || r.Amount <= 0) return BadRequest(new { message = "Amount must be > 0." });
            return await DataClient.ProxyBack(await _data.WithdrawByNumber(accountNumber, r));
        }
    }
}