using System;
using System.ComponentModel.DataAnnotations;
using API_Classes;

namespace DataWebAPI.Models
{
    public class Transaction
    {
        public int Id { get; set; }

        public int AccountId { get; set; }

        public Account Account { get; set; }

        public TransactionType Type { get; set; }

        [Range(0.01, double.MaxValue)]
        public decimal Amount { get; set; }

        public DateTime CreatedAtUtc { get; set; }

        public string Description { get; set; }
    }
}