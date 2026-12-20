using GentleShop.Models;

namespace GentleShop.ViewModels
{
    public class FavoriteProductViewModel
    {
        public Product Product { get; set; } = null!;
        public decimal MinPrice { get; set; }
        public decimal MaxPrice { get; set; }
    }
}