using System.Threading.Tasks;
using API_Classes;
using BusinessWebAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace BusinessWebAPI.Controllers
{
    [ApiController]
    [Route("api/audit-logs")]
    public class AuditLogsController : ControllerBase
    {
        private readonly DataClient _data;

        public AuditLogsController(DataClient data) => _data = data;

        [HttpGet]
        public async Task<IActionResult> GetAll() => await DataClient.ProxyBack(await _data.GetAllAuditLogs());

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateAuditRequest r) => await DataClient.ProxyBack(await _data.CreateAuditLog(r));
    }
}