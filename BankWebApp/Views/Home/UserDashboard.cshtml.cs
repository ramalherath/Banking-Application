using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using API_Classes;
using Newtonsoft.Json;
using RestSharp;

namespace BankWebApp.ViewModels
{
    public class UserDashboardVM
    {
        public SafeUserResponse User { get; set; }
        public List<AccountResponse> Accounts { get; set; }
        public AccountResponse? SelectedAccount { get; set; }
        public ObservableCollection<TransactionResponse> Transactions { get; set; }

        public UserDashboardVM()
        {
            User = new SafeUserResponse();
            Accounts = new List<AccountResponse>();
            SelectedAccount = null;
            Transactions = new ObservableCollection<TransactionResponse>();
        }

        public async Task LoadData(int userId, RestClient client)
        {
            // User
            var userResp = await client.ExecuteAsync(new RestRequest($"users/{userId}", Method.Get));
            var user = JsonConvert.DeserializeObject<SafeUserResponse?>(userResp.Content ?? "");
            if (user != null) User = user;

            // Accounts
            var accResp = await client.ExecuteAsync(new RestRequest($"accounts/by-user/{userId}", Method.Get));
            var accs = JsonConvert.DeserializeObject<List<AccountResponse>?>(accResp.Content ?? "");
            Accounts = accs ?? new List<AccountResponse>();

            // Transactions for first account
            if (Accounts.Any())
            {
                SelectedAccount = Accounts[0];
                var txResp = await client.ExecuteAsync(new RestRequest($"accounts/{SelectedAccount.Id}/transactions", Method.Get));
                var list = JsonConvert.DeserializeObject<List<TransactionResponse>?>(txResp.Content ?? "") ?? new List<TransactionResponse>();
                Transactions = new ObservableCollection<TransactionResponse>(list);
            }
        }
    }
}
