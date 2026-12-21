
namespace GentleShop.ViewModels
{
    public class RevenueStatisticsViewModel
    {
        public DateTime FromDate { get; set; }

        public DateTime ToDate { get; set; }

        public decimal TotalRevenue { get; set; }

        public int PaidOrderCount { get; set; }

        public decimal AverageOrderValue { get; set; }

        public List<MonthlyRevenueViewModel> MonthlyRevenue { get; set; }
            = new();
    }

    public class MonthlyRevenueViewModel
    {
        public string PeriodLabel { get; set; } = string.Empty;

        public decimal Revenue { get; set; }

        public int OrderCount { get; set; }

        public decimal AverageOrderValue { get; set; }

        public decimal RevenuePercentage { get; set; }
    }

    public class OrderStatisticsViewModel
    {
        public int Year { get; set; }
        public int TotalOrders { get; set; }
        public int PaidOrders { get; set; }
        public int PendingOrders { get; set; }
        public int CompletedOrders { get; set; }
        public int CancelledOrders { get; set; }

        public List<StatisticsItemViewModel> StatusStatistics { get; set; } = new();
        public List<StatisticsItemViewModel> PaymentStatistics { get; set; } = new();
        public List<MonthlyOrderViewModel> MonthlyOrders { get; set; } = new();
    }

    public class MonthlyOrderViewModel
    {
        public int Month { get; set; }
        public int OrderCount { get; set; }
    }

    public class UserStatisticsViewModel
    {
        public int Year { get; set; }
        public int TotalUsers { get; set; }
        public int ActiveUsers { get; set; }
        public int InactiveUsers { get; set; }
        public int AdminCount { get; set; }
        public int EmployeeCount { get; set; }
        public int CustomerCount { get; set; }

        public List<MonthlyUserViewModel> MonthlyUsers { get; set; } = new();
    }

    public class MonthlyUserViewModel
    {
        public int Month { get; set; }
        public int UserCount { get; set; }
    }

    public class StatisticsItemViewModel
    {
        public string Label { get; set; } = string.Empty;
        public int Count { get; set; }
    }
}
