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
    /// Suppliers Controller - Quản lý nhà cung cấp
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class SuppliersController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<SuppliersController> _logger;

        public SuppliersController(
            ApplicationDbContext context,
            ILogger<SuppliersController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Lấy danh sách tất cả nhà cung cấp (có phân trang và tìm kiếm)
        /// Yêu cầu permission: "suppliers.view"
        /// </summary>
        [HttpGet]
        [PermissionAuthorize("suppliers.view")]
        public async Task<IActionResult> GetAllSuppliers(
            [FromQuery] string? keyword,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var query = _context.Suppliers
                .AsNoTracking()
                .AsQueryable();

            // Tìm kiếm theo tên, SĐT, hoặc email
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                keyword = keyword.Trim().ToLower();
                query = query.Where(s =>
                    s.Name.ToLower().Contains(keyword) ||
                    (s.Phone != null && s.Phone.Contains(keyword)) ||
                    (s.Email != null && s.Email.ToLower().Contains(keyword)) ||
                    (s.Address != null && s.Address.ToLower().Contains(keyword)));
            }

            var totalCount = await query.CountAsync();

            var suppliers = await query
                .OrderByDescending(s => s.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(s => new SupplierDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    Phone = s.Phone,
                    Email = s.Email,
                    Address = s.Address,
                    IsActive = s.IsActive
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = suppliers
            });
        }

        /// <summary>
        /// Lấy chi tiết nhà cung cấp theo ID
        /// Yêu cầu permission: "suppliers.view"
        /// </summary>
        [HttpGet("{id}")]
        [PermissionAuthorize("suppliers.view")]
        public async Task<IActionResult> GetSupplierById(int id)
        {
            var supplier = await _context.Suppliers
                .AsNoTracking()
                .Where(s => s.Id == id)
                .Select(s => new SupplierDetailDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    Phone = s.Phone,
                    Email = s.Email,
                    Address = s.Address,
                    IsActive = s.IsActive
                })
                .FirstOrDefaultAsync();

            if (supplier == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy nhà cung cấp" });
            }

            return Ok(new { Success = true, Data = supplier });
        }

        /// <summary>
        /// Tạo nhà cung cấp mới
        /// Yêu cầu permission: "suppliers.create"
        /// </summary>
        [HttpPost]
        [PermissionAuthorize("suppliers.create")]
        public async Task<IActionResult> CreateSupplier([FromBody] CreateSupplierRequest request)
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

            // Kiểm tra tên NCC đã tồn tại
            var nameExists = await _context.Suppliers.AnyAsync(s => s.Name.ToLower() == request.Name.ToLower());
            if (nameExists)
            {
                return BadRequest(new { Success = false, Message = "Tên nhà cung cấp đã tồn tại" });
            }

            // Kiểm tra SĐT đã tồn tại
            if (!string.IsNullOrEmpty(request.Phone))
            {
                var phoneExists = await _context.Suppliers.AnyAsync(s => s.Phone == request.Phone);
                if (phoneExists)
                {
                    return BadRequest(new { Success = false, Message = "Số điện thoại đã được sử dụng" });
                }
            }

            // Kiểm tra email đã tồn tại
            if (!string.IsNullOrEmpty(request.Email))
            {
                var emailExists = await _context.Suppliers.AnyAsync(s => s.Email == request.Email);
                if (emailExists)
                {
                    return BadRequest(new { Success = false, Message = "Email đã được sử dụng" });
                }
            }

            var supplier = new Supplier
            {
                Name = request.Name.Trim(),
                Phone = request.Phone?.Trim(),
                Email = request.Email?.Trim().ToLower(),
                Address = request.Address?.Trim(),
                IsActive = true
            };

            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Nhà cung cấp được tạo: {SupplierId} - {SupplierName}", supplier.Id, supplier.Name);

            return Ok(new
            {
                Success = true,
                Message = "Tạo nhà cung cấp thành công",
                Data = new SupplierDto
                {
                    Id = supplier.Id,
                    Name = supplier.Name,
                    Phone = supplier.Phone,
                    Email = supplier.Email,
                    Address = supplier.Address,
                    IsActive = supplier.IsActive
                }
            });
        }

        /// <summary>
        /// Cập nhật thông tin nhà cung cấp
        /// Yêu cầu permission: "suppliers.update"
        /// </summary>
        [HttpPut("{id}")]
        [PermissionAuthorize("suppliers.update")]
        public async Task<IActionResult> UpdateSupplier(int id, [FromBody] UpdateSupplierRequest request)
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

            var supplier = await _context.Suppliers.FindAsync(id);
            if (supplier == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy nhà cung cấp" });
            }

            // Kiểm tra tên nếu thay đổi
            if (!string.IsNullOrEmpty(request.Name) && request.Name.ToLower() != supplier.Name.ToLower())
            {
                var nameExists = await _context.Suppliers.AnyAsync(s => s.Name.ToLower() == request.Name.ToLower() && s.Id != id);
                if (nameExists)
                {
                    return BadRequest(new { Success = false, Message = "Tên nhà cung cấp đã tồn tại" });
                }
            }

            // Kiểm tra SĐT nếu thay đổi
            if (!string.IsNullOrEmpty(request.Phone) && request.Phone != supplier.Phone)
            {
                var phoneExists = await _context.Suppliers.AnyAsync(s => s.Phone == request.Phone && s.Id != id);
                if (phoneExists)
                {
                    return BadRequest(new { Success = false, Message = "Số điện thoại đã được sử dụng" });
                }
            }

            // Kiểm tra email nếu thay đổi
            if (!string.IsNullOrEmpty(request.Email) && request.Email != supplier.Email)
            {
                var emailExists = await _context.Suppliers.AnyAsync(s => s.Email == request.Email && s.Id != id);
                if (emailExists)
                {
                    return BadRequest(new { Success = false, Message = "Email đã được sử dụng" });
                }
            }

            // Cập nhật thông tin
            if (!string.IsNullOrEmpty(request.Name))
                supplier.Name = request.Name.Trim();
            
            if (request.Phone != null)
                supplier.Phone = request.Phone.Trim();
            
            if (request.Email != null)
                supplier.Email = request.Email.Trim().ToLower();
            
            if (request.Address != null)
                supplier.Address = request.Address.Trim();
            
            if (request.IsActive.HasValue)
                supplier.IsActive = request.IsActive.Value;

            await _context.SaveChangesAsync();

            _logger.LogInformation("Nhà cung cấp được cập nhật: {SupplierId}", id);

            return Ok(new
            {
                Success = true,
                Message = "Cập nhật nhà cung cấp thành công",
                Data = new SupplierDto
                {
                    Id = supplier.Id,
                    Name = supplier.Name,
                    Phone = supplier.Phone,
                    Email = supplier.Email,
                    Address = supplier.Address,
                    IsActive = supplier.IsActive
                }
            });
        }

        /// <summary>
        /// Xóa nhà cung cấp
        /// Yêu cầu permission: "suppliers.delete"
        /// </summary>
        [HttpDelete("{id}")]
        [PermissionAuthorize("suppliers.delete")]
        public async Task<IActionResult> DeleteSupplier(int id)
        {
            var supplier = await _context.Suppliers
                .Include(s => s.PurchaseOrders)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (supplier == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy nhà cung cấp" });
            }

            // Kiểm tra NCC có đơn đặt hàng không
            if (supplier.PurchaseOrders.Any())
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Không thể xóa nhà cung cấp đã có lịch sử đặt hàng"
                });
            }

            _context.Suppliers.Remove(supplier);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Nhà cung cấp đã bị xóa: {SupplierId}", id);

            return Ok(new { Success = true, Message = "Xóa nhà cung cấp thành công" });
        }

        /// <summary>
        /// Lấy danh sách sản phẩm của nhà cung cấp
        /// Yêu cầu permission: "suppliers.view"
        /// </summary>
        [HttpGet("{id}/products")]
        [PermissionAuthorize("suppliers.view")]
        public async Task<IActionResult> GetSupplierProducts(
            int id,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var supplierExists = await _context.Suppliers.AnyAsync(s => s.Id == id);
            if (!supplierExists)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy nhà cung cấp" });
            }

            var query = _context.Products
                .Where(p => p.SupplierId == id && p.DeletedAt == null)
                .AsNoTracking();

            var totalCount = await query.CountAsync();

            var products = await query
                .OrderBy(p => p.Name)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(p => new SupplierProductDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Barcode = p.Barcode,
                    SellPrice = p.SellPrice,
                    CostPrice = p.CostPrice,
                    StockQuantity = p.StockQuantity,
                    IsActive = p.IsActive
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = products
            });
        }

        /// <summary>
        /// Tìm kiếm nhà cung cấp nhanh
        /// Không cần permission cụ thể, chỉ cần đăng nhập
        /// </summary>
        [HttpGet("search/quick")]
        public async Task<IActionResult> QuickSearch([FromQuery] string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword) || keyword.Length < 2)
            {
                return BadRequest(new { Success = false, Message = "Từ khóa tìm kiếm phải có ít nhất 2 ký tự" });
            }

            keyword = keyword.Trim().ToLower();

            var suppliers = await _context.Suppliers
                .AsNoTracking()
                .Where(s =>
                    s.Name.ToLower().Contains(keyword) ||
                    (s.Phone != null && s.Phone.Contains(keyword)))
                .Where(s => s.IsActive)
                .Take(10)
                .Select(s => new SupplierDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    Phone = s.Phone,
                    Email = s.Email
                })
                .ToListAsync();

            return Ok(new { Success = true, Count = suppliers.Count, Data = suppliers });
        }
    }

    // ==================== REQUEST DTOs ====================

    public class CreateSupplierRequest
    {
        [Required(ErrorMessage = "Tên nhà cung cấp là bắt buộc")]
        [StringLength(300, ErrorMessage = "Tên không được vượt quá 300 ký tự")]
        public string Name { get; set; } = string.Empty;

        [StringLength(20, ErrorMessage = "Số điện thoại không được vượt quá 20 ký tự")]
        [Phone(ErrorMessage = "Số điện thoại không hợp lệ")]
        public string? Phone { get; set; }

        [StringLength(200, ErrorMessage = "Email không được vượt quá 200 ký tự")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string? Email { get; set; }

        [StringLength(500, ErrorMessage = "Địa chỉ không được vượt quá 500 ký tự")]
        public string? Address { get; set; }
    }

    public class UpdateSupplierRequest
    {
        [StringLength(300, ErrorMessage = "Tên không được vượt quá 300 ký tự")]
        public string? Name { get; set; }

        [StringLength(20, ErrorMessage = "Số điện thoại không được vượt quá 20 ký tự")]
        [Phone(ErrorMessage = "Số điện thoại không hợp lệ")]
        public string? Phone { get; set; }

        [StringLength(200, ErrorMessage = "Email không được vượt quá 200 ký tự")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string? Email { get; set; }

        [StringLength(500, ErrorMessage = "Địa chỉ không được vượt quá 500 ký tự")]
        public string? Address { get; set; }

        public bool? IsActive { get; set; }
    }

    // ==================== RESPONSE DTOs ====================

    public class SupplierDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Address { get; set; }
        public bool IsActive { get; set; }
    }

    public class SupplierDetailDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Address { get; set; }
        public bool IsActive { get; set; }
    }

    public class SupplierProductDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Barcode { get; set; }
        public decimal SellPrice { get; set; }
        public decimal CostPrice { get; set; }
        public int StockQuantity { get; set; }
        public bool IsActive { get; set; }
    }
}
