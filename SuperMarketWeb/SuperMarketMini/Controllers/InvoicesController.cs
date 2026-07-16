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
    /// Invoices Controller - POS Bán hàng (Point of Sale)
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class InvoicesController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<InvoicesController> _logger;

        public InvoicesController(
            ApplicationDbContext context,
            ILogger<InvoicesController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Tạo hóa đơn mới (POS - Point of Sale)
        /// Yêu cầu permission: "invoices.create"
        /// </summary>
        [HttpPost]
        [PermissionAuthorize("invoices.create")]
        public async Task<IActionResult> CreateInvoice([FromBody] CreateInvoiceRequest request)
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

            // Lấy UserId từ JWT token
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int cashierId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            // Kiểm tra shift (nếu có shiftId)
            int? shiftId = null;
            if (request.ShiftId.HasValue)
            {
                var shift = await _context.Shifts
                    .FirstOrDefaultAsync(s => s.Id == request.ShiftId.Value && s.CashierId == cashierId && s.Status == "OPEN");
                
                if (shift == null)
                {
                    return BadRequest(new
                    {
                        Success = false,
                        Message = "Ca làm việc không hợp lệ hoặc đã đóng"
                    });
                }
                shiftId = shift.Id;
            }

            // Validate từng sản phẩm trong hóa đơn
            var invoiceItems = new List<InvoiceItem>();
            decimal subtotal = 0;
            var validationErrors = new List<string>();

            foreach (var item in request.Items)
            {
                var product = await _context.Products
                    .Include(p => p.Inventory)
                    .FirstOrDefaultAsync(p => p.Id == item.ProductId && p.DeletedAt == null && p.IsActive);

                if (product == null)
                {
                    validationErrors.Add($"Sản phẩm ID {item.ProductId} không tồn tại");
                    continue;
                }

                if (product.StockQuantity < item.Quantity)
                {
                    validationErrors.Add($"Sản phẩm '{product.Name}' chỉ còn {product.StockQuantity} trong kho, không đủ {item.Quantity}");
                    continue;
                }

                // Sử dụng giá bán từ database nếu không cung cấp
                var unitPrice = item.UnitPrice > 0 ? item.UnitPrice : product.SellPrice;

                invoiceItems.Add(new InvoiceItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    Quantity = item.Quantity,
                    UnitPrice = unitPrice,
                    CostPrice = product.CostPrice
                });

                subtotal += unitPrice * item.Quantity;
            }

            if (validationErrors.Any())
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Validation failed",
                    Errors = validationErrors
                });
            }

            if (!invoiceItems.Any())
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Hóa đơn phải có ít nhất một sản phẩm"
                });
            }

            // Tính toán tổng tiền
            var discountAmount = request.DiscountAmount ?? 0;
            var totalAmount = subtotal - discountAmount;
            if (totalAmount < 0) totalAmount = 0;

            var paidAmount = request.PaidAmount;
            if (paidAmount < totalAmount)
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Số tiền thanh toán không đủ",
                    Required = totalAmount,
                    Paid = paidAmount
                });
            }

            var changeAmount = paidAmount - totalAmount;

            // Bắt đầu transaction
            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                // Tạo hóa đơn
                var invoice = new Invoice
                {
                    CustomerId = request.CustomerId,
                    CashierId = cashierId,
                    ShiftId = shiftId ?? 0,
                    Subtotal = subtotal,
                    DiscountAmount = discountAmount,
                    TotalAmount = totalAmount,
                    PaidAmount = paidAmount,
                    ChangeAmount = changeAmount,
                    PaymentMethod = request.PaymentMethod ?? "CASH",
                    Status = "PAID",
                    Note = request.Note,
                    CreatedAt = DateTime.Now
                };

                _context.Invoices.Add(invoice);
                await _context.SaveChangesAsync();

                // Thêm chi tiết hóa đơn và cập nhật kho
                foreach (var item in invoiceItems)
                {
                    item.InvoiceId = invoice.Id;
                    _context.InvoiceItems.Add(item);

                    // Cập nhật số lượng tồn kho
                    var product = await _context.Products.FindAsync(item.ProductId);
                    var inventory = await _context.Inventories.FirstOrDefaultAsync(i => i.ProductId == item.ProductId);
                    
                    if (product != null && inventory != null)
                    {
                        var quantityBefore = product.StockQuantity;
                        product.StockQuantity -= item.Quantity;
                        product.UpdatedAt = DateTime.Now;
                        
                        inventory.Quantity = product.StockQuantity;
                        inventory.LastUpdated = DateTime.Now;

                        // Ghi log inventory
                        _context.InventoryLogs.Add(new InventoryLog
                        {
                            ProductId = item.ProductId,
                            UserId = cashierId,
                            ChangeType = "OUT",
                            QuantityBefore = quantityBefore,
                            QuantityChange = -item.Quantity,
                            QuantityAfter = product.StockQuantity,
                            ReferenceId = invoice.Id,
                            Note = $"Bán hàng - Hóa đơn #{invoice.Id}",
                            CreatedAt = DateTime.Now
                        });
                    }
                }

                // Cập nhật thông tin shift nếu có
                if (shiftId.HasValue)
                {
                    var shift = await _context.Shifts.FindAsync(shiftId.Value);
                    if (shift != null)
                    {
                        shift.TotalSales += totalAmount;
                        shift.TotalInvoices++;
                    }
                }

                // Cập nhật điểm khách hàng nếu có
                if (request.CustomerId.HasValue)
                {
                    var customer = await _context.Customers.FindAsync(request.CustomerId.Value);
                    if (customer != null)
                    {
                        // Tích điểm: 1 điểm cho mỗi 10,000đ
                        var points = (int)(totalAmount / 10000);
                        customer.LoyaltyPoints += points;
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                _logger.LogInformation("Hóa đơn được tạo thành công: {InvoiceId} - Total: {TotalAmount}", 
                    invoice.Id, totalAmount);

                // Trả về response với đầy đủ thông tin
                return Ok(new
                {
                    Success = true,
                    Message = "Tạo hóa đơn thành công",
                    Data = new InvoiceResponseDto
                    {
                        Id = invoice.Id,
                        InvoiceNo = invoice.InvoiceNo,
                        CustomerId = invoice.CustomerId,
                        CustomerName = request.CustomerId.HasValue ? 
                            (await _context.Customers.FindAsync(request.CustomerId.Value))?.FullName : null,
                        CashierId = invoice.CashierId,
                        CashierName = User.FindFirst(ClaimTypes.Name)?.Value,
                        ShiftId = invoice.ShiftId,
                        Items = invoiceItems.Select(i => new InvoiceItemDto
                        {
                            ProductId = i.ProductId,
                            ProductName = i.ProductName,
                            Quantity = i.Quantity,
                            UnitPrice = i.UnitPrice,
                            LineTotal = i.Quantity * i.UnitPrice
                        }).ToList(),
                        Subtotal = invoice.Subtotal,
                        DiscountAmount = invoice.DiscountAmount,
                        TotalAmount = invoice.TotalAmount,
                        PaidAmount = invoice.PaidAmount,
                        ChangeAmount = invoice.ChangeAmount,
                        PaymentMethod = invoice.PaymentMethod,
                        Status = invoice.Status,
                        Note = invoice.Note,
                        CreatedAt = invoice.CreatedAt
                    }
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Lỗi khi tạo hóa đơn");
                return StatusCode(500, new
                {
                    Success = false,
                    Message = "Có lỗi xảy ra khi tạo hóa đơn",
                    Error = ex.Message
                });
            }
        }

        /// <summary>
        /// Lấy danh sách hóa đơn
        /// Cashier chỉ xem được hóa đơn của mình
        /// Manager/Admin xem được tất cả
        /// </summary>
        [HttpGet]
        [PermissionAuthorize("invoices.view")]
        public async Task<IActionResult> GetAllInvoices(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] string? status,
            [FromQuery] int? customerId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int currentUserId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            var query = _context.Invoices
                .Include(i => i.Customer)
                .Include(i => i.Cashier)
                .Include(i => i.InvoiceItems)
                .AsQueryable();

            // Cashier chỉ xem được hóa đơn của mình
            if (userRole == "Cashier")
            {
                query = query.Where(i => i.CashierId == currentUserId);
            }

            // Filter theo ngày
            if (fromDate.HasValue)
            {
                query = query.Where(i => i.CreatedAt >= fromDate.Value);
            }
            if (toDate.HasValue)
            {
                query = query.Where(i => i.CreatedAt <= toDate.Value.AddDays(1));
            }

            // Filter theo status
            if (!string.IsNullOrEmpty(status))
            {
                query = query.Where(i => i.Status == status.ToUpper());
            }

            // Filter theo khách hàng
            if (customerId.HasValue)
            {
                query = query.Where(i => i.CustomerId == customerId.Value);
            }

            // Sắp xếp theo thờii gian mới nhất
            query = query.OrderByDescending(i => i.CreatedAt);

            // Phân trang
            var totalCount = await query.CountAsync();
            var invoices = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(i => new InvoiceListDto
                {
                    Id = i.Id,
                    InvoiceNo = i.InvoiceNo,
                    CustomerId = i.CustomerId,
                    CustomerName = i.Customer != null ? i.Customer.FullName : null,
                    CashierId = i.CashierId,
                    CashierName = i.Cashier.FullName,
                    TotalAmount = i.TotalAmount,
                    PaidAmount = i.PaidAmount,
                    ChangeAmount = i.ChangeAmount,
                    PaymentMethod = i.PaymentMethod,
                    Status = i.Status,
                    ItemCount = i.InvoiceItems.Count,
                    CreatedAt = i.CreatedAt
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = invoices
            });
        }

        /// <summary>
        /// Lấy chi tiết hóa đơn theo ID
        /// </summary>
        [HttpGet("{id}")]
        [PermissionAuthorize("invoices.view")]
        public async Task<IActionResult> GetInvoiceById(int id)
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int currentUserId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            var invoice = await _context.Invoices
                .Include(i => i.Customer)
                .Include(i => i.Cashier)
                .Include(i => i.Shift)
                .Include(i => i.InvoiceItems)
                .ThenInclude(ii => ii.Product)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (invoice == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy hóa đơn" });
            }

            // Cashier chỉ xem được hóa đơn của mình
            if (userRole == "Cashier" && invoice.CashierId != currentUserId)
            {
                return Forbid();
            }

            return Ok(new
            {
                Success = true,
                Data = new InvoiceDetailDto
                {
                    Id = invoice.Id,
                    InvoiceNo = invoice.InvoiceNo,
                    CustomerId = invoice.CustomerId,
                    CustomerName = invoice.Customer?.FullName,
                    CustomerPhone = invoice.Customer?.Phone,
                    CashierId = invoice.CashierId,
                    CashierName = invoice.Cashier.FullName,
                    ShiftId = invoice.ShiftId,
                    ShiftInfo = invoice.Shift != null ? new ShiftInfoDto
                    {
                        Id = invoice.Shift.Id,
                        Status = invoice.Shift.Status,
                        StartedAt = invoice.Shift.StartedAt
                    } : null,
                    Items = invoice.InvoiceItems.Select(ii => new InvoiceItemDetailDto
                    {
                        Id = ii.Id,
                        ProductId = ii.ProductId,
                        ProductName = ii.ProductName,
                        Barcode = ii.Product?.Barcode,
                        Quantity = ii.Quantity,
                        UnitPrice = ii.UnitPrice,
                        CostPrice = ii.CostPrice,
                        LineTotal = ii.LineTotal
                    }).ToList(),
                    Subtotal = invoice.Subtotal,
                    DiscountAmount = invoice.DiscountAmount,
                    TotalAmount = invoice.TotalAmount,
                    PaidAmount = invoice.PaidAmount,
                    ChangeAmount = invoice.ChangeAmount,
                    PaymentMethod = invoice.PaymentMethod,
                    Status = invoice.Status,
                    Note = invoice.Note,
                    CreatedAt = invoice.CreatedAt
                }
            });
        }

        /// <summary>
        /// Hủy hóa đơn (chỉ Admin và Manager)
        /// Yêu cầu permission: "invoices.cancel"
        /// </summary>
        [HttpPost("{id}/cancel")]
        [PermissionAuthorize("invoices.cancel")]
        public async Task<IActionResult> CancelInvoice(int id, [FromBody] CancelInvoiceRequest? request)
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int currentUserId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            var invoice = await _context.Invoices
                .Include(i => i.InvoiceItems)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (invoice == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy hóa đơn" });
            }

            if (invoice.Status == "CANCELLED")
            {
                return BadRequest(new { Success = false, Message = "Hóa đơn này đã được hủy trước đó" });
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                // Hoàn trả kho
                foreach (var item in invoice.InvoiceItems)
                {
                    var product = await _context.Products.FindAsync(item.ProductId);
                    var inventory = await _context.Inventories.FirstOrDefaultAsync(i => i.ProductId == item.ProductId);
                    
                    if (product != null && inventory != null)
                    {
                        var quantityBefore = product.StockQuantity;
                        product.StockQuantity += item.Quantity;
                        product.UpdatedAt = DateTime.Now;
                        
                        inventory.Quantity = product.StockQuantity;
                        inventory.LastUpdated = DateTime.Now;

                        // Ghi log inventory
                        _context.InventoryLogs.Add(new InventoryLog
                        {
                            ProductId = item.ProductId,
                            UserId = currentUserId,
                            ChangeType = "IN",
                            QuantityBefore = quantityBefore,
                            QuantityChange = item.Quantity,
                            QuantityAfter = product.StockQuantity,
                            ReferenceId = invoice.Id,
                            Note = $"Hủy hóa đơn - Hoàn trả kho #{invoice.Id}",
                            CreatedAt = DateTime.Now
                        });
                    }
                }

                // Cập nhật trạng thái hóa đơn
                invoice.Status = "CANCELLED";
                
                // Cập nhật shift nếu có
                if (invoice.ShiftId > 0)
                {
                    var shift = await _context.Shifts.FindAsync(invoice.ShiftId);
                    if (shift != null)
                    {
                        shift.TotalSales -= invoice.TotalAmount;
                        shift.TotalInvoices--;
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                _logger.LogInformation("Hóa đơn đã bị hủy: {InvoiceId} - Lý do: {Reason}", 
                    invoice.Id, request?.Reason ?? "Không có lý do");

                return Ok(new
                {
                    Success = true,
                    Message = "Hủy hóa đơn thành công",
                    Data = new
                    {
                        InvoiceId = invoice.Id,
                        InvoiceNo = invoice.InvoiceNo,
                        CancelledAt = DateTime.Now,
                        Reason = request?.Reason
                    }
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Lỗi khi hủy hóa đơn {InvoiceId}", id);
                return StatusCode(500, new
                {
                    Success = false,
                    Message = "Có lỗi xảy ra khi hủy hóa đơn"
                });
            }
        }

        /// <summary>
        /// Lấy báo cáo doanh thu theo ngày
        /// </summary>
        [HttpGet("reports/daily")]
        [RoleAuthorize("Admin", "Manager")]
        public async Task<IActionResult> GetDailyReport([FromQuery] DateTime? date)
        {
            var reportDate = date?.Date ?? DateTime.Now.Date;
            var nextDate = reportDate.AddDays(1);

            var invoices = await _context.Invoices
                .Where(i => i.CreatedAt >= reportDate && i.CreatedAt < nextDate && i.Status == "PAID")
                .ToListAsync();

            var totalSales = invoices.Sum(i => i.TotalAmount);
            var totalInvoices = invoices.Count;
            var averageOrderValue = totalInvoices > 0 ? totalSales / totalInvoices : 0;

            // Thống kê theo phương thức thanh toán
            var paymentMethods = invoices
                .GroupBy(i => i.PaymentMethod)
                .Select(g => new
                {
                    Method = g.Key,
                    Count = g.Count(),
                    Amount = g.Sum(i => i.TotalAmount)
                })
                .ToList();

            return Ok(new
            {
                Success = true,
                Date = reportDate,
                Summary = new
                {
                    TotalSales = totalSales,
                    TotalInvoices = totalInvoices,
                    AverageOrderValue = averageOrderValue,
                    TotalDiscount = invoices.Sum(i => i.DiscountAmount)
                },
                PaymentMethods = paymentMethods
            });
        }

        /// <summary>
        /// Tìm kiếm hóa đơn theo số hóa đơn hoặc tên khách hàng
        /// </summary>
        [HttpGet("search")]
        [PermissionAuthorize("invoices.view")]
        public async Task<IActionResult> SearchInvoices([FromQuery] string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                return BadRequest(new { Success = false, Message = "Vui lòng nhập từ khóa tìm kiếm" });
            }

            var userIdClaim = User.FindFirst("UserId")?.Value;
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int currentUserId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            var query = _context.Invoices
                .Include(i => i.Customer)
                .Include(i => i.Cashier)
                .AsQueryable();

            // Cashier chỉ tìm được hóa đơn của mình
            if (userRole == "Cashier")
            {
                query = query.Where(i => i.CashierId == currentUserId);
            }

            keyword = keyword.Trim().ToLower();
            query = query.Where(i => 
                i.InvoiceNo.ToLower().Contains(keyword) ||
                (i.Customer != null && i.Customer.FullName.ToLower().Contains(keyword)) ||
                (i.Customer != null && i.Customer.Phone != null && i.Customer.Phone.Contains(keyword))
            );

            var invoices = await query
                .OrderByDescending(i => i.CreatedAt)
                .Take(20)
                .Select(i => new InvoiceListDto
                {
                    Id = i.Id,
                    InvoiceNo = i.InvoiceNo,
                    CustomerId = i.CustomerId,
                    CustomerName = i.Customer != null ? i.Customer.FullName : null,
                    CashierId = i.CashierId,
                    CashierName = i.Cashier.FullName,
                    TotalAmount = i.TotalAmount,
                    PaymentMethod = i.PaymentMethod,
                    Status = i.Status,
                    CreatedAt = i.CreatedAt
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                Count = invoices.Count,
                Data = invoices
            });
        }
    }

    // ==================== REQUEST DTOs ====================

    public class CreateInvoiceRequest
    {
        public int? CustomerId { get; set; }
        public int? ShiftId { get; set; }

        [Required(ErrorMessage = "Danh sách sản phẩm không được để trống")]
        [MinLength(1, ErrorMessage = "Phải có ít nhất một sản phẩm")]
        public List<InvoiceItemRequest> Items { get; set; } = new();

        [Range(0, double.MaxValue, ErrorMessage = "Số tiền giảm giá không hợp lệ")]
        public decimal? DiscountAmount { get; set; }

        [Required(ErrorMessage = "Số tiền thanh toán là bắt buộc")]
        [Range(0, 999999999.99, ErrorMessage = "Số tiền thanh toán không hợp lệ")]
        public decimal PaidAmount { get; set; }

        [StringLength(20)]
        public string? PaymentMethod { get; set; } = "CASH";

        [StringLength(500)]
        public string? Note { get; set; }
    }

    public class InvoiceItemRequest
    {
        [Required(ErrorMessage = "ProductId là bắt buộc")]
        [Range(1, int.MaxValue, ErrorMessage = "ProductId không hợp lệ")]
        public int ProductId { get; set; }

        [Required(ErrorMessage = "Số lượng là bắt buộc")]
        [Range(1, int.MaxValue, ErrorMessage = "Số lượng phải lớn hơn 0")]
        public int Quantity { get; set; }

        [Range(0, 999999999.99, ErrorMessage = "Đơn giá không hợp lệ")]
        public decimal UnitPrice { get; set; } // Nếu = 0, sẽ lấy giá từ database
    }

    public class CancelInvoiceRequest
    {
        [StringLength(500)]
        public string? Reason { get; set; }
    }

    // ==================== RESPONSE DTOs ====================

    public class InvoiceResponseDto
    {
        public int Id { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public int CashierId { get; set; }
        public string? CashierName { get; set; }
        public int ShiftId { get; set; }
        public List<InvoiceItemDto> Items { get; set; } = new();
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal ChangeAmount { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? Note { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class InvoiceItemDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }
    }

    public class InvoiceListDto
    {
        public int Id { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public int CashierId { get; set; }
        public string? CashierName { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal ChangeAmount { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public int ItemCount { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class InvoiceDetailDto
    {
        public int Id { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public int CashierId { get; set; }
        public string? CashierName { get; set; }
        public int ShiftId { get; set; }
        public ShiftInfoDto? ShiftInfo { get; set; }
        public List<InvoiceItemDetailDto> Items { get; set; } = new();
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal ChangeAmount { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? Note { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class InvoiceItemDetailDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? Barcode { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal CostPrice { get; set; }
        public decimal LineTotal { get; set; }
    }

    public class ShiftInfoDto
    {
        public int Id { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
    }
}