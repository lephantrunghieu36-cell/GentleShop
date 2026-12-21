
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
        public async Task<IActionResult> Revenue(
    DateTime? fromDate,
    DateTime? toDate)
        {
            DateTime today = DateTime.Today;

            DateTime startDate = fromDate?.Date
                ?? new DateTime(today.Year, today.Month, 1);

            DateTime endDate = toDate?.Date ?? today;

            if (startDate > endDate)
            {
                TempData["Error"] = "Ngày bắt đầu không được lớn hơn ngày kết thúc.";

                startDate = new DateTime(today.Year, today.Month, 1);
                endDate = today;
            }

            DateTime endExclusive = endDate.AddDays(1);

            var paidOrders = await _context.Orders
                .AsNoTracking()
                .Where(o =>
                    o.PaymentStatus == "paid" &&
                    o.CreatedAt >= startDate &&
                    o.CreatedAt < endExclusive)
                .Select(o => new
                {
                    o.TotalPrice,
                    o.CreatedAt
                })
                .ToListAsync();

            decimal totalRevenue = paidOrders.Sum(o => o.TotalPrice);

            var model = new RevenueStatisticsViewModel
            {
                FromDate = startDate,
                ToDate = endDate,

                TotalRevenue = totalRevenue,

                PaidOrderCount = paidOrders.Count,

                AverageOrderValue = paidOrders.Count > 0
                    ? totalRevenue / paidOrders.Count
                    : 0
            };

            model.MonthlyRevenue = paidOrders
                .GroupBy(o => new
                {
                    o.CreatedAt.Year,
                    o.CreatedAt.Month
                })
                .OrderBy(g => g.Key.Year)
                .ThenBy(g => g.Key.Month)
                .Select(g =>
                {
                    decimal revenue = g.Sum(o => o.TotalPrice);
                    int orderCount = g.Count();

                    return new MonthlyRevenueViewModel
                    {
                        PeriodLabel = $"Tháng {g.Key.Month}/{g.Key.Year}",

                        Revenue = revenue,

                        OrderCount = orderCount,

                        AverageOrderValue = orderCount > 0
                            ? revenue / orderCount
                            : 0,

                        RevenuePercentage = totalRevenue > 0
                            ? revenue / totalRevenue * 100
                            : 0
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
