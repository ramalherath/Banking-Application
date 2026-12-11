using System;

namespace API_Classes
{

    public class CreateUserRequest
    {
        public string Name { get; set; } 
        public string Email { get; set; }        
        public string Address { get; set; }
        public string Phone { get; set; }
        public string PictureUrl { get; set; }
        public string Password { get; set; }    
        public bool IsAdmin { get; set; } = false; 
    }

    public class UpdateUserRequest
    {
        public string Name { get; set; }
        public string Email { get; set; }
        public string Address { get; set; }
        public string Phone { get; set; }
        public string PictureUrl { get; set; }
        public string NewPassword { get; set; }
        public bool? IsActive { get; set; } 
        public bool? IsAdmin { get; set; } 
    }



    public class SafeUserResponse 
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Address { get; set; }
        public string Phone { get; set; }
        public string PictureUrl { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsAdmin { get; set; } = false;
    }

    public class LoginRequest
    {
        public string Email { get; set; }
        public string Password { get; set; }
    }

    public class CreateAccountRequest
    {
        public int UserId { get; set; }
        public string AccountNumber { get; set; }
        public decimal OpeningBalance { get; set; }
    }

    public class AccountResponse
    {
        public int Id { get; set; }
        public string AccountNumber { get; set; }
        public decimal Balance { get; set; }
        public int UserId { get; set; }
    }

    public class UpdateAccountByNumberRequest
    {
        public string AccountNumber { get; set; }
        public decimal? NewBalance { get; set; }
        public UpdateUserRequest Holder { get; set; }
    }

    public class CreateAccountForm
    {
        public string AccountNumber { get; set; }
        public decimal InitialBalance { get; set; }
    }

    public enum TransactionType
    {
        Deposit = 1,
        Withdrawal = 2,
        Transfer = 3
    }

    public class AmountRequest
    {
        public decimal Amount { get; set; }
    }

    public class TransactionResponse
    {
        public int Id { get; set; }
        public int AccountId { get; set; }
        public TransactionType Type { get; set; }
        public decimal Amount { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public string Description { get; set; }
        public string AccountNumber { get; set; } 
        public string UserName { get; set; } 
    }

    public class TransferRequest
    {
        public string FromAccountNumber { get; set; }
        public string ToAccountNumber { get; set; }
        public decimal Amount { get; set; }
        public string Description { get; set; }
    }

    public class AuditLogResponse
    {
        public int Id { get; set; }
        public int AdminId { get; set; }
        public string Action { get; set; }
        public DateTime Timestamp { get; set; }
        public string Details { get; set; }
    }

    public class CreateAuditRequest
    {
        public int AdminId { get; set; }
        public string Action { get; set; }
        public string Details { get; set; }
    }
}