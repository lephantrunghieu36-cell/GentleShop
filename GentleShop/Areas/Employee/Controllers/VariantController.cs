using GentleShop.Data;
using GentleShop.Filters;
using GentleShop.Models;
using GentleShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Areas.Employee.Controllers
{
    [Area("Employee")]
    [SessionAuthorize(1)]

    public class VariantController : Controller
    {
        private readonly ApplicationDbContext _context;

        public VariantController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(
            string? keyword,
            string? status,
            int? warehouseId)
        {
            var query = _context.ProductVariants
                .Include(v => v.Product)
                    .ThenInclude(p => p!.Brand)
                .Include(v => v.Product)
                    .ThenInclude(p => p!.Category)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                keyword = keyword.Trim();

                query = query.Where(v =>
                    v.Product!.Name.Contains(keyword) ||
                    (v.Imei != null && v.Imei.Contains(keyword)) ||
                    (v.Variant != null && v.Variant.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(v => v.Status == status);
            }


            var items = await query
                .OrderByDescending(v => v.Id)
                .Select(v => new InventoryIndexViewModel
                {
                    Id = v.Id,
                    ProductName = v.Product!.Name,
                    Thumbnail = v.Product.Thumbnail,
                    BrandName = v.Product.Brand != null
                        ? v.Product.Brand.Name : null,
                    CategoryName = v.Product.Category != null
                        ? v.Product.Category.Name : null,

                    Variant = v.Variant,
                    Imei = v.Imei,

                    ImportPrice = v.ImportPrice,
                    SalePrice = v.SalePrice,

                    Status = v.Status,

                    WarrantyStart = v.WarrantyStart,
                    WarrantyEnd = v.WarrantyEnd
                })
                .ToListAsync();

            ViewBag.Keyword = keyword;
            ViewBag.Status = status;
          

            ViewBag.TotalItems = await _context.ProductVariants.CountAsync();
            ViewBag.AvailableItems = await _context.ProductVariants
                .CountAsync(v => v.Status == "available");
            ViewBag.SoldItems = await _context.ProductVariants
                .CountAsync(v => v.Status == "sold");

            return View(items);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Auth", new { area = "" });

            await LoadDropdowns();

            var model = new ImportCreateViewModel
            {
                Details = new List<ImportCreateDetailViewModel>
                {
                    new()
                    {
                        WarrantyStart = DateTime.Today,
                        WarrantyEnd = DateTime.Today.AddYears(1)
                    }
                }
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ImportCreateViewModel model)
        {
            var employeeId = HttpContext.Session.GetInt32("UserId");

            if (employeeId == null)
                return RedirectToAction("Login", "Auth", new { area = "" });

            if (model.Details == null || !model.Details.Any())
            {
                ModelState.AddModelError("", "Phiếu nhập phải có ít nhất một sản phẩm.");
            }

            if (model.SupplierId.HasValue &&
                !await _context.Suppliers.AnyAsync(x => x.Id == model.SupplierId.Value))
            {
                ModelState.AddModelError(nameof(model.SupplierId), "Nhà cung cấp không tồn tại.");
            }

            if (model.Details != null)
            {
                for (int i = 0; i < model.Details.Count; i++)
                {
                    var detail = model.Details[i];

                    if (!detail.ProductId.HasValue ||
                        !await _context.Products.AnyAsync(p =>
                            p.Id == detail.ProductId.Value &&
                            p.Status == "active"))
                    {
                        ModelState.AddModelError(
                            $"Details[{i}].ProductId",
                            "Sản phẩm không tồn tại hoặc đã ngừng kinh doanh.");
                    }

                    if (detail.WarrantyStart.HasValue &&
                        detail.WarrantyEnd.HasValue &&
                        detail.WarrantyEnd < detail.WarrantyStart)
                    {
                        ModelState.AddModelError(
                            $"Details[{i}].WarrantyEnd",
                            "Ngày kết thúc bảo hành phải sau ngày bắt đầu.");
                    }

                    if (!string.IsNullOrWhiteSpace(detail.Imei))
                    {
                        string imei = detail.Imei.Trim();

                        bool duplicatedInForm = model.Details
                            .Where((x, index) => index != i)
                            .Any(x => x.Imei.Trim() == imei);

                        bool duplicatedInDatabase = await _context.ProductVariants
                            .AnyAsync(v => v.Imei == imei);

                        if (duplicatedInForm || duplicatedInDatabase)
                        {
                            ModelState.AddModelError(
                                $"Details[{i}].Imei",
                                "IMEI đã tồn tại trong hệ thống hoặc bị trùng trong phiếu nhập!");
                        }
                    }
                }
            }

            if (!ModelState.IsValid)
            {
                await LoadDropdowns();
                return View(model);
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var import = new Import
                {
                    Code = $"PN-{DateTime.Now:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4].ToUpper()}",
                    SupplierId = model.SupplierId!.Value,
                    EmployeeId = employeeId.Value,
                    Status = "completed",
                    Note = model.Note?.Trim(),
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now,
                    TotalPrice = 0
                };

                _context.Imports.Add(import);
                await _context.SaveChangesAsync();

                decimal totalPrice = 0;

                foreach (var detail in model.Details)
                {
                    decimal subtotal = detail.ImportPrice;
                    totalPrice += subtotal;

                    var variant = new ProductVariant
                    {
                        ProductId = detail.ProductId!.Value,
                        ImportPrice = detail.ImportPrice,
                        SalePrice = detail.SalePrice,
                        Variant = detail.Variant?.Trim(),
                        Imei = detail.Imei.Trim(),
                        WarrantyStart = detail.WarrantyStart,
                        WarrantyEnd = detail.WarrantyEnd,
                        Status = "available"
                    };

                    _context.ProductVariants.Add(variant);
                    await _context.SaveChangesAsync();

                    var importDetail = new ImportDetail
                    {
                        ImportId = import.Id,
                        ProductVariantId = variant.Id,
                        ImportPrice = detail.ImportPrice,
                        Imei = detail.Imei.Trim(),
                        Subtotal = subtotal,
                        WarrantyStart = detail.WarrantyStart,
                        WarrantyEnd = detail.WarrantyEnd
                    };

                    _context.ImportDetails.Add(importDetail);
                }

                import.TotalPrice = totalPrice;
                import.UpdatedAt = DateTime.Now;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] =
                    $"Tạo phiếu nhập {import.Code} thành công. Tổng tiền: {totalPrice:N0}đ.";

                return RedirectToAction(nameof(Index));
            }
            catch
            {
                await transaction.RollbackAsync();

                ModelState.AddModelError(
                    "",
                    "Đã xảy ra lỗi khi tạo phiếu nhập. Vui lòng kiểm tra lại dữ liệu.");

                await LoadDropdowns();
                return View(model);
            }
        }

        private async Task LoadDropdowns()
        {
            ViewBag.Suppliers = new SelectList(
                await _context.Suppliers
                    .OrderBy(s => s.Name)
                    .ToListAsync(),
                "Id",
                "Name");

            ViewBag.Products = await _context.Products
                .Where(p => p.Status == "active")
                .OrderBy(p => p.Name)
                .Select(p => new
                {
                    p.Id,
                    p.Name
                })
                .ToListAsync();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateSalePrice(int id, decimal salePrice)
        {
            if (HttpContext.Session.GetInt32("UserId") == null ||
                HttpContext.Session.GetInt32("Role") != 1)
            {
                return Unauthorized();
            }

            if (salePrice <= 0)
            {
                TempData["Error"] = "Giá bán phải lớn hơn 0!";
                return RedirectToAction(nameof(Index));
            }

            var variant = await _context.ProductVariants.FindAsync(id);

            if (variant == null)
            {
                return NotFound();
            }

            variant.SalePrice = salePrice;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật giá bán thành công!";

            return RedirectToAction(nameof(Index));
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateImei(int id, string? imei)
        {
            if (HttpContext.Session.GetInt32("UserId") == null ||
                HttpContext.Session.GetInt32("Role") != 1)
            {
                return Unauthorized();
            }

            imei = imei?.Trim();

            if (string.IsNullOrWhiteSpace(imei))
            {
                TempData["Error"] = "IMEI không được để trống!";
                return RedirectToAction(nameof(Index));
            }

            if (imei.Length > 255)
            {
                TempData["Error"] = "IMEI không được vượt quá 255 ký tự!";
                return RedirectToAction(nameof(Index));
            }

            var variant = await _context.ProductVariants.FindAsync(id);

            if (variant == null)
            {
                return NotFound();
            }

            bool imeiExists = await _context.ProductVariants
                .AnyAsync(v => v.Imei == imei && v.Id != id);

            if (imeiExists)
            {
                TempData["Error"] = "IMEI này đã tồn tại trong hệ thống!";
                return RedirectToAction(nameof(Index));
            }

            variant.Imei = imei;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật IMEI biến thể thành công!";

            return RedirectToAction(nameof(Index));
        }


        [HttpGet]
        public async Task<IActionResult> List()
        {
            var query = _context.Imports
                .AsNoTracking()
                .Include(i => i.Supplier)
                .Include(i => i.Employee)
                .AsQueryable();

            var imports = await query
                .OrderByDescending(i => i.CreatedAt)
                .ToListAsync();

            return View(imports);
        }


        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var import = await _context.Imports
                .AsNoTracking()
                .Include(i => i.Supplier)
                .Include(i => i.Employee)
                .Include(i => i.ImportDetails)
                    .ThenInclude(d => d.ProductVariant)
                        .ThenInclude(v => v!.Product)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (import == null)
            {
                TempData["Error"] = "Không tìm thấy phiếu nhập!";
                return RedirectToAction(nameof(List));
            }

            return View(import);
        }
    }
}