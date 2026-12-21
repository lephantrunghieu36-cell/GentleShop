
using GentleShop.Filters;
using GentleShop.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Areas.Employee.Controllers
{
    [Area("Employee")]
    [SessionAuthorize(1)]

    public class ReviewController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ReviewController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(
            string? search,
            string? status)
        {
            var query = _context.Reviews
                .AsNoTracking()
                .Include(r => r.Product)
                .Include(r => r.Customer)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                query = query.Where(r =>
                    (r.Content != null &&
                     r.Content.Contains(search)) ||
                    (r.Product != null &&
                     r.Product.Name.Contains(search)) ||
                    (r.Customer != null &&
                     r.Customer.FullName.Contains(search)));
            }

            ViewBag.Search = search;
            ViewBag.Status = status;

            var reviews = await query
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            return View(reviews);
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var review = await _context.Reviews
                .AsNoTracking()
                .Include(r => r.Product)
                .Include(r => r.Customer)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (review == null)
                return NotFound();

            return View(review);
        }

       

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var review = await _context.Reviews
                .FirstOrDefaultAsync(r => r.Id == id);

            if (review == null)
            {
                TempData["Error"] = "Không tìm thấy bình luận!";

                return RedirectToAction(nameof(Index));
            }

            _context.Reviews.Remove(review);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Xóa bình luận thành công!";

            return RedirectToAction(nameof(Index));
        }
    }
}
