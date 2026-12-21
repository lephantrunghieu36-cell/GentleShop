
using GentleShop.Data;
using GentleShop.Filters;
using GentleShop.Models;
using GentleShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Areas.Employee.Controllers
{
    [Area("Employee")]
    [SessionAuthorize(1)]
    public class StatisticsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public StatisticsController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> Revenue(int? year)
        {
            int selectedYear = year ?? DateTime.Now.Year;

            var paidOrders = await _context.Orders
                .AsNoTracking()
                .Where(o =>
                    o.PaymentStatus == "paid" &&
                    o.CreatedAt.Year == selectedYear)
                .Select(o => new
                {
                    o.TotalPrice,
                    o.CreatedAt
                })
                .ToListAsync();

            var model = new RevenueStatisticsViewModel
            {
                Year = selectedYear,
                TotalRevenue = paidOrders.Sum(o => o.TotalPrice),
                PaidOrderCount = paidOrders.Count,
                AverageOrderValue = paidOrders.Count > 0
                    ? paidOrders.Sum(o => o.TotalPrice) / paidOrders.Count
                    : 0
            };

            model.MonthlyRevenue = Enumerable.Range(1, 12)
                .Select(month =>
                {
                    var orders = paidOrders
                        .Where(o => o.CreatedAt.Month == month)
                        .ToList();

                    return new MonthlyRevenueViewModel
                    {
                        Month = month,
                        Revenue = orders.Sum(o => o.TotalPrice),
                        OrderCount = orders.Count
                    };
                })
                .ToList();

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Orders(int? year)
        {
            int selectedYear = year ?? DateTime.Now.Year;

            var orders = await _context.Orders
                .AsNoTracking()
                .Where(o => o.CreatedAt.Year == selectedYear)
                .Select(o => new
                {
                    o.Status,
                    o.PaymentStatus,
                    o.PaymentMethod,
                    o.CreatedAt
                })
                .ToListAsync();

            var model = new OrderStatisticsViewModel
            {
                Year = selectedYear,
                TotalOrders = orders.Count,
                PaidOrders = orders.Count(o => o.PaymentStatus == "paid"),
                PendingOrders = orders.Count(o => o.Status == "pending"),
                CompletedOrders = orders.Count(o => o.Status == "completed"),
                CancelledOrders = orders.Count(o => o.Status == "cancelled")
            };

            model.StatusStatistics = orders
                .GroupBy(o => o.Status ?? "unknown")
                .Select(g => new StatisticsItemViewModel
                {
                    Label = g.Key,
                    Count = g.Count()
                })
                .OrderByDescending(x => x.Count)
                .ToList();

            model.PaymentStatistics = orders
                .GroupBy(o => o.PaymentMethod ?? "unknown")
                .Select(g => new StatisticsItemViewModel
                {
                    Label = g.Key,
                    Count = g.Count()
                })
                .OrderByDescending(x => x.Count)
                .ToList();

            model.MonthlyOrders = Enumerable.Range(1, 12)
                .Select(month => new MonthlyOrderViewModel
                {
                    Month = month,
                    OrderCount = orders.Count(o => o.CreatedAt.Month == month)
                })
                .ToList();

            return View(model);
        }
        [HttpGet]
        public async Task<IActionResult> Users(int? year)
        {
            int selectedYear = year ?? DateTime.Now.Year;

            var users = await _context.Users
                .AsNoTracking()
                .Select(u => new
                {
                    u.Role,
                    u.Status,
                    u.CreatedAt
                })
                .ToListAsync();

            var model = new UserStatisticsViewModel
            {
                Year = selectedYear,
                TotalUsers = users.Count,
                ActiveUsers = users.Count(u => u.Status),
                InactiveUsers = users.Count(u => !u.Status),
                AdminCount = users.Count(u => u.Role == 0),
                EmployeeCount = users.Count(u => u.Role == 1),
                CustomerCount = users.Count(u => u.Role == 2)
            };

            model.MonthlyUsers = Enumerable.Range(1, 12)
                .Select(month => new MonthlyUserViewModel
                {
                    Month = month,
                    UserCount = users.Count(u =>
                        u.CreatedAt.Year == selectedYear &&
                        u.CreatedAt.Month == month)
                })
                .ToList();

            return View(model);
        }
    }
}
