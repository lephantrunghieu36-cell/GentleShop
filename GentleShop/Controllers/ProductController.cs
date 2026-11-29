using GentleShop.Models;
using GentleShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Controllers
{
    public class ProductController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ProductController(ApplicationDbContext context)
        {
            _context = context;
        }
        [HttpGet]
        public async Task<IActionResult> Index(
            int? brandId,
            int? categoryId,
            string? priceRange,
            string sort = "featured")
        {

            IQueryable<Product> baseQuery = _context.Products
                .Where(p =>
                    p.Status == "active" &&
                    _context.ProductVariants.Any(v => v.ProductId == p.Id));


            var categories = await _context.Categories
                .OrderBy(c => c.Name)
                .Select(c => new ProductFilterOptionViewModel
                {
                    Id = c.Id,
                    Name = c.Name,
                    Count = baseQuery.Count(p => p.CategoryId == c.Id)
                })
                .Where(c => c.Count > 0)
                .ToListAsync();
            var brands = await _context.Brands
                .OrderBy(b => b.Name)
                .Select(b => new ProductFilterOptionViewModel
                {
                    Id = b.Id,
                    Name = b.Name,
                    Count = baseQuery.Count(p => p.BrandId == b.Id)
                })
                .Where(b => b.Count > 0)
                .ToListAsync();

            IQueryable<Product> query = baseQuery;

            if (brandId.HasValue)
            {
                query = query.Where(p => p.BrandId == brandId.Value);
            }

            if (categoryId.HasValue)
            {
                query = query.Where(p => p.CategoryId == categoryId.Value);
            }

            if (!string.IsNullOrWhiteSpace(priceRange))
            {
                switch (priceRange)
                {
                    case "under20":
                        query = query.Where(p =>
                            _context.ProductVariants
                                .Where(v => v.ProductId == p.Id)
                                .Min(v => (decimal?)v.SalePrice) < 20000000);
                        break;

                    case "20to30":
                        query = query.Where(p =>
                            _context.ProductVariants
                                .Where(v => v.ProductId == p.Id)
                                .Min(v => (decimal?)v.SalePrice) >= 20000000 &&
                            _context.ProductVariants
                                .Where(v => v.ProductId == p.Id)
                                .Min(v => (decimal?)v.SalePrice) <= 30000000);
                        break;

                    case "30to40":
                        query = query.Where(p =>
                            _context.ProductVariants
                                .Where(v => v.ProductId == p.Id)
                                .Min(v => (decimal?)v.SalePrice) > 30000000 &&
                            _context.ProductVariants
                                .Where(v => v.ProductId == p.Id)
                                .Min(v => (decimal?)v.SalePrice) <= 40000000);
                        break;

                    case "over40":
                        query = query.Where(p =>
                            _context.ProductVariants
                                .Where(v => v.ProductId == p.Id)
                                .Min(v => (decimal?)v.SalePrice) > 40000000);
                        break;
                }
            }

            int totalProducts = await query.CountAsync();

            query = sort switch
            {
                "priceAsc" => query.OrderBy(p =>
                    _context.ProductVariants
                        .Where(v => v.ProductId == p.Id)
                        .Min(v => (decimal?)v.SalePrice)),

                "priceDesc" => query.OrderByDescending(p =>
                    _context.ProductVariants
                        .Where(v => v.ProductId == p.Id)
                        .Min(v => (decimal?)v.SalePrice)),

                "newest" => query.OrderByDescending(p => p.CreatedAt),

                "featured" => query
                    .OrderByDescending(p => p.IsFeatured)
                    .ThenByDescending(p => p.CreatedAt),

                _ => query
                    .OrderByDescending(p => p.IsFeatured)
                    .ThenByDescending(p => p.CreatedAt)
            };

            var products = await query
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .Select(p => new ProductListItemViewModel
                {
                    Product = p,

                    MinPrice = _context.ProductVariants
                        .Where(v => v.ProductId == p.Id)
                        .Min(v => (decimal?)v.SalePrice) ?? 0,

                    MaxPrice = _context.ProductVariants
                        .Where(v => v.ProductId == p.Id)
                        .Max(v => (decimal?)v.SalePrice) ?? 0,

                    VariantCount = _context.ProductVariants
                        .Count(v => v.ProductId == p.Id)
                })
                .ToListAsync();

            var model = new ProductFilterViewModel
            {
                Products = products,
                Categories = categories,
                Brands = brands,
                BrandId = brandId,
                CategoryId = categoryId,
                PriceRange = priceRange,
                Sort = sort,
                TotalProducts = totalProducts
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var product = await _context.Products
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .Include(p => p.ProductImages)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null)
                return NotFound();

            var variants = await _context.ProductVariants
                .Where(v => v.ProductId == id)
                .OrderBy(v => v.SalePrice)
                .ToListAsync();

            ViewBag.Variants = variants;

            product.ViewCount++;
            await _context.SaveChangesAsync();

            return View(product);
        }
    }
}
