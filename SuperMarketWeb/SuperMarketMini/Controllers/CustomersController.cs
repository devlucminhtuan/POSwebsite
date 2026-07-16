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
    /// Customers Controller - Quản lý khách hàng
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class CustomersController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<CustomersController> _logger;

        public CustomersController(
            ApplicationDbContext context,
            ILogger<CustomersController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Lấy danh sách tất cả khách hàng (có phân trang và tìm kiếm)
        /// Yêu cầu permission: "customers.view"
        /// </summary>
        [HttpGet]
        [PermissionAuthorize("customers.view")]
        public async Task<IActionResult> GetAllCustomers(
            [FromQuery] string? keyword,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var query = _context.Customers
                .AsNoTracking()
                .AsQueryable();

            // Tìm kiếm theo tên hoặc số điện thoại
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                keyword = keyword.Trim().ToLower();
                query = query.Where(c =>
                    c.FullName.ToLower().Contains(keyword) ||
                    (c.Phone != null && c.Phone.Contains(keyword)) ||
                    (c.Email != null && c.Email.ToLower().Contains(keyword)));
            }

            var totalCount = await query.CountAsync();

            var customers = await query
                .OrderByDescending(c => c.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(c => new CustomerDto
                {
                    Id = c.Id,
                    FullName = c.FullName,
                    Phone = c.Phone,
                    Email = c.Email,
                    LoyaltyPoints = c.LoyaltyPoints,
                    CreatedAt = c.CreatedAt
                })
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = customers
            });
        }

        /// <summary>
        /// Lấy chi tiết khách hàng theo ID
        /// Yêu cầu permission: "customers.view"
        /// </summary>
        [HttpGet("{id}")]
        [PermissionAuthorize("customers.view")]
        public async Task<IActionResult> GetCustomerById(int id)
        {
            var customer = await _context.Customers
                .AsNoTracking()
                .Where(c => c.Id == id)
                .Select(c => new CustomerDetailDto
                {
                    Id = c.Id,
                    FullName = c.FullName,
                    Phone = c.Phone,
                    Email = c.Email,
                    LoyaltyPoints = c.LoyaltyPoints,
                    CreatedAt = c.CreatedAt
                })
                .FirstOrDefaultAsync();

            if (customer == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy khách hàng" });
            }

            return Ok(new { Success = true, Data = customer });
        }

        /// <summary>
        /// Tạo khách hàng mới
        /// Yêu cầu permission: "customers.create"
        /// </summary>
        [HttpPost]
        [PermissionAuthorize("customers.create")]
        public async Task<IActionResult> CreateCustomer([FromBody] CreateCustomerRequest request)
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

            // Kiểm tra số điện thoại đã tồn tại chưa
            if (!string.IsNullOrEmpty(request.Phone))
            {
                var phoneExists = await _context.Customers.AnyAsync(c => c.Phone == request.Phone);
                if (phoneExists)
                {
                    return BadRequest(new { Success = false, Message = "Số điện thoại đã được sử dụng" });
                }
            }

            // Kiểm tra email đã tồn tại chưa
            if (!string.IsNullOrEmpty(request.Email))
            {
                var emailExists = await _context.Customers.AnyAsync(c => c.Email == request.Email);
                if (emailExists)
                {
                    return BadRequest(new { Success = false, Message = "Email đã được sử dụng" });
                }
            }

            var customer = new Customer
            {
                FullName = request.FullName.Trim(),
                Phone = request.Phone?.Trim(),
                Email = request.Email?.Trim().ToLower(),
                LoyaltyPoints = 0,
                CreatedAt = DateTime.Now
            };

            _context.Customers.Add(customer);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Khách hàng được tạo: {CustomerId} - {CustomerName}", customer.Id, customer.FullName);

            return Ok(new
            {
                Success = true,
                Message = "Tạo khách hàng thành công",
                Data = new CustomerDto
                {
                    Id = customer.Id,
                    FullName = customer.FullName,
                    Phone = customer.Phone,
                    Email = customer.Email,
                    LoyaltyPoints = customer.LoyaltyPoints,
                    CreatedAt = customer.CreatedAt
                }
            });
        }

        /// <summary>
        /// Cập nhật thông tin khách hàng
        /// Yêu cầu permission: "customers.update"
        /// </summary>
        [HttpPut("{id}")]
        [PermissionAuthorize("customers.update")]
        public async Task<IActionResult> UpdateCustomer(int id, [FromBody] UpdateCustomerRequest request)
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

            var customer = await _context.Customers.FindAsync(id);
            if (customer == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy khách hàng" });
            }

            // Kiểm tra số điện thoại nếu thay đổi
            if (!string.IsNullOrEmpty(request.Phone) && request.Phone != customer.Phone)
            {
                var phoneExists = await _context.Customers.AnyAsync(c => c.Phone == request.Phone && c.Id != id);
                if (phoneExists)
                {
                    return BadRequest(new { Success = false, Message = "Số điện thoại đã được sử dụng" });
                }
            }

            // Kiểm tra email nếu thay đổi
            if (!string.IsNullOrEmpty(request.Email) && request.Email != customer.Email)
            {
                var emailExists = await _context.Customers.AnyAsync(c => c.Email == request.Email && c.Id != id);
                if (emailExists)
                {
                    return BadRequest(new { Success = false, Message = "Email đã được sử dụng" });
                }
            }

            // Cập nhật thông tin
            if (!string.IsNullOrEmpty(request.FullName))
                customer.FullName = request.FullName.Trim();
            
            if (request.Phone != null)
                customer.Phone = request.Phone.Trim();
            
            if (request.Email != null)
                customer.Email = request.Email.Trim().ToLower();

            await _context.SaveChangesAsync();

            _logger.LogInformation("Khách hàng được cập nhật: {CustomerId}", id);

            return Ok(new
            {
                Success = true,
                Message = "Cập nhật khách hàng thành công",
                Data = new CustomerDto
                {
                    Id = customer.Id,
                    FullName = customer.FullName,
                    Phone = customer.Phone,
                    Email = customer.Email,
                    LoyaltyPoints = customer.LoyaltyPoints,
                    CreatedAt = customer.CreatedAt
                }
            });
        }

        /// <summary>
        /// Xóa khách hàng
        /// Yêu cầu permission: "customers.delete"
        /// </summary>
        [HttpDelete("{id}")]
        [PermissionAuthorize("customers.delete")]
        public async Task<IActionResult> DeleteCustomer(int id)
        {
            var customer = await _context.Customers
                .Include(c => c.Invoices)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (customer == null)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy khách hàng" });
            }

            // Kiểm tra khách hàng có hóa đơn không
            if (customer.Invoices.Any())
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Không thể xóa khách hàng đã có lịch sử mua hàng"
                });
            }

            _context.Customers.Remove(customer);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Khách hàng đã bị xóa: {CustomerId}", id);

            return Ok(new { Success = true, Message = "Xóa khách hàng thành công" });
        }

        /// <summary>
        /// Lấy lịch sử hóa đơn của khách hàng
        /// Yêu cầu permission: "customers.view"
        /// </summary>
        [HttpGet("{id}/invoices")]
        [PermissionAuthorize("customers.view")]
        public async Task<IActionResult> GetCustomerInvoices(
            int id,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10)
        {
            var customerExists = await _context.Customers.AnyAsync(c => c.Id == id);
            if (!customerExists)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy khách hàng" });
            }

            var query = _context.Invoices
                .Where(i => i.CustomerId == id)
                .OrderByDescending(i => i.CreatedAt);

            var totalCount = await query.CountAsync();

            var invoices = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(i => new CustomerInvoiceDto
                {
                    Id = i.Id,
                    InvoiceNo = i.InvoiceNo,
                    TotalAmount = i.TotalAmount,
                    PaidAmount = i.PaidAmount,
                    PaymentMethod = i.PaymentMethod,
                    Status = i.Status,
                    CreatedAt = i.CreatedAt
                })
                .ToListAsync();

            // Tính tổng chi tiêu
            var totalSpent = await _context.Invoices
                .Where(i => i.CustomerId == id && i.Status == "PAID")
                .SumAsync(i => i.TotalAmount);

            return Ok(new
            {
                Success = true,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                TotalSpent = totalSpent,
                Data = invoices
            });
        }

        /// <summary>
        /// Tìm kiếm khách hàng nhanh (cho POS)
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

            var customers = await _context.Customers
                .AsNoTracking()
                .Where(c =>
                    c.FullName.ToLower().Contains(keyword) ||
                    (c.Phone != null && c.Phone.Contains(keyword)))
                .Take(10)
                .Select(c => new CustomerDto
                {
                    Id = c.Id,
                    FullName = c.FullName,
                    Phone = c.Phone,
                    Email = c.Email,
                    LoyaltyPoints = c.LoyaltyPoints
                })
                .ToListAsync();

            return Ok(new { Success = true, Count = customers.Count, Data = customers });
        }
    }

    // ==================== REQUEST DTOs ====================

    public class CreateCustomerRequest
    {
        [Required(ErrorMessage = "Họ tên là bắt buộc")]
        [StringLength(200, ErrorMessage = "Họ tên không được vượt quá 200 ký tự")]
        public string FullName { get; set; } = string.Empty;

        [StringLength(20, ErrorMessage = "Số điện thoại không được vượt quá 20 ký tự")]
        [Phone(ErrorMessage = "Số điện thoại không hợp lệ")]
        public string? Phone { get; set; }

        [StringLength(200, ErrorMessage = "Email không được vượt quá 200 ký tự")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string? Email { get; set; }
    }

    public class UpdateCustomerRequest
    {
        [StringLength(200, ErrorMessage = "Họ tên không được vượt quá 200 ký tự")]
        public string? FullName { get; set; }

        [StringLength(20, ErrorMessage = "Số điện thoại không được vượt quá 20 ký tự")]
        [Phone(ErrorMessage = "Số điện thoại không hợp lệ")]
        public string? Phone { get; set; }

        [StringLength(200, ErrorMessage = "Email không được vượt quá 200 ký tự")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string? Email { get; set; }
    }

    // ==================== RESPONSE DTOs ====================

    public class CustomerDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public int LoyaltyPoints { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class CustomerDetailDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public int LoyaltyPoints { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class CustomerInvoiceDto
    {
        public int Id { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }
}
