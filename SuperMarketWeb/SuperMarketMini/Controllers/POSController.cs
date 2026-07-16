using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuperMarketMini.Attributes;
using SuperMarketMini.Data;
using SuperMarketMini.Models;
using SuperMarketMini.Services;
using System.ComponentModel.DataAnnotations;

namespace SuperMarketMini.Controllers
{
    /// <summary>
    /// POS Controller - Hỗ trợ quét mã vạch và thanh toán QR
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class POSController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IQRCodeService _qrCodeService;
        private readonly ILogger<POSController> _logger;

        public POSController(
            ApplicationDbContext context,
            IQRCodeService qrCodeService,
            ILogger<POSController> logger)
        {
            _context = context;
            _qrCodeService = qrCodeService;
            _logger = logger;
        }

        /// <summary>
        /// Quét mã vạch sản phẩm - Lấy thông tin sản phẩm từ barcode
        /// Dùng cho máy quét mã vạch tại quầy POS
        /// </summary>
        /// <param name="barcode">Mã vạch sản phẩm</param>
        /// <returns>Thông tin sản phẩm</returns>
        [HttpPost("scan-barcode")]
        [PermissionAuthorize("invoices.create")]
        public async Task<IActionResult> ScanBarcode([FromBody] ScanBarcodeRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Barcode))
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Vui lòng cung cấp mã vạch"
                });
            }

            var barcode = request.Barcode.Trim();

            // Tìm sản phẩm theo barcode
            var product = await _context.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .Where(p => p.DeletedAt == null && p.IsActive)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Description,
                    p.Barcode,
                    p.SellPrice,
                    p.StockQuantity,
                    p.Unit,
                    CategoryName = p.Category != null ? p.Category.Name : null
                })
                .FirstOrDefaultAsync(p => p.Barcode == barcode);

            if (product == null)
            {
                _logger.LogWarning("Không tìm thấy sản phẩm với barcode: {Barcode}", barcode);
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy sản phẩm với mã vạch này",
                    barcode = barcode
                });
            }

            // Kiểm tra tồn kho
            if (product.StockQuantity <= 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Sản phẩm đã hết hàng",
                    product = product
                });
            }

            _logger.LogInformation("Quét mã vạch thành công: {Barcode} - {ProductName}", barcode, product.Name);

            return Ok(new
            {
                success = true,
                message = "Quét mã vạch thành công",
                product = product
            });
        }

        /// <summary>
        /// Tạo mã QR thanh toán cho hóa đơn
        /// Nếu không truyền thông tin tài khoản, sẽ tự động lấy tài khoản mặc định
        /// </summary>
        /// <param name="request">Thông tin thanh toán (có thể chỉ cần Amount và Description)</param>
        /// <returns>QR code dạng base64 image</returns>
        [HttpPost("qr-payment")]
        [PermissionAuthorize("invoices.create")]
        public async Task<IActionResult> GenerateQRPayment([FromBody] GenerateQRPaymentRequest request)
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

            try
            {
                string accountNumber;
                string accountName;
                string bankName;
                string? bankBin;
                PaymentAccount? defaultAccount = null;

                // Nếu không có thông tin tài khoản, lấy tài khoản mặc định
                if (string.IsNullOrEmpty(request.AccountNumber))
                {
                    defaultAccount = await _context.PaymentAccounts
                        .FirstOrDefaultAsync(a => a.IsDefault && a.IsActive);

                    if (defaultAccount == null)
                    {
                        return BadRequest(new
                        {
                            Success = false,
                            Message = "Chưa có tài khoản thanh toán mặc định. Vui lòng cấu hình tài khoản hoặc cung cấp thông tin tài khoản."
                        });
                    }

                    accountNumber = defaultAccount.AccountNumber;
                    accountName = defaultAccount.AccountHolderName;
                    bankName = defaultAccount.BankName;
                    bankBin = defaultAccount.BankBin;
                }
                else
                {
                    // Sử dụng thông tin từ request
                    accountNumber = request.AccountNumber;
                    accountName = request.AccountName!;
                    bankName = request.BankName ?? "Ngân hàng";
                    bankBin = request.BankBin;
                }

                string qrImageBase64;
                string qrContent;

                // Nếu có đủ thông tin ngân hàng (BankBin) thì tạo VietQR
                if (!string.IsNullOrEmpty(bankBin) && bankBin.Length == 6)
                {
                    // Tạo VietQR theo chuẩn
                    qrImageBase64 = _qrCodeService.GeneratePaymentQR(
                        bankBin,
                        accountNumber,
                        accountName,
                        request.Amount,
                        request.Description
                    );

                    qrContent = $"VietQR - {bankBin} - {accountNumber} - {request.Amount:N0} VNĐ";
                }
                else
                {
                    // Tạo QR đơn giản
                    qrImageBase64 = _qrCodeService.GenerateSimpleTransferQR(
                        accountNumber,
                        bankName,
                        accountName,
                        request.Amount,
                        request.Description
                    );

                    qrContent = $"Transfer - {accountNumber} - {request.Amount:N0} VNĐ";
                }

                // Lưu log vào database
                var userIdClaim = User.FindFirst("UserId")?.Value;
                int.TryParse(userIdClaim, out int currentUserId);

                var qrLog = new QRPaymentLog
                {
                    CreatedByUserId = currentUserId,
                    PaymentAccountId = defaultAccount?.Id,
                    AccountNumber = accountNumber,
                    AccountHolderName = accountName,
                    BankName = bankName,
                    BankBin = bankBin,
                    Amount = request.Amount,
                    Description = request.Description,
                    QrType = !string.IsNullOrEmpty(bankBin) && bankBin.Length == 6 ? "VietQR" : "Simple",
                    CreatedAt = DateTime.Now,
                    ExpiresAt = DateTime.Now.AddMinutes(10),
                    IsConfirmed = false
                };

                _context.QRPaymentLogs.Add(qrLog);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Tạo QR thanh toán thành công: LogId={LogId}, Amount={Amount}, TK={Account}, User={UserId}",
                    qrLog.Id, request.Amount, accountNumber, currentUserId);

                return Ok(new
                {
                    Success = true,
                    Message = "Tạo mã QR thanh toán thành công",
                    Data = new
                    {
                        QrLogId = qrLog.Id,  // ← Trả về ID để tham chiếu sau này
                        QrImageBase64 = qrImageBase64,
                        QrType = qrLog.QrType,
                        QrContent = qrContent,
                        Amount = request.Amount,
                        Description = request.Description,
                        BankName = bankName,
                        AccountNumber = accountNumber,
                        AccountName = accountName,
                        ExpiresAt = qrLog.ExpiresAt
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tạo QR thanh toán");
                return StatusCode(500, new
                {
                    Success = false,
                    Message = "Có lỗi xảy ra khi tạo mã QR",
                    Error = ex.Message
                });
            }
        }

        /// <summary>
        /// Lấy danh sách ngân hàng hỗ trợ VietQR
        /// </summary>
        [HttpGet("banks")]
        [AllowAnonymous]
        public IActionResult GetSupportedBanks()
        {
            // Danh sách các ngân hàng phổ biến ở VN với BIN code
            var banks = new List<BankInfo>
            {
                new BankInfo { Code = "VCB", Name = "Vietcombank", Bin = "970436", ShortName = "VCB" },
                new BankInfo { Code = "TCB", Name = "Techcombank", Bin = "970407", ShortName = "TCB" },
                new BankInfo { Code = "VIB", Name = "VIB Bank", Bin = "970438", ShortName = "VIB" },
                new BankInfo { Code = "BID", Name = "BIDV", Bin = "970418", ShortName = "BIDV" },
                new BankInfo { Code = "CTG", Name = "VietinBank", Bin = "970415", ShortName = "CTG" },
                new BankInfo { Code = "STB", Name = "Sacombank", Bin = "970403", ShortName = "STB" },
                new BankInfo { Code = "MBB", Name = "MB Bank", Bin = "970422", ShortName = "MBB" },
                new BankInfo { Code = "ACB", Name = "ACB", Bin = "970416", ShortName = "ACB" },
                new BankInfo { Code = "VPB", Name = "VPBank", Bin = "970432", ShortName = "VPB" },
                new BankInfo { Code = "TPB", Name = "TPBank", Bin = "970423", ShortName = "TPB" },
                new BankInfo { Code = "HDB", Name = "HDBank", Bin = "970437", ShortName = "HDB" },
                new BankInfo { Code = "OCB", Name = "OCB", Bin = "970448", ShortName = "OCB" },
                new BankInfo { Code = "MSB", Name = "MSB", Bin = "970426", ShortName = "MSB" },
                new BankInfo { Code = "SHB", Name = "SHB", Bin = "970443", ShortName = "SHB" },
                new BankInfo { Code = "EIB", Name = "Eximbank", Bin = "970431", ShortName = "EIB" },
                new BankInfo { Code = "SCB", Name = "SCB", Bin = "970429", ShortName = "SCB" },
                new BankInfo { Code = "MOMO", Name = "Ví MoMo", Bin = "MOMO", ShortName = "MOMO" },
                new BankInfo { Code = "ZALO", Name = "ZaloPay", Bin = "ZALO", ShortName = "ZALO" },
                new BankInfo { Code = "VNPAY", Name = "VNPay", Bin = "VNPAY", ShortName = "VNPAY" }
            };

            return Ok(new
            {
                Success = true,
                Count = banks.Count,
                Data = banks
            });
        }

        /// <summary>
        /// Xác nhận đã nhận thanh toán QR
        /// Dùng để nhân viên xác nhận đã nhận được tiền chuyển khoản
        /// </summary>
        [HttpPost("confirm-qr-payment")]
        [PermissionAuthorize("invoices.create")]
        public async Task<IActionResult> ConfirmQRPayment([FromBody] ConfirmQRPaymentRequest request)
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int cashierId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            // TODO: Kiểm tra hóa đơn tồn tại và chưa thanh toán
            // TODO: Cập nhật trạng thái hóa đơn thành PAID
            // TODO: Ghi log xác nhận thanh toán

            _logger.LogInformation("Xác nhận thanh toán QR - InvoiceId: {InvoiceId}, CashierId: {CashierId}",
                request.InvoiceId, cashierId);

            return Ok(new
            {
                Success = true,
                Message = "Xác nhận thanh toán thành công",
                Data = new
                {
                    InvoiceId = request.InvoiceId,
                    ConfirmedAt = DateTime.Now,
                    ConfirmedBy = cashierId,
                    ReferenceCode = request.ReferenceCode
                }
            });
        }
    }

    // ==================== REQUEST DTOs ====================

    public class ScanBarcodeRequest
    {
        [Required(ErrorMessage = "Mã vạch là bắt buộc")]
        [StringLength(100, ErrorMessage = "Mã vạch không được vượt quá 100 ký tự")]
        public string Barcode { get; set; } = string.Empty;
    }

    public class GenerateQRPaymentRequest
    {
        /// <summary>
        /// Số tài khoản - Nếu không cung cấp sẽ dùng tài khoản mặc định
        /// </summary>
        [StringLength(50, ErrorMessage = "Số tài khoản không được vượt quá 50 ký tự")]
        public string? AccountNumber { get; set; }

        /// <summary>
        /// Tên chủ tài khoản - Nếu không cung cấp sẽ dùng tài khoản mặc định
        /// </summary>
        [StringLength(200, ErrorMessage = "Tên chủ tài khoản không được vượt quá 200 ký tự")]
        public string? AccountName { get; set; }

        /// <summary>
        /// Tên ngân hàng - Nếu không cung cấp sẽ dùng tài khoản mặc định
        /// </summary>
        [StringLength(100, ErrorMessage = "Tên ngân hàng không được vượt quá 100 ký tự")]
        public string? BankName { get; set; }

        /// <summary>
        /// Mã BIN ngân hàng (6 số) - Nếu có sẽ tạo VietQR
        /// Ví dụ: Vietcombank = 970436
        /// </summary>
        [StringLength(6, MinimumLength = 6, ErrorMessage = "Mã BIN phải có 6 số")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "Mã BIN phải là 6 chữ số")]
        public string? BankBin { get; set; }

        [Required(ErrorMessage = "Số tiền là bắt buộc")]
        [Range(1000, 999999999.99, ErrorMessage = "Số tiền phải từ 1,000đ đến 999,999,999đ")]
        public decimal Amount { get; set; }

        [Required(ErrorMessage = "Nội dung chuyển khoản là bắt buộc")]
        [StringLength(100, ErrorMessage = "Nội dung không được vượt quá 100 ký tự")]
        public string Description { get; set; } = string.Empty;
    }

    public class ConfirmQRPaymentRequest
    {
        [Required(ErrorMessage = "InvoiceId là bắt buộc")]
        public int InvoiceId { get; set; }

        /// <summary>
        /// Mã tham chiếu giao dịch từ ngân hàng (nếu có)
        /// </summary>
        [StringLength(100)]
        public string? ReferenceCode { get; set; }

        /// <summary>
        /// Ghi chú thêm về thanh toán
        /// </summary>
        [StringLength(500)]
        public string? Note { get; set; }
    }

    // ==================== RESPONSE DTOs ====================

    public class BankInfo
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Bin { get; set; } = string.Empty;
        public string ShortName { get; set; } = string.Empty;
    }
}