using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System.Threading.Tasks;
using System.Security.Claims;
using RestSharp;
using BankWebApp.Controllers;

namespace BankWebApp.Controllers
{
    public class UserDashboardController : Controller
    {
        private readonly RestClient _client;

        public UserDashboardController(RestClient client)
        {
            _client = client;
        }

        [HttpGet]
        [Route("UserDashboard")]
        public async Task<IActionResult> Index()
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            if (userId == 0)
            {
                return RedirectToAction("Login", "Account");
            }

            var model = new UserDashboardViewModel();
            await model.LoadData(userId, _client);
            return View("Index", model);
        }

        [HttpGet]
        public async Task<IActionResult> LoadAccount(int id, string start, string end)
        {
            var model = new UserDashboardViewModel();
            await model.LoadTransactions(id, _client, start != null ? DateTime.Parse(start) : null, end != null ? DateTime.Parse(end) : null);
            return Json(new { account = model.SelectedAccount, transactions = model.Transactions });
        }
    }
}