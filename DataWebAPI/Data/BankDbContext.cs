using DataWebAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace DataWebAPI.Data
{
    public class BankDbContext : DbContext
    {
        public BankDbContext(DbContextOptions<BankDbContext> options) : base(options) { }

        public DbSet<User> Users => Set<User>();
        public DbSet<Account> Accounts => Set<Account>();
        public DbSet<Transaction> Transactions => Set<Transaction>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

        protected override void OnModelCreating(ModelBuilder b)
        {
            b.Entity<User>().HasIndex(u => u.Email).IsUnique();
            b.Entity<Account>().HasIndex(a => a.AccountNumber).IsUnique();

            b.Entity<Account>().Property(a => a.Balance).HasPrecision(18, 2);
            b.Entity<Transaction>().Property(t => t.Amount).HasPrecision(18, 2);

            b.Entity<User>().Property(u => u.Address).IsRequired(false).HasDefaultValue("");
            b.Entity<User>().Property(u => u.Phone).IsRequired(false).HasDefaultValue("");
            b.Entity<User>().Property(u => u.PictureUrl).IsRequired(false).HasDefaultValue("");
            b.Entity<User>().Property(u => u.IsActive).HasDefaultValue(true); 
            b.Entity<User>().Property(u => u.IsAdmin).HasDefaultValue(false); 

            b.Entity<User>()
                .HasMany(u => u.Accounts)
                .WithOne(a => a.User)
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            b.Entity<Account>()
                .HasMany(a => a.Transactions)
                .WithOne(t => t.Account)
                .HasForeignKey(t => t.AccountId)
                .OnDelete(DeleteBehavior.Cascade);

            b.Entity<AuditLog>().Property(l => l.Timestamp).HasDefaultValueSql("CURRENT_TIMESTAMP");
        }
    }
}