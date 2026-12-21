
using GentleShop.Filters;
using GentleShop.Models;
using GentleShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Areas.Employee.Controllers
{
    [Area("Employee")]
    [SessionAuthorize(1)]

    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            int currentYear = DateTime.Now.Year;

            int userCount = await _context.Users
                .AsNoTracking()
                .CountAsync();

            int productCount = await _context.Products
                .AsNoTracking()
                .CountAsync();

            int orderCount = await _context.Orders
                .AsNoTracking()
                .CountAsync();

            decimal revenueTotal = await _context.Orders
                .AsNoTracking()
                .Where(o =>
                    o.PaymentStatus == "paid" &&
                    o.CreatedAt.Year == currentYear)
                .SumAsync(o => (decimal?)o.TotalPrice) ?? 0;

            var revenueByMonth = await _context.Orders
                .AsNoTracking()
                .Where(o =>
                    o.PaymentStatus == "paid" &&
                    o.CreatedAt.Year == currentYear)
                .GroupBy(o => o.CreatedAt.Month)
                .Select(g => new
                {
                    Month = g.Key,
                    Revenue = g.Sum(o => o.TotalPrice)
                })
                .ToListAsync();

            var productByMonth = await _context.OrderDetails
                .AsNoTracking()
                .Where(d =>
                    d.Order != null &&
                    d.Order.Status == "completed" &&
                    d.Order.CreatedAt.Year == currentYear)
                .GroupBy(d => d.Order!.CreatedAt.Month)
                .Select(g => new
                {
                    Month = g.Key,
                    Quantity = g.Count()
                })
                .ToListAsync();

            var model = new DashboardViewModel
            {
                UserCount = userCount,
                ProductCount = productCount,
                OrderCount = orderCount,
                RevenueTotal = revenueTotal,

                MonthlyRevenueData = Enumerable.Range(1, 12)
                    .Select(month =>
                    {
                        decimal revenue = revenueByMonth
                            .FirstOrDefault(x => x.Month == month)?.Revenue ?? 0;

                        return Math.Round(revenue / 1_000_000m, 2);
                    })
                    .ToList(),

                MonthlyProductData = Enumerable.Range(1, 12)
                    .Select(month =>
                        productByMonth
                            .FirstOrDefault(x => x.Month == month)?.Quantity ?? 0)
                    .ToList()
            };


            var lowStockProducts = await _context.Products
                .AsNoTracking()
                .Select(p => new LowStockProductViewModel
                {
                    ProductId = p.Id,
                    ProductName = p.Name,

                    AvailableVariantCount = _context.ProductVariants
                        .Count(v =>
                            v.ProductId == p.Id &&
                            v.Status == "available")
                })
                .Where(p => p.AvailableVariantCount <= 1)
                .OrderBy(p => p.AvailableVariantCount)
                .ThenBy(p => p.ProductName)
                .Take(10)
                .ToListAsync();


            var bestSellingProducts = await _context.OrderDetails
                .AsNoTracking()
                .Where(d =>
                    d.Order != null &&
                    d.Order.Status == "completed" &&
                    d.ProductVariant != null &&
                    d.ProductVariant.Product != null)
                .GroupBy(d => new
                {
                    d.ProductVariant!.ProductId,
                    d.ProductVariant.Product!.Name
                })
                .Select(g => new BestSellingProductViewModel
                {
                    ProductId = g.Key.ProductId,
                    ProductName = g.Key.Name,
                    SoldQuantity = g.Count()
                })
                .OrderByDescending(p => p.SoldQuantity)
                .ThenBy(p => p.ProductName)
                .Take(5)
                .ToListAsync();


            return View(model);
        }

        [HttpGet]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();

            TempData["Success"] = "Bạn đã đăng xuất thành công!";

            return RedirectToAction("Login", "Auth", new { area = "" });
        }
    }
}
