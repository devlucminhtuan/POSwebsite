using System.ComponentModel.DataAnnotations;

namespace SuperMarketMini.DTOs.Inventory
{
    // ==================== REQUEST DTOs ====================

    /// <summary>
    /// DTO for adjusting inventory (IN, OUT, ADJUST)
    /// </summary>
    public class AdjustInventoryRequest
    {
        [Required(ErrorMessage = "ProductId là bắt buộc")]
        [Range(1, int.MaxValue, ErrorMessage = "ProductId phải lớn hơn 0")]
        public int ProductId { get; set; }

        [Required(ErrorMessage = "Loại thay đổi là bắt buộc")]
        [RegularExpression("^(IN|OUT|ADJUST)$", ErrorMessage = "ChangeType phải là IN, OUT hoặc ADJUST")]
        public string ChangeType { get; set; } = string.Empty; // IN, OUT, ADJUST

        [Required(ErrorMessage = "Số lượng thay đổi là bắt buộc")]
        [Range(1, int.MaxValue, ErrorMessage = "Số lượng phải lớn hơn 0")]
        public int Quantity { get; set; }

        [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự")]
        public string? Note { get; set; }

        public int? ReferenceId { get; set; } // InvoiceId hoặc PurchaseOrderId nếu có
    }

    /// <summary>
    /// DTO for updating inventory thresholds
    /// </summary>
    public class UpdateInventoryThresholdsRequest
    {
        [Range(0, int.MaxValue, ErrorMessage = "MinQuantity phải không âm")]
        public int? MinQuantity { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "MaxQuantity phải không âm")]
        public int? MaxQuantity { get; set; }
    }

    /// <summary>
    /// DTO for bulk inventory adjustment
    /// </summary>
    public class BulkAdjustInventoryRequest
    {
        [Required(ErrorMessage = "Danh sách sản phẩm là bắt buộc")]
        public List<BulkInventoryItem> Items { get; set; } = new();

        [Required(ErrorMessage = "Loại thay đổi là bắt buộc")]
        [RegularExpression("^(IN|OUT)$", ErrorMessage = "ChangeType phải là IN hoặc OUT")]
        public string ChangeType { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự")]
        public string? Note { get; set; }
    }

    public class BulkInventoryItem
    {
        [Required(ErrorMessage = "ProductId là bắt buộc")]
        public int ProductId { get; set; }

        [Required(ErrorMessage = "Số lượng là bắt buộc")]
        [Range(1, int.MaxValue, ErrorMessage = "Số lượng phải lớn hơn 0")]
        public int Quantity { get; set; }
    }

    /// <summary>
    /// DTO for inventory filter/search
    /// </summary>
    public class InventoryFilterRequest
    {
        public int? ProductId { get; set; }
        public int? CategoryId { get; set; }
        public bool? LowStockOnly { get; set; }
        public bool? OutOfStockOnly { get; set; }
        public string? SortBy { get; set; } // "quantity", "productName", "lastUpdated"
        public bool SortDesc { get; set; } = false;
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    // ==================== RESPONSE DTOs ====================

    /// <summary>
    /// Inventory item response DTO
    /// </summary>
    public class InventoryDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? ProductBarcode { get; set; }
        public string? CategoryName { get; set; }
        public int Quantity { get; set; }
        public int MinQuantity { get; set; }
        public int MaxQuantity { get; set; }
        public DateTime LastUpdated { get; set; }
        public bool IsLowStock => Quantity <= MinQuantity;
        public bool IsOutOfStock => Quantity <= 0;
    }

    /// <summary>
    /// Detailed inventory response with product info
    /// </summary>
    public class InventoryDetailDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? ProductDescription { get; set; }
        public string? ProductBarcode { get; set; }
        public decimal SellPrice { get; set; }
        public decimal CostPrice { get; set; }
        public string Unit { get; set; } = string.Empty;
        public string? CategoryName { get; set; }
        public int Quantity { get; set; }
        public int MinQuantity { get; set; }
        public int MaxQuantity { get; set; }
        public DateTime LastUpdated { get; set; }
        public bool IsLowStock => Quantity <= MinQuantity;
        public bool IsOutOfStock => Quantity <= 0;
        public int? SuggestedOrderQuantity => IsLowStock ? MaxQuantity - Quantity : null;
    }

    /// <summary>
    /// Inventory log response DTO
    /// </summary>
    public class InventoryLogDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? ProductBarcode { get; set; }
        public string ChangeType { get; set; } = string.Empty; // IN, OUT, ADJUST
        public int QuantityBefore { get; set; }
        public int QuantityChange { get; set; }
        public int QuantityAfter { get; set; }
        public int? ReferenceId { get; set; }
        public string? ReferenceType { get; set; }
        public string? Note { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>
    /// Inventory summary/statistics DTO
    /// </summary>
    public class InventorySummaryDto
    {
        public int TotalProducts { get; set; }
        public int TotalQuantity { get; set; }
        public int LowStockCount { get; set; }
        public int OutOfStockCount { get; set; }
        public decimal TotalInventoryValue { get; set; }
        public List<LowStockItemDto> LowStockItems { get; set; } = new();
    }

    public class LowStockItemDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int CurrentQuantity { get; set; }
        public int MinQuantity { get; set; }
        public int SuggestedOrderQuantity { get; set; }
    }

    /// <summary>
    /// Paginated inventory response
    /// </summary>
    public class InventoryListResponse
    {
        public bool Success { get; set; }
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; }
        public List<InventoryDto> Data { get; set; } = new();
    }

    /// <summary>
    /// Adjust inventory response
    /// </summary>
    public class AdjustInventoryResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int PreviousQuantity { get; set; }
        public int NewQuantity { get; set; }
        public int ChangeAmount { get; set; }
        public string ChangeType { get; set; } = string.Empty;
        public DateTime AdjustedAt { get; set; }
    }
}
