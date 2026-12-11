using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using API_Classes;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;

namespace BusinessWebAPI.Services
{
    public class DataClient
    {
        private readonly HttpClient _http;

        public DataClient(HttpClient http) => _http = http;

        private static async Task<IActionResult> Proxy(HttpResponseMessage r)
        {
            var body = await r.Content.ReadAsStringAsync();
            return new ContentResult { StatusCode = (int)r.StatusCode, Content = body, ContentType = "application/json" };
        }

        public Task<HttpResponseMessage> GetAllUsers() => _http.GetAsync("/api/users");

        public Task<HttpResponseMessage> CreateUser(CreateUserRequest r) => _http.PostAsJsonAsync("/api/users", r);

        public Task<HttpResponseMessage> GetUser(int id) => _http.GetAsync($"/api/users/{id}");

        public Task<HttpResponseMessage> GetUserByEmail(string email) => _http.GetAsync("/api/users/by-email?email=" + Uri.EscapeDataString(email));

        public Task<HttpResponseMessage> UpdateUser(int id, UpdateUserRequest r) => _http.PutAsJsonAsync($"/api/users/{id}", r);

        public Task<HttpResponseMessage> DeleteUser(int id) => _http.DeleteAsync($"/api/users/{id}");

        public Task<HttpResponseMessage> Login(LoginRequest r) => _http.PostAsJsonAsync("/api/users/login", r);

        public Task<HttpResponseMessage> CreateAccount(CreateAccountRequest r) => _http.PostAsJsonAsync("/api/accounts", r);

        public Task<HttpResponseMessage> GetAccount(int id) => _http.GetAsync($"/api/accounts/{id}");

        public Task<HttpResponseMessage> GetAccountByNumber(string no) => _http.GetAsync("/api/accounts/by-number/" + Uri.EscapeDataString(no));

        public Task<HttpResponseMessage> GetAccountsByUser(int userId) => _http.GetAsync("/api/accounts/by-user/" + userId);

        public Task<HttpResponseMessage> UpdateAccountByNumber(string no, UpdateAccountByNumberRequest r) => _http.PutAsJsonAsync("/api/accounts/by-number/" + Uri.EscapeDataString(no), r);

        public Task<HttpResponseMessage> DeleteAccountByNumber(string no) => _http.DeleteAsync("/api/accounts/by-number/" + Uri.EscapeDataString(no));

        public Task<HttpResponseMessage> GetTransactionsForAccount(int id, DateTime? start, DateTime? end)
        {
            var url = $"/api/accounts/{id}/transactions";
            var queryParts = new List<string>();
            if (start.HasValue) queryParts.Add($"start={Uri.EscapeDataString(start.Value.ToString("o"))}");
            if (end.HasValue) queryParts.Add($"end={Uri.EscapeDataString(end.Value.ToString("o"))}");
            if (queryParts.Any()) url += "?" + string.Join("&", queryParts);
            return _http.GetAsync(url);
        }

        public Task<HttpResponseMessage> DepositByNumber(string no, AmountRequest r) => _http.PostAsJsonAsync("/api/transactions/deposit/by-number/" + Uri.EscapeDataString(no), r);

        public Task<HttpResponseMessage> WithdrawByNumber(string no, AmountRequest r) => _http.PostAsJsonAsync("/api/transactions/withdraw/by-number/" + Uri.EscapeDataString(no), r);
        
        public Task<HttpResponseMessage> GetAllTransactions() => _http.GetAsync("/api/transactions");

        public Task<HttpResponseMessage> Transfer(TransferRequest r) => _http.PostAsJsonAsync("/api/accounts/transfer", r);

        public Task<HttpResponseMessage> GetAllAuditLogs() => _http.GetAsync("/api/audit-logs");

        public Task<HttpResponseMessage> CreateAuditLog(CreateAuditRequest r) => _http.PostAsJsonAsync("/api/audit-logs", r);

        public static Task<IActionResult> ProxyBack(HttpResponseMessage r) => Proxy(r);

        public Task<HttpResponseMessage> GetUniqueAccountNumber() => _http.GetAsync("/api/accounts/unique-number");

    }
}