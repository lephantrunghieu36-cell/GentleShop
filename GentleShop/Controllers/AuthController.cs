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
                "Đăng ký tài khoản thành công! Vui lòng đăng nhập.";

            return RedirectToAction("Login", "Auth");
        }

        [HttpPost]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();

            return RedirectToAction("Index", "Home");
        }
    }
}