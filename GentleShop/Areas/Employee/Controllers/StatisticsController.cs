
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
    DateTime? toDate,
    string groupBy = "day")
        {
            DateTime today = DateTime.Today;

            DateTime startDate = fromDate?.Date
                ?? new DateTime(today.Year, today.Month, 1);

            DateTime endDate = toDate?.Date ?? today;

            if (startDate > endDate)
            {
                TempData["Error"] =
                    "Ngày bắt đầu không được lớn hơn ngày kết thúc.";

                startDate = new DateTime(today.Year, today.Month, 1);
                endDate = today;
            }

            if (!new[] { "day", "week", "month", "year" }
                .Contains(groupBy))
            {
                groupBy = "day";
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
                    o.Id,
                    o.TotalPrice,
                    o.CreatedAt
                })
                .ToListAsync();

            decimal totalRevenue = paidOrders.Sum(o => o.TotalPrice);

            int paidOrderCount = paidOrders.Count;

            decimal averageOrderValue = paidOrderCount > 0
                ? totalRevenue / paidOrderCount
                : 0;

            int totalDays = (endDate - startDate).Days + 1;

            DateTime previousStart = startDate.AddDays(-totalDays);
            DateTime previousEnd = startDate;

            decimal previousRevenue = await _context.Orders
                .AsNoTracking()
                .Where(o =>
                    o.PaymentStatus == "paid" &&
                    o.CreatedAt >= previousStart &&
                    o.CreatedAt < previousEnd)
                .SumAsync(o => (decimal?)o.TotalPrice) ?? 0;

            decimal revenueDifference = totalRevenue - previousRevenue;

            decimal revenueGrowthPercentage = previousRevenue > 0
                ? revenueDifference / previousRevenue * 100
                : 0;

            var orderDetails = await _context.OrderDetails
                .AsNoTracking()
                .Where(d =>
                    d.Order != null &&
                    d.Order.PaymentStatus == "paid" &&
                    d.Order.CreatedAt >= startDate &&
                    d.Order.CreatedAt < endExclusive)
                .Select(d => new
                {
                    d.Subtotal,

                    ImportPrice = d.ProductVariant != null
                        ? d.ProductVariant.ImportPrice
                        : 0,

                    ProductId = d.ProductVariant != null
                        ? d.ProductVariant.ProductId
                        : 0,

                    ProductName = d.ProductVariant != null &&
                                  d.ProductVariant.Product != null
                        ? d.ProductVariant.Product.Name
                        : "Không xác định",

                    Thumbnail = d.ProductVariant != null &&
                                d.ProductVariant.Product != null
                        ? d.ProductVariant.Product.Thumbnail
                        : null
                })
                .ToListAsync();

            decimal grossProfit = orderDetails.Sum(d =>
                d.Subtotal - d.ImportPrice);

            var bestSellingProducts = orderDetails
                .Where(d => d.ProductId > 0)
                .GroupBy(d => new
                {
                    d.ProductId,
                    d.ProductName,
                    d.Thumbnail
                })
                .Select(g => new BestSellingProductViewModel
                {
                    ProductId = g.Key.ProductId,

                    ProductName = g.Key.ProductName,

                    Thumbnail = g.Key.Thumbnail,

                    SoldQuantity = g.Count(),

                    Revenue = g.Sum(x => x.Subtotal),

                    GrossProfit = g.Sum(x =>
                        x.Subtotal - x.ImportPrice)
                })
                .OrderByDescending(x => x.SoldQuantity)
                .ThenByDescending(x => x.Revenue)
                .Take(10)
                .ToList();

            var monthlyRevenue = paidOrders
                .GroupBy(o =>
                {
                    DateTime date = o.CreatedAt.Date;

                    switch (groupBy)
                    {
                        case "week":
                            int offset =
                                ((int)date.DayOfWeek + 6) % 7;

                            return date.AddDays(-offset);

                        case "month":
                            return new DateTime(
                                date.Year, date.Month, 1);

                        case "year":
                            return new DateTime(
                                date.Year, 1, 1);

                        default:
                            return date;
                    }
                })
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    decimal revenue = g.Sum(o => o.TotalPrice);

                    int orderCount = g.Count();

                    string label = groupBy switch
                    {
                        "week" =>
                            $"Tuần từ {g.Key:dd/MM/yyyy}",

                        "month" =>
                            $"Tháng {g.Key:MM/yyyy}",

                        "year" =>
                            $"Năm {g.Key:yyyy}",

                        _ =>
                            g.Key.ToString("dd/MM/yyyy")
                    };

                    return new MonthlyRevenueViewModel
                    {
                        PeriodLabel = label,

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

            var model = new RevenueStatisticsViewModel
            {
                FromDate = startDate,
                ToDate = endDate,
                GroupBy = groupBy,
                TotalRevenue = totalRevenue,
                PaidOrderCount = paidOrderCount,
                AverageOrderValue = averageOrderValue,
                PreviousRevenue = previousRevenue,
                RevenueDifference = revenueDifference,
                RevenueGrowthPercentage = revenueGrowthPercentage,
                GrossProfit = grossProfit,
                MonthlyRevenue = monthlyRevenue,
                BestSellingProducts = bestSellingProducts
            };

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
