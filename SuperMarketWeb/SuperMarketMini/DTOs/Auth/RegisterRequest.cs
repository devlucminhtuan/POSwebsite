using System.ComponentModel.DataAnnotations;

namespace SuperMarketMini.DTOs.Auth
{
    public class RegisterRequest
    {
        [Required]
        [StringLength(200, MinimumLength = 2)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [StringLength(100, MinimumLength = 3)]
        public string Username { get; set; } = string.Empty;

        [Required]
        [StringLength(100, MinimumLength = 6)]
        public string Password { get; set; } = string.Empty;

        [Required]
        [Compare("Password", ErrorMessage = "Passwords do not match")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [StringLength(20)]
        public string? Phone { get; set; }

        // Role mặc định sẽ là Cashier nếu không chỉ định
        [StringLength(50)]
        public string? Role { get; set; } = "Cashier";
    }
}
