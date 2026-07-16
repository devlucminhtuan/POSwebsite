using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuperMarketMini.Attributes;
using SuperMarketMini.DTOs.Inventory;
using SuperMarketMini.Services;
using System.Security.Claims;

namespace SuperMarketMini.Controllers
{
    /// <summary>
    /// Inventory Controller - Quản lý kho hàng
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class InventoryController : ControllerBase
    {
        private readonly IInventoryService _inventoryService;
        private readonly ILogger<InventoryController> _logger;

        public InventoryController(
            IInventoryService inventoryService,
            ILogger<InventoryController> logger)
        {
            _inventoryService = inventoryService;
            _logger = logger;
        }

        /// <summary>
        /// Lấy danh sách tồn kho (có phân trang và filter)
        /// Yêu cầu permission: "inventory.view"
        /// </summary>
        [HttpGet]
        [PermissionAuthorize("inventory.view")]
        public async Task<IActionResult> GetAllInventory([FromQuery] InventoryFilterRequest? filter)
        {
            var result = await _inventoryService.GetAllInventoryAsync(filter);
            return Ok(result);
        }

        /// <summary>
        /// Lấy chi tiết tồn kho theo ID
        /// Yêu cầu permission: "inventory.view"
        /// </summary>
        [HttpGet("{id}")]
        [PermissionAuthorize("inventory.view")]
        public async Task<IActionResult> GetInventoryById(int id)
        {
            var inventory = await _inventoryService.GetInventoryByIdAsync(id);

            if (inventory == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = $"Không tìm thấy tồn kho với Id: {id}"
                });
            }

