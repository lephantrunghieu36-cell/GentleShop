using GentleShop.Data;
using GentleShop.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Controllers
{
    public class BlogController : Controller
    {
        private readonly ApplicationDbContext _context;

        public BlogController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string? category, string? keyword)
        {
            var query = _context.Blogs
                .AsNoTracking()
                .Where(b => b.Status == "published"
                         && b.PublishedAt != null);


            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(b =>
                    b.Title.Contains(keyword) ||
                    (b.Summary != null && b.Summary.Contains(keyword)));
            }

            var blogs = await query
                .OrderByDescending(b => b.IsFeatured)
                .ThenByDescending(b => b.PublishedAt)
                .ToListAsync();

            ViewBag.Categories = await _context.Blogs
                .AsNoTracking()
                .Where(b => b.Status == "published"
                         && b.Category != null
                         && b.Category != "")
                .Select(b => b.Category!)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            ViewBag.SelectedCategory = category;
            ViewBag.Keyword = keyword;

            return View(blogs);
        }


        public async Task<IActionResult> Details(int id)
        {
            var blog = await _context.Blogs
                .FirstOrDefaultAsync(b =>
                    b.Id == id &&
                    b.Status == "published" &&
                    b.PublishedAt != null);

            if (blog == null)
            {
                return NotFound();
            }

            blog.ViewCount++;
            await _context.SaveChangesAsync();

            var relatedBlogs = await _context.Blogs
                .AsNoTracking()
                .Where(b =>
                    b.Id != id &&
                    b.Status == "published" &&
                    b.PublishedAt != null &&
                    b.Category == blog.Category)
                .OrderByDescending(b => b.IsFeatured)
                .ThenByDescending(b => b.PublishedAt)
                .Take(3)
                .ToListAsync();

            ViewBag.RelatedBlogs = relatedBlogs;

            return View(blog);
        }

    }
}