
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
            ViewBag.Banners = new[]
           {
                new
                {
                    Badge = "GAMING COLLECTION",
                    Title = "Bứt Phá Giới Hạn",
                    SubTitle = "Làm Chủ Cuộc Chơi",
                    Description = "Khám phá những mẫu laptop gaming hiệu năng cao, trang bị GPU RTX thế hệ mới và hệ thống tản nhiệt mạnh mẽ.",
                    Image = "https://images.unsplash.com/photo-1603302576837-37561b2e2302?auto=format&fit=crop&w=1600&q=85",
                    ButtonText = "Khám phá Gaming",
                    Link = "/Product/Index"
                },
                new
                {
                    Badge = "BUSINESS COLLECTION",
                    Title = "Tinh Tế Trong",
                    SubTitle = "Từng Trải Nghiệm",
                    Description = "Laptop văn phòng mỏng nhẹ, thiết kế sang trọng, thời lượng pin ấn tượng dành cho công việc và học tập.",
                    Image = "https://images.unsplash.com/photo-1496181133206-80ce9b88a853?auto=format&fit=crop&w=1600&q=85",
                    ButtonText = "Khám phá ngay",
                    Link = "/Product/Index"
                },
                new
                {
                    Badge = "PROFESSIONAL WORKSTATION",
                    Title = "Sức Mạnh Công Nghệ",
                    SubTitle = "Không Giới Hạn",
                    Description = "Giải pháp laptop chuyên nghiệp dành cho thiết kế đồ họa, lập trình, dựng phim và xử lý công việc chuyên sâu.",
                    Image = "https://images.unsplash.com/photo-1593642632823-8f785ba67e45?auto=format&fit=crop&w=1600&q=85",
                    ButtonText = "Xem sản phẩm",
                    Link = "/Product/Index"
                }
            };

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
