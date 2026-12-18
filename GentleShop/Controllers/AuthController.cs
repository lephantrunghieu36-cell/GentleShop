using GentleShop.Models;
using GentleShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Controllers
{
    public class AuthController : Controller
    {
        private readonly ApplicationDbContext _context;

        private const int CustomerRole = 0;
        private const int EmployeeRole = 1;
        private const int AdminRole = 2;

        public AuthController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public IActionResult Login()
        {
            if (HttpContext.Session.GetInt32("UserId") != null)
            {
                return RedirectByRole(
                    HttpContext.Session.GetInt32("Role") ?? CustomerRole
                );
            }

            return View(new LoginViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            string login = model.UsernameOrEmail.Trim();

            var user = await _context.Users
                .FirstOrDefaultAsync(u =>
                    u.Email == login || u.Username == login);

            if (user == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Email hoặc tên đăng nhập không chính xác!"
                );

                return View(model);
            }

            if (!user.Status)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Tài khoản của bạn đã bị khóa!"
                );

                return View(model);
            }

            bool isPasswordValid = BCrypt.Net.BCrypt.Verify(
                model.Password,
                user.Password
            );

            if (!isPasswordValid)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Mật khẩu không chính xác."
                );

                return View(model);
            }

            HttpContext.Session.Clear();

            HttpContext.Session.SetInt32("UserId", user.Id);
            HttpContext.Session.SetString("Username", user.Username);
            HttpContext.Session.SetString("FullName", user.FullName);
            HttpContext.Session.SetString("Email", user.Email);
            HttpContext.Session.SetInt32("Role", user.Role);

            return RedirectByRole(user.Role);
        }

        private IActionResult RedirectByRole(int role)
        {
            switch (role)
            {
                case EmployeeRole:
                    return RedirectToAction("Index", "Employee");

                case AdminRole:
                    return RedirectToAction("Index", "Admin");

                case CustomerRole:
                    return RedirectToAction("Index", "Home");

                default:
                    HttpContext.Session.Clear();
                    return RedirectToAction("Login");
            }
        }

        [HttpGet]
        public IActionResult Register()
        {
            if (HttpContext.Session.GetInt32("UserId") != null)
            {
                return RedirectToAction("Index", "Home");
            }

            return View(new RegisterViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            string username = model.Username.Trim();
            string email = model.Email.Trim();

            bool usernameExists = await _context.Users
                .AnyAsync(u => u.Username == username);

            if (usernameExists)
            {
                ModelState.AddModelError(
                    nameof(model.Username),
                    "Tên đăng nhập đã được sử dụng!"
                );
            }

            bool emailExists = await _context.Users
                .AnyAsync(u => u.Email == email);

            if (emailExists)
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "Email này đã được đăng ký!"
                );
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            string hashedPassword = BCrypt.Net.BCrypt.HashPassword(
                model.Password
            );

            var user = new User
            {
                Username = username,
                FullName = model.FullName.Trim(),
                Email = email,
                Phone = model.Phone?.Trim(),
                Address = model.Address?.Trim(),
                Password = hashedPassword,
                Role = 0,
                Status = true,
                CreatedAt = DateTime.Now
            };

            _context.Users.Add(user);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Đăng ký tài khoản thành công! Vui lòng đăng nhập!";

            return RedirectToAction("Login", "Auth");
        }

        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == userId.Value);

            if (user == null)
            {
                HttpContext.Session.Clear();
                return RedirectToAction("Login", "Auth");
            }

            var model = new ProfileViewModel
            {
                FullName = user.FullName,
                Email = user.Email,
                Phone = user.Phone,
                Address = user.Address
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ProfileViewModel model)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == userId.Value);

            if (user == null)
            {
                HttpContext.Session.Clear();
                return RedirectToAction("Login", "Auth");
            }

            string email = model.Email.Trim();

            bool emailExists = await _context.Users
                .AnyAsync(u => u.Email == email && u.Id != userId.Value);

            if (emailExists)
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "Email này đã được sử dụng bởi tài khoản khác."
                );

                return View(model);
            }

            user.FullName = model.FullName.Trim();
            user.Email = email;
            user.Phone = model.Phone?.Trim();
            user.Address = model.Address?.Trim();

            await _context.SaveChangesAsync();

            HttpContext.Session.SetString("FullName", user.FullName);
            HttpContext.Session.SetString("Email", user.Email);

            TempData["SuccessMessage"] = "Cập nhật thông tin cá nhân thành công!";

            return RedirectToAction(nameof(Profile));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            if (!ModelState.IsValid)
            {
                TempData["PasswordError"] =
                    ModelState.Values
                        .SelectMany(v => v.Errors)
                        .Select(e => e.ErrorMessage)
                        .FirstOrDefault() ?? "Thông tin mật khẩu không hợp lệ.";

                return RedirectToAction(nameof(Profile));
            }

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == userId.Value);

            if (user == null)
            {
                HttpContext.Session.Clear();
                return RedirectToAction("Login", "Auth");
            }

            bool isCurrentPasswordValid = BCrypt.Net.BCrypt.Verify(
                model.CurrentPassword,
                user.Password
            );

            if (!isCurrentPasswordValid)
            {
                TempData["PasswordError"] = "Mật khẩu hiện tại không chính xác.";
                return RedirectToAction(nameof(Profile));
            }

            bool isSamePassword = BCrypt.Net.BCrypt.Verify(
                model.NewPassword,
                user.Password
            );

            if (isSamePassword)
            {
                TempData["PasswordError"] =
                    "Mật khẩu mới phải khác mật khẩu hiện tại.";

                return RedirectToAction(nameof(Profile));
            }

            user.Password = BCrypt.Net.BCrypt.HashPassword(model.NewPassword);

            await _context.SaveChangesAsync();

            TempData["PasswordSuccess"] = "Đổi mật khẩu thành công!";

            return RedirectToAction(nameof(Profile));
        }

        [HttpPost]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();

            return RedirectToAction("Index", "Home");
        }
    }
}