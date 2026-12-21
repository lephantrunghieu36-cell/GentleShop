
using GentleShop.Models;
using GentleShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace GentleShop.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.Banners = await _context.Banners
                .AsNoTracking()
                .Where(b => b.IsActive)
                .OrderBy(b => b.CreatedAt)
                .ToListAsync();

            var productsQuery = _context.Products
                .Where(p => p.Status == "active"
                    && p.ProductVariants.Any(v =>
                        v.Status == "available"
                        && !string.IsNullOrEmpty(v.Variant)))
                .Include(p => p.Brand)
                .Include(p => p.ProductVariants);

            var model = new HomeViewModel
            {
                BestSellers = await productsQuery
                    .OrderByDescending(p => p.SoldCount)
                    .Take(5)
                    .ToListAsync(),

                LatestProducts = await productsQuery
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(5)
                    .ToListAsync(),

                Brands = await _context.Brands
                    .OrderBy(b => b.Name)
                    .Take(5)
                    .ToListAsync(),

                Categories = await _context.Categories
                    .AsNoTracking()
                    .Where(c => _context.Products.Any(p =>
                        p.CategoryId == c.Id &&
                        p.Status == "active" &&
                        p.ProductVariants.Any(v =>
                            v.Status == "available" &&
                            !string.IsNullOrEmpty(v.Variant))))
                    .OrderBy(c => c.Name)
                    .ToListAsync()
            };

            return View(model);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id
                    ?? HttpContext.TraceIdentifier
            });
        }

        public IActionResult About()
        {
            return View();
        }

        public IActionResult Warranty()
        {
            return View();
        }

    }
}
