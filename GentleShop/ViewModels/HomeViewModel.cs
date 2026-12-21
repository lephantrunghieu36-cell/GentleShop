using GentleShop.Models;

namespace GentleShop.ViewModels
{
    public class HomeViewModel
    {
        public List<Product> BestSellers { get; set; } = new();
        public List<Product> LatestProducts { get; set; } = new();
        public List<Brand> Brands { get; set; } = new();
        public List<Category> Categories { get; set; } = new();
    }
}