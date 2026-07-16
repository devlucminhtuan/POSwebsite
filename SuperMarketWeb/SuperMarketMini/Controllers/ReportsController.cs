using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuperMarketMini.Attributes;
using SuperMarketMini.Data;
using System.Security.Claims;

namespace SuperMarketMini.Controllers
{
    /// <summary>
    /// Reports Controller - Báo cáo thống kê
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ReportsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ReportsController> _logger;

        public ReportsController(
            ApplicationDbContext context,
            ILogger<ReportsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Báo cáo doanh thu theo ngày
        /// Yêu cầu permission: "reports.view"
        /// </summary>
        [HttpGet("sales/daily")]
        [PermissionAuthorize("reports.view")]
        public async Task<IActionResult> GetDailySalesReport([FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate)
        {
            var startDate = fromDate?.Date ?? DateTime.Now.AddDays(-7).Date;
            var endDate = toDate?.Date ?? DateTime.Now.Date;

            if (endDate < startDate)
            {
                return BadRequest(new { Success = false, Message = "Ngày kết thúc phải sau ngày bắt đầu" });
            }

            var dailySales = new List<DailySalesReport>();
            var currentDate = startDate;

            while (currentDate <= endDate)
            {
                var nextDate = currentDate.AddDays(1);

                var invoices = await _context.Invoices
                    .Where(i => i.CreatedAt >= currentDate && i.CreatedAt < nextDate && i.Status == "PAID")
                    .ToListAsync();

                var totalSales = invoices.Sum(i => i.TotalAmount);
                var totalInvoices = invoices.Count;
                var totalDiscount = invoices.Sum(i => i.DiscountAmount);

                dailySales.Add(new DailySalesReport
                {
                    Date = currentDate,
                    TotalSales = totalSales,
                    TotalInvoices = totalInvoices,
                    TotalDiscount = totalDiscount,
                    AverageOrderValue = totalInvoices > 0 ? totalSales / totalInvoices : 0
                });

                currentDate = nextDate;
            }

            return Ok(new
            {
                Success = true,
                FromDate = startDate,
                ToDate = endDate,
                TotalDays = dailySales.Count,
                Summary = new
                {
                    TotalSales = dailySales.Sum(d => d.TotalSales),
                    TotalInvoices = dailySales.Sum(d => d.TotalInvoices),
                    TotalDiscount = dailySales.Sum(d => d.TotalDiscount),
                    AverageDailySales = dailySales.Any() ? dailySales.Average(d => d.TotalSales) : 0
                },
                Data = dailySales
            });
        }

        /// <summary>
        /// Báo cáo doanh thu theo tháng
        /// Yêu cầu permission: "reports.view"
        /// </summary>
        [HttpGet("sales/monthly")]
        [PermissionAuthorize("reports.view")]
        public async Task<IActionResult> GetMonthlySalesReport([FromQuery] int? year)
        {
            var reportYear = year ?? DateTime.Now.Year;

            var monthlySales = new List<MonthlySalesReport>();

            for (int month = 1; month <= 12; month++)
            {
                var startDate = new DateTime(reportYear, month, 1);
                var endDate = startDate.AddMonths(1);

                var invoices = await _context.Invoices
                    .Where(i => i.CreatedAt >= startDate && i.CreatedAt < endDate && i.Status == "PAID")
                    .ToListAsync();

                var totalSales = invoices.Sum(i => i.TotalAmount);
                var totalInvoices = invoices.Count;
                var totalDiscount = invoices.Sum(i => i.DiscountAmount);

                monthlySales.Add(new MonthlySalesReport
                {
                    Month = month,
                    Year = reportYear,
                    MonthName = startDate.ToString("MMMM"),
                    TotalSales = totalSales,
                    TotalInvoices = totalInvoices,
                    TotalDiscount = totalDiscount,
                    AverageOrderValue = totalInvoices > 0 ? totalSales / totalInvoices : 0
                });
            }

            return Ok(new
            {
                Success = true,
                Year = reportYear,
                Summary = new
                {
                    TotalSales = monthlySales.Sum(m => m.TotalSales),
                    TotalInvoices = monthlySales.Sum(m => m.TotalInvoices),
                    TotalDiscount = monthlySales.Sum(m => m.TotalDiscount),
                    BestMonth = monthlySales.OrderByDescending(m => m.TotalSales).FirstOrDefault()?.MonthName
                },
                Data = monthlySales
            });
        }

        /// <summary>
        /// Báo cáo sản phẩm bán chạy
        /// Yêu cầu permission: "reports.view"
        /// </summary>
        [HttpGet("products/top-selling")]
        [PermissionAuthorize("reports.view")]
        public async Task<IActionResult> GetTopSellingProducts(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int top = 10)
        {
            var startDate = fromDate?.Date ?? DateTime.Now.AddDays(-30).Date;
            var endDate = (toDate?.Date ?? DateTime.Now.Date).AddDays(1);

            var topProducts = await _context.InvoiceItems
                .Where(ii => ii.Invoice.Status == "PAID" && ii.Invoice.CreatedAt >= startDate && ii.Invoice.CreatedAt < endDate)
                .GroupBy(ii => new { ii.ProductId, ii.ProductName })
                .Select(g => new TopProductReport
                {
                    ProductId = g.Key.ProductId,
                    ProductName = g.Key.ProductName,
                    TotalQuantity = g.Sum(ii => ii.Quantity),
                    TotalRevenue = g.Sum(ii => ii.LineTotal),
                    AveragePrice = g.Average(ii => ii.UnitPrice)
                })
                .OrderByDescending(p => p.TotalQuantity)
                .Take(top)
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                FromDate = startDate,
                ToDate = endDate,
                TotalProducts = topProducts.Count,
                Data = topProducts
            });
        }

