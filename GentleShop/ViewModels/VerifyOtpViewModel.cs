using System.ComponentModel.DataAnnotations;

namespace GentleShop.ViewModels
{
    public class VerifyOtpViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập mã OTP.")]
        [RegularExpression(@"^\d{6}$",
            ErrorMessage = "Mã OTP phải gồm đúng 6 chữ số.")]
        public string Otp { get; set; } = string.Empty;
    }
}