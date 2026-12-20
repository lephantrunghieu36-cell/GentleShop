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
                .Include(p => p.Favorites)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null)
                return NotFound();

            var variants = await _context.ProductVariants
                .Where(v => v.ProductId == id)
                .OrderBy(v => v.SalePrice)
                .ToListAsync();

            ViewBag.Variants = variants;

            var reviews = await _context.Reviews
                .AsNoTracking()
                .Include(r => r.Customer)
                .Where(r =>
                    r.ProductId == id)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            ViewBag.Reviews = reviews;
            ViewBag.ReviewCount = reviews.Count;

            product.ViewCount++;
            await _context.SaveChangesAsync();

            return View(product);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitReview(
            int productId,
            string? content)
        {
            var customerId = HttpContext.Session.GetInt32("UserId");
            var role = HttpContext.Session.GetInt32("Role");

            if (customerId == null)
            {
                TempData["ReviewError"] =
                    "Vui lòng đăng nhập để bình luận sản phẩm!";

                return RedirectToAction("Login", "Account");
            }

            if (role != 2)
            {
                TempData["ReviewError"] =
                    "Chỉ khách hàng mới có thể bình luận sản phẩm!";

                return RedirectToAction(nameof(Details),
                    new { id = productId });
            }

            var productExists = await _context.Products
                .AnyAsync(p => p.Id == productId);

            if (!productExists)
                return NotFound();

            if (string.IsNullOrWhiteSpace(content))
            {
                TempData["ReviewError"] =
                    "Vui lòng nhập nội dung bình luận!";

                return RedirectToAction(nameof(Details),
                    new { id = productId });
            }

            content = content.Trim();

            if (content.Length > 1000)
            {
                TempData["ReviewError"] =
                    "Nội dung bình luận không được vượt quá 1000 ký tự!";

                return RedirectToAction(nameof(Details),
                    new { id = productId });
            }

            var review = new Review
            {
                ProductId = productId,
                CustomerId = customerId.Value,
                Content = content,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };

            _context.Reviews.Add(review);

            await _context.SaveChangesAsync();

            TempData["ReviewSuccess"] =
                "Gửi bình luận thành công!";

            return RedirectToAction(nameof(Details),
                new { id = productId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleFavorite(int productId)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
            {
                return Json(new
                {
                    success = false,
                    requireLogin = true,
                    message = "Vui lòng đăng nhập để sử dụng chức năng yêu thích!"
                });
            }

            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == productId && p.Status == "active");

            if (product == null)
            {
                return Json(new
                {
                    success = false,
                    message = "Sản phẩm không tồn tại!"
                });
            }

            var favorite = await _context.Favorites
                .FirstOrDefaultAsync(f =>
                    f.UserId == userId.Value &&
                    f.ProductId == productId);

            if (favorite == null)
            {
                _context.Favorites.Add(new Favorite
                {
                    UserId = userId.Value,
                    ProductId = productId,
                    CreatedAt = DateTime.Now
                });

                await _context.SaveChangesAsync();

                return Json(new
                {
                    success = true,
                    isFavorite = true,
                    message = "Đã thêm vào danh sách yêu thích!"
                });
            }

            _context.Favorites.Remove(favorite);
            await _context.SaveChangesAsync();

            return Json(new
            {
                success = true,
                isFavorite = false,
                message = "Đã xóa khỏi danh sách yêu thích!"
            });
        }

        [HttpGet]
        public async Task<IActionResult> Favorites()
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var favorites = await _context.Favorites
    .Where(f => f.UserId == userId.Value)
    .Include(f => f.Product)
        .ThenInclude(p => p.Brand)
    .Include(f => f.Product)
        .ThenInclude(p => p.Category)
    .Include(f => f.Product)
        .ThenInclude(p => p.ProductImages)
    .Include(f => f.Product)
        .ThenInclude(p => p.ProductVariants)
    .Where(f => f.Product.Status == "active")
    .OrderByDescending(f => f.CreatedAt)
    .Select(f => f.Product)
    .ToListAsync();

            return View(favorites);
        }
    }
}
