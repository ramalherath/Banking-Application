using System.ComponentModel.DataAnnotations;

namespace BankWebApp.ViewModels
{
    public class ProfileEditVM
    {
        public int Id { get; set; }

        [Required, StringLength(120)]
        public string? Name { get; set; }

        [Required, EmailAddress, StringLength(160)]
        public string? Email { get; set; }

        [StringLength(40)]
        public string? Phone { get; set; }

        [StringLength(300)]
        public string? PictureUrl { get; set; }

        [DataType(DataType.Password)]
        public string? CurrentPassword { get; set; }

        [DataType(DataType.Password)]
        public string? NewPassword { get; set; }

        [DataType(DataType.Password)]
        [Compare("NewPassword", ErrorMessage = "New password and confirmation do not match.")]
        public string? ConfirmNewPassword { get; set; }
    }
}