            return Ok(new
            {
                Success = true,
                Data = inventory
            });
        }

        /// <summary>
        /// Lấy tồn kho theo Product ID
        /// Yêu cầu permission: "inventory.view"
        /// </summary>
        [HttpGet("product/{productId}")]
        [PermissionAuthorize("inventory.view")]
        public async Task<IActionResult> GetInventoryByProductId(int productId)
        {
            var inventory = await _inventoryService.GetInventoryByProductIdAsync(productId);

            if (inventory == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = $"Không tìm thấy tồn kho cho sản phẩm Id: {productId}"
                });
            }

            return Ok(new
            {
                Success = true,
                Data = inventory
            });
        }

        /// <summary>
        /// Điều chỉnh tồn kho (Nhập kho, Xuất kho, Điều chỉnh)
        /// Yêu cầu permission: "inventory.adjust"
        /// 
        /// ChangeType:
        /// - IN: Nhập thêm hàng vào kho (tăng số lượng)
        /// - OUT: Xuất hàng khỏi kho (giảm số lượng)
        /// - ADJUST: Điều chỉnh số lượng về giá trị cụ thể
        /// </summary>
        [HttpPost("adjust")]
        [PermissionAuthorize("inventory.adjust")]
        public async Task<IActionResult> AdjustInventory([FromBody] AdjustInventoryRequest request)
        {
            // Validate model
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

            // Get current user ID from claims
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
            {
                return Unauthorized(new
                {
                    Success = false,
                    Message = "Không thể xác định ngườI dùng"
                });
            }

            try
            {
                var result = await _inventoryService.AdjustInventoryAsync(request, userId);

                if (result == null)
                {
                    return BadRequest(new
                    {
                        Success = false,
                        Message = "Không thể điều chỉnh tồn kho. Vui lòng kiểm tra: " +
                                  "1) Sản phẩm có tồn tại, " +
                                  "2) Số lượng xuất không vượt quá tồn kho hiện có (đối với OUT), " +
                                  "3) Sản phẩm chưa bị xóa"
                    });
                }

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LỗI khi điều chỉnh tồn kho cho ProductId: {ProductId}", request.ProductId);
                return StatusCode(500, new
                {
                    Success = false,
                    Message = "Đã xảy ra lỗI khi điều chỉnh tồn kho",
                    Error = ex.Message
                });
            }
        }

        /// <summary>
        /// Điều chỉnh tồn kho hàng loạt cho nhiều sản phẩm
        /// Yêu cầu permission: "inventory.adjust"
        /// </summary>
        [HttpPost("adjust-bulk")]
        [PermissionAuthorize("inventory.adjust")]
        public async Task<IActionResult> BulkAdjustInventory([FromBody] BulkAdjustInventoryRequest request)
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

            // Get current user ID
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
            {
                return Unauthorized(new
                {
                    Success = false,
                    Message = "Không thể xác định ngườI dùng"
                });
            }

            try
            {
                var results = await _inventoryService.BulkAdjustInventoryAsync(request, userId);

                return Ok(new
                {
                    Success = true,
                    Message = $"Đã xử lý {results.Count}/{request.Items.Count} sản phẩm",
                    Data = results
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LỗI khi điều chỉnh tồn kho hàng loạt");
                return StatusCode(500, new
                {
                    Success = false,
                    Message = "Đã xảy ra lỗI khi điều chỉnh tồn kho hàng loạt",
                    Error = ex.Message
                });
            }
        }

        /// <summary>
        /// Cập nhật ngưỡng tồn kho (Min/Max quantity)
        /// Yêu cầu permission: "inventory.adjust"
        /// </summary>
        [HttpPut("{id}/thresholds")]
        [PermissionAuthorize("inventory.adjust")]
        public async Task<IActionResult> UpdateInventoryThresholds(int id, [FromBody] UpdateInventoryThresholdsRequest request)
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

            var success = await _inventoryService.UpdateInventoryThresholdsAsync(id, request);

            if (!success)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = $"Không tìm thấy tồn kho với Id: {id}"
                });
            }

            return Ok(new
            {
                Success = true,
                Message = "Cập nhật ngưỡng tồn kho thành công"
            });
        }

        /// <summary>
        /// Lấy lịch sử thay đổi tồn kho
        /// Yêu cầu permission: "inventory.view"
        /// </summary>
        [HttpGet("logs")]
        [PermissionAuthorize("inventory.view")]
        public async Task<IActionResult> GetInventoryLogs(
            [FromQuery] int? productId,
            [FromQuery] string? changeType,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            var logs = await _inventoryService.GetInventoryLogsAsync(productId, changeType, fromDate, toDate, page, pageSize);

            return Ok(new
            {
                Success = true,
                Count = logs.Count,
                Page = page,
                PageSize = pageSize,
                Data = logs
            });
        }

        /// <summary>
        /// Lấy danh sách sản phẩm sắp hết hàng (low stock)
        /// Yêu cầu permission: "inventory.view"
        /// </summary>
        [HttpGet("low-stock")]
        [PermissionAuthorize("inventory.view")]
        public async Task<IActionResult> GetLowStockItems([FromQuery] int? threshold)
        {
            var items = await _inventoryService.GetLowStockItemsAsync(threshold);

            return Ok(new
            {
                Success = true,
                Count = items.Count,
                Threshold = threshold,
                Data = items
            });
        }

        /// <summary>
        /// Lấy danh sách sản phẩm hết hàng (out of stock)
        /// Yêu cầu permission: "inventory.view"
        /// </summary>
        [HttpGet("out-of-stock")]
        [PermissionAuthorize("inventory.view")]
        public async Task<IActionResult> GetOutOfStockItems()
        {
            var items = await _inventoryService.GetOutOfStockItemsAsync();

            return Ok(new
            {
                Success = true,
                Count = items.Count,
                Data = items
            });
        }

        /// <summary>
        /// Lấy thống kê tổng quan về tồn kho
        /// Yêu cầu permission: "inventory.view"
        /// </summary>
        [HttpGet("summary")]
        [PermissionAuthorize("inventory.view")]
        public async Task<IActionResult> GetInventorySummary()
        {
            var summary = await _inventoryService.GetInventorySummaryAsync();

            return Ok(new
            {
                Success = true,
                Data = summary
            });
        }

        /// <summary>
        /// Kiểm tra sản phẩm có đủ tồn kho không
        /// Yêu cầu permission: "inventory.view"
        /// </summary>
        [HttpGet("check-stock")]
        [PermissionAuthorize("inventory.view")]
        public async Task<IActionResult> CheckStock([FromQuery] int productId, [FromQuery] int quantity)
        {
            var hasStock = await _inventoryService.HasSufficientStockAsync(productId, quantity);

            return Ok(new
            {
                Success = true,
                ProductId = productId,
                RequestedQuantity = quantity,
                HasSufficientStock = hasStock
            });
        }

        /// <summary>
        /// Nhập kho (Stock In) - Helper endpoint
        /// Yêu cầu permission: "inventory.adjust"
        /// </summary>
        [HttpPost("stock-in")]
        [PermissionAuthorize("inventory.adjust")]
        public async Task<IActionResult> StockIn([FromBody] StockInOutRequest request)
        {
            return await ProcessStockAdjustment(request.ProductId, request.Quantity, "IN", request.Note);
        }

        /// <summary>
        /// Xuất kho (Stock Out) - Helper endpoint
        /// Yêu cầu permission: "inventory.adjust"
        /// </summary>
        [HttpPost("stock-out")]
        [PermissionAuthorize("inventory.adjust")]
        public async Task<IActionResult> StockOut([FromBody] StockInOutRequest request)
        {
            return await ProcessStockAdjustment(request.ProductId, request.Quantity, "OUT", request.Note);
        }

        private async Task<IActionResult> ProcessStockAdjustment(int productId, int quantity, string changeType, string? note)
        {
            // Get current user ID
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
            {
                return Unauthorized(new
                {
                    Success = false,
                    Message = "Không thể xác định ngườI dùng"
                });
            }

            var request = new AdjustInventoryRequest
            {
                ProductId = productId,
                ChangeType = changeType,
                Quantity = quantity,
                Note = note
            };

            try
            {
                var result = await _inventoryService.AdjustInventoryAsync(request, userId);

                if (result == null)
                {
                    string action = changeType == "IN" ? "nhập kho" : "xuất kho";
                    return BadRequest(new
                    {
                        Success = false,
                        Message = $"Không thể {action}. Vui lòng kiểm tra số lượng tồn kho và trạng thái sản phẩm."
                    });
                }

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LỗI khi {Action} cho ProductId: {ProductId}", changeType, productId);
                return StatusCode(500, new
                {
                    Success = false,
                    Message = "Đã xảy ra lỗI",
                    Error = ex.Message
                });
            }
        }
    }

    /// <summary>
    /// Request DTO for stock in/out helper endpoints
    /// </summary>
    public class StockInOutRequest
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
        public string? Note { get; set; }
    }
}
