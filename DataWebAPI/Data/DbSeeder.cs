using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using API_Classes;
using DataWebAPI.Models;
using DataWebAPI.Services;

namespace DataWebAPI.Data
{
    public static class DbSeeder
    {
        public static async Task EnsureCreatedAndSeedAsync(BankDbContext db)
        {
            await db.Database.EnsureCreatedAsync();
            if (db.Users.Any()) return;

            var rnd = new Random(12345);


            var adminHash = PasswordHasher.Hash("admin123");
            db.Users.Add(new User
            {
                Name = "Admin",
                Email = "admin@bankapp.com",
                PasswordHash = adminHash.Item1,
                PasswordSalt = adminHash.Item2,
                Phone = "N/A",
                PictureUrl = "",
                IsAdmin = true,
                IsActive = true
            });

            var firstNames = new[] { "Kasun", "Amaya", "Nimal", "Dilani", "Ruwan", "Ishara", "Suren", "Anupama", "Tharindu", "Sanduni", "Heshan", "Anju" };
            var lastNames = new[] { "Perera", "Silva", "Fernando", "Kumara", "Bandara", "Rathnayake", "Wijesinghe", "Jayasinghe" };
            var cities = new[] { "Colombo", "Kandy", "Galle", "Matara", "Kurunegala", "Gampaha" };

            var users = new List<User>();
            for (int i = 0; i < 10; i++)
            {
                var name = $"{firstNames[rnd.Next(firstNames.Length)]} {lastNames[rnd.Next(lastNames.Length)]}";
                var email = $"user{i + 1}@example.lk";
                var hs = PasswordHasher.Hash("demo123");

                users.Add(new User
                {
                    Name = name,
                    Email = email,
                    Address = cities[rnd.Next(cities.Length)],
                    Phone = $"+94-7{rnd.Next(0, 9)}-{rnd.Next(1000000, 9999999)}",
                    PictureUrl = "",
                    PasswordHash = hs.Item1,
                    PasswordSalt = hs.Item2,
                    IsActive = true,
                    IsAdmin = false
                });
            }

            db.Users.AddRange(users);
            await db.SaveChangesAsync();


            foreach (var u in db.Users)
            {
                int accounts = rnd.Next(1, 4);
                for (int i = 0; i < accounts; i++)
                {
                    var accNo = "ACC-" + rnd.Next(0, 999999).ToString("D6");
                    while (db.Accounts.Any(a => a.AccountNumber == accNo))
                        accNo = "ACC-" + rnd.Next(0, 999999).ToString("D6");

                    var opening = rnd.Next(500, 5000);
                    var acc = new Account
                    {
                        UserId = u.Id,
                        AccountNumber = accNo,
                        Balance = opening
                    };
                    db.Accounts.Add(acc);
                    await db.SaveChangesAsync();

                    db.Transactions.Add(new Transaction
                    {
                        AccountId = acc.Id,
                        Type = TransactionType.Deposit,
                        Amount = opening,
                        CreatedAtUtc = DateTime.UtcNow.AddDays(-rnd.Next(5, 25)),
                        Description = "Opening deposit"
                    });

                    int txns = rnd.Next(4, 9);
                    for (int t = 0; t < txns; t++)
                    {
                        bool deposit = rnd.NextDouble() < 0.6;
                        var amount = (decimal)rnd.Next(50, 800);

                        if (!deposit && acc.Balance - amount < 0) continue;

                        acc.Balance += deposit ? amount : -amount;
                        db.Transactions.Add(new Transaction
                        {
                            AccountId = acc.Id,
                            Type = deposit ? TransactionType.Deposit : TransactionType.Withdrawal,
                            Amount = amount,
                            CreatedAtUtc = DateTime.UtcNow.AddDays(-rnd.Next(0, 15)),
                            Description = deposit ? "Deposit" : "Withdrawal"
                        });
                    }

                    await db.SaveChangesAsync();
                }
            }
        }
    }
}