using System.ComponentModel.DataAnnotations;

namespace SuperMarketMini.DTOs.Auth
{
    public class RefreshTokenRequest
    {
        [Required]
        public string RefreshToken { get; set; } = string.Empty;
    }
}
