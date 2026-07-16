using Microsoft.EntityFrameworkCore;
using SuperMarketMini.Data;
using SuperMarketMini.DTOs.Inventory;
using SuperMarketMini.Models;

namespace SuperMarketMini.Services
{
    /// <summary>
    /// Implementation of inventory management service
    /// </summary>
    public class InventoryService : IInventoryService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<InventoryService> _logger;

        public InventoryService(
            ApplicationDbContext context,
            ILogger<InventoryService> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<InventoryListResponse> GetAllInventoryAsync(InventoryFilterRequest? filter = null)
        {
            filter ??= new InventoryFilterRequest();

            var query = _context.Inventories
                .Include(i => i.Product)
                .ThenInclude(p => p.Category)
                .Where(i => i.Product.DeletedAt == null)
                .AsQueryable();

            // Apply filters
            if (filter.ProductId.HasValue)
            {
                query = query.Where(i => i.ProductId == filter.ProductId.Value);
            }

            if (filter.CategoryId.HasValue)
            {
                query = query.Where(i => i.Product.CategoryId == filter.CategoryId.Value);
            }

            if (filter.LowStockOnly == true)
            {
                query = query.Where(i => i.Quantity <= i.MinQuantity);
            }

            if (filter.OutOfStockOnly == true)
            {
                query = query.Where(i => i.Quantity <= 0);
            }

            // Apply sorting
            query = filter.SortBy?.ToLower() switch
            {
                "quantity" => filter.SortDesc ? query.OrderByDescending(i => i.Quantity) : query.OrderBy(i => i.Quantity),
                "productname" => filter.SortDesc ? query.OrderByDescending(i => i.Product.Name) : query.OrderBy(i => i.Product.Name),
                "lastupdated" => filter.SortDesc ? query.OrderByDescending(i => i.LastUpdated) : query.OrderBy(i => i.LastUpdated),
                _ => query.OrderBy(i => i.Product.Name)
            };

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)filter.PageSize);

