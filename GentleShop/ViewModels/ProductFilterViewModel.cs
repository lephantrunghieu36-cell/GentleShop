using GentleShop.Models;

namespace GentleShop.ViewModels
{
    public class ProductFilterOptionViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class ProductFilterViewModel
    {
        public List<ProductListItemViewModel> Products { get; set; } = new();

        public List<ProductFilterOptionViewModel> Categories { get; set; } = new();

        public List<ProductFilterOptionViewModel> Brands { get; set; } = new();

        public int? BrandId { get; set; }
        public string? Keyword { get; set; }
        public int? CategoryId { get; set; }

        public string? PriceRange { get; set; }

        public string Sort { get; set; } = "featured";

        public int TotalProducts { get; set; }
        public int CurrentPage { get; set; } = 1;

        public int TotalPages { get; set; }
    }
}