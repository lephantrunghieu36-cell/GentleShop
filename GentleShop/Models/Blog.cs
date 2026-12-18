
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GentleShop.Models
{
    public class Blog
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(255)]
        public string Title { get; set; } = string.Empty;

        [StringLength(255)]
        public string? Slug { get; set; }

        [StringLength(500)]
        public string? Summary { get; set; }

        public string? Content { get; set; }

        public string? Thumbnail { get; set; }

        [StringLength(100)]
        public string? Category { get; set; }

        public bool IsFeatured { get; set; } = false;

        public int ViewCount { get; set; } = 0;

        [Required]
        [StringLength(20)]
        public string Status { get; set; } = "draft";

        public DateTime? PublishedAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        public int EmployeeId { get; set; }

        [ForeignKey(nameof(EmployeeId))]
        public User? Employee { get; set; }
    }
}
