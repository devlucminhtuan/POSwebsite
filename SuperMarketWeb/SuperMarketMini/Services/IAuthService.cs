using SuperMarketMini.DTOs.Auth;

namespace SuperMarketMini.Services
{
    public interface IAuthService
    {
        Task<RegisterResponse> RegisterAsync(RegisterRequest request);
        Task<bool> IsUsernameExistsAsync(string username);
        
        // Password Reset
        Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request);
        Task<ResetPasswordResponse> ResetPasswordAsync(ResetPasswordRequest request);
    }
}
