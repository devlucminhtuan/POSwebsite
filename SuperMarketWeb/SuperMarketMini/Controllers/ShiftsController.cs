using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuperMarketMini.Attributes;
using SuperMarketMini.Data;
using SuperMarketMini.Models;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace SuperMarketMini.Controllers
{
    /// <summary>
    /// Shifts Controller - Quản lý ca làm việc
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ShiftsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ShiftsController> _logger;

        public ShiftsController(
            ApplicationDbContext context,
            ILogger<ShiftsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Lấy danh sách ca làm việc (có phân trang và filter)
        /// Cashier chỉ xem được ca của mình
        /// Manager/Admin xem được tất cả
        /// </summary>
        [HttpGet]
        [PermissionAuthorize("shifts.manage")]
        public async Task<IActionResult> GetAllShifts(
            [FromQuery] string? status,
            [FromQuery] int? cashierId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int currentUserId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            var query = _context.Shifts
                .Include(s => s.Cashier)
                .AsNoTracking()
                .AsQueryable();

            // Cashier chỉ xem được ca của mình
            if (userRole == "Cashier")
            {
                query = query.Where(s => s.CashierId == currentUserId);
            }
            // Manager/Admin có thể filter theo cashier
            else if (cashierId.HasValue)
            {
                query = query.Where(s => s.CashierId == cashierId.Value);
            }

            // Filter theo status
            if (!string.IsNullOrEmpty(status))
            {
                query = query.Where(s => s.Status == status.ToUpper());
            }

            // Filter theo ngày
            if (fromDate.HasValue)
            {
                query = query.Where(s => s.StartedAt >= fromDate.Value);
            }
            if (toDate.HasValue)
            {
                query = query.Where(s => s.StartedAt <= toDate.Value.AddDays(1));
            }

            var totalCount = await query.CountAsync();

            var shifts = await query
                .OrderByDescending(s => s.StartedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(s => new ShiftDto
                {
                    Id = s.Id,
                    CashierId = s.CashierId,
                    CashierName = s.Cashier.FullName,
                    OpeningCash = s.OpeningCash,
                    ClosingCash = s.ClosingCash,
                    TotalSales = s.TotalSales,
                    TotalInvoices = s.TotalInvoices,
                    Status = s.Status,
                    Note = s.Note,
                    StartedAt = s.StartedAt,
                    EndedAt = s.EndedAt
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = shifts
            });
        }

        /// <summary>
        /// Lấy chi tiết ca làm việc theo ID
        /// </summary>
        [HttpGet("{id}")]
        [PermissionAuthorize("shifts.manage")]
        public async Task<IActionResult> GetShiftById(int id)
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int currentUserId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            var shift = await _context.Shifts
                .Include(s => s.Cashier)
                .Include(s => s.Invoices)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (shift == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy ca làm việc" });
            }

            // Cashier chỉ xem được ca của mình
            if (userRole == "Cashier" && shift.CashierId != currentUserId)
            {
                return Forbid();
            }

            return Ok(new
            {
                Success = true,
                Data = new ShiftDetailDto
                {
                    Id = shift.Id,
                    CashierId = shift.CashierId,
                    CashierName = shift.Cashier.FullName,
                    OpeningCash = shift.OpeningCash,
                    ClosingCash = shift.ClosingCash,
                    TotalSales = shift.TotalSales,
                    TotalInvoices = shift.TotalInvoices,
                    Status = shift.Status,
                    Note = shift.Note,
                    StartedAt = shift.StartedAt,
                    EndedAt = shift.EndedAt,
                    Invoices = shift.Invoices.Select(i => new ShiftInvoiceDto
                    {
                        Id = i.Id,
                        InvoiceNo = i.InvoiceNo,
                        TotalAmount = i.TotalAmount,
                        PaymentMethod = i.PaymentMethod,
                        CreatedAt = i.CreatedAt
                    }).ToList()
                }
            });
        }

        /// <summary>
        /// Lấy ca làm việc đang mở của user hiện tại
        /// </summary>
        [HttpGet("current")]
        public async Task<IActionResult> GetCurrentShift()
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            var shift = await _context.Shifts
                .Include(s => s.Cashier)
                .Where(s => s.CashierId == userId && s.Status == "OPEN")
                .OrderByDescending(s => s.StartedAt)
                .FirstOrDefaultAsync();

            if (shift == null)
            {
                return Ok(new
                {
                    Success = true,
                    HasOpenShift = false,
                    Message = "Không có ca làm việc nào đang mở"
                });
            }

            return Ok(new
            {
                Success = true,
                HasOpenShift = true,
                Data = new ShiftDto
                {
                    Id = shift.Id,
                    CashierId = shift.CashierId,
                    CashierName = shift.Cashier.FullName,
                    OpeningCash = shift.OpeningCash,
                    ClosingCash = shift.ClosingCash,
                    TotalSales = shift.TotalSales,
                    TotalInvoices = shift.TotalInvoices,
                    Status = shift.Status,
                    Note = shift.Note,
                    StartedAt = shift.StartedAt,
                    EndedAt = shift.EndedAt
                }
            });
        }

        /// <summary>
        /// Mở ca làm việc mới
        /// </summary>
        [HttpPost("open")]
        public async Task<IActionResult> OpenShift([FromBody] OpenShiftRequest request)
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

            var userIdClaim = User.FindFirst("UserId")?.Value;
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int currentUserId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            // Mặc định nhân viên vào ca là chính người đang đăng nhập
            int targetCashierId = currentUserId;

            // Nếu Admin/Manager chọn nhân viên khác để mở ca giúp
            if ((userRole == "Admin" || userRole == "Manager") && request.CashierId.HasValue)
            {
                targetCashierId = request.CashierId.Value;
                
                // Kiểm tra nhân viên đó có tồn tại không
                var cashierUser = await _context.Users.FindAsync(targetCashierId);
                if (cashierUser == null)
                {
                    return BadRequest(new { Success = false, Message = "Nhân viên thu ngân không tồn tại" });
                }
            }
            else if (userRole != "Cashier" && userRole != "Admin" && userRole != "Manager")
            {
                return BadRequest(new { Success = false, Message = "Bạn không có quyền thực hiện thao tác này" });
            }

            // Kiểm tra nhân viên mục tiêu (targetCashierId) đã có ca nào đang mở chưa
            var existingOpenShift = await _context.Shifts
                .FirstOrDefaultAsync(s => s.CashierId == targetCashierId && s.Status == "OPEN");

            if (existingOpenShift != null)
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = (targetCashierId == currentUserId) 
                        ? "Bạn đã có một ca làm việc đang mở" 
                        : "Nhân viên này đã có một ca làm việc đang mở",
                    Data = new { ShiftId = existingOpenShift.Id, StartedAt = existingOpenShift.StartedAt }
                });
            }

            // Tạo bản ghi ca làm việc mới với đúng ID của nhân viên mục tiêu
            var shift = new Shift
            {
                CashierId = targetCashierId,
                OpeningCash = request.OpeningCash,
                TotalSales = 0,
                TotalInvoices = 0,
                Status = "OPEN",
                Note = request.Note?.Trim(),
                StartedAt = DateTime.Now
            };

            _context.Shifts.Add(shift);
            await _context.SaveChangesAsync();

            // Load lại đầy đủ thông tin ca vừa tạo kèm tên thu ngân để trả về Frontend
            var createdShift = await _context.Shifts
                .Include(s => s.Cashier)
                .FirstOrDefaultAsync(s => s.Id == shift.Id);

            _logger.LogInformation("Ca làm việc được mở: {ShiftId} - Cashier: {CashierId} (Bởi: {AdminId})", 
                shift.Id, targetCashierId, currentUserId);

            return Ok(new
            {
                Success = true,
                Message = "Mở ca làm việc thành công",
                Data = new ShiftDto
                {
                    Id = createdShift!.Id,
                    CashierId = createdShift.CashierId,
                    CashierName = createdShift.Cashier.FullName,
                    OpeningCash = createdShift.OpeningCash,
                    TotalSales = createdShift.TotalSales,
                    TotalInvoices = createdShift.TotalInvoices,
                    Status = createdShift.Status,
                    Note = createdShift.Note,
                    StartedAt = createdShift.StartedAt
                }
            });
        }

        /// <summary>
        /// Đóng ca làm việc
        /// </summary>
        [HttpPost("{id}/close")]
        public async Task<IActionResult> CloseShift(int id, [FromBody] CloseShiftRequest request)
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            var shift = await _context.Shifts.FindAsync(id);

            if (shift == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy ca làm việc" });
            }

            // Cashier chỉ có thể đóng ca của mình, Admin/Manager có thể đóng mọi ca
            if (userRole == "Cashier" && shift.CashierId != userId)
            {
                return Forbid();
            }

            if (shift.Status != "OPEN")
            {
                return BadRequest(new { Success = false, Message = "Ca làm việc này đã được đóng trước đó" });
            }

            // Cập nhật thông tin đóng ca
            shift.ClosingCash = request.ClosingCash;
            shift.Status = "CLOSED";
            shift.Note = string.IsNullOrEmpty(shift.Note)
                ? request.Note?.Trim()
                : shift.Note + "\n" + request.Note?.Trim();
            shift.EndedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            _logger.LogInformation("Ca làm việc được đóng: {ShiftId} - TotalSales: {TotalSales}",
                shift.Id, shift.TotalSales);

            return Ok(new
            {
                Success = true,
                Message = "Đóng ca làm việc thành công",
                Data = new ShiftCloseResultDto
                {
                    Id = shift.Id,
                    CashierId = shift.CashierId,
                    OpeningCash = shift.OpeningCash,
                    ClosingCash = shift.ClosingCash,
                    TotalSales = shift.TotalSales,
                    TotalInvoices = shift.TotalInvoices,
                    CashDifference = (request.ClosingCash - shift.OpeningCash - shift.TotalSales),
                    Status = shift.Status,
                    StartedAt = shift.StartedAt,
                    EndedAt = shift.EndedAt
                }
            });
        }

        /// <summary>
        /// Cập nhật ghi chú ca làm việc
        /// </summary>
        [HttpPut("{id}")]
        [PermissionAuthorize("shifts.manage")]
        public async Task<IActionResult> UpdateShift(int id, [FromBody] UpdateShiftRequest request)
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int currentUserId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            var shift = await _context.Shifts.FindAsync(id);

            if (shift == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy ca làm việc" });
            }

            // Cashier chỉ có thể cập nhật ca của mình
            if (userRole == "Cashier" && shift.CashierId != currentUserId)
            {
                return Forbid();
            }

            // Cập nhật ghi chú
            if (request.Note != null)
            {
                shift.Note = request.Note.Trim();
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("Ca làm việc được cập nhật: {ShiftId}", id);

            return Ok(new
            {
                Success = true,
                Message = "Cập nhật ca làm việc thành công",
                Data = new ShiftDto
                {
                    Id = shift.Id,
                    CashierId = shift.CashierId,
                    OpeningCash = shift.OpeningCash,
                    ClosingCash = shift.ClosingCash,
                    TotalSales = shift.TotalSales,
                    TotalInvoices = shift.TotalInvoices,
                    Status = shift.Status,
                    Note = shift.Note,
                    StartedAt = shift.StartedAt,
                    EndedAt = shift.EndedAt
                }
            });
        }

        /// <summary>
        /// Lấy báo cáo ca làm việc
        /// </summary>
        [HttpGet("{id}/report")]
        [PermissionAuthorize("shifts.manage")]
        public async Task<IActionResult> GetShiftReport(int id)
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int currentUserId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            var shift = await _context.Shifts
                .Include(s => s.Cashier)
                .Include(s => s.Invoices)
                .ThenInclude(i => i.InvoiceItems)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (shift == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy ca làm việc" });
            }

            // Cashier chỉ xem được ca của mình
            if (userRole == "Cashier" && shift.CashierId != currentUserId)
            {
                return Forbid();
            }

            // Tính toán thống kê
            var paymentSummary = shift.Invoices
                .GroupBy(i => i.PaymentMethod)
                .Select(g => new PaymentMethodSummary
                {
                    Method = g.Key,
                    Count = g.Count(),
                    TotalAmount = g.Sum(i => i.TotalAmount)
                })
                .ToList();

            var productSummary = shift.Invoices
                .SelectMany(i => i.InvoiceItems)
                .GroupBy(ii => ii.ProductName)
                .Select(g => new ProductSummary
                {
                    ProductName = g.Key,
                    Quantity = g.Sum(ii => ii.Quantity),
                    TotalAmount = g.Sum(ii => ii.LineTotal)
                })
                .OrderByDescending(p => p.TotalAmount)
                .Take(10)
                .ToList();

            return Ok(new
            {
                Success = true,
                Data = new ShiftReportDto
                {
                    ShiftId = shift.Id,
                    CashierName = shift.Cashier.FullName,
                    StartedAt = shift.StartedAt,
                    EndedAt = shift.EndedAt,
                    OpeningCash = shift.OpeningCash,
                    ClosingCash = shift.ClosingCash,
                    TotalSales = shift.TotalSales,
                    TotalInvoices = shift.TotalInvoices,
                    Status = shift.Status,
                    PaymentSummary = paymentSummary,
                    TopProducts = productSummary,
                    CashDifference = (shift.ClosingCash ?? 0) - shift.OpeningCash - shift.TotalSales
                }
            });
        }
    }

    // ==================== REQUEST DTOs ====================

    public class OpenShiftRequest
    {
        public int? CashierId { get; set; }

        [Required(ErrorMessage = "Số tiền đầu ca là bắt buộc")]
        [Range(0, 999999999.99, ErrorMessage = "Số tiền không hợp lệ")]
        public decimal OpeningCash { get; set; }

        [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự")]
        public string? Note { get; set; }
    }

    public class CloseShiftRequest
    {
        [Required(ErrorMessage = "Số tiền cuối ca là bắt buộc")]
        [Range(0, 999999999.99, ErrorMessage = "Số tiền không hợp lệ")]
        public decimal ClosingCash { get; set; }

        [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự")]
        public string? Note { get; set; }
    }

    public class UpdateShiftRequest
    {
        [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự")]
        public string? Note { get; set; }
    }

    // ==================== RESPONSE DTOs ====================

    public class ShiftDto
    {
        public int Id { get; set; }
        public int CashierId { get; set; }
        public string CashierName { get; set; } = string.Empty;
        public decimal OpeningCash { get; set; }
        public decimal? ClosingCash { get; set; }
        public decimal TotalSales { get; set; }
        public int TotalInvoices { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Note { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
    }

    public class ShiftDetailDto
    {
        public int Id { get; set; }
        public int CashierId { get; set; }
        public string CashierName { get; set; } = string.Empty;
        public decimal OpeningCash { get; set; }
        public decimal? ClosingCash { get; set; }
        public decimal TotalSales { get; set; }
        public int TotalInvoices { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Note { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public List<ShiftInvoiceDto> Invoices { get; set; } = new();
    }

    public class ShiftInvoiceDto
    {
        public int Id { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class ShiftCloseResultDto
    {
        public int Id { get; set; }
        public int CashierId { get; set; }
        public decimal OpeningCash { get; set; }
        public decimal? ClosingCash { get; set; }
        public decimal TotalSales { get; set; }
        public int TotalInvoices { get; set; }
        public decimal CashDifference { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
    }

    public class ShiftReportDto
    {
        public int ShiftId { get; set; }
        public string CashierName { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public decimal OpeningCash { get; set; }
        public decimal? ClosingCash { get; set; }
        public decimal TotalSales { get; set; }
        public int TotalInvoices { get; set; }
        public string Status { get; set; } = string.Empty;
        public decimal CashDifference { get; set; }
        public List<PaymentMethodSummary> PaymentSummary { get; set; } = new();
        public List<ProductSummary> TopProducts { get; set; } = new();
    }

    public class PaymentMethodSummary
    {
        public string Method { get; set; } = string.Empty;
        public int Count { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class ProductSummary
    {
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal TotalAmount { get; set; }
    }
}