
using GentleShop.Filters;
using GentleShop.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Areas.Employee.Controllers
{
    [Area("Employee")]
    [SessionAuthorize(1)]

    public class BannerController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;

        private readonly string[] _allowedExtensions =
        {
            ".jpg", ".jpeg", ".png", ".webp"
        };

        private const long MaxFileSize = 5 * 1024 * 1024;
        public BannerController(
            ApplicationDbContext context,
            IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        public async Task<IActionResult> Index(string? search)
        {
            var query = _context.Banners
                .AsNoTracking();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                query = query.Where(b =>
                    b.Title.Contains(search));
            }

            ViewBag.Search = search;

            var banners = await query
                .OrderBy(b => b.CreatedAt)
                .ToListAsync();

            return View(banners);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new Banner
            {
                IsActive = true
            });
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
    Banner banner,
    IFormFile? imageFile)
        {

            try
            {
                ModelState.Remove(nameof(Banner.Image));

                ValidateBanner(banner, true);

                if (imageFile == null || imageFile.Length == 0)
                {
                    ModelState.AddModelError(
                        "imageFile",
                        "Vui lòng chọn ảnh banner!");
                }
                else if (!ValidateImage(imageFile))
                {
                    ModelState.AddModelError(
                        "imageFile",
                        "Ảnh không hợp lệ. Chỉ chấp nhận JPG, JPEG, PNG, WEBP và tối đa 5MB!");
                }

                banner.Title = banner.Title.Trim();
                banner.Subtitle = banner.Subtitle?.Trim();
                banner.Image = await UploadImage(imageFile!);
                banner.CreatedAt = DateTime.Now;
                banner.UpdatedAt = DateTime.Now;

                _context.Banners.Add(banner);

                await _context.SaveChangesAsync();
                TempData["Success"] = "Thêm banner thành công!";

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(
                    "",
                    "Có lỗi xảy ra khi lưu Banner: " + ex.Message);

                return View(banner);
            }
        }


        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var banner = await _context.Banners.FindAsync(id);

            if (banner == null)
                return NotFound();

            return View(banner);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
     int id,
     Banner banner,
     IFormFile? imageFile)
        {
            try
            {
                var existingBanner = await _context.Banners
                    .FirstOrDefaultAsync(b => b.Id == id);

                if (existingBanner == null)
                {
                    return NotFound();
                }


                banner.Image = existingBanner.Image;

                ModelState.Remove(nameof(Banner.Image));

                ValidateBanner(banner, false);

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
                    banner.Id = id;
                    banner.Image = existingBanner.Image;
                    banner.CreatedAt = existingBanner.CreatedAt;

                    return View(banner);
                }

                existingBanner.Title = banner.Title.Trim();
                existingBanner.Subtitle = banner.Subtitle?.Trim();
                existingBanner.IsActive = banner.IsActive;
                existingBanner.UpdatedAt = DateTime.Now;

                if (imageFile != null && imageFile.Length > 0)
                {
                    string? oldImage = existingBanner.Image;
                    string newImage = await UploadImage(imageFile);
                    existingBanner.Image = newImage;

                    await _context.SaveChangesAsync();
                    DeleteImage(oldImage);

                    TempData["Success"] =
                        "Cập nhật banner và hình ảnh thành công!";

                    return RedirectToAction(nameof(Index));
                }

                await _context.SaveChangesAsync();

                TempData["Success"] = "Cập nhật banner thành công!";

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                throw;
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var banner = await _context.Banners.FindAsync(id);

            if (banner == null)
            {
                TempData["Error"] = "Không tìm thấy banner!";

                return RedirectToAction(nameof(Index));
            }

            string? image = banner.Image;

            _context.Banners.Remove(banner);

            await _context.SaveChangesAsync();

            DeleteImage(image);

            TempData["Success"] = "Xóa banner thành công!";

            return RedirectToAction(nameof(Index));
        }

        private void ValidateBanner(
            Banner banner,
            bool isCreate)
        {
            if (string.IsNullOrWhiteSpace(banner.Title))
            {
                ModelState.AddModelError(
                    nameof(banner.Title),
                    "Tiêu đề banner không được để trống!");
            }
            else
            {
                banner.Title = banner.Title.Trim();

                if (banner.Title.Length > 200)
                {
                    ModelState.AddModelError(
                        nameof(banner.Title),
                        "Tiêu đề không được vượt quá 200 ký tự!");
                }
            }

            if (!string.IsNullOrWhiteSpace(banner.Subtitle))
            {
                banner.Subtitle = banner.Subtitle.Trim();

                if (banner.Subtitle.Length > 500)
                {
                    ModelState.AddModelError(
                        nameof(banner.Subtitle),
                        "Mô tả phụ không được vượt quá 500 ký tự!");
                }
            }
        }


        private bool ValidateImage(IFormFile file)
        {
            string extension = Path.GetExtension(file.FileName)
                .ToLowerInvariant();

            return file.Length > 0 &&
                   file.Length <= MaxFileSize &&
                   _allowedExtensions.Contains(extension);
        }

        private async Task<string> UploadImage(IFormFile file)
        {
            string folder = Path.Combine(
                _environment.WebRootPath,
                "img");

            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string extension = Path.GetExtension(file.FileName)
                .ToLowerInvariant();

            string fileName =
                $"banner_{Guid.NewGuid():N}{extension}";

            string filePath = Path.Combine(folder, fileName);

            using (var stream = new FileStream(
                filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return "/img/" + fileName;
        }

        private void DeleteImage(string? imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
                return;

            string fileName = Path.GetFileName(imagePath);

            string fullPath = Path.Combine(
                _environment.WebRootPath,
                "img",
                fileName);

            if (System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
            }
        }
    }
}
