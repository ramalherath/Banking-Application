using System.Threading.Tasks;
using API_Classes;
using BusinessWebAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace BusinessWebAPI.Controllers
{
    [ApiController]
    [Route("api/users")]
    public class UsersController : ControllerBase
    {
        private readonly DataClient _data;
        private readonly ILogger<UsersController> _logger;

        public UsersController(DataClient data, ILogger<UsersController> logger)
        {
            _data = data;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            _logger.LogInformation("GetAllUsers");
            return await DataClient.ProxyBack(await _data.GetAllUsers());
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateUserRequest r)
        {
            _logger.LogInformation("CreateUser for email: {Email}", r.Email);
            return await DataClient.ProxyBack(await _data.CreateUser(r));
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Get(int id)
        {
            _logger.LogInformation("GetUser ID: {Id}", id);
            return await DataClient.ProxyBack(await _data.GetUser(id));
        }

        [HttpGet("by-email")]
        public async Task<IActionResult> GetByEmail([FromQuery] string email)
        {
            _logger.LogInformation("GetUserByEmail: {Email}", email);
            return await DataClient.ProxyBack(await _data.GetUserByEmail(email));
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateUserRequest r)
        {
            _logger.LogInformation("UpdateUser ID: {Id}", id);
            return await DataClient.ProxyBack(await _data.UpdateUser(id, r));
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            _logger.LogInformation("DeleteUser ID: {Id}", id);
            return await DataClient.ProxyBack(await _data.DeleteUser(id));
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest r)
        {
            _logger.LogInformation("Login for email: {Email}", r.Email);
            return await DataClient.ProxyBack(await _data.Login(r));
        }
    }
}