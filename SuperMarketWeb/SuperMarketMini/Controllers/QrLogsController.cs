using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuperMarketMini.Attributes;
using SuperMarketMini.Data;
using SuperMarketMini.Services;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace SuperMarketMini.Controllers
{
    /// <summary>
    /// Tra cứu lịch sử tạo mã QR thanh toán
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class QrLogsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<QrLogsController> _logger;

        public QrLogsController(
            ApplicationDbContext context,
            ILogger<QrLogsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Lấy danh sách log QR (có filter và phân trang)
        /// Admin/Manager xem tất cả, Cashier chỉ xem của mình
        /// </summary>
        [HttpGet]
        [PermissionAuthorize("invoices.view")]
        public async Task<IActionResult> GetQrLogs(
            [FromQuery] int? userId,
            [FromQuery] int? accountId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] bool? isConfirmed,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var currentUserId = GetCurrentUserId();
            var currentUserRole = GetCurrentUserRole();

            var query = _context.QRPaymentLogs
                .AsNoTracking()
                .Include(l => l.CreatedByUser)
                .Include(l => l.PaymentAccount)
                .AsQueryable();

            // Cashier chỉ xem log của mình
            if (currentUserRole == "Cashier")
            {
                query = query.Where(l => l.CreatedByUserId == currentUserId);
            }

            // Filter theo user
            if (userId.HasValue)
            {
                query = query.Where(l => l.CreatedByUserId == userId.Value);
            }

            // Filter theo account
            if (accountId.HasValue)
            {
                query = query.Where(l => l.PaymentAccountId == accountId.Value);
            }

            // Filter theo ngày
            if (fromDate.HasValue)
            {
                query = query.Where(l => l.CreatedAt >= fromDate.Value);
            }
            if (toDate.HasValue)
            {
                query = query.Where(l => l.CreatedAt <= toDate.Value.AddDays(1));
            }

            // Filter theo trạng thái xác nhận
            if (isConfirmed.HasValue)
            {
                query = query.Where(l => l.IsConfirmed == isConfirmed.Value);
            }

            // Sắp xếp mới nhất trước
            query = query.OrderByDescending(l => l.CreatedAt);

            var totalCount = await query.CountAsync();

            var logs = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(l => new QrLogDto
                {
                    Id = l.Id,
                    CreatedByUserId = l.CreatedByUserId,
                    CreatedByUserName = l.CreatedByUser != null ? l.CreatedByUser.FullName : "Unknown",
                    PaymentAccountId = l.PaymentAccountId,
                    AccountName = l.PaymentAccount != null ? l.PaymentAccount.AccountName : null,
                    // ✅ SỬA: Dùng static method từ Service - tránh lỗi EF Core client projection
                    AccountNumber = DataMaskingService.MaskAccountNumber(l.AccountNumber),
                    AccountHolderName = l.AccountHolderName,
                    BankName = l.BankName,
                    BankBin = l.BankBin,
                    Amount = l.Amount,
                    Description = l.Description,
                    QrType = l.QrType,
                    CreatedAt = l.CreatedAt,
                    ExpiresAt = l.ExpiresAt,
                    IsConfirmed = l.IsConfirmed,
                    ConfirmedAt = l.ConfirmedAt,
                    ReferenceCode = l.ReferenceCode
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = logs
            });
        }

        /// <summary>
        /// Lấy chi tiết một log QR
        /// </summary>
        [HttpGet("{id}")]
        [PermissionAuthorize("invoices.view")]
        public async Task<IActionResult> GetQrLogById(int id)
        {
            var currentUserId = GetCurrentUserId();
            var currentUserRole = GetCurrentUserRole();

            var log = await _context.QRPaymentLogs
                .AsNoTracking()
                .Include(l => l.CreatedByUser)
                .Include(l => l.PaymentAccount)
                .Include(l => l.ConfirmedByUser)
                .Where(l => l.Id == id)
                .Select(l => new QrLogDetailDto
                {
                    Id = l.Id,
                    InvoiceId = l.InvoiceId,
                    CreatedByUserId = l.CreatedByUserId,
                    CreatedByUserName = l.CreatedByUser != null ? l.CreatedByUser.FullName : "Unknown",
                    PaymentAccountId = l.PaymentAccountId,
                    AccountName = l.PaymentAccount != null ? l.PaymentAccount.AccountName : null,
                    AccountNumber = l.AccountNumber,
                    AccountHolderName = l.AccountHolderName,
                    BankName = l.BankName,
                    BankBin = l.BankBin,
                    Amount = l.Amount,
                    Description = l.Description,
                    QrType = l.QrType,
                    CreatedAt = l.CreatedAt,
                    ExpiresAt = l.ExpiresAt,
                    IsConfirmed = l.IsConfirmed,
                    ConfirmedAt = l.ConfirmedAt,
                    ConfirmedByUserId = l.ConfirmedByUserId,
                    ConfirmedByUserName = l.ConfirmedByUser != null ? l.ConfirmedByUser.FullName : null,
                    ReferenceCode = l.ReferenceCode,
                    Note = l.Note
                })
                .FirstOrDefaultAsync();

            if (log == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Không tìm thấy log QR"
                });
            }

            // Cashier chỉ xem log của mình
            if (currentUserRole == "Cashier" && log.CreatedByUserId != currentUserId)
            {
                return Forbid();
            }

            return Ok(new
            {
                Success = true,
                Data = log
            });
        }

        /// <summary>
        /// Cập nhật trạng thái xác nhận đã nhận tiền
        /// </summary>
        [HttpPost("{id}/confirm")]
        [PermissionAuthorize("invoices.create")]
        public async Task<IActionResult> ConfirmQrPayment(int id, [FromBody] ConfirmQrLogRequest request)
        {
            var currentUserId = GetCurrentUserId();

            var log = await _context.QRPaymentLogs.FindAsync(id);
            if (log == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Không tìm thấy log QR"
                });
            }

            // Cập nhật thông tin xác nhận
            log.IsConfirmed = true;
            log.ConfirmedAt = DateTime.Now;
            log.ConfirmedByUserId = currentUserId;
            log.ReferenceCode = request.ReferenceCode;
            log.Note = request.Note;

            await _context.SaveChangesAsync();

            _logger.LogInformation("Xác nhận QR payment: LogId={LogId}, ConfirmedBy={UserId}", id, currentUserId);

            return Ok(new
            {
                Success = true,
                Message = "Xác nhận thanh toán thành công",
                Data = new
                {
                    LogId = log.Id,
                    ConfirmedAt = log.ConfirmedAt,
                    ConfirmedBy = currentUserId
                }
            });
        }

        /// <summary>
        /// Thống kê QR theo tài khoản
        /// </summary>
        [HttpGet("statistics/by-account")]
        [RoleAuthorize("Admin", "Manager")]
        public async Task<IActionResult> GetStatisticsByAccount(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate)
        {
            var query = _context.QRPaymentLogs
                .AsNoTracking()
                .Where(l => l.IsConfirmed)
                .AsQueryable();

            if (fromDate.HasValue)
            {
                query = query.Where(l => l.ConfirmedAt >= fromDate.Value);
            }
            if (toDate.HasValue)
            {
                query = query.Where(l => l.ConfirmedAt <= toDate.Value.AddDays(1));
            }

            var stats = await query
                .GroupBy(l => new { l.PaymentAccountId, l.AccountHolderName, l.BankName })
                .Select(g => new
                {
                    PaymentAccountId = g.Key.PaymentAccountId,
                    AccountHolderName = g.Key.AccountHolderName,
                    BankName = g.Key.BankName,
                    TotalTransactions = g.Count(),
                    TotalAmount = g.Sum(l => l.Amount)
                })
                .OrderByDescending(s => s.TotalAmount)
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                Data = stats
            });
        }

        /// <summary>
        /// Thống kê QR theo nhân viên
        /// </summary>
        [HttpGet("statistics/by-user")]
        [RoleAuthorize("Admin", "Manager")]
        public async Task<IActionResult> GetStatisticsByUser(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate)
        {
            var query = _context.QRPaymentLogs
                .AsNoTracking()
                .Include(l => l.CreatedByUser)
                .Where(l => l.IsConfirmed)
                .AsQueryable();

            if (fromDate.HasValue)
            {
                query = query.Where(l => l.ConfirmedAt >= fromDate.Value);
            }
            if (toDate.HasValue)
            {
                query = query.Where(l => l.ConfirmedAt <= toDate.Value.AddDays(1));
            }

            var stats = await query
                .GroupBy(l => new { l.CreatedByUserId, l.CreatedByUser.FullName })
                .Select(g => new
                {
                    UserId = g.Key.CreatedByUserId,
                    UserName = g.Key.FullName,
                    TotalTransactions = g.Count(),
                    TotalAmount = g.Sum(l => l.Amount)
                })
                .OrderByDescending(s => s.TotalAmount)
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                Data = stats
            });
        }

        /// <summary>
        /// Lấy ID user hiện tại từ JWT token
        /// </summary>
        private int GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            return int.TryParse(userIdClaim, out int userId) ? userId : 0;
        }

        /// <summary>
        /// Lấy Role user hiện tại từ JWT token
        /// </summary>
        private string GetCurrentUserRole()
        {
            return User.FindFirst(ClaimTypes.Role)?.Value ?? "Cashier";
        }

        // ✅ ĐÃ CHUYỂN: Method MaskAccountNumber sang DataMaskingService để tái sử dụng và tránh lỗi EF Core
        // Xem: Services/DataMaskingService.cs
    }

    // ==================== REQUEST DTOs ====================

    public class ConfirmQrLogRequest
    {
        /// <summary>
        /// Mã tham chiếu giao dịch từ ngân hàng
        /// </summary>
        [StringLength(100)]
        public string? ReferenceCode { get; set; }

        /// <summary>
        /// Ghi chú
        /// </summary>
        [StringLength(500)]
        public string? Note { get; set; }
    }

    // ==================== RESPONSE DTOs ====================

    public class QrLogDto
    {
        public int Id { get; set; }
        public int CreatedByUserId { get; set; }
        public string CreatedByUserName { get; set; } = string.Empty;
        public int? PaymentAccountId { get; set; }
        public string? AccountName { get; set; }
        public string AccountNumber { get; set; } = string.Empty; // Đã che
        public string AccountHolderName { get; set; } = string.Empty;
        public string BankName { get; set; } = string.Empty;
        public string? BankBin { get; set; }
        public decimal Amount { get; set; }
        public string Description { get; set; } = string.Empty;
        public string QrType { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public bool IsConfirmed { get; set; }
        public DateTime? ConfirmedAt { get; set; }
        public string? ReferenceCode { get; set; }
    }

    public class QrLogDetailDto
    {
        public int Id { get; set; }
        public int? InvoiceId { get; set; }
        public int CreatedByUserId { get; set; }
        public string CreatedByUserName { get; set; } = string.Empty;
        public int? PaymentAccountId { get; set; }
        public string? AccountName { get; set; }
        public string AccountNumber { get; set; } = string.Empty; // Full
        public string AccountHolderName { get; set; } = string.Empty;
        public string BankName { get; set; } = string.Empty;
        public string? BankBin { get; set; }
        public decimal Amount { get; set; }
        public string Description { get; set; } = string.Empty;
        public string QrType { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public bool IsConfirmed { get; set; }
        public DateTime? ConfirmedAt { get; set; }
        public int? ConfirmedByUserId { get; set; }
        public string? ConfirmedByUserName { get; set; }
        public string? ReferenceCode { get; set; }
        public string? Note { get; set; }
    }
}
