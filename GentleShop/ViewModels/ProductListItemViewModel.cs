using GentleShop.Models;

namespace GentleShop.ViewModels
{
    public class ProductListItemViewModel
    {
        public Product Product { get; set; } = null!;

        public decimal MinPrice { get; set; }

        public decimal MaxPrice { get; set; }

        public int VariantCount { get; set; }
    }
}