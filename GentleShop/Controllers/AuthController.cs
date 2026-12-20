using GentleShop.Models;
using GentleShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Mail;
using System.Text.Json;

namespace GentleShop.Controllers
{
    public class AuthController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;

        private const int CustomerRole = 0;
        private const int EmployeeRole = 1;
        private const int AdminRole = 2;

        public AuthController(
    ApplicationDbContext context,
    IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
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
                return View(model);

            string username = model.Username.Trim();
            string email = model.Email.Trim();

            bool usernameExists = await _context.Users
                .AnyAsync(u => u.Username == username);

            bool emailExists = await _context.Users
                .AnyAsync(u => u.Email == email);

            if (usernameExists)
            {
                ModelState.AddModelError(
                    nameof(model.Username),
                    "Tên đăng nhập đã được sử dụng!"
                );
            }

            if (emailExists)
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "Email này đã được đăng ký!"
                );
            }

            if (!ModelState.IsValid)
                return View(model);

            // Hash mật khẩu trước khi lưu tạm
            var regUser = new
            {
                Username = username,
                FullName = model.FullName.Trim(),
                Email = email,
                Phone = model.Phone?.Trim(),
                Address = model.Address?.Trim(),
                Password = BCrypt.Net.BCrypt.HashPassword(model.Password)
            };

            // Lưu thông tin đăng ký vào Session
            HttpContext.Session.SetString(
                "RegUser",
                JsonSerializer.Serialize(regUser)
            );

            // Tạo OTP 6 chữ số
            string otp = Random.Shared.Next(100000, 1000000).ToString();

            HttpContext.Session.SetString("RegOtp", otp);

            HttpContext.Session.SetString(
                "RegOtpExpiry",
                DateTime.UtcNow.AddMinutes(5).ToString("O")
            );

            try
            {
                await SendOtpEmail(email, otp);

                TempData["OtpMessage"] =
                    "Mã xác thực đã được gửi đến email của bạn.";

                return RedirectToAction(nameof(VerifyOtp));
            }
            catch
            {
                HttpContext.Session.Remove("RegUser");
                HttpContext.Session.Remove("RegOtp");
                HttpContext.Session.Remove("RegOtpExpiry");

                ModelState.AddModelError(
                    "",
                    "Không thể gửi mã OTP. Vui lòng kiểm tra email và thử lại."
                );

                return View(model);
            }
        }

        private async Task SendOtpEmail(string email, string otp)
        {
            var senderEmail = _configuration["EmailSettings:SenderEmail"];
            var password = _configuration["EmailSettings:Password"];
            var host = _configuration["EmailSettings:Host"];
            var port = int.Parse(_configuration["EmailSettings:Port"] ?? "587");
            var senderName = _configuration["EmailSettings:SenderName"] ?? "GentleShop";

            using var message = new MailMessage();

            message.From = new MailAddress(senderEmail!, senderName);
            message.To.Add(email);
            message.Subject = "Mã xác thực đăng ký tài khoản GentleShop";

            message.Body = $@"
        <div style='font-family:Arial,sans-serif;padding:25px;background:#f8fafc'>
            <div style='max-width:500px;margin:auto;background:white;padding:30px;border-radius:15px'>
                <h2 style='color:#4f46e5'>GentleShop</h2>
                <h3>Xác thực tài khoản</h3>
                <p>Xin chào,</p>
                <p>Mã OTP xác thực đăng ký tài khoản của bạn là:</p>
                <div style='font-size:32px;font-weight:bold;letter-spacing:10px;
                            color:#4f46e5;padding:20px;text-align:center;
                            background:#eef2ff;border-radius:10px'>
                    {otp}
                </div>
                <p>Mã OTP có hiệu lực trong <b>5 phút</b>.</p>
                <p>Vui lòng không chia sẻ mã này với bất kỳ ai.</p>
                <p>Trân trọng,<br/>GentleShop</p>
            </div>
        </div>";

            message.IsBodyHtml = true;

            using var smtp = new SmtpClient(host, port)
            {
                Credentials = new NetworkCredential(senderEmail, password),
                EnableSsl = true
            };

            await smtp.SendMailAsync(message);
        }

        [HttpGet]
        public IActionResult VerifyOtp()
        {
            var regUser = HttpContext.Session.GetString("RegUser");

            if (string.IsNullOrEmpty(regUser))
                return RedirectToAction(nameof(Register));

            return View(new VerifyOtpViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyOtp(VerifyOtpViewModel model)
        {
            var regUserJson = HttpContext.Session.GetString("RegUser");
            var savedOtp = HttpContext.Session.GetString("RegOtp");
            var expiryString = HttpContext.Session.GetString("RegOtpExpiry");

            if (string.IsNullOrEmpty(regUserJson) ||
                string.IsNullOrEmpty(savedOtp) ||
                string.IsNullOrEmpty(expiryString))
            {
                TempData["ErrorMessage"] = "Phiên đăng ký đã hết hạn. Vui lòng đăng ký lại.";
                return RedirectToAction(nameof(Register));
            }

            if (!DateTime.TryParse(
                expiryString,
                null,
                System.Globalization.DateTimeStyles.RoundtripKind,
                out DateTime expiry))
            {
                return RedirectToAction(nameof(Register));
            }

            if (DateTime.UtcNow > expiry)
            {
                ModelState.AddModelError("", "Mã OTP đã hết hạn. Vui lòng đăng ký lại.");
                return View(model);
            }

            if (!ModelState.IsValid)
                return View(model);

            if (!string.Equals(model.Otp, savedOtp, StringComparison.Ordinal))
            {
                ModelState.AddModelError("", "Mã OTP không chính xác!");
                return View(model);
            }

            var regUser = JsonSerializer.Deserialize<RegisterSessionModel>(
                regUserJson
            );

            if (regUser == null)
                return RedirectToAction(nameof(Register));

            bool usernameExists = await _context.Users
                .AnyAsync(u => u.Username == regUser.Username);

            bool emailExists = await _context.Users
                .AnyAsync(u => u.Email == regUser.Email);

            if (usernameExists || emailExists)
            {
                ModelState.AddModelError(
                    "",
                    "Tên đăng nhập hoặc email đã được sử dụng. Vui lòng đăng ký lại."
                );

                return View(model);
            }

            var user = new User
            {
                Username = regUser.Username,
                FullName = regUser.FullName,
                Email = regUser.Email,
                Phone = regUser.Phone,
                Address = regUser.Address,
                Password = regUser.Password,
                Role = 0,
                Status = true,
                CreatedAt = DateTime.Now
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            HttpContext.Session.Remove("RegUser");
            HttpContext.Session.Remove("RegOtp");
            HttpContext.Session.Remove("RegOtpExpiry");

            TempData["SuccessMessage"] =
                "Xác thực email và đăng ký tài khoản thành công! Vui lòng đăng nhập.";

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

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            string email = model.Email.Trim();

            var user = await _context.Users
                .FirstOrDefaultAsync(u =>
                    u.Email == email && u.Status);

            if (user == null)
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "Email không tồn tại hoặc tài khoản không khả dụng."
                );

                return View(model);
            }

            string otp = Random.Shared.Next(100000, 1000000).ToString();

            HttpContext.Session.Remove("ForgotOtpVerified");

            HttpContext.Session.SetString("ForgotEmail", email);
            HttpContext.Session.SetString("ForgotOtp", otp);

            HttpContext.Session.SetString(
                "ForgotOtpExpiry",
                DateTime.UtcNow.AddMinutes(5).ToString("O")
            );

            HttpContext.Session.SetInt32("ForgotOtpAttempts", 0);

            try
            {
                await SendOtpEmail(email, otp);

                TempData["OtpMessage"] =
                    "Mã OTP đặt lại mật khẩu đã được gửi đến email của bạn.";

                return RedirectToAction(nameof(VerifyForgotOtp));
            }
            catch
            {
                HttpContext.Session.Remove("ForgotEmail");
                HttpContext.Session.Remove("ForgotOtp");
                HttpContext.Session.Remove("ForgotOtpExpiry");
                HttpContext.Session.Remove("ForgotOtpAttempts");

                ModelState.AddModelError(
                    "",
                    "Không thể gửi OTP. Vui lòng thử lại sau."
                );

                return View(model);
            }
        }

        [HttpGet]
        public IActionResult VerifyForgotOtp()
        {
            if (string.IsNullOrEmpty(
                HttpContext.Session.GetString("ForgotEmail")))
            {
                return RedirectToAction(nameof(ForgotPassword));
            }

            return View(new VerifyForgotOtpViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyForgotOtp(
    VerifyForgotOtpViewModel model)
        {
            var email = HttpContext.Session.GetString("ForgotEmail");
            var savedOtp = HttpContext.Session.GetString("ForgotOtp");
            var expiryString = HttpContext.Session.GetString("ForgotOtpExpiry");

            if (string.IsNullOrEmpty(email) ||
                string.IsNullOrEmpty(savedOtp) ||
                string.IsNullOrEmpty(expiryString))
            {
                return RedirectToAction(nameof(ForgotPassword));
            }

            if (!DateTime.TryParse(
                expiryString,
                null,
                System.Globalization.DateTimeStyles.RoundtripKind,
                out DateTime expiry))
            {
                return RedirectToAction(nameof(ForgotPassword));
            }

            if (DateTime.UtcNow > expiry)
            {
                ModelState.AddModelError(
                    "",
                    "Mã OTP đã hết hạn. Vui lòng thực hiện lại."
                );

                return View(model);
            }

            if (!ModelState.IsValid)
                return View(model);

            int attempts = HttpContext.Session.GetInt32(
                "ForgotOtpAttempts") ?? 0;

            if (attempts >= 5)
            {
                HttpContext.Session.Remove("ForgotOtp");
                HttpContext.Session.Remove("ForgotOtpExpiry");
                HttpContext.Session.Remove("ForgotEmail");
                HttpContext.Session.Remove("ForgotOtpAttempts");

                TempData["ErrorMessage"] =
                    "Bạn đã nhập sai OTP quá 5 lần. Vui lòng thực hiện lại.";

                return RedirectToAction(nameof(ForgotPassword));
            }

            if (!string.Equals(model.Otp, savedOtp, StringComparison.Ordinal))
            {
                attempts++;

                HttpContext.Session.SetInt32(
                    "ForgotOtpAttempts", attempts);

                ModelState.AddModelError(
                    "",
                    $"Mã OTP không chính xác. Bạn còn {5 - attempts} lần thử."
                );

                return View(model);
            }

            HttpContext.Session.SetString(
                "ForgotOtpVerified", "true");

            HttpContext.Session.Remove("ForgotOtp");
            HttpContext.Session.Remove("ForgotOtpExpiry");
            HttpContext.Session.Remove("ForgotOtpAttempts");

            return RedirectToAction(nameof(ResetPassword));
        }

        [HttpGet]
        public IActionResult ResetPassword()
        {
            var verified = HttpContext.Session.GetString(
                "ForgotOtpVerified");

            var email = HttpContext.Session.GetString("ForgotEmail");

            if (verified != "true" || string.IsNullOrEmpty(email))
            {
                return RedirectToAction(nameof(ForgotPassword));
            }

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(
    ResetPasswordViewModel model)
        {
            var verified = HttpContext.Session.GetString(
                "ForgotOtpVerified");

            var email = HttpContext.Session.GetString("ForgotEmail");

            if (verified != "true" || string.IsNullOrEmpty(email))
            {
                return RedirectToAction(nameof(ForgotPassword));
            }

            if (!ModelState.IsValid)
                return View(model);

            var user = await _context.Users
                .FirstOrDefaultAsync(u =>
                    u.Email == email && u.Status);

            if (user == null)
            {
                HttpContext.Session.Remove("ForgotOtpVerified");
                HttpContext.Session.Remove("ForgotEmail");

                TempData["ErrorMessage"] =
                    "Tài khoản không còn khả dụng.";

                return RedirectToAction(nameof(ForgotPassword));
            }

            user.Password = BCrypt.Net.BCrypt.HashPassword(
                model.NewPassword);

            await _context.SaveChangesAsync();

            HttpContext.Session.Remove("ForgotEmail");
            HttpContext.Session.Remove("ForgotOtp");
            HttpContext.Session.Remove("ForgotOtpExpiry");
            HttpContext.Session.Remove("ForgotOtpAttempts");
            HttpContext.Session.Remove("ForgotOtpVerified");

            TempData["SuccessMessage"] =
                "Đặt lại mật khẩu thành công! Vui lòng đăng nhập.";

            return RedirectToAction("Login", "Auth");
        }
    }
}