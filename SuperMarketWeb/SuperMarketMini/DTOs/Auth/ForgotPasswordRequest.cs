using System.ComponentModel.DataAnnotations;

namespace SuperMarketMini.DTOs.Auth
{
    public class ForgotPasswordRequest
    {
        [Required(ErrorMessage = "Username là bắt buộc")]
        [StringLength(100)]
        public string Username { get; set; } = string.Empty;
    }

    public class ForgotPasswordResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? ResetToken { get; set; } // Chỉ để test/demo, production không trả về
    }
}
