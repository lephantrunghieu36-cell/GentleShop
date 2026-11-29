using System.ComponentModel.DataAnnotations;

namespace GentleShop.ViewModels
{
    public class ImportCreateViewModel
    {
        [Required(ErrorMessage = "Vui lòng chọn nhà cung cấp.")]
        public int? SupplierId { get; set; }

        [StringLength(1000)]
        public string? Note { get; set; }

        public List<ImportCreateDetailViewModel> Details { get; set; } = new();
    }

    public class ImportCreateDetailViewModel
    {
        [Required(ErrorMessage = "Vui lòng chọn sản phẩm.")]
        public int? ProductId { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập IMEI.")]
        [StringLength(255)]
        public string Imei { get; set; } = string.Empty;

        [StringLength(255)]
        public string? Variant { get; set; }

        [Range(typeof(decimal), "0.01", "9999999999",
            ErrorMessage = "Giá nhập phải lớn hơn 0.")]
        public decimal ImportPrice { get; set; }

        [Range(typeof(decimal), "0", "9999999999",
            ErrorMessage = "Giá bán không hợp lệ.")]
        public decimal SalePrice { get; set; }

        public DateTime? WarrantyStart { get; set; }

        public DateTime? WarrantyEnd { get; set; }
    }
}