using System.Collections.Generic;
using System.Collections.ObjectModel;
using API_Classes;
using RestSharp;
using Newtonsoft.Json;
using System.Linq;
using System.Threading.Tasks;

namespace BankWebApp.Controllers
{
    public class UserDashboardViewModel
    {
        public SafeUserResponse User { get; set; }
        public List<AccountResponse> Accounts { get; set; } = new List<AccountResponse>();
        public AccountResponse SelectedAccount { get; set; }
        public ObservableCollection<TransactionResponse> Transactions { get; set; } = new ObservableCollection<TransactionResponse>();

        public async Task LoadData(int userId, RestClient client)
        {
            await LoadUser(userId, client); 
            var accReq = new RestRequest($"accounts/by-user/{userId}", Method.Get);
            var accResp = await client.ExecuteAsync(accReq);
            Accounts = JsonConvert.DeserializeObject<List<AccountResponse>>(accResp.Content) ?? new List<AccountResponse>();

            if (Accounts.Any())
            {
                SelectedAccount = Accounts[0];
                await LoadTransactions(SelectedAccount.Id, client);
            }
        }

        public async Task LoadUser(int userId, RestClient client)
        {
            var userReq = new RestRequest($"users/{userId}", Method.Get);
            var userResp = await client.ExecuteAsync(userReq);
            if (userResp.IsSuccessful && !string.IsNullOrEmpty(userResp.Content))
            {
                User = JsonConvert.DeserializeObject<SafeUserResponse>(userResp.Content);
            }
            else
            {
                User = new SafeUserResponse { PictureUrl = string.Empty };
            }
        }

        public async Task LoadTransactions(int accountId, RestClient client, DateTime? start = null, DateTime? end = null)
        {
            var txReq = new RestRequest($"accounts/{accountId}/transactions", Method.Get);
            if (start.HasValue) txReq.AddQueryParameter("start", start.Value.ToString("yyyy-MM-dd"));
            if (end.HasValue) txReq.AddQueryParameter("end", end.Value.ToString("yyyy-MM-dd"));
            var txResp = await client.ExecuteAsync(txReq);
            if (txResp.IsSuccessful && !string.IsNullOrEmpty(txResp.Content))
            {
                Transactions = JsonConvert.DeserializeObject<ObservableCollection<TransactionResponse>>(txResp.Content) ?? new ObservableCollection<TransactionResponse>();
            }
            else
            {
                Transactions = new ObservableCollection<TransactionResponse>();
            }
        }
    }
}