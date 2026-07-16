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
    /// Quản lý tài khoản ngân hàng để nhận thanh toán QR
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class PaymentAccountsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<PaymentAccountsController> _logger;

        public PaymentAccountsController(
            ApplicationDbContext context,
            ILogger<PaymentAccountsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Lấy danh sách tất cả tài khoản thanh toán
        /// </summary>
        [HttpGet]
        [PermissionAuthorize("invoices.view")]
        public async Task<IActionResult> GetAllAccounts()
        {
            // FIXED: Query dữ liệu trước, rồi mới transform ở client
            var rawAccounts = await _context.PaymentAccounts
                .AsNoTracking()
                .OrderByDescending(a => a.IsDefault)
                .ThenByDescending(a => a.CreatedAt)
                .ToListAsync();

            // Transform ở client side (sau khi đã có dữ liệu)
            var accounts = rawAccounts.Select(a => new PaymentAccountDto
            {
                Id = a.Id,
                AccountName = a.AccountName,
                AccountHolderName = a.AccountHolderName,
                AccountNumber = MaskAccountNumber(a.AccountNumber),
                BankName = a.BankName,
                BankBin = a.BankBin,
                BankCode = a.BankCode,
                IsDefault = a.IsDefault,
                IsActive = a.IsActive,
                Description = a.Description,
                CreatedAt = a.CreatedAt
            }).ToList();

            return Ok(new
            {
                Success = true,
                Count = accounts.Count,
                Data = accounts
            });
        }

        /// <summary>
        /// Lấy tài khoản mặc định để thanh toán
        /// </summary>
        [HttpGet("default")]
        [PermissionAuthorize("invoices.view")]
        public async Task<IActionResult> GetDefaultAccount()
        {
            var account = await _context.PaymentAccounts
                .AsNoTracking()
                .Where(a => a.IsDefault && a.IsActive)
                .Select(a => new PaymentAccountDetailDto
                {
                    Id = a.Id,
                    AccountName = a.AccountName,
                    AccountHolderName = a.AccountHolderName,
                    AccountNumber = a.AccountNumber,
                    BankName = a.BankName,
                    BankBin = a.BankBin,
                    BankCode = a.BankCode,
                    Description = a.Description
                })
                .FirstOrDefaultAsync();

            if (account == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Chưa có tài khoản thanh toán mặc định. Vui lòng cấu hình tài khoản."
                });
            }

            return Ok(new
            {
                Success = true,
                Data = account
            });
        }

        /// <summary>
        /// Lấy chi tiết tài khoản theo ID
        /// </summary>
        [HttpGet("{id}")]
        [PermissionAuthorize("invoices.view")]
        public async Task<IActionResult> GetAccountById(int id)
        {
            var account = await _context.PaymentAccounts
                .AsNoTracking()
                .Where(a => a.Id == id)
                .Select(a => new PaymentAccountDetailDto
                {
                    Id = a.Id,
                    AccountName = a.AccountName,
                    AccountHolderName = a.AccountHolderName,
                    AccountNumber = a.AccountNumber,
                    BankName = a.BankName,
                    BankBin = a.BankBin,
                    BankCode = a.BankCode,
                    IsDefault = a.IsDefault,
                    IsActive = a.IsActive,
                    Description = a.Description,
                    CreatedAt = a.CreatedAt
                })
                .FirstOrDefaultAsync();

            if (account == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Không tìm thấy tài khoản"
                });
            }

            return Ok(new
            {
                Success = true,
                Data = account
            });
        }

        /// <summary>
        /// Thêm tài khoản thanh toán mới
        /// </summary>
        [HttpPost]
        [PermissionAuthorize("invoices.create")]
        public async Task<IActionResult> CreateAccount([FromBody] CreatePaymentAccountRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState
                    .Where(x => x.Value?.Errors.Count > 0)
                    .ToDictionary(
                        kvp => kvp.Key,
                        kvp => kvp.Value?.Errors.Select(e => e.ErrorMessage).ToArray()
                    );

                return BadRequest(new
                {
                    Success = false,
                    Message = "Validation failed",
                    Errors = errors
                });
            }

            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            // Nếu đặt làm mặc định, bỏ mặc định các tài khoản khác
            if (request.IsDefault)
            {
                var currentDefaults = await _context.PaymentAccounts
                    .Where(a => a.IsDefault)
                    .ToListAsync();

                foreach (var acc in currentDefaults)
                {
                    acc.IsDefault = false;
                    acc.UpdatedAt = DateTime.Now;
                }
            }

            var account = new PaymentAccount
            {
                AccountName = request.AccountName.Trim(),
                AccountHolderName = request.AccountHolderName.Trim().ToUpper(),
                AccountNumber = request.AccountNumber.Trim(),
                BankName = request.BankName.Trim(),
                BankBin = request.BankBin?.Trim(),
                BankCode = request.BankCode?.Trim().ToUpper(),
                IsDefault = request.IsDefault,
                IsActive = true,
                Description = request.Description?.Trim(),
                CreatedBy = userId,
                CreatedAt = DateTime.Now
            };

            _context.PaymentAccounts.Add(account);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Tạo tài khoản thanh toán thành công: {AccountId} - {BankName}",
                account.Id, account.BankName);

            return Ok(new
            {
                Success = true,
                Message = "Tạo tài khoản thanh toán thành công",
                Data = new PaymentAccountDetailDto
                {
                    Id = account.Id,
                    AccountName = account.AccountName,
                    AccountHolderName = account.AccountHolderName,
                    AccountNumber = account.AccountNumber,
                    BankName = account.BankName,
                    BankBin = account.BankBin,
                    BankCode = account.BankCode,
                    IsDefault = account.IsDefault,
                    IsActive = account.IsActive,
                    Description = account.Description
                }
            });
        }

        /// <summary>
        /// Cập nhật tài khoản thanh toán
        /// </summary>
        [HttpPut("{id}")]
        [PermissionAuthorize("invoices.create")]
        public async Task<IActionResult> UpdateAccount(int id, [FromBody] UpdatePaymentAccountRequest request)
        {
            var account = await _context.PaymentAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Không tìm thấy tài khoản"
                });
            }

            // Nếu đặt làm mặc định, bỏ mặc định các tài khoản khác
            if (request.IsDefault == true && !account.IsDefault)
            {
                var currentDefaults = await _context.PaymentAccounts
                    .Where(a => a.IsDefault && a.Id != id)
                    .ToListAsync();

                foreach (var acc in currentDefaults)
                {
                    acc.IsDefault = false;
                    acc.UpdatedAt = DateTime.Now;
                }
            }

            // Cập nhật thông tin
            if (!string.IsNullOrEmpty(request.AccountName))
                account.AccountName = request.AccountName.Trim();

            if (!string.IsNullOrEmpty(request.AccountHolderName))
                account.AccountHolderName = request.AccountHolderName.Trim().ToUpper();

            if (!string.IsNullOrEmpty(request.AccountNumber))
                account.AccountNumber = request.AccountNumber.Trim();

            if (!string.IsNullOrEmpty(request.BankName))
                account.BankName = request.BankName.Trim();

            if (request.BankBin != null)
                account.BankBin = string.IsNullOrEmpty(request.BankBin) ? null : request.BankBin.Trim();

            if (request.BankCode != null)
                account.BankCode = string.IsNullOrEmpty(request.BankCode) ? null : request.BankCode.Trim().ToUpper();

            if (request.IsDefault.HasValue)
                account.IsDefault = request.IsDefault.Value;

            if (request.IsActive.HasValue)
                account.IsActive = request.IsActive.Value;

            if (request.Description != null)
                account.Description = string.IsNullOrEmpty(request.Description) ? null : request.Description.Trim();

            account.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            _logger.LogInformation("Cập nhật tài khoản thanh toán thành công: {AccountId}", id);

            return Ok(new
            {
                Success = true,
                Message = "Cập nhật tài khoản thành công",
                Data = new PaymentAccountDetailDto
                {
                    Id = account.Id,
                    AccountName = account.AccountName,
                    AccountHolderName = account.AccountHolderName,
                    AccountNumber = account.AccountNumber,
                    BankName = account.BankName,
                    BankBin = account.BankBin,
                    BankCode = account.BankCode,
                    IsDefault = account.IsDefault,
                    IsActive = account.IsActive,
                    Description = account.Description
                }
            });
        }

        /// <summary>
        /// Đặt tài khoản làm mặc định
        /// </summary>
        [HttpPost("{id}/set-default")]
        [PermissionAuthorize("invoices.create")]
        public async Task<IActionResult> SetDefaultAccount(int id)
        {
            var account = await _context.PaymentAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Không tìm thấy tài khoản"
                });
            }

            // Bỏ mặc định các tài khoản khác
            var currentDefaults = await _context.PaymentAccounts
                .Where(a => a.IsDefault && a.Id != id)
                .ToListAsync();

            foreach (var acc in currentDefaults)
            {
                acc.IsDefault = false;
                acc.UpdatedAt = DateTime.Now;
            }

            // Đặt tài khoản này làm mặc định
            account.IsDefault = true;
            account.IsActive = true;
            account.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            _logger.LogInformation("Đặt tài khoản mặc định thành công: {AccountId}", id);

            return Ok(new
            {
                Success = true,
                Message = $"Đã đặt '{account.AccountName}' làm tài khoản mặc định"
            });
        }

        /// <summary>
        /// Xóa tài khoản thanh toán
        /// </summary>
        [HttpDelete("{id}")]
        [PermissionAuthorize("invoices.create")]
        public async Task<IActionResult> DeleteAccount(int id)
        {
            var account = await _context.PaymentAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Không tìm thấy tài khoản"
                });
            }

            // Không cho xóa tài khoản mặc định
            if (account.IsDefault)
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Không thể xóa tài khoản mặc định. Vui lòng đặt tài khoản khác làm mặc định trước."
                });
            }

            _context.PaymentAccounts.Remove(account);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Xóa tài khoản thanh toán thành công: {AccountId}", id);

            return Ok(new
            {
                Success = true,
                Message = "Xóa tài khoản thành công"
            });
        }

        /// <summary>
        /// Ẩn số tài khoản (chỉ hiện 4 số cuối)
        /// </summary>
        private string MaskAccountNumber(string accountNumber)
        {
            if (string.IsNullOrEmpty(accountNumber) || accountNumber.Length <= 4)
                return accountNumber;

            return "****" + accountNumber[^4..];
        }
    }

    // ==================== REQUEST DTOs ====================

    public class CreatePaymentAccountRequest
    {
        [Required(ErrorMessage = "Tên tài khoản là bắt buộc")]
        [StringLength(100, ErrorMessage = "Tên tài khoản không được vượt quá 100 ký tự")]
        public string AccountName { get; set; } = string.Empty; // VD: "TK Chính", "TK Phụ"

        [Required(ErrorMessage = "Tên chủ tài khoản là bắt buộc")]
        [StringLength(200, ErrorMessage = "Tên chủ tài khoản không được vượt quá 200 ký tự")]
        public string AccountHolderName { get; set; } = string.Empty; // VD: "NGUYEN VAN A"

        [Required(ErrorMessage = "Số tài khoản là bắt buộc")]
        [StringLength(50, ErrorMessage = "Số tài khoản không được vượt quá 50 ký tự")]
        public string AccountNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Tên ngân hàng là bắt buộc")]
        [StringLength(100, ErrorMessage = "Tên ngân hàng không được vượt quá 100 ký tự")]
        public string BankName { get; set; } = string.Empty;

        [StringLength(6, ErrorMessage = "Mã BIN phải có 6 số")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "Mã BIN phải là 6 chữ số")]
        public string? BankBin { get; set; } // VD: "970436" (Vietcombank)

        [StringLength(20, ErrorMessage = "Mã ngân hàng không được vượt quá 20 ký tự")]
        public string? BankCode { get; set; } // VD: "VCB"

        public bool IsDefault { get; set; } = false;

        [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự")]
        public string? Description { get; set; }
    }

    public class UpdatePaymentAccountRequest
    {
        [StringLength(100, ErrorMessage = "Tên tài khoản không được vượt quá 100 ký tự")]
        public string? AccountName { get; set; }

        [StringLength(200, ErrorMessage = "Tên chủ tài khoản không được vượt quá 200 ký tự")]
        public string? AccountHolderName { get; set; }

        [StringLength(50, ErrorMessage = "Số tài khoản không được vượt quá 50 ký tự")]
        public string? AccountNumber { get; set; }

        [StringLength(100, ErrorMessage = "Tên ngân hàng không được vượt quá 100 ký tự")]
        public string? BankName { get; set; }

        [StringLength(6, ErrorMessage = "Mã BIN phải có 6 số")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "Mã BIN phải là 6 chữ số")]
        public string? BankBin { get; set; }

        [StringLength(20, ErrorMessage = "Mã ngân hàng không được vượt quá 20 ký tự")]
        public string? BankCode { get; set; }

        public bool? IsDefault { get; set; }

        public bool? IsActive { get; set; }

        [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự")]
        public string? Description { get; set; }
    }

    // ==================== RESPONSE DTOs ====================

    public class PaymentAccountDto
    {
        public int Id { get; set; }
        public string AccountName { get; set; } = string.Empty;
        public string AccountHolderName { get; set; } = string.Empty;
        public string AccountNumber { get; set; } = string.Empty; // Đã che
        public string BankName { get; set; } = string.Empty;
        public string? BankBin { get; set; }
        public string? BankCode { get; set; }
        public bool IsDefault { get; set; }
        public bool IsActive { get; set; }
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class PaymentAccountDetailDto
    {
        public int Id { get; set; }
        public string AccountName { get; set; } = string.Empty;
        public string AccountHolderName { get; set; } = string.Empty;
        public string AccountNumber { get; set; } = string.Empty;
        public string BankName { get; set; } = string.Empty;
        public string? BankBin { get; set; }
        public string? BankCode { get; set; }
        public bool IsDefault { get; set; }
        public bool IsActive { get; set; }
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
