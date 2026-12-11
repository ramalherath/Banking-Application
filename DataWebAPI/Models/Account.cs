using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace DataWebAPI.Models
{
    public class Account
    {
        public int Id { get; set; }

        [Required, MaxLength(40)]
        public string AccountNumber { get; set; }

        public decimal Balance { get; set; }

        public int UserId { get; set; }

        public User User { get; set; }

        public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
    }
}
