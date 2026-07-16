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
    /// Categories Controller - Quản lý danh mục sản phẩm
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class CategoriesController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<CategoriesController> _logger;

        public CategoriesController(
            ApplicationDbContext context,
            ILogger<CategoriesController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Lấy tất cả danh mục (tree structure)
        /// </summary>
        [HttpGet]
        [AllowAnonymous] // Cho phép xem không cần đăng nhập
        public async Task<IActionResult> GetAllCategories()
        {
            var categories = await _context.Categories
                .Where(c => c.IsActive)
                .OrderBy(c => c.SortOrder)
                .ThenBy(c => c.Name)
                .Select(c => new CategoryDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    IsActive = c.IsActive,
                    ParentId = c.ParentId,
                    SortOrder = c.SortOrder,
                    SeoAlias = c.SeoAlias,
                    SeoTitle = c.SeoTitle,
                    SeoDescription = c.SeoDescription,
                    ProductCount = c.Products.Count(p => p.DeletedAt == null && p.IsActive)
                })
                .ToListAsync();

            // Build tree structure
            var categoryTree = BuildCategoryTree(categories);

            return Ok(new
            {
                Success = true,
                Count = categories.Count,
                Data = categoryTree
            });
        }

        /// <summary>
        /// Lấy danh mục theo ID
        /// </summary>
        [HttpGet("{id}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetCategoryById(int id)
        {
            var category = await _context.Categories
                .Include(c => c.Parent)
                .Include(c => c.Children)
                .Include(c => c.Products)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (category == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy danh mục" });
            }

            return Ok(new
            {
                Success = true,
                Data = new CategoryDetailDto
                {
                    Id = category.Id,
                    Name = category.Name,
                    IsActive = category.IsActive,
                    ParentId = category.ParentId,
                    ParentName = category.Parent?.Name,
                    SortOrder = category.SortOrder,
                    SeoAlias = category.SeoAlias,
                    SeoTitle = category.SeoTitle,
                    SeoKeyword = category.SeoKeyword,
                    SeoDescription = category.SeoDescription,
                    ProductCount = category.Products.Count(p => p.DeletedAt == null && p.IsActive),
                    Children = category.Children
                        .Where(c => c.IsActive)
                        .OrderBy(c => c.SortOrder)
                        .Select(c => new CategoryDto
                        {
                            Id = c.Id,
                            Name = c.Name,
                            IsActive = c.IsActive,
                            ParentId = c.ParentId,
                            SortOrder = c.SortOrder,
                            ProductCount = c.Products.Count(p => p.DeletedAt == null && p.IsActive)
                        })
                        .ToList()
                }
            });
        }

        /// <summary>
        /// Tạo danh mục mới
        /// Yêu cầu permission: "categories.create"
        /// </summary>
        [HttpPost]
        [PermissionAuthorize("categories.create")]
        public async Task<IActionResult> CreateCategory([FromBody] CreateCategoryRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Validation failed",
                    Errors = ModelState
                        .Where(x => x.Value?.Errors.Count > 0)
                        .ToDictionary(
                            kvp => kvp.Key,
                            kvp => kvp.Value?.Errors.Select(e => e.ErrorMessage).ToArray()
                        )
                });
            }

            // Validate parent category
            if (request.ParentId.HasValue)
            {
                var parentExists = await _context.Categories.AnyAsync(c => c.Id == request.ParentId.Value);
                if (!parentExists)
                {
                    return BadRequest(new
                    {
                        Success = false,
                        Message = "Danh mục cha không tồn tại"
                    });
                }

                // Không cho phép tạo vòng lặp (parent là con của chính nó)
                if (request.ParentId.Value == request.Id)
                {
                    return BadRequest(new
                    {
                        Success = false,
                        Message = "Danh mục không thể là cha của chính nó"
                    });
                }
            }

            // Generate SEO alias nếu không cung cấp
            var seoAlias = request.SeoAlias ?? GenerateSeoAlias(request.Name);

            // Kiểm tra SEO alias đã tồn tại chưa
            var aliasExists = await _context.Categories.AnyAsync(c => c.SeoAlias == seoAlias);
            if (aliasExists)
            {
                seoAlias = $"{seoAlias}-{Guid.NewGuid().ToString().Substring(0, 8)}";
            }

            var category = new Category
            {
                Name = request.Name.Trim(),
                ParentId = request.ParentId,
                SortOrder = request.SortOrder ?? 0,
                SeoAlias = seoAlias,
                SeoTitle = request.SeoTitle,
                SeoKeyword = request.SeoKeyword,
                SeoDescription = request.SeoDescription,
                IsActive = request.IsActive ?? true
            };

            _context.Categories.Add(category);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Danh mục được tạo: {CategoryId} - {CategoryName}", category.Id, category.Name);

            return Ok(new
            {
                Success = true,
                Message = "Tạo danh mục thành công",
                Data = new CategoryDto
                {
                    Id = category.Id,
                    Name = category.Name,
                    ParentId = category.ParentId,
                    SortOrder = category.SortOrder,
                    SeoAlias = category.SeoAlias,
                    IsActive = category.IsActive
                }
            });
        }

        /// <summary>
        /// Cập nhật danh mục
        /// Yêu cầu permission: "categories.update"
        /// </summary>
        [HttpPut("{id}")]
        [PermissionAuthorize("categories.update")]
        public async Task<IActionResult> UpdateCategory(int id, [FromBody] UpdateCategoryRequest request)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy danh mục" });
            }

            // Validate parent category
            if (request.ParentId.HasValue && request.ParentId.Value != category.ParentId)
            {
                var parentExists = await _context.Categories.AnyAsync(c => c.Id == request.ParentId.Value);
                if (!parentExists)
                {
                    return BadRequest(new
                    {
                        Success = false,
                        Message = "Danh mục cha không tồn tại"
                    });
                }

                // Không cho phép tạo vòng lặp
                if (request.ParentId.Value == id)
                {
                    return BadRequest(new
                    {
                        Success = false,
                        Message = "Danh mục không thể là cha của chính nó"
                    });
                }

                // Kiểm tra không cho phép chuyển danh mục cha thành con của chính nó
                var isChild = await IsChildCategory(id, request.ParentId.Value);
                if (isChild)
                {
                    return BadRequest(new
                    {
                        Success = false,
                        Message = "Không thể chuyển danh mục cha thành con của chính nó"
                    });
                }
            }

            // Update fields
            if (!string.IsNullOrEmpty(request.Name))
            {
                category.Name = request.Name.Trim();
            }

            if (request.ParentId.HasValue)
            {
                category.ParentId = request.ParentId.Value > 0 ? request.ParentId : null;
            }

            if (request.SortOrder.HasValue)
            {
                category.SortOrder = request.SortOrder.Value;
            }

            if (!string.IsNullOrEmpty(request.SeoAlias))
            {
                category.SeoAlias = request.SeoAlias;
            }

            if (request.SeoTitle != null)
            {
                category.SeoTitle = request.SeoTitle;
            }

            if (request.SeoKeyword != null)
            {
                category.SeoKeyword = request.SeoKeyword;
            }

            if (request.SeoDescription != null)
            {
                category.SeoDescription = request.SeoDescription;
            }

            if (request.IsActive.HasValue)
            {
                category.IsActive = request.IsActive.Value;
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("Danh mục được cập nhật: {CategoryId}", id);

            return Ok(new
            {
                Success = true,
                Message = "Cập nhật danh mục thành công",
                Data = new CategoryDto
                {
                    Id = category.Id,
                    Name = category.Name,
                    ParentId = category.ParentId,
                    SortOrder = category.SortOrder,
                    SeoAlias = category.SeoAlias,
                    IsActive = category.IsActive
                }
            });
        }

        /// <summary>
        /// Xóa danh mục
        /// Yêu cầu permission: "categories.delete"
        /// </summary>
        [HttpDelete("{id}")]
        [PermissionAuthorize("categories.delete")]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var category = await _context.Categories
                .Include(c => c.Children)
                .Include(c => c.Products)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (category == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy danh mục" });
            }

            // Kiểm tra có danh mục con không
            if (category.Children.Any(c => c.IsActive))
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Không thể xóa danh mục có chứa danh mục con"
                });
            }

            // Kiểm tra có sản phẩm thuộc danh mục không
            var activeProducts = category.Products.Count(p => p.DeletedAt == null && p.IsActive);
            if (activeProducts > 0)
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = $"Không thể xóa danh mục có {activeProducts} sản phẩm đang hoạt động"
                });
            }

            // Soft delete: chỉ vô hiệu hóa
            category.IsActive = false;
            await _context.SaveChangesAsync();

            _logger.LogInformation("Danh mục bị vô hiệu hóa: {CategoryId}", id);

            return Ok(new
            {
                Success = true,
                Message = "Xóa danh mục thành công"
            });
        }

        /// <summary>
        /// Lấy sản phẩm theo danh mục
        /// </summary>
        [HttpGet("{id}/products")]
        [AllowAnonymous]
        public async Task<IActionResult> GetProductsByCategory(
            int id,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy danh mục" });
            }

            // Lấy tất cả ID danh mục con (nếu có)
            var categoryIds = new List<int> { id };
            await GetChildCategoryIds(id, categoryIds);

            var query = _context.Products
                .Where(p => p.CategoryId.HasValue && categoryIds.Contains(p.CategoryId.Value))
                .Where(p => p.DeletedAt == null && p.IsActive)
                .OrderBy(p => p.Name);

            var totalCount = await query.CountAsync();
            var products = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Description,
                    p.SellPrice,
                    p.CostPrice,
                    p.StockQuantity,
                    p.Unit,
                    p.Barcode,
                    p.ImageUrl,
                    CategoryName = p.Category != null ? p.Category.Name : null
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                CategoryName = category.Name,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = products
            });
        }

        /// <summary>
        /// Lấy danh mục cha (root categories)
        /// </summary>
        [HttpGet("roots")]
        [AllowAnonymous]
        public async Task<IActionResult> GetRootCategories()
        {
            var categories = await _context.Categories
                .Where(c => c.ParentId == null && c.IsActive)
                .OrderBy(c => c.SortOrder)
                .ThenBy(c => c.Name)
                .Select(c => new CategoryDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    IsActive = c.IsActive,
                    ParentId = c.ParentId,
                    SortOrder = c.SortOrder,
                    SeoAlias = c.SeoAlias,
                    ProductCount = c.Products.Count(p => p.DeletedAt == null && p.IsActive)
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                Count = categories.Count,
                Data = categories
            });
        }

        #region Helper Methods

        private List<CategoryTreeDto> BuildCategoryTree(List<CategoryDto> categories)
        {
            var lookup = categories.ToLookup(c => c.ParentId);
            var rootCategories = lookup[null].ToList();

            foreach (var category in rootCategories)
            {
                AddChildren(category, lookup);
            }

            return rootCategories.Select(c => new CategoryTreeDto
            {
                Id = c.Id,
                Name = c.Name,
                IsActive = c.IsActive,
                SortOrder = c.SortOrder,
                SeoAlias = c.SeoAlias,
                SeoDescription = c.SeoDescription,
                ProductCount = c.ProductCount,
                Children = c.Children
            }).ToList();
        }

        private void AddChildren(CategoryDto parent, ILookup<int?, CategoryDto> lookup)
        {
            var children = lookup[parent.Id].ToList();
            foreach (var child in children)
            {
                AddChildren(child, lookup);
            }
            parent.Children = children.Select(c => new CategoryTreeDto
            {
                Id = c.Id,
                Name = c.Name,
                IsActive = c.IsActive,
                SortOrder = c.SortOrder,
                SeoAlias = c.SeoAlias,
                SeoDescription = c.SeoDescription,
                ProductCount = c.ProductCount,
                Children = c.Children
            }).ToList();
        }

        private async Task GetChildCategoryIds(int parentId, List<int> result)
        {
            var children = await _context.Categories
                .Where(c => c.ParentId == parentId && c.IsActive)
                .Select(c => c.Id)
                .ToListAsync();

            foreach (var childId in children)
            {
                result.Add(childId);
                await GetChildCategoryIds(childId, result);
            }
        }

        private async Task<bool> IsChildCategory(int parentId, int childId)
        {
            var child = await _context.Categories.FindAsync(childId);
            if (child == null) return false;

            if (child.ParentId == parentId) return true;
            if (child.ParentId == null) return false;

            return await IsChildCategory(parentId, child.ParentId.Value);
        }

        private string GenerateSeoAlias(string name)
        {
            // Remove accents
            var normalized = name.Normalize(System.Text.NormalizationForm.FormD);
            var chars = normalized.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray();
            var result = new string(chars).Normalize(System.Text.NormalizationForm.FormC);

            // Replace spaces with hyphens and remove special characters
            result = result.ToLowerInvariant()
                .Replace(" ", "-")
                .Replace("--", "-");

            // Remove invalid characters
            var validChars = result.Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray();
            return new string(validChars).Trim('-');
        }

        #endregion
    }

    // ==================== REQUEST DTOs ====================

    public class CreateCategoryRequest
    {
        [Required(ErrorMessage = "Tên danh mục là bắt buộc")]
        [StringLength(200, ErrorMessage = "Tên danh mục không được vượt quá 200 ký tự")]
        public string Name { get; set; } = string.Empty;

        public int? ParentId { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "Thứ tự sắp xếp không hợp lệ")]
        public int? SortOrder { get; set; }

        [StringLength(255, ErrorMessage = "SEO Alias không được vượt quá 255 ký tự")]
        public string? SeoAlias { get; set; }

        public string? SeoTitle { get; set; }

        [StringLength(255, ErrorMessage = "SEO Keyword không được vượt quá 255 ký tự")]
        public string? SeoKeyword { get; set; }

        [StringLength(255, ErrorMessage = "SEO Description không được vượt quá 255 ký tự")]
        public string? SeoDescription { get; set; }

        public bool? IsActive { get; set; } = true;

        public int Id { get; set; } // For validation only
    }

    public class UpdateCategoryRequest
    {
        [StringLength(200, ErrorMessage = "Tên danh mục không được vượt quá 200 ký tự")]
        public string? Name { get; set; }

        public int? ParentId { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "Thứ tự sắp xếp không hợp lệ")]
        public int? SortOrder { get; set; }

        [StringLength(255, ErrorMessage = "SEO Alias không được vượt quá 255 ký tự")]
        public string? SeoAlias { get; set; }

        public string? SeoTitle { get; set; }

        [StringLength(255, ErrorMessage = "SEO Keyword không được vượt quá 255 ký tự")]
        public string? SeoKeyword { get; set; }

        [StringLength(255, ErrorMessage = "SEO Description không được vượt quá 255 ký tự")]
        public string? SeoDescription { get; set; }

        public bool? IsActive { get; set; }
    }

    // ==================== RESPONSE DTOs ====================

    public class CategoryDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int? ParentId { get; set; }
        public int SortOrder { get; set; }
        public string? SeoAlias { get; set; }
        public string? SeoTitle { get; set; }
        public string? SeoDescription { get; set; }
        public int ProductCount { get; set; }
        public List<CategoryTreeDto>? Children { get; set; }
    }

    public class CategoryTreeDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int SortOrder { get; set; }
        public string? SeoAlias { get; set; }
        public string? SeoDescription { get; set; }
        public int ProductCount { get; set; }
        public List<CategoryTreeDto>? Children { get; set; }
    }

    public class CategoryDetailDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int? ParentId { get; set; }
        public string? ParentName { get; set; }
        public int SortOrder { get; set; }
        public string? SeoAlias { get; set; }
        public string? SeoTitle { get; set; }
        public string? SeoKeyword { get; set; }
        public string? SeoDescription { get; set; }
        public int ProductCount { get; set; }
        public List<CategoryDto> Children { get; set; } = new();
    }
}   