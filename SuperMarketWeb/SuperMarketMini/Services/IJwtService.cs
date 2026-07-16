using SuperMarketMini.DTOs.Auth;
using SuperMarketMini.Models;

namespace SuperMarketMini.Services
{
    public interface IJwtService
    {
        string GenerateToken(User user, List<string> permissions);
        string GenerateRefreshToken();
        bool ValidateToken(string token, out int userId);
        Task<LoginResponse> LoginAsync(LoginRequest request);
        Task<LoginResponse> RefreshTokenAsync(string refreshToken);
        Task<bool> RevokeRefreshTokenAsync(int userId);
    }
}
