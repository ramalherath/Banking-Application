using API_Classes;
using System.Collections.Generic;

namespace BankWebApp.ViewModels
{
    public class AdminDashboardVM
    {
        public SafeUserResponse Admin { get; set; } = new SafeUserResponse();
        public List<SafeUserResponse> AllUsers { get; set; } = new List<SafeUserResponse>();
        public List<TransactionResponse> AllTransactions { get; set; } = new List<TransactionResponse>();
        public List<AuditLogResponse> AuditLogs { get; set; } = new List<AuditLogResponse>();
    }
}