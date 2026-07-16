using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuperMarketMini.Attributes;
using SuperMarketMini.Data;
using SuperMarketMini.Models;
using System.ComponentModel.DataAnnotations;

namespace SuperMarketMini.Controllers
{
    /// <summary>
    /// AuditLogs Controller - Quản lý nhật ký hệ thống
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class AuditLogsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<AuditLogsController> _logger;

        public AuditLogsController(
            ApplicationDbContext context,
            ILogger<AuditLogsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Lấy danh sách nhật ký (có phân trang và filter)
        /// Yêu cầu Role: Admin hoặc Manager
        /// </summary>
        [HttpGet]
        [RoleAuthorize("Admin", "Manager")]
        public async Task<IActionResult> GetAllAuditLogs(
            [FromQuery] int? userId,
            [FromQuery] string? action,
            [FromQuery] string? tableName,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            var query = _context.AuditLogs
                .Include(al => al.User)
                .AsNoTracking()
                .AsQueryable();

            // Filter theo user
            if (userId.HasValue)
            {
                query = query.Where(al => al.UserId == userId.Value);
            }

            // Filter theo action
            if (!string.IsNullOrEmpty(action))
            {
                query = query.Where(al => al.Action == action.ToUpper());
            }

            // Filter theo table
            if (!string.IsNullOrEmpty(tableName))
            {
                query = query.Where(al => al.TableName == tableName);
            }

            // Filter theo ngày
            if (fromDate.HasValue)
            {
                query = query.Where(al => al.CreatedAt >= fromDate.Value);
            }
            if (toDate.HasValue)
            {
                query = query.Where(al => al.CreatedAt <= toDate.Value.AddDays(1));
            }

            var totalCount = await query.CountAsync();

            var auditLogs = await query
                .OrderByDescending(al => al.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(al => new AuditLogDto
                {
                    Id = al.Id,
                    UserId = al.UserId,
                    UserName = al.User != null ? al.User.FullName : null,
                    Action = al.Action,
                    TableName = al.TableName,
                    RecordId = al.RecordId,
                    OldValue = al.OldValue,
                    NewValue = al.NewValue,
                    IpAddress = al.IpAddress,
                    CreatedAt = al.CreatedAt
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = auditLogs
            });
        }

        /// <summary>
        /// Lấy chi tiết nhật ký theo ID
        /// Yêu cầu Role: Admin hoặc Manager
        /// </summary>
        [HttpGet("{id}")]
        [RoleAuthorize("Admin", "Manager")]
        public async Task<IActionResult> GetAuditLogById(int id)
        {
            var auditLog = await _context.AuditLogs
                .Include(al => al.User)
                .FirstOrDefaultAsync(al => al.Id == id);

            if (auditLog == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy nhật ký" });
            }

            return Ok(new
            {
                Success = true,
                Data = new AuditLogDetailDto
                {
                    Id = auditLog.Id,
                    UserId = auditLog.UserId,
                    // ✅ SỬA: Dùng tên property rõ ràng
                    UserFullName = auditLog.User?.FullName,
                    UserUsername = auditLog.User?.Username,
                    Action = auditLog.Action,
                    TableName = auditLog.TableName,
                    RecordId = auditLog.RecordId,
                    OldValue = auditLog.OldValue,
                    NewValue = auditLog.NewValue,
                    IpAddress = auditLog.IpAddress,
                    CreatedAt = auditLog.CreatedAt
                }
            });
        }

        /// <summary>
        /// Lấy nhật ký theo ngườii dùng
        /// Yêu cầu Role: Admin hoặc Manager
        /// </summary>
        [HttpGet("user/{userId}")]
        [RoleAuthorize("Admin", "Manager")]
        public async Task<IActionResult> GetAuditLogsByUser(
            int userId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            // Kiểm tra user tồn tại
            var userExists = await _context.Users.AnyAsync(u => u.Id == userId);
            if (!userExists)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy ngườii dùng" });
            }

            var query = _context.AuditLogs
                .Where(al => al.UserId == userId)
                .Include(al => al.User)
                .AsNoTracking()
                .AsQueryable();

            // Filter theo ngày
            if (fromDate.HasValue)
            {
                query = query.Where(al => al.CreatedAt >= fromDate.Value);
            }
            if (toDate.HasValue)
            {
                query = query.Where(al => al.CreatedAt <= toDate.Value.AddDays(1));
            }

            var totalCount = await query.CountAsync();

            var auditLogs = await query
                .OrderByDescending(al => al.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(al => new AuditLogDto
                {
                    Id = al.Id,
                    UserId = al.UserId,
                    UserName = al.User != null ? al.User.FullName : null,
                    Action = al.Action,
                    TableName = al.TableName,
                    RecordId = al.RecordId,
                    OldValue = al.OldValue,
                    NewValue = al.NewValue,
                    IpAddress = al.IpAddress,
                    CreatedAt = al.CreatedAt
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = auditLogs
            });
        }

        /// <summary>
        /// Lấy nhật ký theo bảng dữ liệu
        /// Yêu cầu Role: Admin hoặc Manager
        /// </summary>
        [HttpGet("table/{tableName}")]
        [RoleAuthorize("Admin", "Manager")]
        public async Task<IActionResult> GetAuditLogsByTable(
            string tableName,
            [FromQuery] int? recordId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            var query = _context.AuditLogs
                .Where(al => al.TableName == tableName)
                .Include(al => al.User)
                .AsNoTracking()
                .AsQueryable();

            // Filter theo record ID
            if (recordId.HasValue)
            {
                query = query.Where(al => al.RecordId == recordId.Value);
            }

            var totalCount = await query.CountAsync();

            var auditLogs = await query
                .OrderByDescending(al => al.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(al => new AuditLogDto
                {
                    Id = al.Id,
                    UserId = al.UserId,
                    UserName = al.User != null ? al.User.FullName : null,
                    Action = al.Action,
                    TableName = al.TableName,
                    RecordId = al.RecordId,
                    OldValue = al.OldValue,
                    NewValue = al.NewValue,
                    IpAddress = al.IpAddress,
                    CreatedAt = al.CreatedAt
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = auditLogs
            });
        }

        /// <summary>
        /// Lấy danh sách các action types
        /// Yêu cầu Role: Admin hoặc Manager
        /// </summary>
        [HttpGet("actions")]
        [RoleAuthorize("Admin", "Manager")]
        public async Task<IActionResult> GetActionTypes()
        {
            var actions = await _context.AuditLogs
                .Select(al => al.Action)
                .Distinct()
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                Data = actions
            });
        }

        /// <summary>
        /// Lấy danh sách các bảng có nhật ký
        /// Yêu cầu Role: Admin hoặc Manager
        /// </summary>
        [HttpGet("tables")]
        [RoleAuthorize("Admin", "Manager")]
        public async Task<IActionResult> GetTableNames()
        {
            var tables = await _context.AuditLogs
                .Where(al => al.TableName != null)
                .Select(al => al.TableName!)
                .Distinct()
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                Data = tables
            });
        }

        /// <summary>
        /// Tạo nhật ký mới (thường được gọi từ các service khác)
        /// Yêu cầu Role: Admin hoặc Manager
        /// </summary>
        [HttpPost]
        [RoleAuthorize("Admin", "Manager")]
        public async Task<IActionResult> CreateAuditLog([FromBody] CreateAuditLogRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState
                    .Where(x => x.Value?.Errors.Count > 0)
                    .ToDictionary(
                        kvp => kvp.Key,
                        kvp => kvp.Value?.Errors.Select(e => e.ErrorMessage).ToArray()
                    );

                return BadRequest(new { Success = false, Message = "Validation failed", Errors = errors });
            }

            var auditLog = new AuditLog
            {
                UserId = request.UserId,
                Action = request.Action.ToUpper(),
                TableName = request.TableName,
                RecordId = request.RecordId,
                OldValue = request.OldValue,
                NewValue = request.NewValue,
                IpAddress = request.IpAddress,
                CreatedAt = DateTime.Now
            };

            _context.AuditLogs.Add(auditLog);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Audit log created: {AuditLogId} - Action: {Action}", auditLog.Id, auditLog.Action);

            return Ok(new
            {
                Success = true,
                Message = "Tạo nhật ký thành công",
                Data = new AuditLogDto
                {
                    Id = auditLog.Id,
                    UserId = auditLog.UserId,
                    Action = auditLog.Action,
                    TableName = auditLog.TableName,
                    RecordId = auditLog.RecordId,
                    CreatedAt = auditLog.CreatedAt
                }
            });
        }

        /// <summary>
        /// Xóa nhật ký cũ (chỉ Admin)
        /// Yêu cầu Role: Admin
        /// </summary>
        [HttpDelete("cleanup")]
        [RoleAuthorize("Admin")]
        public async Task<IActionResult> CleanupOldAuditLogs([FromQuery] DateTime? beforeDate)
        {
            var cutoffDate = beforeDate ?? DateTime.Now.AddYears(-1);

            var oldLogs = await _context.AuditLogs
                .Where(al => al.CreatedAt < cutoffDate)
                .ToListAsync();

            var count = oldLogs.Count;

            if (count > 0)
            {
                _context.AuditLogs.RemoveRange(oldLogs);
                await _context.SaveChangesAsync();
            }

            _logger.LogInformation("Cleanup audit logs: {Count} logs deleted before {Date}", count, cutoffDate);

            return Ok(new
            {
                Success = true,
                Message = $"Đã xóa {count} nhật ký cũ",
                DeletedCount = count,
                BeforeDate = cutoffDate
            });
        }

        /// <summary>
        /// Lấy thống kê nhật ký
        /// Yêu cầu Role: Admin hoặc Manager
        /// </summary>
        [HttpGet("statistics")]
        [RoleAuthorize("Admin", "Manager")]
        public async Task<IActionResult> GetAuditLogStatistics()
        {
            var today = DateTime.Now.Date;
            var last7Days = today.AddDays(-7);
            var last30Days = today.AddDays(-30);

            var totalLogs = await _context.AuditLogs.CountAsync();
            var todayLogs = await _context.AuditLogs.CountAsync(al => al.CreatedAt >= today);
            var last7DaysLogs = await _context.AuditLogs.CountAsync(al => al.CreatedAt >= last7Days);
            var last30DaysLogs = await _context.AuditLogs.CountAsync(al => al.CreatedAt >= last30Days);

            var actionStats = await _context.AuditLogs
                .GroupBy(al => al.Action)
                .Select(g => new ActionStatistics
                {
                    Action = g.Key,
                    Count = g.Count()
                })
                .OrderByDescending(a => a.Count)
                .ToListAsync();

            var tableStats = await _context.AuditLogs
                .Where(al => al.TableName != null)
                .GroupBy(al => al.TableName!)
                .Select(g => new TableStatistics
                {
                    TableName = g.Key,
                    Count = g.Count()
                })
                .OrderByDescending(t => t.Count)
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                Summary = new
                {
                    TotalLogs = totalLogs,
                    TodayLogs = todayLogs,
                    Last7DaysLogs = last7DaysLogs,
                    Last30DaysLogs = last30DaysLogs
                },
                ActionStatistics = actionStats,
                TableStatistics = tableStats
            });
        }
    }

    // ==================== REQUEST DTOs ====================

    public class CreateAuditLogRequest
    {
        public int? UserId { get; set; }

        [Required(ErrorMessage = "Hành động là bắt buộc")]
        [StringLength(50, ErrorMessage = "Hành động không được vượt quá 50 ký tự")]
        public string Action { get; set; } = string.Empty;

        [StringLength(100, ErrorMessage = "Tên bảng không được vượt quá 100 ký tự")]
        public string? TableName { get; set; }

        public int? RecordId { get; set; }

        public string? OldValue { get; set; }

        public string? NewValue { get; set; }

        [StringLength(45, ErrorMessage = "Địa chỉ IP không được vượt quá 45 ký tự")]
        public string? IpAddress { get; set; }
    }

    // ==================== RESPONSE DTOs ====================

    public class AuditLogDto
    {
        public int Id { get; set; }
        public int? UserId { get; set; }
        public string? UserName { get; set; }
        public string Action { get; set; } = string.Empty;
        public string? TableName { get; set; }
        public int? RecordId { get; set; }
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
        public string? IpAddress { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class AuditLogDetailDto
    {
        public int Id { get; set; }
        public int? UserId { get; set; }
        // ✅ SỬA: Xóa property trùng tên - chỉ giữ UserName (FullName)
        // public string? UserName { get; set; }
        // public string? Username { get; set; }
        public string? UserFullName { get; set; }
        public string? UserUsername { get; set; }
        public string Action { get; set; } = string.Empty;
        public string? TableName { get; set; }
        public int? RecordId { get; set; }
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
        public string? IpAddress { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ActionStatistics
    {
        public string Action { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class TableStatistics
    {
        public string TableName { get; set; } = string.Empty;
        public int Count { get; set; }
    }
}
