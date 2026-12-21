
using GentleShop.Filters;
using GentleShop.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Areas.Employee.Controllers
{
    [Area("Employee")]
    [SessionAuthorize(1)]

    public class VoucherController : Controller
    {
        private readonly ApplicationDbContext _context;

        public VoucherController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string? search, string? status)
        {
            var query = _context.Vouchers.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                query = query.Where(v =>
                    v.Code.Contains(search));
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(v => v.Status == status);
            }

            ViewBag.Search = search;
            ViewBag.Status = status;

            var vouchers = await query
                .OrderByDescending(v => v.CreatedAt)
                .ToListAsync();

            return View(vouchers);
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var voucher = await _context.Vouchers
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == id);

            if (voucher == null)
                return NotFound();

            return View(voucher);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new Voucher
            {
                StartDate = DateTime.Today,
                EndDate = DateTime.Today.AddDays(7),
                Status = "active",
                Type = "percent",
                Quantity = 1
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Voucher voucher)
        {
            ValidateVoucher(voucher, true);

            if (!ModelState.IsValid)
                return View(voucher);

            voucher.Code = voucher.Code.Trim().ToUpperInvariant();
            voucher.Type = voucher.Type.Trim().ToLowerInvariant();
            voucher.Status = voucher.Status.Trim().ToLowerInvariant();

            voucher.CreatedAt = DateTime.Now;
            voucher.UpdatedAt = DateTime.Now;

            _context.Vouchers.Add(voucher);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Thêm voucher thành công!";

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var voucher = await _context.Vouchers.FindAsync(id);

            if (voucher == null)
                return NotFound();

            return View(voucher);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Voucher voucher)
        {
            var existingVoucher = await _context.Vouchers
                .FirstOrDefaultAsync(v => v.Id == id);

            if (existingVoucher == null)
                return NotFound();

            ValidateVoucher(voucher, false, id);

            if (!ModelState.IsValid)
            {
                voucher.Id = id;
                voucher.CreatedAt = existingVoucher.CreatedAt;

                return View(voucher);
            }

            existingVoucher.Code = voucher.Code.Trim().ToUpperInvariant();
            existingVoucher.DiscountValue = voucher.DiscountValue;
            existingVoucher.Quantity = voucher.Quantity;
            existingVoucher.MinAmount = voucher.MinAmount;
            existingVoucher.StartDate = voucher.StartDate;
            existingVoucher.EndDate = voucher.EndDate;
            existingVoucher.Type = voucher.Type.Trim().ToLowerInvariant();
            existingVoucher.Status = voucher.Status.Trim().ToLowerInvariant();
            existingVoucher.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật voucher thành công!";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var voucher = await _context.Vouchers.FindAsync(id);

            if (voucher == null)
            {
                TempData["Error"] = "Không tìm thấy voucher!";
                return RedirectToAction(nameof(Index));
            }

            if (await _context.Orders.AnyAsync(o => o.VoucherId == id))
            {
                TempData["Error"] =
                    "Không thể xóa voucher đã được sử dụng trong đơn hàng!";

                return RedirectToAction(nameof(Index));
            }

            _context.Vouchers.Remove(voucher);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Xóa voucher thành công!";

            return RedirectToAction(nameof(Index));
        }

        private void ValidateVoucher(
            Voucher voucher,
            bool isCreate,
            int? id = null)
        {
            if (string.IsNullOrWhiteSpace(voucher.Code))
            {
                ModelState.AddModelError(
                    nameof(voucher.Code),
                    "Mã voucher không được để trống!");
            }
            else
            {
                voucher.Code = voucher.Code.Trim().ToUpperInvariant();

                if (voucher.Code.Length > 50)
                {
                    ModelState.AddModelError(
                        nameof(voucher.Code),
                        "Mã voucher không được vượt quá 50 ký tự!");
                }

                if (_context.Vouchers.Any(v =>
                    v.Code == voucher.Code && v.Id != id))
                {
                    ModelState.AddModelError(
                        nameof(voucher.Code),
                        "Mã voucher đã tồn tại!");
                }
            }

            if (voucher.DiscountValue <= 0)
            {
                ModelState.AddModelError(
                    nameof(voucher.DiscountValue),
                    "Giá trị giảm giá phải lớn hơn 0!");
            }

            if (voucher.Quantity <= 0)
            {
                ModelState.AddModelError(
                    nameof(voucher.Quantity),
                    "Số lượng voucher phải lớn hơn 0!");
            }

            if (voucher.MinAmount < 0)
            {
                ModelState.AddModelError(
                    nameof(voucher.MinAmount),
                    "Giá trị đơn hàng tối thiểu không được âm!");
            }

            if (voucher.StartDate == default)
            {
                ModelState.AddModelError(
                    nameof(voucher.StartDate),
                    "Vui lòng chọn ngày bắt đầu!");
            }

            if (voucher.EndDate == default)
            {
                ModelState.AddModelError(
                    nameof(voucher.EndDate),
                    "Vui lòng chọn ngày kết thúc!");
            }
            else if (voucher.StartDate != default &&
                     voucher.EndDate <= voucher.StartDate)
            {
                ModelState.AddModelError(
                    nameof(voucher.EndDate),
                    "Ngày kết thúc phải sau ngày bắt đầu!");
            }

            if (isCreate && voucher.StartDate != default &&
                voucher.StartDate.Date < DateTime.Today)
            {
                ModelState.AddModelError(
                    nameof(voucher.StartDate),
                    "Ngày bắt đầu không được ở trong quá khứ!");
            }

            if (voucher.EndDate != default &&
                voucher.EndDate.Date < DateTime.Today)
            {
                ModelState.AddModelError(
                    nameof(voucher.EndDate),
                    "Ngày kết thúc không được ở trong quá khứ!");
            }

            if (string.IsNullOrWhiteSpace(voucher.Type))
            {
                ModelState.AddModelError(
                    nameof(voucher.Type),
                    "Vui lòng chọn loại voucher!");
            }
            else
            {
                voucher.Type = voucher.Type.Trim().ToLowerInvariant();

                if (voucher.Type != "percent" &&
                    voucher.Type != "fixed")
                {
                    ModelState.AddModelError(
                        nameof(voucher.Type),
                        "Loại voucher không hợp lệ!");
                }

                if (voucher.Type == "percent" &&
                    voucher.DiscountValue > 100)
                {
                    ModelState.AddModelError(
                        nameof(voucher.DiscountValue),
                        "Giảm giá theo phần trăm không được vượt quá 100%!");
                }
            }

            if (string.IsNullOrWhiteSpace(voucher.Status))
            {
                ModelState.AddModelError(
                    nameof(voucher.Status),
                    "Vui lòng chọn trạng thái!");
            }
            else
            {
                voucher.Status = voucher.Status.Trim().ToLowerInvariant();

                if (voucher.Status != "active" &&
                    voucher.Status != "inactive")
                {
                    ModelState.AddModelError(
                        nameof(voucher.Status),
                        "Trạng thái voucher không hợp lệ!");
                }
            }
        }
    }
}
