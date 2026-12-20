using System.ComponentModel.DataAnnotations;

namespace GentleShop.Models
{
    public class User
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Username { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [StringLength(20)]
        public string? Phone { get; set; }

        public string? Address { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public int Role { get; set; }

        public bool Status { get; set; } = true;

        public string Password { get; set; } = string.Empty;

        public ICollection<Blog> Blogs { get; set; }
            = new List<Blog>();

        public ICollection<Review> Reviews { get; set; } = new List<Review>();

        public ICollection<Favorite> Favorites { get; set; }
    = new List<Favorite>();
        public ICollection<UserPermission> UserPermissions { get; set; }
    = new List<UserPermission>();
    }
}
