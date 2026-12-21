
using GentleShop.Filters;
using GentleShop.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GentleShop.Areas.Employee.Controllers
{
    [Area("Employee")]
    [SessionAuthorize(1)]

    public class BlogController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;

        private readonly string[] _allowedExtensions =
        {
            ".jpg", ".jpeg", ".png", ".webp"
        };

        private const long MaxFileSize = 5 * 1024 * 1024;

        public BlogController(
            ApplicationDbContext context,
            IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        public async Task<IActionResult> Index(
            string? search,
            string? status,
            string? category)
        {
            var query = _context.Blogs
                .AsNoTracking()
                .Where(b => b.EmployeeId ==
                    HttpContext.Session.GetInt32("UserId"));

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                query = query.Where(b =>
                    b.Title.Contains(search) ||
                    (b.Summary != null &&
                     b.Summary.Contains(search)));
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(b => b.Status == status);
            }

            if (!string.IsNullOrWhiteSpace(category))
            {
                query = query.Where(b => b.Category == category);
            }

            ViewBag.Search = search;
            ViewBag.Status = status;
            ViewBag.Category = category;

            ViewBag.Categories = await _context.Blogs
                .AsNoTracking()
                .Where(b => b.EmployeeId ==
                    HttpContext.Session.GetInt32("UserId") &&
                    b.Category != null &&
                    b.Category != "")
                .Select(b => b.Category!)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            var blogs = await query
                .OrderByDescending(b => b.CreatedAt)
                .ToListAsync();

            return View(blogs);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new Blog
            {
                Status = "draft",
                IsFeatured = false,
                ViewCount = 0,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            Blog blog,
            IFormFile? imageFile)
        {
            ValidateBlog(blog);

            if (imageFile != null && imageFile.Length > 0)
            {
                if (!ValidateImage(imageFile))
                {
                    ModelState.AddModelError(
                        "imageFile",
                        "Ảnh không hợp lệ. Chỉ chấp nhận JPG, JPEG, PNG, WEBP và tối đa 5MB!");
                }
            }

            if (!ModelState.IsValid)
                return View(blog);

            var employeeId = HttpContext.Session.GetInt32("UserId");

            if (employeeId == null)
            {
                TempData["Error"] =
                    "Không xác định được tài khoản nhân viên!";

                return RedirectToAction(nameof(Index));
            }

            blog.Title = blog.Title.Trim();
            blog.Summary = blog.Summary?.Trim();
            blog.Category = blog.Category?.Trim();

            blog.Slug = await GenerateUniqueSlug(blog.Title);

            blog.EmployeeId = employeeId.Value;
            blog.ViewCount = 0;
            blog.CreatedAt = DateTime.Now;
            blog.UpdatedAt = DateTime.Now;

            if (blog.Status == "published" &&
                blog.PublishedAt == null)
            {
                blog.PublishedAt = DateTime.Now;
            }

            if (imageFile != null && imageFile.Length > 0)
            {
                blog.Thumbnail = await UploadImage(imageFile);
            }

            _context.Blogs.Add(blog);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Thêm bài viết thành công!";

            return RedirectToAction(nameof(Index));
        }

        // CHỈNH SỬA BLOG - GET
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var employeeId = HttpContext.Session.GetInt32("UserId");

            var blog = await _context.Blogs
                .FirstOrDefaultAsync(b =>
                    b.Id == id &&
                    b.EmployeeId == employeeId);

            if (blog == null)
                return NotFound();

            return View(blog);
        }

        // CHỈNH SỬA BLOG - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            Blog blog,
            IFormFile? imageFile)
        {
            var employeeId = HttpContext.Session.GetInt32("UserId");

            var existingBlog = await _context.Blogs
                .FirstOrDefaultAsync(b =>
                    b.Id == id &&
                    b.EmployeeId == employeeId);

            if (existingBlog == null)
                return NotFound();

            ValidateBlog(blog);

            if (imageFile != null && imageFile.Length > 0)
            {
                if (!ValidateImage(imageFile))
                {
                    ModelState.AddModelError(
                        "imageFile",
                        "Ảnh không hợp lệ. Chỉ chấp nhận JPG, JPEG, PNG, WEBP và tối đa 5MB!");
                }
            }

            if (!ModelState.IsValid)
            {
                blog.Id = id;
                blog.Thumbnail = existingBlog.Thumbnail;
                blog.EmployeeId = existingBlog.EmployeeId;
                blog.CreatedAt = existingBlog.CreatedAt;
                blog.ViewCount = existingBlog.ViewCount;
                blog.Slug = existingBlog.Slug;

                return View(blog);
            }

            existingBlog.Title = blog.Title.Trim();
            existingBlog.Summary = blog.Summary?.Trim();
            existingBlog.Content = blog.Content;
            existingBlog.Category = blog.Category?.Trim();
            existingBlog.IsFeatured = blog.IsFeatured;
            existingBlog.Status = blog.Status;
            existingBlog.UpdatedAt = DateTime.Now;

            if (existingBlog.Status == "published" &&
                existingBlog.PublishedAt == null)
            {
                existingBlog.PublishedAt = DateTime.Now;
            }

            if (existingBlog.Status != "published")
            {
                existingBlog.PublishedAt = null;
            }

            // Cập nhật slug nếu tiêu đề thay đổi
            if (!string.Equals(
                existingBlog.Title,
                blog.Title.Trim(),
                StringComparison.Ordinal))
            {
                existingBlog.Slug =
                    await GenerateUniqueSlug(blog.Title, id);
            }

            if (imageFile != null && imageFile.Length > 0)
            {
                string? oldImage = existingBlog.Thumbnail;

                existingBlog.Thumbnail =
                    await UploadImage(imageFile);

                await _context.SaveChangesAsync();

                DeleteImage(oldImage);

                TempData["Success"] =
                    "Cập nhật bài viết và hình ảnh thành công!";

                return RedirectToAction(nameof(Index));
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật bài viết thành công!";

            return RedirectToAction(nameof(Index));
        }

        // XÓA BLOG
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var employeeId = HttpContext.Session.GetInt32("UserId");

            var blog = await _context.Blogs
                .FirstOrDefaultAsync(b =>
                    b.Id == id &&
                    b.EmployeeId == employeeId);

            if (blog == null)
            {
                TempData["Error"] = "Không tìm thấy bài viết!";

                return RedirectToAction(nameof(Index));
            }

            string? image = blog.Thumbnail;

            _context.Blogs.Remove(blog);

            await _context.SaveChangesAsync();

            DeleteImage(image);

            TempData["Success"] = "Xóa bài viết thành công!";

            return RedirectToAction(nameof(Index));
        }

        // XEM CHI TIẾT BLOG TRONG KHU VỰC NHÂN VIÊN
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var employeeId = HttpContext.Session.GetInt32("UserId");

            var blog = await _context.Blogs
                .AsNoTracking()
                .FirstOrDefaultAsync(b =>
                    b.Id == id &&
                    b.EmployeeId == employeeId);

            if (blog == null)
                return NotFound();

            return View(blog);
        }

        // KIỂM TRA DỮ LIỆU BLOG
        private void ValidateBlog(Blog blog)
        {
            if (string.IsNullOrWhiteSpace(blog.Title))
            {
                ModelState.AddModelError(
                    nameof(blog.Title),
                    "Tiêu đề bài viết không được để trống!");
            }
            else if (blog.Title.Trim().Length > 255)
            {
                ModelState.AddModelError(
                    nameof(blog.Title),
                    "Tiêu đề không được vượt quá 255 ký tự!");
            }

            if (!string.IsNullOrWhiteSpace(blog.Summary) &&
                blog.Summary.Trim().Length > 500)
            {
                ModelState.AddModelError(
                    nameof(blog.Summary),
                    "Mô tả ngắn không được vượt quá 500 ký tự!");
            }

            if (!string.IsNullOrWhiteSpace(blog.Category) &&
                blog.Category.Trim().Length > 100)
            {
                ModelState.AddModelError(
                    nameof(blog.Category),
                    "Danh mục không được vượt quá 100 ký tự!");
            }

            var validStatuses = new[] { "draft", "published" };

            if (!validStatuses.Contains(blog.Status))
            {
                ModelState.AddModelError(
                    nameof(blog.Status),
                    "Trạng thái bài viết không hợp lệ!");
            }
        }

        // KIỂM TRA ẢNH
        private bool ValidateImage(IFormFile file)
        {
            string extension = Path.GetExtension(file.FileName)
                .ToLowerInvariant();

            return file.Length > 0 &&
                   file.Length <= MaxFileSize &&
                   _allowedExtensions.Contains(extension);
        }

        // UPLOAD ẢNH
        private async Task<string> UploadImage(IFormFile file)
        {
            string folder = Path.Combine(
                _environment.WebRootPath,
                "img",
                "blogs");

            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string extension = Path.GetExtension(file.FileName)
                .ToLowerInvariant();

            string fileName =
                $"blog_{Guid.NewGuid():N}{extension}";

            string filePath = Path.Combine(folder, fileName);

            using (var stream = new FileStream(
                filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return "/img/blogs/" + fileName;
        }

        private void DeleteImage(string? imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
                return;

            string fileName = Path.GetFileName(imagePath);

            string fullPath = Path.Combine(
                _environment.WebRootPath,
                "img",
                "blogs",
                fileName);

            if (System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
            }
        }

        private async Task<string> GenerateUniqueSlug(
            string title,
            int? excludeId = null)
        {
            string slug = RemoveVietnamese(title);

            slug = Regex.Replace(slug, @"[^a-zA-Z0-9\s-]", "");
            slug = Regex.Replace(slug, @"\s+", "-");
            slug = Regex.Replace(slug, @"-+", "-");
            slug = slug.Trim('-').ToLowerInvariant();

            if (string.IsNullOrWhiteSpace(slug))
            {
                slug = "bai-viet";
            }

            string result = slug;
            int count = 1;

            while (await _context.Blogs.AnyAsync(b =>
                b.Slug == result &&
                (!excludeId.HasValue || b.Id != excludeId.Value)))
            {
                result = $"{slug}-{count}";
                count++;
            }

            return result;
        }

        private static string RemoveVietnamese(string text)
        {
            string normalized = text.Normalize(NormalizationForm.FormD);

            var builder = new StringBuilder();

            foreach (char c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) !=
                    UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(c);
                }
            }

            return builder.ToString()
                .Normalize(NormalizationForm.FormC)
                .Replace('đ', 'd')
                .Replace('Đ', 'D');
        }
    }
}
