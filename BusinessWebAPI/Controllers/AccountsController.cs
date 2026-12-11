using System;
using System.Threading.Tasks;
using API_Classes;
using BusinessWebAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace BusinessWebAPI.Controllers
{
    [ApiController]
    [Route("api/accounts")]
    public class AccountsController : ControllerBase
    {
        private readonly DataClient _data;
        public AccountsController(DataClient data) { _data = data; }
        
        [HttpPost] public async Task<IActionResult> Create([FromBody] CreateAccountRequest r) => await DataClient.ProxyBack(await _data.CreateAccount(r));

        [HttpGet("{id:int}")] public async Task<IActionResult> Get(int id) => await DataClient.ProxyBack(await _data.GetAccount(id));

        [HttpGet("by-number/{no}")] public async Task<IActionResult> GetByNumber(string no) => await DataClient.ProxyBack(await _data.GetAccountByNumber(no));

        [HttpGet("by-user/{userId:int}")] public async Task<IActionResult> GetByUser(int userId) => await DataClient.ProxyBack(await _data.GetAccountsByUser(userId));

        [HttpPut("by-number/{no}")] public async Task<IActionResult> UpdateByNumber(string no, [FromBody] UpdateAccountByNumberRequest r) => await DataClient.ProxyBack(await _data.UpdateAccountByNumber(no, r));

        [HttpDelete("by-number/{no}")] public async Task<IActionResult> DeleteByNumber(string no) => await DataClient.ProxyBack(await _data.DeleteAccountByNumber(no));

        [HttpGet("{id:int}/transactions")] public async Task<IActionResult> History(int id, [FromQuery] DateTime? start, [FromQuery] DateTime? end) => await DataClient.ProxyBack(await _data.GetTransactionsForAccount(id, start, end));

        [HttpGet("unique-number")]
        public async Task<IActionResult> GetUniqueNumber()
        {
            return await DataClient.ProxyBack(await _data.GetUniqueAccountNumber());
        }

        [HttpPost("transfer")]
        public async Task<IActionResult> Transfer([FromBody] TransferRequest r)
        {
            if (r == null || r.FromAccountNumber == r.ToAccountNumber || r.Amount <= 0)
                return BadRequest(new { message = "Invalid transfer request." });
            return await DataClient.ProxyBack(await _data.Transfer(r));
        }
    }
}