            var items = await query
                .Skip((filter.Page - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(i => new InventoryDto
                {
                    Id = i.Id,
                    ProductId = i.ProductId,
                    ProductName = i.Product.Name,
                    ProductBarcode = i.Product.Barcode,
                    CategoryName = i.Product.Category != null ? i.Product.Category.Name : null,
                    Quantity = i.Quantity,
                    MinQuantity = i.MinQuantity,
                    MaxQuantity = i.MaxQuantity,
                    LastUpdated = i.LastUpdated
                })
                .ToListAsync();

            return new InventoryListResponse
            {
                Success = true,
                TotalCount = totalCount,
                Page = filter.Page,
                PageSize = filter.PageSize,
                TotalPages = totalPages,
                Data = items
            };
        }

        /// <inheritdoc />
        public async Task<InventoryDetailDto?> GetInventoryByIdAsync(int id)
        {
            var inventory = await _context.Inventories
                .Include(i => i.Product)
                .ThenInclude(p => p.Category)
                .Where(i => i.Id == id && i.Product.DeletedAt == null)
                .Select(i => new InventoryDetailDto
                {
                    Id = i.Id,
                    ProductId = i.ProductId,
                    ProductName = i.Product.Name,
                    ProductDescription = i.Product.Description,
                    ProductBarcode = i.Product.Barcode,
                    SellPrice = i.Product.SellPrice,
                    CostPrice = i.Product.CostPrice,
                    Unit = i.Product.Unit,
                    CategoryName = i.Product.Category != null ? i.Product.Category.Name : null,
                    Quantity = i.Quantity,
                    MinQuantity = i.MinQuantity,
                    MaxQuantity = i.MaxQuantity,
                    LastUpdated = i.LastUpdated
                })
                .FirstOrDefaultAsync();

            return inventory;
        }

        /// <inheritdoc />
        public async Task<InventoryDetailDto?> GetInventoryByProductIdAsync(int productId)
        {
            var inventory = await _context.Inventories
                .Include(i => i.Product)
                .ThenInclude(p => p.Category)
                .Where(i => i.ProductId == productId && i.Product.DeletedAt == null)
                .Select(i => new InventoryDetailDto
                {
                    Id = i.Id,
                    ProductId = i.ProductId,
                    ProductName = i.Product.Name,
                    ProductDescription = i.Product.Description,
                    ProductBarcode = i.Product.Barcode,
                    SellPrice = i.Product.SellPrice,
                    CostPrice = i.Product.CostPrice,
                    Unit = i.Product.Unit,
                    CategoryName = i.Product.Category != null ? i.Product.Category.Name : null,
                    Quantity = i.Quantity,
                    MinQuantity = i.MinQuantity,
                    MaxQuantity = i.MaxQuantity,
                    LastUpdated = i.LastUpdated
                })
                .FirstOrDefaultAsync();

            return inventory;
        }

        /// <inheritdoc />
        public async Task<AdjustInventoryResponse?> AdjustInventoryAsync(AdjustInventoryRequest request, int userId)
        {
            // Start transaction
            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                // Get inventory with lock
                var inventory = await _context.Inventories
                    .Include(i => i.Product)
                    .FirstOrDefaultAsync(i => i.ProductId == request.ProductId);

                if (inventory == null)
                {
                    _logger.LogWarning("Inventory not found for ProductId: {ProductId}", request.ProductId);
                    return null;
                }

                // Check if product is deleted
                if (inventory.Product.DeletedAt != null)
                {
                    _logger.LogWarning("Cannot adjust inventory for deleted product: {ProductId}", request.ProductId);
                    return null;
                }

                int previousQuantity = inventory.Quantity;
                int newQuantity;

                // Calculate new quantity based on change type
                switch (request.ChangeType.ToUpper())
                {
                    case "IN":
                        newQuantity = previousQuantity + request.Quantity;
                        break;
                    case "OUT":
                        newQuantity = previousQuantity - request.Quantity;
                        if (newQuantity < 0)
                        {
                            _logger.LogWarning("Insufficient stock for ProductId: {ProductId}. Available: {Available}, Requested: {Requested}",
                                request.ProductId, previousQuantity, request.Quantity);
                            return null;
                        }
                        break;
                    case "ADJUST":
                        newQuantity = request.Quantity; // Set to exact quantity
                        break;
                    default:
                        _logger.LogWarning("Invalid ChangeType: {ChangeType}", request.ChangeType);
                        return null;
                }

                // Update inventory
                inventory.Quantity = newQuantity;
                inventory.LastUpdated = DateTime.Now;

                // Update product stock quantity
                inventory.Product.StockQuantity = newQuantity;
                inventory.Product.UpdatedAt = DateTime.Now;

                // Create inventory log
                var log = new InventoryLog
                {
                    ProductId = request.ProductId,
                    UserId = userId,
                    ChangeType = request.ChangeType.ToUpper(),
                    QuantityBefore = previousQuantity,
                    QuantityChange = request.Quantity,
                    QuantityAfter = newQuantity,
                    ReferenceId = request.ReferenceId,
                    Note = request.Note,
                    CreatedAt = DateTime.Now
                };

                _context.InventoryLogs.Add(log);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                _logger.LogInformation("Inventory adjusted for ProductId: {ProductId}. {Previous} -> {New} ({Type} {Change})",
                    request.ProductId, previousQuantity, newQuantity, request.ChangeType, request.Quantity);

                return new AdjustInventoryResponse
                {
                    Success = true,
                    Message = "Inventory adjusted successfully",
                    ProductId = request.ProductId,
                    ProductName = inventory.Product.Name,
                    PreviousQuantity = previousQuantity,
                    NewQuantity = newQuantity,
                    ChangeAmount = request.Quantity,
                    ChangeType = request.ChangeType.ToUpper(),
                    AdjustedAt = DateTime.Now
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Error adjusting inventory for ProductId: {ProductId}", request.ProductId);
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<List<AdjustInventoryResponse>> BulkAdjustInventoryAsync(BulkAdjustInventoryRequest request, int userId)
        {
            var results = new List<AdjustInventoryResponse>();

            foreach (var item in request.Items)
            {
                var adjustRequest = new AdjustInventoryRequest
                {
                    ProductId = item.ProductId,
                    ChangeType = request.ChangeType,
                    Quantity = item.Quantity,
                    Note = request.Note
                };

                var result = await AdjustInventoryAsync(adjustRequest, userId);
                if (result != null)
                {
                    results.Add(result);
                }
            }

            return results;
        }

        /// <inheritdoc />
        public async Task<bool> UpdateInventoryThresholdsAsync(int id, UpdateInventoryThresholdsRequest request)
        {
            var inventory = await _context.Inventories.FindAsync(id);
            if (inventory == null)
            {
                return false;
            }

            if (request.MinQuantity.HasValue)
            {
                inventory.MinQuantity = request.MinQuantity.Value;
            }

            if (request.MaxQuantity.HasValue)
            {
                inventory.MaxQuantity = request.MaxQuantity.Value;
            }

            inventory.LastUpdated = DateTime.Now;
            await _context.SaveChangesAsync();

            _logger.LogInformation("Inventory thresholds updated for Id: {Id}. Min: {Min}, Max: {Max}",
                id, inventory.MinQuantity, inventory.MaxQuantity);

            return true;
        }

        /// <inheritdoc />
        public async Task<List<InventoryLogDto>> GetInventoryLogsAsync(
            int? productId = null,
            string? changeType = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int page = 1,
            int pageSize = 50)
        {
            var query = _context.InventoryLogs
                .Include(l => l.Product)
                .Include(l => l.User)
                .AsQueryable();

            if (productId.HasValue)
            {
                query = query.Where(l => l.ProductId == productId.Value);
            }

            if (!string.IsNullOrEmpty(changeType))
            {
                query = query.Where(l => l.ChangeType == changeType.ToUpper());
            }

            if (fromDate.HasValue)
            {
                query = query.Where(l => l.CreatedAt >= fromDate.Value);
            }

            if (toDate.HasValue)
            {
                query = query.Where(l => l.CreatedAt <= toDate.Value);
            }

            var logs = await query
                .OrderByDescending(l => l.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            // Map to DTO after query to avoid client evaluation issues
            return logs.Select(l => new InventoryLogDto
            {
                Id = l.Id,
                ProductId = l.ProductId,
                ProductName = l.Product?.Name ?? "Unknown",
                ProductBarcode = l.Product?.Barcode,
                ChangeType = l.ChangeType,
                QuantityBefore = l.QuantityBefore,
                QuantityChange = l.QuantityChange,
                QuantityAfter = l.QuantityAfter,
                ReferenceId = l.ReferenceId,
                ReferenceType = GetReferenceType(l.ChangeType, l.ReferenceId),
                Note = l.Note,
                CreatedBy = l.User?.FullName,
                CreatedAt = l.CreatedAt
            }).ToList();
        }

        /// <inheritdoc />
        public async Task<List<LowStockItemDto>> GetLowStockItemsAsync(int? threshold = null)
        {
            var query = _context.Inventories
                .Include(i => i.Product)
                .Where(i => i.Product.DeletedAt == null)
                .AsQueryable();

            if (threshold.HasValue)
            {
                query = query.Where(i => i.Quantity <= threshold.Value);
            }
            else
            {
                query = query.Where(i => i.Quantity <= i.MinQuantity);
            }

            return await query
                .OrderBy(i => i.Quantity)
                .Select(i => new LowStockItemDto
                {
                    ProductId = i.ProductId,
                    ProductName = i.Product.Name,
                    CurrentQuantity = i.Quantity,
                    MinQuantity = i.MinQuantity,
                    SuggestedOrderQuantity = i.MaxQuantity - i.Quantity > 0 ? i.MaxQuantity - i.Quantity : i.MinQuantity
                })
                .ToListAsync();
        }

        /// <inheritdoc />
        public async Task<List<InventoryDto>> GetOutOfStockItemsAsync()
        {
            return await _context.Inventories
                .Include(i => i.Product)
                .ThenInclude(p => p.Category)
                .Where(i => i.Quantity <= 0 && i.Product.DeletedAt == null)
                .OrderBy(i => i.Product.Name)
                .Select(i => new InventoryDto
                {
                    Id = i.Id,
                    ProductId = i.ProductId,
                    ProductName = i.Product.Name,
                    ProductBarcode = i.Product.Barcode,
                    CategoryName = i.Product.Category != null ? i.Product.Category.Name : null,
                    Quantity = i.Quantity,
                    MinQuantity = i.MinQuantity,
                    MaxQuantity = i.MaxQuantity,
                    LastUpdated = i.LastUpdated
                })
                .ToListAsync();
        }

        /// <inheritdoc />
        public async Task<InventorySummaryDto> GetInventorySummaryAsync()
        {
            var inventories = await _context.Inventories
                .Include(i => i.Product)
                .Where(i => i.Product.DeletedAt == null)
                .ToListAsync();

            var totalProducts = inventories.Count;
            var totalQuantity = inventories.Sum(i => i.Quantity);
            var lowStockCount = inventories.Count(i => i.Quantity <= i.MinQuantity);
            var outOfStockCount = inventories.Count(i => i.Quantity <= 0);
            var totalInventoryValue = inventories.Sum(i => i.Quantity * i.Product.CostPrice);

            var lowStockItems = inventories
                .Where(i => i.Quantity <= i.MinQuantity)
                .OrderBy(i => i.Quantity)
                .Take(10)
                .Select(i => new LowStockItemDto
                {
                    ProductId = i.ProductId,
                    ProductName = i.Product.Name,
                    CurrentQuantity = i.Quantity,
                    MinQuantity = i.MinQuantity,
                    SuggestedOrderQuantity = i.MaxQuantity - i.Quantity > 0 ? i.MaxQuantity - i.Quantity : i.MinQuantity
                })
                .ToList();

            return new InventorySummaryDto
            {
                TotalProducts = totalProducts,
                TotalQuantity = totalQuantity,
                LowStockCount = lowStockCount,
                OutOfStockCount = outOfStockCount,
                TotalInventoryValue = totalInventoryValue,
                LowStockItems = lowStockItems
            };
        }

        /// <inheritdoc />
        public async Task<bool> HasSufficientStockAsync(int productId, int requiredQuantity)
        {
            var inventory = await _context.Inventories
                .FirstOrDefaultAsync(i => i.ProductId == productId);

            return inventory != null && inventory.Quantity >= requiredQuantity;
        }

        /// <inheritdoc />
        public async Task<bool> ReserveStockAsync(int productId, int quantity, int referenceId, string referenceType)
        {
            // This is a placeholder for future implementation
            // In a real scenario, you might want to track reserved stock separately
            _logger.LogInformation("Stock reserved for ProductId: {ProductId}, Quantity: {Quantity}, Reference: {ReferenceType} {ReferenceId}",
                productId, quantity, referenceType, referenceId);
            return await Task.FromResult(true);
        }

        /// <inheritdoc />
        public async Task<bool> ReleaseStockAsync(int productId, int quantity, int referenceId, string referenceType)
        {
            // This is a placeholder for future implementation
            _logger.LogInformation("Stock released for ProductId: {ProductId}, Quantity: {Quantity}, Reference: {ReferenceType} {ReferenceId}",
                productId, quantity, referenceType, referenceId);
            return await Task.FromResult(true);
        }

        private string? GetReferenceType(string changeType, int? referenceId)
        {
            if (!referenceId.HasValue) return null;

            return changeType.ToUpper() switch
            {
                "OUT" => "Invoice",
                "IN" => "PurchaseOrder",
                _ => null
            };
        }
    }
}
