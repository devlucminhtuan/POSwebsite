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
    /// PurchaseOrders Controller - Quản lý đơn đặt hàng nhà cung cấp
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class PurchaseOrdersController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<PurchaseOrdersController> _logger;

        public PurchaseOrdersController(
            ApplicationDbContext context,
            ILogger<PurchaseOrdersController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Lấy danh sách đơn đặt hàng (có phân trang và filter)
        /// Yêu cầu permission: "purchaseorders.view"
        /// </summary>
        [HttpGet]
        [PermissionAuthorize("purchaseorders.view")]
        public async Task<IActionResult> GetAllPurchaseOrders(
            [FromQuery] string? status,
            [FromQuery] int? supplierId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var query = _context.PurchaseOrders
                .Include(po => po.Supplier)
                .Include(po => po.User)
                .AsNoTracking()
                .AsQueryable();

            // Filter theo status
            if (!string.IsNullOrEmpty(status))
            {
                query = query.Where(po => po.Status == status.ToUpper());
            }

            // Filter theo supplier
            if (supplierId.HasValue)
            {
                query = query.Where(po => po.SupplierId == supplierId.Value);
            }

            // Filter theo ngày
            if (fromDate.HasValue)
            {
                query = query.Where(po => po.CreatedAt >= fromDate.Value);
            }
            if (toDate.HasValue)
            {
                query = query.Where(po => po.CreatedAt <= toDate.Value.AddDays(1));
            }

            var totalCount = await query.CountAsync();

            var purchaseOrders = await query
                .OrderByDescending(po => po.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(po => new PurchaseOrderDto
                {
                    Id = po.Id,
                    SupplierId = po.SupplierId,
                    SupplierName = po.Supplier.Name,
                    CreatedBy = po.CreatedBy,
                    CreatedByName = po.User.FullName,
                    TotalAmount = po.TotalAmount,
                    Status = po.Status,
                    Note = po.Note,
                    OrderedAt = po.OrderedAt,
                    ReceivedAt = po.ReceivedAt,
                    CreatedAt = po.CreatedAt,
                    ItemCount = po.PurchaseOrderItems.Count
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = purchaseOrders
            });
        }

        /// <summary>
        /// Lấy chi tiết đơn đặt hàng theo ID
        /// Yêu cầu permission: "purchaseorders.view"
        /// </summary>
        [HttpGet("{id}")]
        [PermissionAuthorize("purchaseorders.view")]
        public async Task<IActionResult> GetPurchaseOrderById(int id)
        {
            var purchaseOrder = await _context.PurchaseOrders
                .Include(po => po.Supplier)
                .Include(po => po.User)
                .Include(po => po.PurchaseOrderItems)
                .ThenInclude(poi => poi.Product)
                .FirstOrDefaultAsync(po => po.Id == id);

            if (purchaseOrder == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy đơn đặt hàng" });
            }

            return Ok(new
            {
                Success = true,
                Data = new PurchaseOrderDetailDto
                {
                    Id = purchaseOrder.Id,
                    SupplierId = purchaseOrder.SupplierId,
                    SupplierName = purchaseOrder.Supplier.Name,
                    SupplierPhone = purchaseOrder.Supplier.Phone,
                    SupplierEmail = purchaseOrder.Supplier.Email,
                    CreatedBy = purchaseOrder.CreatedBy,
                    CreatedByName = purchaseOrder.User.FullName,
                    TotalAmount = purchaseOrder.TotalAmount,
                    Status = purchaseOrder.Status,
                    Note = purchaseOrder.Note,
                    OrderedAt = purchaseOrder.OrderedAt,
                    ReceivedAt = purchaseOrder.ReceivedAt,
                    CreatedAt = purchaseOrder.CreatedAt,
                    Items = purchaseOrder.PurchaseOrderItems.Select(poi => new PurchaseOrderItemDto
                    {
                        Id = poi.Id,
                        ProductId = poi.ProductId,
                        ProductName = poi.Product.Name,
                        ProductBarcode = poi.Product.Barcode,
                        Quantity = poi.Quantity,
                        UnitCost = poi.UnitCost,
                        LineTotal = poi.LineTotal
                    }).ToList()
                }
            });
        }

        /// <summary>
        /// Tạo đơn đặt hàng mới
        /// Yêu cầu permission: "purchaseorders.create"
        /// </summary>
        [HttpPost]
        [PermissionAuthorize("purchaseorders.create")]
        public async Task<IActionResult> CreatePurchaseOrder([FromBody] CreatePurchaseOrderRequest request)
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

            // Lấy UserId từ JWT token
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int createdBy))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            // Kiểm tra nhà cung cấp tồn tại
            var supplier = await _context.Suppliers.FindAsync(request.SupplierId);
            if (supplier == null)
            {
                return BadRequest(new { Success = false, Message = "Nhà cung cấp không tồn tại" });
            }

            // Validate các sản phẩm
            var orderItems = new List<PurchaseOrderItem>();
            var validationErrors = new List<string>();
            decimal totalAmount = 0;

            foreach (var item in request.Items)
            {
                var product = await _context.Products
                    .FirstOrDefaultAsync(p => p.Id == item.ProductId && p.DeletedAt == null);

                if (product == null)
                {
                    validationErrors.Add($"Sản phẩm ID {item.ProductId} không tồn tại");
                    continue;
                }

                if (item.Quantity <= 0)
                {
                    validationErrors.Add($"Số lượng sản phẩm '{product.Name}' phải lớn hơn 0");
                    continue;
                }

                if (item.UnitCost < 0)
                {
                    validationErrors.Add($"Đơn giá sản phẩm '{product.Name}' không hợp lệ");
                    continue;
                }

                orderItems.Add(new PurchaseOrderItem
                {
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    UnitCost = item.UnitCost
                });

                totalAmount += item.Quantity * item.UnitCost;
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

            if (!orderItems.Any())
            {
                return BadRequest(new { Success = false, Message = "Đơn đặt hàng phải có ít nhất một sản phẩm" });
            }

            // Tạo đơn đặt hàng
            var purchaseOrder = new PurchaseOrder
            {
                SupplierId = request.SupplierId,
                CreatedBy = createdBy,
                TotalAmount = totalAmount,
                Status = "DRAFT",
                Note = request.Note?.Trim(),
                CreatedAt = DateTime.Now,
                PurchaseOrderItems = orderItems
            };

            _context.PurchaseOrders.Add(purchaseOrder);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Đơn đặt hàng được tạo: {PurchaseOrderId}", purchaseOrder.Id);

            return Ok(new
            {
                Success = true,
                Message = "Tạo đơn đặt hàng thành công",
                Data = new PurchaseOrderDto
                {
                    Id = purchaseOrder.Id,
                    SupplierId = purchaseOrder.SupplierId,
                    SupplierName = supplier.Name,
                    CreatedBy = purchaseOrder.CreatedBy,
                    TotalAmount = purchaseOrder.TotalAmount,
                    Status = purchaseOrder.Status,
                    Note = purchaseOrder.Note,
                    CreatedAt = purchaseOrder.CreatedAt,
                    ItemCount = orderItems.Count
                }
            });
        }

        /// <summary>
        /// Cập nhật đơn đặt hàng (chỉ khi status là DRAFT)
        /// Yêu cầu permission: "purchaseorders.create"
        /// </summary>
        [HttpPut("{id}")]
        [PermissionAuthorize("purchaseorders.create")]
        public async Task<IActionResult> UpdatePurchaseOrder(int id, [FromBody] UpdatePurchaseOrderRequest request)
        {
            var purchaseOrder = await _context.PurchaseOrders
                .Include(po => po.PurchaseOrderItems)
                .FirstOrDefaultAsync(po => po.Id == id);

            if (purchaseOrder == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy đơn đặt hàng" });
            }

            // Chỉ cho phép cập nhật khi status là DRAFT
            if (purchaseOrder.Status != "DRAFT")
            {
                return BadRequest(new { Success = false, Message = "Chỉ có thể cập nhật đơn đặt hàng ở trạng thái DRAFT" });
            }

            // Cập nhật ghi chú
            if (request.Note != null)
            {
                purchaseOrder.Note = request.Note.Trim();
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("Đơn đặt hàng được cập nhật: {PurchaseOrderId}", id);

            return Ok(new
            {
                Success = true,
                Message = "Cập nhật đơn đặt hàng thành công",
                Data = new PurchaseOrderDto
                {
                    Id = purchaseOrder.Id,
                    SupplierId = purchaseOrder.SupplierId,
                    TotalAmount = purchaseOrder.TotalAmount,
                    Status = purchaseOrder.Status,
                    Note = purchaseOrder.Note,
                    CreatedAt = purchaseOrder.CreatedAt
                }
            });
        }

        /// <summary>
        /// Gửi đơn đặt hàng cho nhà cung cấp (chuyển status từ DRAFT sang ORDERED)
        /// Yêu cầu permission: "purchaseorders.create"
        /// </summary>
        [HttpPost("{id}/send")]
        [PermissionAuthorize("purchaseorders.create")]
        public async Task<IActionResult> SendPurchaseOrder(int id)
        {
            var purchaseOrder = await _context.PurchaseOrders
                .Include(po => po.PurchaseOrderItems)
                .FirstOrDefaultAsync(po => po.Id == id);

            if (purchaseOrder == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy đơn đặt hàng" });
            }

            if (purchaseOrder.Status != "DRAFT")
            {
                return BadRequest(new { Success = false, Message = "Chỉ có thể gửi đơn đặt hàng ở trạng thái DRAFT" });
            }

            if (!purchaseOrder.PurchaseOrderItems.Any())
            {
                return BadRequest(new { Success = false, Message = "Đơn đặt hàng không có sản phẩm" });
            }

            purchaseOrder.Status = "ORDERED";
            purchaseOrder.OrderedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            _logger.LogInformation("Đơn đặt hàng đã được gửi: {PurchaseOrderId}", id);

            return Ok(new
            {
                Success = true,
                Message = "Đơn đặt hàng đã được gửi cho nhà cung cấp",
                Data = new { PurchaseOrderId = purchaseOrder.Id, Status = purchaseOrder.Status, OrderedAt = purchaseOrder.OrderedAt }
            });
        }

        /// <summary>
        /// Nhận hàng từ đơn đặt hàng (chuyển status từ ORDERED sang RECEIVED và cập nhật kho)
        /// Yêu cầu permission: "purchaseorders.receive"
        /// </summary>
        [HttpPost("{id}/receive")]
        [PermissionAuthorize("purchaseorders.receive")]
        public async Task<IActionResult> ReceivePurchaseOrder(int id, [FromBody] ReceivePurchaseOrderRequest? request)
        {
            // Lấy UserId từ JWT token
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
            {
                return Unauthorized(new { Success = false, Message = "Không xác định được ngườii dùng" });
            }

            var purchaseOrder = await _context.PurchaseOrders
                .Include(po => po.PurchaseOrderItems)
                .ThenInclude(poi => poi.Product)
                .FirstOrDefaultAsync(po => po.Id == id);

            if (purchaseOrder == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy đơn đặt hàng" });
            }

            if (purchaseOrder.Status != "ORDERED")
            {
                return BadRequest(new { Success = false, Message = "Chỉ có thể nhận hàng từ đơn đặt hàng ở trạng thái ORDERED" });
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                // Cập nhật kho cho từng sản phẩm
                foreach (var item in purchaseOrder.PurchaseOrderItems)
                {
                    var product = await _context.Products.FindAsync(item.ProductId);
                    var inventory = await _context.Inventories.FirstOrDefaultAsync(i => i.ProductId == item.ProductId);

                    if (product != null && inventory != null)
                    {
                        var quantityBefore = product.StockQuantity;
                        product.StockQuantity += item.Quantity;
                        product.CostPrice = item.UnitCost; // Cập nhật giá vốn mới
                        product.UpdatedAt = DateTime.Now;

                        inventory.Quantity = product.StockQuantity;
                        inventory.LastUpdated = DateTime.Now;

                        // Ghi log inventory
                        _context.InventoryLogs.Add(new InventoryLog
                        {
                            ProductId = item.ProductId,
                            UserId = userId,
                            ChangeType = "IN",
                            QuantityBefore = quantityBefore,
                            QuantityChange = item.Quantity,
                            QuantityAfter = product.StockQuantity,
                            ReferenceId = purchaseOrder.Id,
                            Note = $"Nhập hàng từ PO #{purchaseOrder.Id}",
                            CreatedAt = DateTime.Now
                        });
                    }
                }

                purchaseOrder.Status = "RECEIVED";
                purchaseOrder.ReceivedAt = DateTime.Now;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                _logger.LogInformation("Đơn đặt hàng đã được nhận: {PurchaseOrderId}", id);

                return Ok(new
                {
                    Success = true,
                    Message = "Nhận hàng thành công và đã cập nhật kho",
                    Data = new { PurchaseOrderId = purchaseOrder.Id, Status = purchaseOrder.Status, ReceivedAt = purchaseOrder.ReceivedAt }
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Lỗi khi nhận hàng từ PO {PurchaseOrderId}", id);
                return StatusCode(500, new { Success = false, Message = "Có lỗi xảy ra khi nhận hàng" });
            }
        }

        /// <summary>
        /// Hủy đơn đặt hàng
        /// Yêu cầu permission: "purchaseorders.create"
        /// </summary>
        [HttpPost("{id}/cancel")]
        [PermissionAuthorize("purchaseorders.create")]
        public async Task<IActionResult> CancelPurchaseOrder(int id, [FromBody] CancelPurchaseOrderRequest? request)
        {
            var purchaseOrder = await _context.PurchaseOrders.FindAsync(id);

            if (purchaseOrder == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy đơn đặt hàng" });
            }

            if (purchaseOrder.Status == "RECEIVED")
            {
                return BadRequest(new { Success = false, Message = "Không thể hủy đơn đặt hàng đã nhận hàng" });
            }

            if (purchaseOrder.Status == "CANCELLED")
            {
                return BadRequest(new { Success = false, Message = "Đơn đặt hàng này đã được hủy trước đó" });
            }

            purchaseOrder.Status = "CANCELLED";

            await _context.SaveChangesAsync();

            _logger.LogInformation("Đơn đặt hàng đã bị hủy: {PurchaseOrderId} - Lý do: {Reason}",
                id, request?.Reason ?? "Không có lý do");

            return Ok(new
            {
                Success = true,
                Message = "Hủy đơn đặt hàng thành công",
                Data = new { PurchaseOrderId = purchaseOrder.Id, Status = purchaseOrder.Status, Reason = request?.Reason }
            });
        }

        /// <summary>
        /// Xóa đơn đặt hàng (chỉ khi status là DRAFT hoặc CANCELLED)
        /// Yêu cầu permission: "purchaseorders.create"
        /// </summary>
        [HttpDelete("{id}")]
        [PermissionAuthorize("purchaseorders.create")]
        public async Task<IActionResult> DeletePurchaseOrder(int id)
        {
            var purchaseOrder = await _context.PurchaseOrders
                .Include(po => po.PurchaseOrderItems)
                .FirstOrDefaultAsync(po => po.Id == id);

            if (purchaseOrder == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy đơn đặt hàng" });
            }

            if (purchaseOrder.Status != "DRAFT" && purchaseOrder.Status != "CANCELLED")
            {
                return BadRequest(new { Success = false, Message = "Chỉ có thể xóa đơn đặt hàng ở trạng thái DRAFT hoặc CANCELLED" });
            }

            _context.PurchaseOrderItems.RemoveRange(purchaseOrder.PurchaseOrderItems);
            _context.PurchaseOrders.Remove(purchaseOrder);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Đơn đặt hàng đã bị xóa: {PurchaseOrderId}", id);

            return Ok(new { Success = true, Message = "Xóa đơn đặt hàng thành công" });
        }

        /// <summary>
        /// Thêm sản phẩm vào đơn đặt hàng (chỉ khi status là DRAFT)
        /// Yêu cầu permission: "purchaseorders.create"
        /// </summary>
        [HttpPost("{id}/items")]
        [PermissionAuthorize("purchaseorders.create")]
        public async Task<IActionResult> AddItemToPurchaseOrder(int id, [FromBody] AddPurchaseOrderItemRequest request)
        {
            var purchaseOrder = await _context.PurchaseOrders
                .Include(po => po.PurchaseOrderItems)
                .FirstOrDefaultAsync(po => po.Id == id);

            if (purchaseOrder == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy đơn đặt hàng" });
            }

            if (purchaseOrder.Status != "DRAFT")
            {
                return BadRequest(new { Success = false, Message = "Chỉ có thể thêm sản phẩm khi đơn đặt hàng ở trạng thái DRAFT" });
            }

            // Kiểm tra sản phẩm tồn tại
            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == request.ProductId && p.DeletedAt == null);

            if (product == null)
            {
                return BadRequest(new { Success = false, Message = "Sản phẩm không tồn tại" });
            }

            if (request.Quantity <= 0)
            {
                return BadRequest(new { Success = false, Message = "Số lượng phải lớn hơn 0" });
            }

            if (request.UnitCost < 0)
            {
                return BadRequest(new { Success = false, Message = "Đơn giá không hợp lệ" });
            }

            // Kiểm tra sản phẩm đã có trong đơn chưa
            var existingItem = purchaseOrder.PurchaseOrderItems.FirstOrDefault(poi => poi.ProductId == request.ProductId);
            if (existingItem != null)
            {
                // Cập nhật số lượng và giá
                existingItem.Quantity = request.Quantity;
                existingItem.UnitCost = request.UnitCost;
            }
            else
            {
                // Thêm mới
                var newItem = new PurchaseOrderItem
                {
                    OrderId = id,
                    ProductId = request.ProductId,
                    Quantity = request.Quantity,
                    UnitCost = request.UnitCost
                };
                _context.PurchaseOrderItems.Add(newItem);
            }

            // Tính lại tổng tiền
            purchaseOrder.TotalAmount = purchaseOrder.PurchaseOrderItems.Sum(poi => poi.Quantity * poi.UnitCost);

            await _context.SaveChangesAsync();

            _logger.LogInformation("Sản phẩm được thêm vào PO {PurchaseOrderId}: ProductId {ProductId}", id, request.ProductId);

            return Ok(new
            {
                Success = true,
                Message = "Thêm sản phẩm thành công",
                Data = new { PurchaseOrderId = purchaseOrder.Id, TotalAmount = purchaseOrder.TotalAmount }
            });
        }

        /// <summary>
        /// Xóa sản phẩm khỏi đơn đặt hàng (chỉ khi status là DRAFT)
        /// Yêu cầu permission: "purchaseorders.create"
        /// </summary>
        [HttpDelete("{id}/items/{itemId}")]
        [PermissionAuthorize("purchaseorders.create")]
        public async Task<IActionResult> RemoveItemFromPurchaseOrder(int id, int itemId)
        {
            var purchaseOrder = await _context.PurchaseOrders
                .Include(po => po.PurchaseOrderItems)
                .FirstOrDefaultAsync(po => po.Id == id);

            if (purchaseOrder == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy đơn đặt hàng" });
            }

            if (purchaseOrder.Status != "DRAFT")
            {
                return BadRequest(new { Success = false, Message = "Chỉ có thể xóa sản phẩm khi đơn đặt hàng ở trạng thái DRAFT" });
            }

            var item = purchaseOrder.PurchaseOrderItems.FirstOrDefault(poi => poi.Id == itemId);
            if (item == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy sản phẩm trong đơn đặt hàng" });
            }

            _context.PurchaseOrderItems.Remove(item);

            // Tính lại tổng tiền
            purchaseOrder.TotalAmount = purchaseOrder.PurchaseOrderItems.Sum(poi => poi.Quantity * poi.UnitCost) - (item.Quantity * item.UnitCost);

            await _context.SaveChangesAsync();

            _logger.LogInformation("Sản phẩm {ItemId} được xóa khỏi PO {PurchaseOrderId}", itemId, id);

            return Ok(new { Success = true, Message = "Xóa sản phẩm thành công" });
        }
    }

    // ==================== REQUEST DTOs ====================

    public class CreatePurchaseOrderRequest
    {
        [Required(ErrorMessage = "Nhà cung cấp là bắt buộc")]
        [Range(1, int.MaxValue, ErrorMessage = "SupplierId không hợp lệ")]
        public int SupplierId { get; set; }

        [Required(ErrorMessage = "Danh sách sản phẩm không được để trống")]
        [MinLength(1, ErrorMessage = "Phải có ít nhất một sản phẩm")]
        public List<PurchaseOrderItemRequest> Items { get; set; } = new();

        [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự")]
        public string? Note { get; set; }
    }

    public class PurchaseOrderItemRequest
    {
        [Required(ErrorMessage = "ProductId là bắt buộc")]
        [Range(1, int.MaxValue, ErrorMessage = "ProductId không hợp lệ")]
        public int ProductId { get; set; }

        [Required(ErrorMessage = "Số lượng là bắt buộc")]
        [Range(1, int.MaxValue, ErrorMessage = "Số lượng phải lớn hơn 0")]
        public int Quantity { get; set; }

        [Required(ErrorMessage = "Đơn giá là bắt buộc")]
        [Range(0, 999999999.99, ErrorMessage = "Đơn giá không hợp lệ")]
        public decimal UnitCost { get; set; }
    }

    public class UpdatePurchaseOrderRequest
    {
        [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự")]
        public string? Note { get; set; }
    }

    public class AddPurchaseOrderItemRequest
    {
        [Required(ErrorMessage = "ProductId là bắt buộc")]
        [Range(1, int.MaxValue, ErrorMessage = "ProductId không hợp lệ")]
        public int ProductId { get; set; }

        [Required(ErrorMessage = "Số lượng là bắt buộc")]
        [Range(1, int.MaxValue, ErrorMessage = "Số lượng phải lớn hơn 0")]
        public int Quantity { get; set; }

        [Required(ErrorMessage = "Đơn giá là bắt buộc")]
        [Range(0, 999999999.99, ErrorMessage = "Đơn giá không hợp lệ")]
        public decimal UnitCost { get; set; }
    }

    public class ReceivePurchaseOrderRequest
    {
        public string? Note { get; set; }
    }

    public class CancelPurchaseOrderRequest
    {
        public string? Reason { get; set; }
    }

    // ==================== RESPONSE DTOs ====================

    public class PurchaseOrderDto
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public int CreatedBy { get; set; }
        public string? CreatedByName { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Note { get; set; }
        public DateTime? OrderedAt { get; set; }
        public DateTime? ReceivedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public int ItemCount { get; set; }
    }

    public class PurchaseOrderDetailDto
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string? SupplierPhone { get; set; }
        public string? SupplierEmail { get; set; }
        public int CreatedBy { get; set; }
        public string? CreatedByName { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Note { get; set; }
        public DateTime? OrderedAt { get; set; }
        public DateTime? ReceivedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<PurchaseOrderItemDto> Items { get; set; } = new();
    }

    public class PurchaseOrderItemDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? ProductBarcode { get; set; }
        public int Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public decimal LineTotal { get; set; }
    }
}
