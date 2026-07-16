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
    /// Products Controller - Demonstrates Permission-based Authorization
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize] // Yêu cầu đăng nhập cho tất cả endpoints
    public class ProductsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ProductsController> _logger;
        private readonly IBarcodeValidator _barcodeValidator;

        public ProductsController(
            ApplicationDbContext context,
            ILogger<ProductsController> logger,
            IBarcodeValidator barcodeValidator)
        {
            _context = context;
            _logger = logger;
            _barcodeValidator = barcodeValidator;
        }

        /// <summary>
        /// Get all products - Cashier, Manager, Admin, Warehouse đều có thể xem
        /// Yêu cầu permission: "products.view"
        /// </summary>
        [HttpGet]
        [PermissionAuthorize("products.view")]
        public async Task<IActionResult> GetAllProducts()
        {
            var products = await _context.Products
                .Where(p => p.DeletedAt == null) // Filter out soft-deleted products
                .Include(p => p.Category)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Description,
                    SellPrice = p.SellPrice,
                    p.CostPrice,
                    p.StockQuantity,
                    p.Unit,
                    p.Barcode,
                    p.IsActive,
                    Category = p.Category != null ? new { p.Category.Id, p.Category.Name } : null
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                Count = products.Count,
                Data = products
            });
        }

        /// <summary>
        /// Get product by id - Yêu cầu permission: "products.view"
        /// </summary>
        [HttpGet("{id}")]
        [PermissionAuthorize("products.view")]
        public async Task<IActionResult> GetProductById(int id)
        {
            var product = await _context.Products
                .Where(p => p.DeletedAt == null) // Filter out soft-deleted products
                .Include(p => p.Category)
                .Where(p => p.Id == id)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Description,
                    SellPrice = p.SellPrice,
                    p.CostPrice,
                    p.StockQuantity,
                    p.Unit,
                    p.Barcode,
                    p.IsActive,
                    p.CreatedAt,
                    p.UpdatedAt,
                    Category = p.Category != null ? new { p.Category.Id, p.Category.Name } : null
                })
                .FirstOrDefaultAsync();

            if (product == null)
                return NotFound(new { Success = false, Message = "Product not found" });

            return Ok(new
            {
                Success = true,
                Data = product
            });
        }

        /// <summary>
        /// Create new product - Manager, Admin, Warehouse có quyền
        /// Yêu cầu permission: "products.create"
        /// StockQuantity được tự động tạo = 0 và đồng bộ với Inventory
        /// </summary>
        [HttpPost]
        [PermissionAuthorize("products.create")]
        public async Task<IActionResult> CreateProduct([FromBody] CreateProductRequest request)
        {
            // 1. Validate Model State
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

            // 2. Validate Category exists if provided
            if (request.CategoryId.HasValue && request.CategoryId.Value > 0)
            {
                var categoryExists = await _context.Categories.AnyAsync(c => c.Id == request.CategoryId.Value);
                if (!categoryExists)
                {
                    return BadRequest(new
                    {
                        Success = false,
                        Message = "Validation failed",
                        Errors = new { CategoryId = new[] { $"Category with Id {request.CategoryId.Value} does not exist" } }
                    });
                }
            }

            // 3. Validate Barcode unique using BarcodeValidator
            // This properly handles:
            // - Trim whitespace
            // - Exclude soft-deleted records (DeletedAt != null)
            // - Exact match comparison (not Contains)
            var barcodeValidation = await _barcodeValidator.ValidateForCreateAsync(request.Barcode);
            if (!barcodeValidation.IsValid)
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Validation failed",
                    Errors = new { Barcode = new[] { barcodeValidation.ErrorMessage } }
                });
            }

            // 4. Validate Price logic
            if (request.SellPrice < request.CostPrice)
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Validation failed",
                    Errors = new { SellPrice = new[] { "Sell price cannot be less than cost price" } }
                });
            }

            // 5. Create Product and Inventory in Transaction
            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var product = new Product
                {
                    Name = request.Name.Trim(),
                    Description = request.Description?.Trim(),
                    SellPrice = request.SellPrice,
                    CostPrice = request.CostPrice,
                    StockQuantity = 0, // Mặc định = 0, sẽ được cập nhật qua Inventory
                    Unit = request.Unit?.Trim() ?? "pcs",
                    Barcode = barcodeValidation.NormalizedBarcode, // Use validated & normalized barcode
                    CategoryId = request.CategoryId,
                    SupplierId = request.SupplierId,
                    IsActive = true,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now,
                    SKU = $"SKU-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString().Substring(0, 8).ToUpper()}" // Generate unique SKU
                };

                _context.Products.Add(product);
                await _context.SaveChangesAsync();

                // Tạo Inventory record với Quantity = 0
                var inventory = new Inventory
                {
                    ProductId = product.Id,
                    Quantity = 0,
                    MinQuantity = request.MinQuantity ?? 5,
                    MaxQuantity = request.MaxQuantity ?? 200,
                    LastUpdated = DateTime.Now
                };
                _context.Inventories.Add(inventory);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                _logger.LogInformation("Product created successfully: {ProductId} - {ProductName}", product.Id, product.Name);

                return Ok(new
                {
                    Success = true,
                    Message = "Product created successfully",
                    Data = new ProductResponseDto
                    {
                        Id = product.Id,
                        Name = product.Name,
                        Description = product.Description,
                        SellPrice = product.SellPrice,
                        CostPrice = product.CostPrice,
                        Unit = product.Unit,
                        Barcode = product.Barcode,
                        IsActive = product.IsActive,
                        CategoryId = product.CategoryId,
                        StockQuantity = product.StockQuantity,
                        Inventory = new InventoryDto
                        {
                            Quantity = inventory.Quantity,
                            MinQuantity = inventory.MinQuantity,
                            MaxQuantity = inventory.MaxQuantity
                        },
                        CreatedAt = product.CreatedAt
                    }
                });
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Database error while creating product");

                // Check for specific SQL errors
                if (ex.InnerException?.Message.Contains("duplicate") == true ||
                    ex.InnerException?.Message.Contains("2601") == true ||
                    ex.InnerException?.Message.Contains("2627") == true)
                {
                    return BadRequest(new
                    {
                        Success = false,
                        Message = "Validation failed",
                        Errors = new { Barcode = new[] { "Barcode already exists (database constraint)" } }
                    });
                }

                return BadRequest(new
                {
                    Success = false,
                    Message = "Database error occurred",
                    Error = "Unable to save product. Please check your data and try again."
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Unexpected error while creating product");

                return BadRequest(new
                {
                    Success = false,
                    Message = "An error occurred while creating product",
                    Error = ex.Message
                });
            }
        }

        /// <summary>
        /// Update product - Manager, Admin, Warehouse có quyền
        /// Yêu cầu permission: "products.edit"
        /// </summary>
        [HttpPut("{id}")]
        [PermissionAuthorize("products.edit")]
        public async Task<IActionResult> UpdateProduct(int id, [FromBody] UpdateProductRequest request)
        {
            // Validate Model State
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

            var product = await _context.Products.FindAsync(id);
            if (product == null)
                return NotFound(new { Success = false, Message = "Product not found" });

            // Validate Category exists if changed
            if (request.CategoryId.HasValue && request.CategoryId.Value > 0 &&
                request.CategoryId != product.CategoryId)
            {
                var categoryExists = await _context.Categories.AnyAsync(c => c.Id == request.CategoryId.Value);
                if (!categoryExists)
                {
                    return BadRequest(new
                    {
                        Success = false,
                        Message = "Validation failed",
                        Errors = new { CategoryId = new[] { $"Category with Id {request.CategoryId.Value} does not exist" } }
                    });
                }
            }

            // 3. Validate Barcode using BarcodeValidator for Update
            // This properly handles:
            // - Trim whitespace
            // - Exclude soft-deleted records (DeletedAt != null)
            // - Exclude current product from duplicate check (so it doesn't conflict with itself)
            // - Exact match comparison (not Contains)
            var barcodeValidation = await _barcodeValidator.ValidateForUpdateAsync(
                request.Barcode,
                product.Id,
                product.Barcode);

            if (!barcodeValidation.IsValid)
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Validation failed",
                    Errors = new { Barcode = new[] { barcodeValidation.ErrorMessage } }
                });
            }

            // Validate price logic if both prices are being updated
            var newSellPrice = request.SellPrice ?? product.SellPrice;
            var newCostPrice = request.CostPrice ?? product.CostPrice;
            if (newSellPrice < newCostPrice)
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Validation failed",
                    Errors = new { SellPrice = new[] { "Sell price cannot be less than cost price" } }
                });
            }

            // Update product fields
            product.Name = request.Name?.Trim() ?? product.Name;
            product.Description = request.Description?.Trim() ?? product.Description;
            product.SellPrice = newSellPrice;
            product.CostPrice = newCostPrice;
            // StockQuantity không được cập nhật trực tiếp - chỉ thay đổi qua Inventory/Invoice/PurchaseOrder
            product.Unit = request.Unit?.Trim() ?? product.Unit;
            // Use validated & normalized barcode from validator
            // If request.Barcode is null/empty, keep current barcode
            product.Barcode = barcodeValidation.NormalizedBarcode ?? product.Barcode;
            product.CategoryId = request.CategoryId ?? product.CategoryId;
            product.SupplierId = request.SupplierId ?? product.SupplierId;
            product.IsActive = request.IsActive ?? product.IsActive;
            product.UpdatedAt = DateTime.Now;

            try
            {
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    Success = true,
                    Message = "Product updated successfully",
                    Data = new ProductResponseDto
                    {
                        Id = product.Id,
                        Name = product.Name,
                        Description = product.Description,
                        SellPrice = product.SellPrice,
                        CostPrice = product.CostPrice,
                        Unit = product.Unit,
                        Barcode = product.Barcode,
                        IsActive = product.IsActive,
                        CategoryId = product.CategoryId
                    }
                });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Database error while updating product {ProductId}", id);

                if (ex.InnerException?.Message.Contains("duplicate") == true ||
                    ex.InnerException?.Message.Contains("2601") == true ||
                    ex.InnerException?.Message.Contains("2627") == true)
                {
                    return BadRequest(new
                    {
                        Success = false,
                        Message = "Validation failed",
                        Errors = new { Barcode = new[] { "Barcode already exists (database constraint)" } }
                    });
                }

                return BadRequest(new
                {
                    Success = false,
                    Message = "Database error occurred",
                    Error = "Unable to update product. Please check your data and try again."
                });
            }
        }

        /// <summary>
        /// Delete product - Chỉ Admin và Manager có quyền
        /// Yêu cầu permission: "products.delete"
        /// </summary>
        [HttpDelete("{id}")]
        [PermissionAuthorize("products.delete")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
                return NotFound(new { Success = false, Message = "Product not found" });

            // Soft delete: Set DeletedAt and clear Barcode to release unique constraint
            product.DeletedAt = DateTime.Now;
            product.Barcode = null; // Release barcode for reuse
            product.IsActive = false;
            product.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            _logger.LogInformation("Product soft-deleted successfully: {ProductId} - {ProductName}", product.Id, product.Name);

            return Ok(new
            {
                Success = true,
                Message = "Product deleted successfully"
            });
        }

        /// <summary>
        /// Search products by name - Mọi user đăng nhập đều có thể xem
        /// Yêu cầu permission: "products.view"
        /// </summary>
        [HttpGet("search")]
        [PermissionAuthorize("products.view")]
        public async Task<IActionResult> SearchProducts([FromQuery] string keyword)
        {
            var query = _context.Products
                .Where(p => p.DeletedAt == null) // Filter out soft-deleted products
                .AsQueryable();

            if (!string.IsNullOrEmpty(keyword))
            {
                query = query.Where(p => p.Name.Contains(keyword) || 
                                         (p.Barcode != null && p.Barcode.Contains(keyword)));
            }

            var products = await query
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    SellPrice = p.SellPrice,
                    p.StockQuantity,
                    p.Barcode
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                Count = products.Count,
                Data = products
            });
        }

        /// <summary>
        /// Get low stock products - Manager, Admin, Warehouse
        /// Yêu cầu permission: "products.view" hoặc "inventory.view"
        /// </summary>
        [HttpGet("low-stock")]
        [PermissionAuthorize("products.view", "inventory.view")]
        public async Task<IActionResult> GetLowStockProducts([FromQuery] int threshold = 10)
        {
            var products = await _context.Products
                .Where(p => p.DeletedAt == null) // Filter out soft-deleted products
                .Where(p => p.StockQuantity <= threshold)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.StockQuantity,
                    p.Unit,
                    SellPrice = p.SellPrice
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                Threshold = threshold,
                Count = products.Count,
                Data = products
            });
        }
    }

    // ==================== REQUEST DTOs ====================

    /// <summary>
    /// DTO for creating a new product
    /// </summary>
    public class CreateProductRequest
    {
        [Required(ErrorMessage = "Product name is required")]
        [StringLength(300, MinimumLength = 1, ErrorMessage = "Name must be between 1 and 300 characters")]
        public string Name { get; set; } = string.Empty;

        [StringLength(2000, ErrorMessage = "Description cannot exceed 2000 characters")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Sell price is required")]
        [Range(0, 999999999.99, ErrorMessage = "Sell price must be between 0 and 999,999,999.99")]
        [Display(Name = "Sell Price")]
        public decimal SellPrice { get; set; }

        [Required(ErrorMessage = "Cost price is required")]
        [Range(0, 999999999.99, ErrorMessage = "Cost price must be between 0 and 999,999,999.99")]
        [Display(Name = "Cost Price")]
        public decimal CostPrice { get; set; }

        [StringLength(50, ErrorMessage = "Unit cannot exceed 50 characters")]
        public string Unit { get; set; } = "pcs";

        [StringLength(100, ErrorMessage = "Barcode cannot exceed 100 characters")]
        [RegularExpression(@"^[\w\-\s]*$", ErrorMessage = "Barcode can only contain letters, numbers, hyphens and spaces")]
        public string? Barcode { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "CategoryId must be greater than 0")]
        public int? CategoryId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "SupplierId must be greater than 0")]
        public int? SupplierId { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "Min quantity must be non-negative")]
        [Display(Name = "Minimum Quantity")]
        public int? MinQuantity { get; set; } = 5;

        [Range(0, int.MaxValue, ErrorMessage = "Max quantity must be non-negative")]
        [Display(Name = "Maximum Quantity")]
        public int? MaxQuantity { get; set; } = 200;
    }

    /// <summary>
    /// DTO for updating an existing product
    /// </summary>
    public class UpdateProductRequest
    {
        [StringLength(300, MinimumLength = 1, ErrorMessage = "Name must be between 1 and 300 characters")]
        public string? Name { get; set; }

        [StringLength(2000, ErrorMessage = "Description cannot exceed 2000 characters")]
        public string? Description { get; set; }

        [Range(0, 999999999.99, ErrorMessage = "Sell price must be between 0 and 999,999,999.99")]
        [Display(Name = "Sell Price")]
        public decimal? SellPrice { get; set; }

        [Range(0, 999999999.99, ErrorMessage = "Cost price must be between 0 and 999,999,999.99")]
        [Display(Name = "Cost Price")]
        public decimal? CostPrice { get; set; }

        [StringLength(50, ErrorMessage = "Unit cannot exceed 50 characters")]
        public string? Unit { get; set; }

        [StringLength(100, ErrorMessage = "Barcode cannot exceed 100 characters")]
        [RegularExpression(@"^[\w\-\s]*$", ErrorMessage = "Barcode can only contain letters, numbers, hyphens and spaces")]
        public string? Barcode { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "CategoryId must be greater than 0")]
        public int? CategoryId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "SupplierId must be greater than 0")]
        public int? SupplierId { get; set; }

        public bool? IsActive { get; set; }
    }

    // ==================== RESPONSE DTOs ====================

    /// <summary>
    /// Product response DTO
    /// </summary>
    public class ProductResponseDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal SellPrice { get; set; }
        public decimal CostPrice { get; set; }
        public string Unit { get; set; } = string.Empty;
        public string? Barcode { get; set; }
        public bool IsActive { get; set; }
        public int? CategoryId { get; set; }
        public int StockQuantity { get; set; }
        public InventoryDto? Inventory { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>
    /// Inventory DTO for product response
    /// </summary>
    public class InventoryDto
    {
        public int Quantity { get; set; }
        public int MinQuantity { get; set; }
        public int MaxQuantity { get; set; }
    }
}
