using Microsoft.EntityFrameworkCore;
using SuperMarketMini.Data;
using SuperMarketMini.DTOs.Auth;
using SuperMarketMini.Models;

namespace SuperMarketMini.Services
{
    public class AuthService : IAuthService
    {
        private readonly ApplicationDbContext _context;

        public AuthService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<RegisterResponse> RegisterAsync(RegisterRequest request)
        {
            // Kiểm tra username đã tồn tại chưa
            if (await IsUsernameExistsAsync(request.Username))
            {
                return new RegisterResponse
                {
                    Success = false,
                    Message = "Username already exists"
                };
            }

            // Validate role (chỉ cho phép các role hợp lệ)
            var validRoles = new[] { "Admin", "Manager", "Cashier", "Warehouse" };
            var role = request.Role ?? "Cashier";
            
            if (!validRoles.Contains(role))
            {
                role = "Cashier"; // Default role
            }

            // Tạo user mới
            var user = new User
            {
                FullName = request.FullName,
                Username = request.Username,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                Role = role,
                Phone = request.Phone,
                IsActive = true,
                CreatedAt = DateTime.Now
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            // Gán Role mặc định cho user trong bảng UserRoles (nếu role tồn tại)
            await AssignRoleToUserAsync(user.Id, role);

            return new RegisterResponse
            {
                Success = true,
                Message = "User registered successfully",
                User = new UserInfo
                {
                    Id = user.Id,
                    FullName = user.FullName,
                    Username = user.Username,
                    Role = user.Role,
                    Permissions = new List<string>()
                }
            };
        }

        public async Task<bool> IsUsernameExistsAsync(string username)
        {
            return await _context.Users
                .AnyAsync(u => u.Username.ToLower() == username.ToLower());
        }

        public async Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Username.ToLower() == request.Username.ToLower());

            if (user == null)
            {
                // Không tiết lộ user không tồn tại để bảo mật
                return new ForgotPasswordResponse
                {
                    Success = true,
                    Message = "Nếu tài khoản tồn tại, bạn sẽ nhận được hướng dẫn đặt lại mật khẩu"
                };
            }

            // Tạo reset token (trong production nên dùng cryptographically secure random)
            var resetToken = Guid.NewGuid().ToString("N");
            user.PasswordResetToken = resetToken;
            user.PasswordResetExpires = DateTime.Now.AddHours(1); // Token hết hạn sau 1 giờ

            await _context.SaveChangesAsync();

            // TODO: Gửi email với link reset password
            // Trong demo, trả về token để test
            return new ForgotPasswordResponse
            {
                Success = true,
                Message = "Token đặt lại mật khẩu đã được tạo (trong production sẽ gửi qua email)",
                ResetToken = resetToken // Chỉ cho demo
            };
        }

        public async Task<ResetPasswordResponse> ResetPasswordAsync(ResetPasswordRequest request)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.PasswordResetToken == request.Token);

            if (user == null || user.PasswordResetExpires < DateTime.Now)
            {
                return new ResetPasswordResponse
                {
                    Success = false,
                    Message = "Token không hợp lệ hoặc đã hết hạn"
                };
            }

            // Hash mật khẩu mới
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            
            // Xóa token
            user.PasswordResetToken = null;
            user.PasswordResetExpires = null;

            await _context.SaveChangesAsync();

            return new ResetPasswordResponse
            {
                Success = true,
                Message = "Đặt lại mật khẩu thành công"
            };
        }

        private async Task AssignRoleToUserAsync(int userId, string roleName)
        {
            var role = await _context.Roles
                .FirstOrDefaultAsync(r => r.Name.ToLower() == roleName.ToLower());

            if (role != null)
            {
                var userRole = new UserRole
                {
                    UserId = userId,
                    RoleId = role.Id,
                    AssignedAt = DateTime.Now
                };

                _context.UserRoles.Add(userRole);
                await _context.SaveChangesAsync();
            }
        }
    }
}
