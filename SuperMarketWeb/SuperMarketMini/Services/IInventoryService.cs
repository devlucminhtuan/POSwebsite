using SuperMarketMini.DTOs.Inventory;

namespace SuperMarketMini.Services
{
    /// <summary>
    /// Service interface for inventory management operations
    /// </summary>
    public interface IInventoryService
    {
        /// <summary>
        /// Get all inventory items with optional filtering
        /// </summary>
        Task<InventoryListResponse> GetAllInventoryAsync(InventoryFilterRequest? filter = null);

        /// <summary>
        /// Get inventory by ID
        /// </summary>
        Task<InventoryDetailDto?> GetInventoryByIdAsync(int id);

        /// <summary>
        /// Get inventory by Product ID
        /// </summary>
        Task<InventoryDetailDto?> GetInventoryByProductIdAsync(int productId);

        /// <summary>
        /// Adjust inventory quantity (IN, OUT, ADJUST)
        /// </summary>
        Task<AdjustInventoryResponse?> AdjustInventoryAsync(AdjustInventoryRequest request, int userId);

        /// <summary>
        /// Bulk adjust inventory for multiple products
        /// </summary>
        Task<List<AdjustInventoryResponse>> BulkAdjustInventoryAsync(BulkAdjustInventoryRequest request, int userId);

        /// <summary>
        /// Update inventory thresholds (min/max quantity)
        /// </summary>
        Task<bool> UpdateInventoryThresholdsAsync(int id, UpdateInventoryThresholdsRequest request);

        /// <summary>
        /// Get inventory logs with optional filtering
        /// </summary>
        Task<List<InventoryLogDto>> GetInventoryLogsAsync(int? productId = null, string? changeType = null, DateTime? fromDate = null, DateTime? toDate = null, int page = 1, int pageSize = 50);

        /// <summary>
        /// Get low stock items
        /// </summary>
        Task<List<LowStockItemDto>> GetLowStockItemsAsync(int? threshold = null);

        /// <summary>
        /// Get out of stock items
        /// </summary>
        Task<List<InventoryDto>> GetOutOfStockItemsAsync();

        /// <summary>
        /// Get inventory summary/statistics
        /// </summary>
        Task<InventorySummaryDto> GetInventorySummaryAsync();

        /// <summary>
        /// Check if product has sufficient stock
        /// </summary>
        Task<bool> HasSufficientStockAsync(int productId, int requiredQuantity);

        /// <summary>
        /// Reserve stock for order (decrease available quantity)
        /// </summary>
        Task<bool> ReserveStockAsync(int productId, int quantity, int referenceId, string referenceType);

        /// <summary>
        /// Release reserved stock (increase available quantity)
        /// </summary>
        Task<bool> ReleaseStockAsync(int productId, int quantity, int referenceId, string referenceType);
    }
}
