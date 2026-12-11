using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace DataWebAPI.Models
{
    public class User
    {
        public int Id { get; set; }

        [Required, MaxLength(120)]
        public string Name { get; set; }

        [Required, MaxLength(160)]
        public string Email { get; set; }

        [MaxLength(240)]
        public string Address { get; set; } = "";

        [MaxLength(40)]
        public string Phone { get; set; } = "";

        [MaxLength(300)]
        public string PictureUrl { get; set; } = "";

        [Required]
        public string PasswordHash { get; set; }

        [Required]
        public string PasswordSalt { get; set; }

        public bool IsActive { get; set; } = true;

        public bool IsAdmin { get; set; } = false;

        public ICollection<Account> Accounts { get; set; } = new List<Account>();
    }
}