        /// <summary>
        /// Báo cáo doanh thu theo danh mục sản phẩm
        /// Yêu cầu permission: "reports.view"
        /// </summary>
        [HttpGet("sales/by-category")]
        [PermissionAuthorize("reports.view")]
        public async Task<IActionResult> GetSalesByCategory(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate)
        {
            var startDate = fromDate?.Date ?? DateTime.Now.AddDays(-30).Date;
            var endDate = (toDate?.Date ?? DateTime.Now.Date).AddDays(1);

            var salesByCategory = await _context.InvoiceItems
                .Where(ii => ii.Invoice.Status == "PAID" && ii.Invoice.CreatedAt >= startDate && ii.Invoice.CreatedAt < endDate)
                .GroupBy(ii => new
                {
                    CategoryId = ii.Product.CategoryId,
                    CategoryName = ii.Product.Category != null ? ii.Product.Category.Name : "Không có danh mục"
                })
                .Select(g => new CategorySalesReport
                {
                    CategoryId = g.Key.CategoryId,
                    CategoryName = g.Key.CategoryName,
                    TotalQuantity = g.Sum(ii => ii.Quantity),
                    TotalRevenue = g.Sum(ii => ii.LineTotal),
                    ProductCount = g.Select(ii => ii.ProductId).Distinct().Count()
                })
                .OrderByDescending(c => c.TotalRevenue)
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                FromDate = startDate,
                ToDate = endDate,
                TotalCategories = salesByCategory.Count,
                TotalRevenue = salesByCategory.Sum(c => c.TotalRevenue),
                Data = salesByCategory
            });
        }

        /// <summary>
        /// Báo cáo tồn kho
        /// Yêu cầu permission: "reports.view"
        /// </summary>
        [HttpGet("inventory/summary")]
        [PermissionAuthorize("reports.view")]
        public async Task<IActionResult> GetInventoryReport()
        {
            var totalProducts = await _context.Products.CountAsync(p => p.DeletedAt == null);
            var totalInventoryValue = await _context.Inventories
                .SumAsync(i => (decimal)i.Quantity * i.Product.CostPrice);

            var lowStockProducts = await _context.Inventories
                .Where(i => i.Quantity <= i.MinQuantity)
                .Include(i => i.Product)
                .Select(i => new LowStockReport
                {
                    ProductId = i.ProductId,
                    ProductName = i.Product.Name,
                    CurrentQuantity = i.Quantity,
                    MinQuantity = i.MinQuantity,
                    MaxQuantity = i.MaxQuantity
                })
                .ToListAsync();

            var outOfStockProducts = await _context.Inventories
                .Where(i => i.Quantity == 0)
                .CountAsync();

            return Ok(new
            {
                Success = true,
                Summary = new
                {
                    TotalProducts = totalProducts,
                    TotalInventoryValue = totalInventoryValue,
                    LowStockCount = lowStockProducts.Count,
                    OutOfStockCount = outOfStockProducts
                },
                LowStockProducts = lowStockProducts
            });
        }

        /// <summary>
        /// Báo cáo khách hàng hàng đầu
        /// Yêu cầu permission: "reports.view"
        /// </summary>
        [HttpGet("customers/top")]
        [PermissionAuthorize("reports.view")]
        public async Task<IActionResult> GetTopCustomers(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int top = 10)
        {
            var startDate = fromDate?.Date ?? DateTime.Now.AddDays(-90).Date;
            var endDate = (toDate?.Date ?? DateTime.Now.Date).AddDays(1);

            var topCustomers = await _context.Invoices
                .Where(i => i.Status == "PAID" && i.CustomerId != null && i.CreatedAt >= startDate && i.CreatedAt < endDate)
                .GroupBy(i => new { i.CustomerId, i.Customer.FullName, i.Customer.Phone })
                .Select(g => new TopCustomerReport
                {
                    CustomerId = g.Key.CustomerId ?? 0,
                    CustomerName = g.Key.FullName,
                    Phone = g.Key.Phone,
                    TotalOrders = g.Count(),
                    TotalSpent = g.Sum(i => i.TotalAmount),
                    AverageOrderValue = g.Average(i => i.TotalAmount)
                })
                .OrderByDescending(c => c.TotalSpent)
                .Take(top)
                .ToListAsync();

            return Ok(new
            {
                Success = true,
                FromDate = startDate,
                ToDate = endDate,
                TotalCustomers = topCustomers.Count,
                Data = topCustomers
            });
        }

        /// <summary>
        /// Báo cáo tổng quan dashboard
        /// Yêu cầu permission: "reports.view"
        /// </summary>
        [HttpGet("dashboard")]
        [PermissionAuthorize("reports.view")]
        public async Task<IActionResult> GetDashboardReport()
        {
            var today = DateTime.Now.Date;
            var yesterday = today.AddDays(-1);
            var thisMonth = new DateTime(today.Year, today.Month, 1);
            var lastMonth = thisMonth.AddMonths(-1);

            // Hôm nay
            var todayInvoices = await _context.Invoices
                .Where(i => i.CreatedAt >= today && i.CreatedAt < today.AddDays(1) && i.Status == "PAID")
                .ToListAsync();
            var todaySales = todayInvoices.Sum(i => i.TotalAmount);
            var todayInvoiceCount = todayInvoices.Count;

            // Hôm qua
            var yesterdayInvoices = await _context.Invoices
                .Where(i => i.CreatedAt >= yesterday && i.CreatedAt < today && i.Status == "PAID")
                .ToListAsync();
            var yesterdaySales = yesterdayInvoices.Sum(i => i.TotalAmount);

            // Tháng này
            var thisMonthInvoices = await _context.Invoices
                .Where(i => i.CreatedAt >= thisMonth && i.Status == "PAID")
                .ToListAsync();
            var thisMonthSales = thisMonthInvoices.Sum(i => i.TotalAmount);
            var thisMonthInvoiceCount = thisMonthInvoices.Count;

            // Tháng trước
            var lastMonthInvoices = await _context.Invoices
                .Where(i => i.CreatedAt >= lastMonth && i.CreatedAt < thisMonth && i.Status == "PAID")
                .ToListAsync();
            var lastMonthSales = lastMonthInvoices.Sum(i => i.TotalAmount);

            // Thống kê sản phẩm
            var totalProducts = await _context.Products.CountAsync(p => p.DeletedAt == null);
            var lowStockCount = await _context.Inventories.CountAsync(i => i.Quantity <= i.MinQuantity);

            // Thống kê khách hàng
            var totalCustomers = await _context.Customers.CountAsync();
            var newCustomersToday = await _context.Customers.CountAsync(c => c.CreatedAt >= today);

            return Ok(new
            {
                Success = true,
                Today = new
                {
                    Sales = todaySales,
                    InvoiceCount = todayInvoiceCount,
                    AverageOrderValue = todayInvoiceCount > 0 ? todaySales / todayInvoiceCount : 0,
                    SalesChange = yesterdaySales > 0 ? ((todaySales - yesterdaySales) / yesterdaySales * 100) : 0
                },
                ThisMonth = new
                {
                    Sales = thisMonthSales,
                    InvoiceCount = thisMonthInvoiceCount,
                    SalesChange = lastMonthSales > 0 ? ((thisMonthSales - lastMonthSales) / lastMonthSales * 100) : 0
                },
                Products = new
                {
                    Total = totalProducts,
                    LowStock = lowStockCount
                },
                Customers = new
                {
                    Total = totalCustomers,
                    NewToday = newCustomersToday
                }
            });
        }
    }

    // ==================== RESPONSE DTOs ====================

    public class DailySalesReport
    {
        public DateTime Date { get; set; }
        public decimal TotalSales { get; set; }
        public int TotalInvoices { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal AverageOrderValue { get; set; }
    }

    public class MonthlySalesReport
    {
        public int Month { get; set; }
        public int Year { get; set; }
        public string MonthName { get; set; } = string.Empty;
        public decimal TotalSales { get; set; }
        public int TotalInvoices { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal AverageOrderValue { get; set; }
    }

    public class TopProductReport
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int TotalQuantity { get; set; }
        public decimal TotalRevenue { get; set; }
        public decimal AveragePrice { get; set; }
    }

    public class CategorySalesReport
    {
        public int? CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int TotalQuantity { get; set; }
        public decimal TotalRevenue { get; set; }
        public int ProductCount { get; set; }
    }

    public class LowStockReport
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int CurrentQuantity { get; set; }
        public int MinQuantity { get; set; }
        public int MaxQuantity { get; set; }
    }

    public class TopCustomerReport
    {
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public int TotalOrders { get; set; }
        public decimal TotalSpent { get; set; }
        public decimal AverageOrderValue { get; set; }
    }
}
