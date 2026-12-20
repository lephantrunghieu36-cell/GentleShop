using GentleShop.Models;

namespace GentleShop.ViewModels
{
    public class UserPermissionViewModel
    {
        public int UserId { get; set; }

        public string FullName { get; set; } = string.Empty;

        public string Username { get; set; } = string.Empty;

        public List<PermissionGroupViewModel> Groups { get; set; }
            = new List<PermissionGroupViewModel>();

        public List<int> SelectedPermissionIds { get; set; }
            = new List<int>();
    }

    public class PermissionGroupViewModel
    {
        public string GroupName { get; set; } = string.Empty;

        public List<PermissionItemViewModel> Permissions { get; set; }
            = new List<PermissionItemViewModel>();
    }

    public class PermissionItemViewModel
    {
        public int Id { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }

        public bool IsSelected { get; set; }
    }
}