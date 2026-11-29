namespace GentleShop.ViewModels
{
    public class InventoryIndexViewModel
    {
        public int Id { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? Thumbnail { get; set; }
        public string? BrandName { get; set; }
        public string? CategoryName { get; set; }

        public string? Variant { get; set; }
        public string? Imei { get; set; }

        public decimal ImportPrice { get; set; }
        public decimal SalePrice { get; set; }

        public string Status { get; set; } = string.Empty;

        public DateTime? WarrantyStart { get; set; }
        public DateTime? WarrantyEnd { get; set; }
    }
}