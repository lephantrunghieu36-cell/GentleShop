using GentleShop.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Areas.Employee.Controllers
{
    [Area("Employee")]
    public class OrderController : Controller
    {
        private readonly ApplicationDbContext _context;

        public OrderController(
            ApplicationDbContext context)
        {
            _context = context;
        }

        private bool IsEmployee()
        {
            return HttpContext.Session.GetInt32("UserId") != null
                && HttpContext.Session.GetInt32("Role") == 1;
        }


        [HttpGet]
        public async Task<IActionResult> Index(
            string? keyword,
            string? status,
            string? paymentMethod,
            string? paymentStatus)
        {
            if (!IsEmployee())
                return RedirectToAction("Login", "Auth",
                    new { area = "" });

            var query = _context.Orders
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                keyword = keyword.Trim();

                query = query.Where(o =>
                    o.Code.Contains(keyword) ||
                    o.FullName.Contains(keyword) ||
                    o.Phone.Contains(keyword));
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                status = status.Trim().ToLower();

                query = query.Where(o =>
                    o.Status.ToLower() == status);
            }

            if (!string.IsNullOrWhiteSpace(paymentMethod))
            {
                paymentMethod = paymentMethod.Trim().ToLower();

                query = query.Where(o =>
                    o.PaymentMethod.ToLower() == paymentMethod);
            }

            if (!string.IsNullOrWhiteSpace(paymentStatus))
            {
                paymentStatus = paymentStatus.Trim().ToLower();

                query = query.Where(o =>
                    o.PaymentStatus.ToLower() == paymentStatus);
            }

            var orders = await query
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();
            ViewBag.TotalOrders = await _context.Orders.CountAsync();

            ViewBag.PendingOrders = await _context.Orders
                .CountAsync(o => o.Status == "pending");

            ViewBag.ShippingOrders = await _context.Orders
                .CountAsync(o => o.Status == "shipping");

            ViewBag.CompletedOrders = await _context.Orders
                .CountAsync(o => o.Status == "completed" ||
                                 o.Status == "delivered");

            ViewBag.Keyword = keyword;
            ViewBag.Status = status;
            ViewBag.PaymentMethod = paymentMethod;
            ViewBag.PaymentStatus = paymentStatus;

            return View(orders);
        }


        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            if (!IsEmployee())
                return RedirectToAction("Login", "Auth",
                    new { area = "" });

            var order = await _context.Orders
                .AsNoTracking()
                .Include(o => o.OrderDetails)
                    .ThenInclude(d => d.ProductVariant)
                        .ThenInclude(v => v.Product)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
                return NotFound();

            return View(order);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeStatus(
            int id,
            string status)
        {
            if (!IsEmployee())
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(status))
            {
                TempData["Error"] = "Trạng thái không hợp lệ.";
                return RedirectToAction(nameof(Details),
                    new { id });
            }

            status = status.Trim().ToLower();

            var validStatuses = new[]
            {
                "confirmed",
                "shipping",
                "completed",
                "cancelled"
            };

            if (!validStatuses.Contains(status))
            {
                TempData["Error"] = "Trạng thái không hợp lệ.";
                return RedirectToAction(nameof(Details),
                    new { id });
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                var order = await _context.Orders
                    .Include(o => o.OrderDetails)
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                    return NotFound();

                var currentStatus =
                    order.Status?.ToLower() ?? "pending";

                bool isAllowed = status switch
                {
                    "confirmed" => currentStatus == "pending",

                    "shipping" => currentStatus == "confirmed",

                    "completed" => currentStatus == "shipping",

                    "cancelled" =>
                        currentStatus == "pending" ||
                        currentStatus == "confirmed",

                    _ => false
                };

                if (!isAllowed)
                {
                    TempData["Error"] =
                        "Không thể chuyển từ trạng thái hiện tại sang trạng thái đã chọn.";

                    return RedirectToAction(nameof(Details),
                        new { id });
                }

                var variantIds = order.OrderDetails
                    .Select(d => d.ProductVariantId)
                    .Distinct()
                    .ToList();

                var variants = await _context.ProductVariants
                    .Where(v => variantIds.Contains(v.Id))
                    .ToListAsync();

                if (status == "completed")
                {
                    if (order.PaymentMethod != "cod" &&
                        order.PaymentStatus?.ToLower() != "paid")
                    {
                        TempData["Error"] =
                            "Đơn hàng trực tuyến chưa được thanh toán thành công.";

                        return RedirectToAction(nameof(Details),
                            new { id });
                    }

                    foreach (var variant in variants)
                    {
                        if (variant.Status != "reserved")
                        {
                            throw new InvalidOperationException(
                                $"Sản phẩm IMEI {variant.Imei} không ở trạng thái reserved.");
                        }

                        variant.Status = "sold";
                    }

                    if (order.PaymentMethod == "cod")
                    {
                        order.PaymentStatus = "paid";
                    }

                    order.ReceivedAt = DateTime.Now;
                }

                if (status == "cancelled")
                {
                    if (order.PaymentStatus?.ToLower() == "paid")
                    {
                        TempData["Error"] =
                            "Đơn hàng đã thanh toán. Cần xử lý hoàn tiền trước khi hủy.";

                        return RedirectToAction(nameof(Details),
                            new { id });
                    }

                    foreach (var variant in variants)
                    {
                        if (variant.Status == "reserved")
                        {
                            variant.Status = "available";
                        }
                    }
                }

                order.Status = status;
                order.UpdatedAt = DateTime.Now;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] =
                    "Cập nhật trạng thái đơn hàng thành công.";

                return RedirectToAction(nameof(Details),
                    new { id });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] =
                    "Không thể cập nhật trạng thái đơn hàng. Vui lòng thử lại.";

                return RedirectToAction(nameof(Details),
                    new { id });
            }
        }
    }
}
