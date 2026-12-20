namespace GentleShop.ViewModels
{
    public class DashboardViewModel
    {
        public int UserCount { get; set; }
        public int ProductCount { get; set; }
        public int OrderCount { get; set; }

        public decimal RevenueTotal { get; set; }

        public List<decimal> MonthlyRevenueData { get; set; } = new();

        public List<int> MonthlyProductData { get; set; } = new();

        public List<LowStockProductViewModel> LowStockProducts { get; set; } = new();

        public List<BestSellingProductViewModel> BestSellingProducts { get; set; } = new();
    }

    public class LowStockProductViewModel
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int AvailableVariantCount { get; set; }
    }

    public class BestSellingProductViewModel
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int SoldQuantity { get; set; }
    }
}
