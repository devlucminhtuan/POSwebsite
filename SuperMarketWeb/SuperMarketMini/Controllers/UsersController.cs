using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuperMarketMini.Attributes;
using SuperMarketMini.Data;
using SuperMarketMini.Models;

namespace SuperMarketMini.Controllers
{
    /// <summary>
    /// Users Controller - Demonstrates Role-based and Permission-based Authorization
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize] // Yêu cầu đăng nhập cho tất cả endpoints
    public class UsersController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public UsersController(ApplicationDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Get all users - Yêu cầu permission "users.view"
        /// </summary>
        [HttpGet]
        [PermissionAuthorize("users.view")]
        public async Task<IActionResult> GetAllUsers()
        {
            var users = await _context.Users
                .Select(u => new
                {
                    u.Id,
                    u.FullName,
                    u.Username,
                    u.Role,
                    u.Phone,
                    u.IsActive,
                    u.CreatedAt,
                    u.LastLogin
                })
                .ToListAsync();

            return Ok(users);
        }

        /// <summary>
        /// Get user by id - Yêu cầu permission "users.view"
        /// </summary>
        [HttpGet("{id}")]
        [PermissionAuthorize("users.view")]
        public async Task<IActionResult> GetUserById(int id)
        {
            var user = await _context.Users
                .Select(u => new
                {
                    u.Id,
                    u.FullName,
                    u.Username,
                    u.Role,
                    u.Phone,
                    u.IsActive,
                    u.CreatedAt,
                    u.LastLogin
                })
                .FirstOrDefaultAsync(u => u.Id == id);

            if (user == null)
                return NotFound(new { Success = false, Message = "User not found" });

            return Ok(user);
        }

        /// <summary>
        /// Create new user - Chỉ Admin hoặc Manager có quyền
        /// Yêu cầu Role: Admin hoặc Manager
        /// </summary>
        [HttpPost]
        [RoleAuthorize("Admin", "Manager")]
        [PermissionAuthorize("users.create")]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
        {
            // Kiểm tra username đã tồn tại
            if (await _context.Users.AnyAsync(u => u.Username == request.Username))
            {
                return BadRequest(new { Success = false, Message = "Username already exists" });
            }

            var user = new User
            {
                FullName = request.FullName,
                Username = request.Username,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                Role = request.Role,
                Phone = request.Phone,
                IsActive = true,
                CreatedAt = DateTime.Now
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            // Gán role cho user
            var role = await _context.Roles.FirstOrDefaultAsync(r => r.Name == request.Role);
            if (role != null)
            {
                _context.UserRoles.Add(new UserRole
                {
                    UserId = user.Id,
                    RoleId = role.Id,
                    AssignedAt = DateTime.Now
                });
                await _context.SaveChangesAsync();
            }

            return Ok(new
            {
                Success = true,
                Message = "User created successfully",
                User = new { user.Id, user.FullName, user.Username, user.Role }
            });
        }

        /// <summary>
        /// Update user - Yêu cầu permission "users.edit"
        /// </summary>
        [HttpPut("{id}")]
        [PermissionAuthorize("users.edit")]
        public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserRequest request)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null)
                return NotFound(new { Success = false, Message = "User not found" });

            user.FullName = request.FullName ?? user.FullName;
            user.Phone = request.Phone ?? user.Phone;
            user.IsActive = request.IsActive ?? user.IsActive;

            // Chỉ Admin mới được đổi role
            if (request.Role != null && User.IsInRole("Admin"))
            {
                user.Role = request.Role;
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                Success = true,
                Message = "User updated successfully",
                User = new { user.Id, user.FullName, user.Username, user.Role, user.IsActive }
            });
        }

        /// <summary>
        /// Delete user - Chỉ Admin có quyền
        /// Yêu cầu Role: Admin
        /// </summary>
        [HttpDelete("{id}")]
        [RoleAuthorize("Admin")]
        [PermissionAuthorize("users.delete")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _context.Users
                .Include(u => u.UserRoles)
                .FirstOrDefaultAsync(u => u.Id == id);

            if (user == null)
                return NotFound(new { Success = false, Message = "User not found" });

            // Không cho phép xóa chính mình
            var currentUserId = User.FindFirst("UserId")?.Value;
            if (currentUserId == id.ToString())
            {
                return BadRequest(new { Success = false, Message = "Cannot delete yourself" });
            }

            // Kiểm tra các dữ liệu kinh doanh quan trọng không được phép xóa (để bảo toàn lịch sử)
            var hasInvoices = await _context.Invoices.AnyAsync(i => i.CashierId == id);
            var hasPurchaseOrders = await _context.PurchaseOrders.AnyAsync(po => po.CreatedBy == id);
            var hasShifts = await _context.Shifts.AnyAsync(s => s.CashierId == id);

            if (hasInvoices || hasPurchaseOrders || hasShifts)
            {
                return BadRequest(new { 
                    Success = false, 
                    Message = "Không thể xóa người dùng này vì đã có dữ liệu giao dịch (Hóa đơn, Đơn nhập hàng hoặc Ca làm việc). Vui lòng sử dụng chức năng 'Khóa tài khoản' thay vì xóa." 
                });
            }

            // Xử lý các bảng log (cho phép gán NULL hoặc xóa)
            // 1. Audit Logs
            var auditLogs = await _context.AuditLogs.Where(al => al.UserId == id).ToListAsync();
            foreach (var log in auditLogs) log.UserId = null;

            // 2. Inventory Logs
            var invLogs = await _context.InventoryLogs.Where(il => il.UserId == id).ToListAsync();
            foreach (var log in invLogs) log.UserId = null;

            // 3. User Roles (Xóa hẳn)
            if (user.UserRoles.Any())
            {
                _context.UserRoles.RemoveRange(user.UserRoles);
            }

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();

            return Ok(new { Success = true, Message = "User deleted successfully" });
        }

        /// <summary>
        /// Get user roles - Yêu cầu đăng nhập (any authenticated user)
        /// </summary>
        [HttpGet("roles")]
        [AllowAnonymous] // Cho phép không cần đăng nhập để xem danh sách roles
        public async Task<IActionResult> GetRoles()
        {
            var roles = await _context.Roles
                .Select(r => new { r.Id, r.Name, r.Description })
                .ToListAsync();

            return Ok(roles);
        }

        /// <summary>
        /// Admin only endpoint - Ví dụ cho việc sử dụng RoleAuthorize
        /// </summary>
        [HttpGet("admin/dashboard")]
        [RoleAuthorize("Admin")]
        public IActionResult GetAdminDashboard()
        {
            return Ok(new
            {
                Message = "This is admin only data",
                TotalUsers = _context.Users.Count(),
                TotalRoles = _context.Roles.Count(),
                TotalPermissions = _context.Permissions.Count()
            });
        }

        /// <summary>
        /// Manager or Admin endpoint
        /// </summary>
        [HttpGet("management/stats")]
        [RoleAuthorize("Admin", "Manager")]
        public IActionResult GetManagementStats()
        {
            return Ok(new
            {
                Message = "Management statistics",
                ActiveUsers = _context.Users.Count(u => u.IsActive),
                InactiveUsers = _context.Users.Count(u => !u.IsActive)
            });
        }
    }

    // DTOs
    public class CreateUserRequest
    {
        public string FullName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Role { get; set; } = "Cashier";
        public string? Phone { get; set; }
    }

    public class UpdateUserRequest
    {
        public string? FullName { get; set; }
        public string? Phone { get; set; }
        public bool? IsActive { get; set; }
        public string? Role { get; set; }
    }
}
