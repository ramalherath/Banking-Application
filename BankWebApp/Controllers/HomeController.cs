using API_Classes;
using BankWebApp.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using RestSharp;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace BankWebApp.Controllers
{
    [Route("")]
    public class HomeController : Controller
    {
        private readonly RestClient _client = new RestClient("http://localhost:7200/api/");
        private readonly ILogger<HomeController> _logger;

        private const string SessionUserIdKey = "UserId";
        private const string SessionUserRoleKey = "UserRole";
        private const string SessionAdminIdKey = "AdminId";
        private const string SessionAdminRoleKey = "AdminRole";
        private const string SessionActiveRoleKey = "ActiveRole";

        public HomeController(ILogger<HomeController> logger) => _logger = logger;

        private int? GetUserSessionId() => HttpContext.Session.GetInt32(SessionUserIdKey);
        private int? GetAdminSessionId() => HttpContext.Session.GetInt32(SessionAdminIdKey);
        private string? GetActiveRole() => HttpContext.Session.GetString(SessionActiveRoleKey);

        private void SetUserSession(int id)
        {
            HttpContext.Session.SetInt32(SessionUserIdKey, id);
            HttpContext.Session.SetString(SessionUserRoleKey, "User");
            HttpContext.Session.SetString(SessionActiveRoleKey, "User");
        }

        private void SetAdminSession(int id)
        {
            HttpContext.Session.SetInt32(SessionAdminIdKey, id);
            HttpContext.Session.SetString(SessionAdminRoleKey, "Admin");
            HttpContext.Session.SetString(SessionActiveRoleKey, "Admin");
        }

        private void ClearUserSession()
        {
            HttpContext.Session.Remove(SessionUserIdKey);
            HttpContext.Session.Remove(SessionUserRoleKey);
            if (GetActiveRole() == "User") HttpContext.Session.Remove(SessionActiveRoleKey);
        }

        private void ClearAdminSession()
        {
            HttpContext.Session.Remove(SessionAdminIdKey);
            HttpContext.Session.Remove(SessionAdminRoleKey);
            if (GetActiveRole() == "Admin") HttpContext.Session.Remove(SessionActiveRoleKey);
        }

        [HttpGet("")]
        public IActionResult Index() => View();

        [HttpGet("login")]
        public IActionResult Login([FromQuery] bool? admin)
        {
            ViewBag.AdminLogin = admin.GetValueOrDefault(false);
            return View();
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(string email, string password, bool? admin)
        {
            var isAdminLogin = admin.GetValueOrDefault(false);

            var loginReq = new RestRequest("users/login", Method.Post)
                .AddJsonBody(new LoginRequest { Email = email, Password = password });
            var loginResp = await _client.ExecuteAsync(loginReq);

            if (!loginResp.IsSuccessful || string.IsNullOrEmpty(loginResp.Content))
            {
                TempData["Error"] = "Invalid credentials.";
                ViewBag.AdminLogin = isAdminLogin;
                return View();
            }

            var user = JsonConvert.DeserializeObject<SafeUserResponse>(loginResp.Content ?? "");
            if (user == null)
            {
                TempData["Error"] = "Login failed.";
                ViewBag.AdminLogin = isAdminLogin;
                return View();
            }

            if (isAdminLogin && !user.IsAdmin)
            {
                TempData["Error"] = "This is the admin login. That account is not an admin.";
                ViewBag.AdminLogin = true;
                return View("Login");
            }
            if (!isAdminLogin && user.IsAdmin)
            {
                TempData["Error"] = "This is the user login. That account is an admin.";
                ViewBag.AdminLogin = false;
                return View("Login");
            }

            if (isAdminLogin)
            {
                SetAdminSession(user.Id);
            }
            else
            {
                SetUserSession(user.Id);
            }

            return RedirectToAction(isAdminLogin ? "AdminDashboard" : "UserDashboard");
        }


        [HttpGet("logout")]
        public IActionResult Logout()
        {
            var role = (Request.Query["role"].Count > 0) ? Request.Query["role"].ToString().ToLowerInvariant() : "";

            if (Request.Query["confirm"] != "true")
            {
                return RedirectToAction("Index", new { logoutConfirm = true, role = role });
            }

            if (string.IsNullOrEmpty(role))
            {
                HttpContext.Session.Clear();
            }
            else if (role == "admin")
            {
                ClearAdminSession();
            }
            else if (role == "user")
            {
                ClearUserSession();
            }
            else
            {
                HttpContext.Session.Clear();
            }

            return RedirectToAction("Index");
        }

        [HttpGet("user-dashboard")]
        public async Task<IActionResult> UserDashboard()
        {
            var userId = GetUserSessionId();
            if (userId == null) return RedirectToAction("Login");

            var viewModel = new UserDashboardVM();
            await viewModel.LoadData(userId.Value, _client);
            return View(viewModel);
        }

        [HttpPost("transfer")]
        public async Task<IActionResult> Transfer([FromBody] TransferRequest request)
        {
            var userId = GetUserSessionId();
            if (userId == null)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return Json(new { success = false, message = "Session expired. Please login again." });
                return RedirectToAction("Login");
            }

            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            try
            {
                _logger.LogInformation("Transfer request: {FromAccountNumber} -> {ToAccountNumber} Amount: {Amount}",
                    request.FromAccountNumber, request.ToAccountNumber, request.Amount);

                var r = new RestRequest("accounts/transfer", Method.Post).AddJsonBody(request);
                var resp = await _client.ExecuteAsync(r);

                if (resp.IsSuccessful)
                {
                    var accountsReq = new RestRequest($"accounts/by-user/{userId}", Method.Get);
                    var accountsResp = await _client.ExecuteAsync(accountsReq);
                    var updatedAccounts = JsonConvert.DeserializeObject<List<AccountResponse>>(accountsResp.Content ?? "[]") ?? new List<AccountResponse>();

                    if (isAjax)
                    {
                        return Json(new
                        {
                            success = true,
                            message = "Transfer successful.",
                            updatedAccounts = updatedAccounts.Select(a => new {
                                id = a.Id,
                                accountNumber = a.AccountNumber,
                                balance = a.Balance
                            }).ToList()
                        });
                    }

                    TempData["Message"] = "Transfer successful.";
                }
                else
                {
                    string errorMessage = "Transfer failed.";
                    try
                    {
                        var err = JsonConvert.DeserializeObject<dynamic>(resp.Content ?? "{}");
                        errorMessage = "Transfer failed: " + (err?.message ?? "Unknown error.");
                    }
                    catch { }

                    _logger.LogError("Transfer failed: {ErrorMessage}", errorMessage);

                    if (isAjax)
                        return Json(new { success = false, message = errorMessage });

                    TempData["Error"] = errorMessage;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during transfer");
                if (isAjax)
                    return Json(new { success = false, message = "An error occurred during transfer." });

                TempData["Error"] = "An error occurred during transfer.";
            }

            return isAjax ? Json(new { success = false, message = "Unexpected error." }) : RedirectToAction("UserDashboard");
        }

        [HttpGet("loadaccount")]
        public async Task<IActionResult> LoadAccount(int id, string? start, string? end)
        {
            var userId = GetUserSessionId();
            if (userId == null) return Unauthorized();

            var accResp = await _client.ExecuteAsync(new RestRequest($"accounts/{id}", Method.Get));
            if (!accResp.IsSuccessful || string.IsNullOrEmpty(accResp.Content))
                return NotFound();

            AccountResponse? account = JsonConvert.DeserializeObject<AccountResponse>(accResp.Content ?? "");
            if (account == null || account.UserId != userId) return Unauthorized();

            var txReq = new RestRequest($"accounts/{id}/transactions", Method.Get);
            if (!string.IsNullOrEmpty(start)) txReq.AddQueryParameter("start", start);
            if (!string.IsNullOrEmpty(end)) txReq.AddQueryParameter("end", end);

            var txResp = await _client.ExecuteAsync(txReq);
            var transactions = JsonConvert.DeserializeObject<List<TransactionResponse>>(txResp.Content ?? "[]")
                               ?? new List<TransactionResponse>();

            return Json(new { account, transactions });
        }

        [HttpGet("profile-edit")]
        public async Task<IActionResult> ProfileEdit()
        {
            var uid = GetUserSessionId() ?? GetAdminSessionId();
            if (uid == null) return RedirectToAction("Login");

            var resp = await _client.ExecuteAsync(new RestRequest($"users/{uid}", Method.Get));
            var me = resp.IsSuccessful && !string.IsNullOrEmpty(resp.Content)
                ? JsonConvert.DeserializeObject<SafeUserResponse>(resp.Content ?? "")
                : new SafeUserResponse();

            return View(me);
        }

        public class ProfileEditForm
        {
            public string? Name { get; set; }
            public string? Email { get; set; }
            public string? Phone { get; set; }
            public string? PictureUrl { get; set; }
            public string? CurrentPassword { get; set; }
            public string? NewPassword { get; set; }
            public bool? IsActive { get; set; }
            public bool? IsAdmin { get; set; }
        }

        [HttpPost("profile-edit")]
        public async Task<IActionResult> ProfileEdit(ProfileEditForm form)
        {
            var uid = GetUserSessionId() ?? GetAdminSessionId();
            if (uid == null)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return Unauthorized(new { success = false, message = "Not authenticated." });

                return RedirectToAction("Login");
            }

            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest"
                         || (Request.ContentType != null && Request.ContentType.Contains("application/json"));

            if (!string.IsNullOrEmpty(form.NewPassword))
            {
                var meResp = await _client.ExecuteAsync(new RestRequest($"users/{uid}", Method.Get));
                var me = JsonConvert.DeserializeObject<SafeUserResponse>(meResp.Content ?? "");
                var emailToVerify = me?.Email ?? form.Email ?? "";

                if (string.IsNullOrEmpty(form.CurrentPassword))
                {
                    var message = "Enter your current password to set a new one.";
                    if (isAjax) return BadRequest(new { success = false, message });
                    TempData["Error"] = message;
                    return RedirectToAction("ProfileEdit");
                }

                var login = await _client.ExecuteAsync(
                    new RestRequest("users/login", Method.Post)
                        .AddJsonBody(new LoginRequest { Email = emailToVerify, Password = form.CurrentPassword })
                );
                if (!login.IsSuccessful)
                {
                    var message = "Current password is incorrect.";
                    if (isAjax) return BadRequest(new { success = false, message });
                    TempData["Error"] = message;
                    return RedirectToAction("ProfileEdit");
                }
            }

            var update = new UpdateUserRequest
            {
                Name = form.Name,
                Email = form.Email,
                Phone = form.Phone,
                PictureUrl = form.PictureUrl,
                NewPassword = string.IsNullOrEmpty(form.NewPassword) ? null : form.NewPassword,
                IsActive = form.IsActive,
                IsAdmin = form.IsAdmin
            };

            var put = await _client.ExecuteAsync(new RestRequest($"users/{uid}", Method.Put).AddJsonBody(update));
            if (!put.IsSuccessful)
            {
                var msg = "Update failed.";
                try
                {
                    var body = put.Content ?? "{}";
                    dynamic d = JsonConvert.DeserializeObject<dynamic>(body);
                    if (d?.message != null) msg = (string)d.message;
                }
                catch { }

                if (isAjax)
                    return StatusCode((int)(put.StatusCode == 0 ? System.Net.HttpStatusCode.InternalServerError : put.StatusCode),
                                      new { success = false, message = msg });

                TempData["Error"] = msg;
                return RedirectToAction("ProfileEdit");
            }


            if (isAjax)
            {

                SafeUserResponse? updated = null;
                try
                {
                    var meResp = await _client.ExecuteAsync(new RestRequest($"users/{uid}", Method.Get));
                    if (meResp.IsSuccessful && !string.IsNullOrEmpty(meResp.Content))
                        updated = JsonConvert.DeserializeObject<SafeUserResponse>(meResp.Content ?? "");
                }
                catch {  }

                return Ok(new { success = true, message = "Profile updated.", user = updated });
            }

            TempData["Message"] = "Profile updated.";
            return RedirectToAction("ProfileEdit");
        }


        [HttpPatch("profile-picture")]
        public async Task<IActionResult> UpdateProfilePicture([FromBody] string pictureUrl)
        {
            var uid = GetUserSessionId() ?? GetAdminSessionId();
            if (uid == null) return Unauthorized();

            var update = new UpdateUserRequest { PictureUrl = pictureUrl };
            var put = await _client.ExecuteAsync(new RestRequest($"users/{uid}", Method.Put).AddJsonBody(update));
            if (!put.IsSuccessful)
            {
                return StatusCode((int)put.StatusCode);
            }

            return Ok();
        }

        [HttpGet("admin/profile-edit")]
        public async Task<IActionResult> AdminProfileEdit()
        {
            var uid = GetAdminSessionId();
            if (uid == null)
                return RedirectToAction("Login", new { admin = true });

            var resp = await _client.ExecuteAsync(new RestRequest($"users/{uid}", Method.Get));
            var me = resp.IsSuccessful && !string.IsNullOrEmpty(resp.Content)
                ? JsonConvert.DeserializeObject<SafeUserResponse>(resp.Content ?? "")
                : new SafeUserResponse();

            return View("AdminProfileEdit", me);
        }

        [HttpGet("admin/user-edit/{id:int}")]
        public async Task<IActionResult> UserEdit(int id)
        {
            var adminId = GetAdminSessionId();
            if (adminId == null)
                return RedirectToAction("Login", new { admin = true });

            var resp = await _client.ExecuteAsync(new RestRequest($"users/{id}", Method.Get));
            if (!resp.IsSuccessful || string.IsNullOrEmpty(resp.Content))
                return NotFound();

            var user = JsonConvert.DeserializeObject<SafeUserResponse>(resp.Content ?? "");

            var accReq = new RestRequest($"accounts/by-user/{id}", Method.Get);
            var accResp = await _client.ExecuteAsync(accReq);
            List<AccountResponse> accounts;
            if (!accResp.IsSuccessful || string.IsNullOrEmpty(accResp.Content))
            {
                accounts = new List<AccountResponse>();
                _logger.LogWarning("Failed to fetch accounts for user {UserId} (status {Status})", id, accResp?.StatusCode);
            }
            else
            {
                try
                {
                    accounts = JsonConvert.DeserializeObject<List<AccountResponse>>(accResp.Content ?? "[]") ?? new List<AccountResponse>();
                }
                catch (JsonException ex)
                {
                    _logger.LogError(ex, "Failed to deserialize accounts for user {UserId}: {Content}", id, accResp.Content ?? "null");
                    accounts = new List<AccountResponse>();
                }
            }

            ViewBag.Accounts = accounts;
            return View("UserEdit", user);
        }


        [HttpPost("admin/user-edit/{id:int}/delete-account")]
        public async Task<IActionResult> DeleteAccount(int id, [FromForm] string accountNumber)
        {
            var adminId = GetAdminSessionId();
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            if (adminId == null)
            {
                if (isAjax) return Unauthorized(new { success = false, message = "Unauthorized" });
                return RedirectToAction("Login", new { admin = true });
            }

            if (string.IsNullOrEmpty(accountNumber))
            {
                var msg = "Account number required.";
                if (isAjax) return BadRequest(new { success = false, message = msg });
                TempData["Error"] = msg;
                return RedirectToAction("UserEdit", new { id });
            }

            RestResponse accResp;
            try
            {
                var accReq = new RestRequest($"accounts/by-user/{id}", Method.Get);
                accResp = await _client.ExecuteAsync(accReq);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception while fetching accounts for user {UserId} before delete", id);
                if (isAjax) return StatusCode(500, new { success = false, message = "Server error." });
                TempData["Error"] = "Could not verify user's accounts. Operation cancelled.";
                return RedirectToAction("UserEdit", new { id });
            }

            List<AccountResponse> accounts;
            try
            {
                if (!accResp.IsSuccessful || string.IsNullOrEmpty(accResp.Content))
                {
                    _logger.LogWarning("Failed to get accounts for user {UserId} before delete: {Status}", id, accResp?.StatusDescription);
                    if (isAjax) return StatusCode((int)(accResp?.StatusCode ?? System.Net.HttpStatusCode.InternalServerError), new { success = false, message = "Could not verify user's accounts. Operation cancelled." });
                    TempData["Error"] = "Could not verify user's accounts. Operation cancelled.";
                    return RedirectToAction("UserEdit", new { id });
                }

                accounts = JsonConvert.DeserializeObject<List<AccountResponse>>(accResp.Content ?? "[]") ?? new List<AccountResponse>();
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Failed to deserialize accounts for user {UserId}: {Content}", id, accResp.Content ?? "null");
                if (isAjax) return StatusCode(500, new { success = false, message = "Could not verify user's accounts. Operation cancelled." });
                TempData["Error"] = "Could not verify user's accounts. Operation cancelled.";
                return RedirectToAction("UserEdit", new { id });
            }

            if (accounts.Count <= 1)
            {
                var msg = "Cannot delete the user's last bank account. A user must have at least one account.";
                if (isAjax) return BadRequest(new { success = false, message = msg });
                TempData["Error"] = msg;
                return RedirectToAction("UserEdit", new { id });
            }

            try
            {
                var delReq = new RestRequest($"accounts/by-number/{Uri.EscapeDataString(accountNumber)}", Method.Delete);
                var delResp = await _client.ExecuteAsync(delReq);

                if (!delResp.IsSuccessful)
                {
                    string errMsg = delResp.StatusDescription ?? "Delete failed.";
                    try
                    {
                        var parsed = JsonConvert.DeserializeObject<dynamic>(delResp.Content ?? "{}");
                        if (parsed?.message != null) errMsg = (string)parsed.message;
                    }
                    catch { }

                    _logger.LogWarning("Delete account {Account} for user {UserId} failed: {Status} {Content}", accountNumber, id, delResp.StatusCode, delResp.Content ?? "null");

                    if (isAjax) return StatusCode((int)(delResp.StatusCode == 0 ? System.Net.HttpStatusCode.InternalServerError : delResp.StatusCode), new { success = false, message = errMsg });

                    TempData["Error"] = "Delete failed: " + errMsg;
                    return RedirectToAction("UserEdit", new { id });
                }

                try
                {
                    await LogAudit(adminId.Value, "DeleteAccount", $"Deleted account {accountNumber} for user {id}");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Audit logging failed after deleting account {Account}", accountNumber);
                }

                if (isAjax) return Ok(new { success = true, message = $"Deleted account {accountNumber}." });

                TempData["Message"] = $"Deleted account {accountNumber}.";
                return RedirectToAction("UserEdit", new { id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception while deleting account {Account} for user {UserId}", accountNumber, id);
                if (isAjax) return StatusCode(500, new { success = false, message = "Server error while deleting account." });
                TempData["Error"] = "Delete failed (server error).";
                return RedirectToAction("UserEdit", new { id });
            }
        }

        [HttpPost("admin/user-edit/{id:int}/create-account")]
        public async Task<IActionResult> CreateAccount(int id)
        {
            var adminId = GetAdminSessionId();
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            if (adminId == null)
            {
                if (isAjax) return Unauthorized(new { success = false, message = "Unauthorized" });
                return RedirectToAction("Login", new { admin = true });
            }

            RestResponse uniqResp;
            try
            {
                var uniqReq = new RestRequest("accounts/unique-number", Method.Get);
                uniqResp = await _client.ExecuteAsync(uniqReq);

                _logger.LogDebug("Unique-number resp (status {Status}): {Content}", uniqResp.StatusCode, uniqResp.Content);
                if (!uniqResp.IsSuccessful || string.IsNullOrEmpty(uniqResp.Content))
                {
                    _logger.LogError("Failed to obtain unique account number. Resp: {Resp}", uniqResp?.Content ?? "null");
                    var msg = "Failed to obtain account number. Account not created.";
                    if (isAjax) return StatusCode(500, new { success = false, message = "Failed to obtain account number." });
                    TempData["Error"] = msg;
                    return RedirectToAction("UserEdit", new { id });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception while requesting unique account number");
                if (isAjax) return StatusCode(500, new { success = false, message = "Failed to obtain account number." });
                TempData["Error"] = "Failed to obtain account number. Account not created.";
                return RedirectToAction("UserEdit", new { id });
            }

            string accountNo;
            try
            {
                var parsed = JsonConvert.DeserializeObject<dynamic>(uniqResp.Content ?? "");
                accountNo = (string)parsed?.number;
                if (string.IsNullOrWhiteSpace(accountNo))
                    accountNo = uniqResp.Content?.Trim('"', ' ', '\n', '\r');
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to parse unique-number response: {Content}", uniqResp.Content ?? "null");
                if (isAjax) return StatusCode(500, new { success = false, message = "Failed to parse account number." });
                TempData["Error"] = "Failed to parse account number. Account not created.";
                return RedirectToAction("UserEdit", new { id });
            }

            if (string.IsNullOrEmpty(accountNo))
            {
                _logger.LogError("Unique number empty after parsing. Raw content: {Content}", uniqResp.Content ?? "null");
                if (isAjax) return StatusCode(500, new { success = false, message = "Failed to obtain account number." });
                TempData["Error"] = "Failed to obtain account number. Account not created.";
                return RedirectToAction("UserEdit", new { id });
            }

            try
            {
                var createAccBody = new
                {
                    UserId = id,
                    AccountNumber = accountNo,
                    Balance = 0m
                };

                var accReq = new RestRequest("accounts", Method.Post).AddJsonBody(createAccBody);
                var accResp = await _client.ExecuteAsync(accReq);

                _logger.LogDebug("Create-account resp (status {Status}): {Content}", accResp.StatusCode, accResp.Content);

                if (!accResp.IsSuccessful)
                {
                    string errMsg = "Account creation failed.";
                    try
                    {
                        var j = JsonConvert.DeserializeObject<dynamic>(accResp.Content ?? "{}");
                        if (j?.message != null) errMsg = (string)j.message;
                    }
                    catch { }

                    _logger.LogError("Account creation failed for user {UserId}: {Status} {Content}", id, accResp.StatusCode, accResp.Content);
                    if (isAjax) return StatusCode((int)(accResp.StatusCode == 0 ? System.Net.HttpStatusCode.InternalServerError : accResp.StatusCode), new { success = false, message = errMsg });
                    TempData["Error"] = $"Account creation failed: {errMsg}";
                    return RedirectToAction("UserEdit", new { id });
                }

                AccountResponse createdAccount = null;
                try
                {
                    createdAccount = JsonConvert.DeserializeObject<AccountResponse>(accResp.Content ?? "");
                }
                catch (JsonException ex)
                {
                    _logger.LogError(ex, "Failed to parse created account response: {Content}", accResp.Content ?? "null");
                    if (isAjax) return StatusCode(500, new { success = false, message = "Failed to parse created account response." });
                    TempData["Error"] = "Failed to create account (invalid response).";
                    return RedirectToAction("UserEdit", new { id });
                }

                try
                {
                    await LogAudit(adminId.Value, "CreateAccount", $"Admin {adminId.Value} created account {accountNo} for user {id}");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Logging audit failed after account create: {Acc}", accountNo);
                }

                if (isAjax)
                {
                    return Ok(new
                    {
                        success = true,
                        message = $"Created account {accountNo} for user {id}.",
                        account = createdAccount
                    });
                }

                TempData["Message"] = $"Created account {accountNo} for user {id}.";
                return RedirectToAction("UserEdit", new { id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception while creating account for user {UserId}", id);
                if (isAjax) return StatusCode(500, new { success = false, message = "Account creation failed (server error)." });
                TempData["Error"] = "Account creation failed (exception).";
                return RedirectToAction("UserEdit", new { id });
            }
        }



        [HttpPost("admin/user-edit/{id:int}")]
        public async Task<IActionResult> UserEdit(int id, [FromForm] ProfileEditForm form)
        {
            var adminId = GetAdminSessionId();
            if (adminId == null)
                return Request.Headers["X-Requested-With"] == "XMLHttpRequest"
                    ? Unauthorized(new { success = false, message = "Unauthorized" })
                    : RedirectToAction("Login", new { admin = true });

            var update = new UpdateUserRequest
            {
                Name = form.Name,
                Email = form.Email,
                Phone = form.Phone,
                PictureUrl = form.PictureUrl,
                NewPassword = string.IsNullOrEmpty(form.NewPassword) ? null : form.NewPassword
            };

            var put = await _client.ExecuteAsync(new RestRequest($"users/{id}", Method.Put).AddJsonBody(update));

            if (!put.IsSuccessful)
            {
                var msg = "Update failed.";
                try
                {
                    var body = put.Content ?? "{}";
                    dynamic d = JsonConvert.DeserializeObject<dynamic>(body);
                    if (d?.message != null) msg = (string)d.message;
                }
                catch { }

                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return StatusCode((int)(put.StatusCode == 0 ? System.Net.HttpStatusCode.InternalServerError : put.StatusCode),
                                    new { success = false, message = msg });

                TempData["Error"] = msg;
                return RedirectToAction("UserEdit", new { id });
            }

            SafeUserResponse updatedUser = null;
            try
            {
                var meResp = await _client.ExecuteAsync(new RestRequest($"users/{id}", Method.Get));
                if (meResp.IsSuccessful && !string.IsNullOrEmpty(meResp.Content))
                    updatedUser = JsonConvert.DeserializeObject<SafeUserResponse>(meResp.Content ?? "");
            }
            catch { }

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Ok(new { success = true, message = "User updated.", user = updatedUser });

            TempData["Message"] = "User updated.";
            return RedirectToAction("UserEdit", new { id });
        }


        [HttpPost("admin/deactivate/{id:int}")]
        public async Task<IActionResult> Deactivate(int id, [FromForm] string activate)
        {

            int? adminId = null;
            string? role = null;


            var adminIdFromSession = HttpContext.Session.GetInt32("AdminId");
            if (adminIdFromSession.HasValue)
            {
                adminId = adminIdFromSession;
                role = HttpContext.Session.GetString("AdminRole") ?? "Admin";
            }
            else
            {

                adminId = HttpContext.Session.GetInt32("UserId");
                role = HttpContext.Session.GetString("Role");
            }


            if (adminId == null || !string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {

                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest" || Request.ContentType?.StartsWith("application/json") == true)
                    return Unauthorized();

                return RedirectToAction("Login", new { admin = true });
            }

            bool activateFlag = false;
            if (!string.IsNullOrWhiteSpace(activate))
            {

                var s = activate.Trim();
                if (bool.TryParse(s, out var b)) activateFlag = b;
                else if (s == "1" || string.Equals(s, "on", StringComparison.OrdinalIgnoreCase)) activateFlag = true;
                else activateFlag = false;
            }
            else
            {
                activateFlag = false;
            }

            if (id == adminId.Value && activateFlag == false)
            {
                TempData["Error"] = "Cannot deactivate self.";
                return RedirectToAction("AdminDashboard");
            }

            try
            {
                var update = new UpdateUserRequest { IsActive = activateFlag };
                var putReq = new RestRequest($"users/{id}", Method.Put).AddJsonBody(update);
                var putResp = await _client.ExecuteAsync(putReq);

                if (!putResp.IsSuccessful)
                {

                    string body = putResp.Content ?? putResp.StatusDescription ?? "Operation failed.";
                    try
                    {
                        var parsed = JsonConvert.DeserializeObject<dynamic>(body);
                        if (parsed?.message != null) body = (string)parsed.message;
                    }
                    catch { }

                    _logger.LogWarning("Failed to set IsActive={Activate} for user {UserId}: {Status} {Content}", activateFlag, id, putResp.StatusCode, putResp.Content);

                    if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                        return StatusCode((int)putResp.StatusCode, body);

                    TempData["Error"] = body;
                    return RedirectToAction("AdminDashboard");
                }

                try
                {
                    await LogAudit(adminId.Value, activateFlag ? "ActivateUser" : "DeactivateUser", $"Set active={activateFlag} for user ID {id}");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Audit logging failed after set active={Activate} for user {UserId}", activateFlag, id);
                }

                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return Ok(new { message = activateFlag ? "User activated." : "User deactivated." });

                TempData["Message"] = activateFlag ? "User activated." : "User deactivated.";
                return RedirectToAction("AdminDashboard");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception while updating active flag for user {UserId}", id);
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return StatusCode(500, new { message = "Server error." });

                TempData["Error"] = "Operation failed (server error).";
                return RedirectToAction("AdminDashboard");
            }
        }

        [HttpPost("admin/reset-pw/{id:int}")]
        public async Task<IActionResult> ResetPw(int id, [FromForm] string newPassword)
        {
            var adminId = GetAdminSessionId();
            if (adminId == null)
                return RedirectToAction("Login", new { admin = true });

            if (string.IsNullOrEmpty(newPassword)) { TempData["Error"] = "New password required."; return RedirectToAction("AdminDashboard"); }

            var update = new UpdateUserRequest { NewPassword = newPassword };
            var put = await _client.ExecuteAsync(new RestRequest($"users/{id}", Method.Put).AddJsonBody(update));
            if (!put.IsSuccessful)
            {
                TempData["Error"] = "Reset failed.";
                return RedirectToAction("AdminDashboard");
            }

            await LogAudit(adminId.Value, "ResetPassword", $"Reset password for user ID {id}");
            TempData["Message"] = "Password reset.";
            return RedirectToAction("AdminDashboard");
        }

        [HttpGet("admin-dashboard")]
        public async Task<IActionResult> AdminDashboard()
        {
            var adminId = GetAdminSessionId();
            if (adminId == null)
                return RedirectToAction("Login", new { admin = true });

            var adminResp = await _client.ExecuteAsync(new RestRequest($"users/{adminId}", Method.Get));
            SafeUserResponse? admin = null;
            if (adminResp.IsSuccessful && !string.IsNullOrEmpty(adminResp.Content))
                admin = JsonConvert.DeserializeObject<SafeUserResponse>(adminResp.Content ?? "");

            var vm = new AdminDashboardVM
            {
                Admin = admin ?? new SafeUserResponse { Name = "Admin", Email = "—", Phone = "—", PictureUrl = "" }
            };

            
            var usersResp = await _client.ExecuteAsync(new RestRequest("users", Method.Get));
            vm.AllUsers = JsonConvert.DeserializeObject<List<SafeUserResponse>>(usersResp.Content ?? "[]") ?? new List<SafeUserResponse>();

            var txResp = await _client.ExecuteAsync(new RestRequest("transactions", Method.Get));
            vm.AllTransactions = JsonConvert.DeserializeObject<List<TransactionResponse>>(txResp.Content ?? "[]") ?? new List<TransactionResponse>();

            var auditResp = await _client.ExecuteAsync(new RestRequest("audit-logs", Method.Get));
            if (!auditResp.IsSuccessful)
            {
                _logger.LogWarning("Audit logs request failed (status {Status}): {Content}", auditResp.StatusCode, auditResp.Content ?? "null");
                vm.AuditLogs = new List<AuditLogResponse>();
            }
            else
            {
                try
                {
                    vm.AuditLogs = JsonConvert.DeserializeObject<List<AuditLogResponse>>(auditResp.Content ?? "[]") ?? new List<AuditLogResponse>();
                }
                catch (JsonException ex)
                {
                    _logger.LogError(ex, "Failed to deserialize audit logs: {Content}", auditResp.Content ?? "null");
                    vm.AuditLogs = new List<AuditLogResponse>();
                }
            }

            return View(vm);
        }

        [HttpGet("admin/search-account")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> SearchAccount([FromQuery] string no)
        {
            var adminId = GetAdminSessionId();
            if (adminId == null) return Unauthorized();

            if (string.IsNullOrEmpty(no))
                return BadRequest(new { message = "Account number is required." });

            _logger.LogInformation("Admin {AdminId} searching account {No}", adminId, no);

            var accResp = await _client.ExecuteAsync(new RestRequest($"accounts/by-number/{Uri.EscapeDataString(no)}", Method.Get));
            if (!accResp.IsSuccessful || string.IsNullOrEmpty(accResp.Content))
                return NotFound(new { message = "Account not found." });

            var account = JsonConvert.DeserializeObject<AccountResponse>(accResp.Content ?? "");
            if (account == null) return NotFound(new { message = "Account not found." });

            var userResp = await _client.ExecuteAsync(new RestRequest($"users/{account.UserId}", Method.Get));
            SafeUserResponse? user = null;
            if (userResp.IsSuccessful && !string.IsNullOrEmpty(userResp.Content))
                user = JsonConvert.DeserializeObject<SafeUserResponse>(userResp.Content ?? "");

            return Json(new { account, user });
        }

        [HttpPost("admin/create-user")]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest r)
        {
            var adminId = GetAdminSessionId();
            if (adminId == null) return Unauthorized();

            if (r == null || string.IsNullOrEmpty(r.Name) || string.IsNullOrEmpty(r.Email) || string.IsNullOrEmpty(r.Password))
                return BadRequest(new { message = "Name, Email and Password are required." });

            if (!Regex.IsMatch(r.Email ?? "", @"^[^@\s]+@[^@\s]+\.(com)$", RegexOptions.IgnoreCase))
            {
                return BadRequest(new { message = "Email must be a valid .com address (e.g. user@domain.com)" });
            }

            _logger.LogInformation("Admin {AdminId} creating user: {Email} (IsAdmin={IsAdmin})", adminId, r.Email, r.IsAdmin);

            var req = new RestRequest("users", Method.Post).AddJsonBody(r);
            var resp = await _client.ExecuteAsync(req);

            if (!resp.IsSuccessful || string.IsNullOrEmpty(resp.Content))
            {
                return StatusCode((int)(resp?.StatusCode ?? System.Net.HttpStatusCode.InternalServerError),
                                  resp?.Content ?? "{\"message\":\"Create failed\"}");
            }

            SafeUserResponse createdUser;
            try
            {
                createdUser = JsonConvert.DeserializeObject<SafeUserResponse>(resp.Content ?? "");
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Failed to deserialize created user: {Content}", resp.Content ?? "null");
                return StatusCode(500, new { message = "User created but response invalid." });
            }

            if (createdUser == null || createdUser.Id <= 0)
            {
                return new ContentResult { StatusCode = (int)resp.StatusCode, Content = resp.Content, ContentType = "application/json" };
            }

            AccountResponse createdAccount = null;

            if (!r.IsAdmin)
            {
                RestResponse accResp = null;
                try
                {
                    var uniqReq = new RestRequest("accounts/unique-number", Method.Get);
                    var uniqResp = await _client.ExecuteAsync(uniqReq);

                    if (!uniqResp.IsSuccessful || string.IsNullOrEmpty(uniqResp.Content))
                    {
                        await AttemptRollbackUser(createdUser.Id);
                        _logger.LogError("Failed to obtain unique account number from DataWebAPI. Response: {Resp}", uniqResp?.Content ?? "null");
                        return StatusCode(500, new { message = "Failed to create bank account for new user. User creation rolled back." });
                    }

                    string accountNo = null;
                    try
                    {
                        var parsed = JsonConvert.DeserializeObject<dynamic>(uniqResp.Content ?? "");
                        accountNo = (string)parsed?.number;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to parse unique-number response: {Content}", uniqResp.Content ?? "null");
                        accountNo = null;
                    }

                    if (string.IsNullOrEmpty(accountNo))
                    {
                        await AttemptRollbackUser(createdUser.Id);
                        return StatusCode(500, new { message = "Failed to create bank account for new user. User creation rolled back." });
                    }

                    var createAccBody = new CreateAccountRequest
                    {
                        UserId = createdUser.Id,
                        AccountNumber = accountNo,
                        OpeningBalance = 0m
                    };
                    var accReq = new RestRequest("accounts", Method.Post).AddJsonBody(createAccBody);
                    accResp = await _client.ExecuteAsync(accReq);

                    if (!accResp.IsSuccessful || string.IsNullOrEmpty(accResp.Content))
                    {
                        await AttemptRollbackUser(createdUser.Id);
                        _logger.LogError("Failed to create account after obtaining number {Number}. Account response: {Resp}", accountNo, accResp?.Content ?? "null");
                        return StatusCode(500, new { message = "Failed to create bank account for new user. User creation rolled back." });
                    }

                    try
                    {
                        createdAccount = JsonConvert.DeserializeObject<AccountResponse>(accResp.Content ?? "");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to parse created account response: {Content}", accResp.Content ?? "null");
                        await AttemptRollbackUser(createdUser.Id);
                        return StatusCode(500, new { message = "Failed to create bank account for new user. User creation rolled back." });
                    }

                    await LogAudit(adminId.Value, "CreateAccountForUser", $"Created account {createdAccount?.AccountNumber} for new user ID {createdUser.Id}");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Exception while creating account for new user {UserId}", createdUser.Id);
                    await AttemptRollbackUser(createdUser.Id);
                    return StatusCode(500, new { message = "Failed to create bank account for new user. User creation rolled back." });
                }
            }
            return Ok(new
            {
                message = "User created successfully.",
                user = createdUser,
                account = createdAccount 
            });
        }

        private async Task AttemptRollbackUser(int createdUserId)
        {
            try
            {
                var delUserReq = new RestRequest($"users/{createdUserId}", Method.Delete);
                await _client.ExecuteAsync(delUserReq);
                _logger.LogWarning("Rolled back user creation after account creation failure for userId {UserId}", createdUserId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to roll back created user {UserId} after account creation failure", createdUserId);
            }
        }

        private async Task LogAudit(int adminId, string action, string details)
        {
            var r = new RestRequest("audit-logs", Method.Post).AddJsonBody(new CreateAuditRequest { AdminId = adminId, Action = action, Details = details });
            await _client.ExecuteAsync(r);
        }

        [HttpDelete("/admin/delete-user/{id:int}")]
        public async Task<IActionResult> DeleteUser(int id)
        {

            int? adminId = HttpContext.Session.GetInt32("AdminId") ?? HttpContext.Session.GetInt32("UserId");
            var role = HttpContext.Session.GetString("Role") ?? HttpContext.Session.GetString("AdminRole");

            if (adminId == null || string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase) == false)
            {
                return RedirectToAction("Login", new { admin = true });
            }

            try
            {
                var delReq = new RestRequest($"users/{id}", Method.Delete);
                var delResp = await _client.ExecuteAsync(delReq);

                if (!delResp.IsSuccessful)
                {

                    string errMsg = delResp.StatusDescription ?? "Delete failed.";
                    try
                    {
                        var parsed = JsonConvert.DeserializeObject<dynamic>(delResp.Content ?? "{}");
                        if (parsed?.message != null) errMsg = (string)parsed.message;
                    }
                    catch {}

                    _logger.LogWarning("Delete user {Id} failed: {Status} {Content}", id, delResp.StatusCode, delResp.Content ?? "null");

                    return StatusCode((int)(delResp.StatusCode), delResp.Content ?? errMsg);
                }

                try
                {
                    await LogAudit(adminId.Value, "DeleteUser", $"Deleted user ID {id}");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Audit logging failed for DeleteUser {Id}", id);
                }

                return Ok(new { message = "User deleted." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception while deleting user {Id}", id);
                return StatusCode(500, new { message = "Server error while deleting user." });
            }
        }

        [HttpGet("admin/audit-logs-json")]
        public async Task<IActionResult> GetAuditLogsJson()
        {
            var adminId = GetAdminSessionId();
            if (adminId == null) return Unauthorized();

            var auditResp = await _client.ExecuteAsync(new RestRequest("audit-logs", Method.Get));
            if (!auditResp.IsSuccessful || string.IsNullOrEmpty(auditResp.Content))
            {
                _logger.LogWarning("Audit logs request failed (status {Status}): {Content}", auditResp.StatusCode, auditResp.Content ?? "null");
                return Json(new List<object>());
            }

            try
            {
                var logs = JsonConvert.DeserializeObject<List<AuditLogResponse>>(auditResp.Content ?? "[]") ?? new List<AuditLogResponse>();
                return Json(logs);
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Failed to deserialize audit logs: {Content}", auditResp.Content ?? "null");
                return Json(new List<object>());
            }
        }

        [HttpGet("admin/users-json")]
        public async Task<IActionResult> GetUsersJson()
        {
            var adminId = GetAdminSessionId();
            if (adminId == null) return Unauthorized();

            var usersResp = await _client.ExecuteAsync(new RestRequest("users", Method.Get));
            var txResp = await _client.ExecuteAsync(new RestRequest("transactions", Method.Get));

            List<SafeUserResponse> users = new List<SafeUserResponse>();
            List<TransactionResponse> txs = new List<TransactionResponse>();

            try
            {
                if (usersResp.IsSuccessful && !string.IsNullOrEmpty(usersResp.Content))
                    users = JsonConvert.DeserializeObject<List<SafeUserResponse>>(usersResp.Content ?? "[]") ?? new List<SafeUserResponse>();
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Failed to deserialize users: {Content}", usersResp.Content ?? "null");
            }

            try
            {
                if (txResp.IsSuccessful && !string.IsNullOrEmpty(txResp.Content))
                    txs = JsonConvert.DeserializeObject<List<TransactionResponse>>(txResp.Content ?? "[]") ?? new List<TransactionResponse>();
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Failed to deserialize transactions: {Content}", txResp.Content ?? "null");
            }
            return Json(new { users, transactions = txs });
        }
    }
}
