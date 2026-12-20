
using GentleShop.Models;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Data
{
    public static class BannerSeeder
    {
        public static async Task SeedAsync(ApplicationDbContext context)
        {
            if (await context.Banners.AnyAsync())
                return;

            var banners = new List<Banner>
            {
                new Banner
                {
                    Title = "Bứt Phá Giới Hạn",
                    Subtitle = "GAMING COLLECTION",
                    Image = "https://images.unsplash.com/photo-1603302576837-37561b2e2302?auto=format&fit=crop&w=1600&q=85",
                    IsActive = true,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                },

                new Banner
                {
                    Title = "Tinh Tế Trong Từng Trải Nghiệm",
                    Subtitle = "BUSINESS COLLECTION",
                    Image = "https://images.unsplash.com/photo-1496181133206-80ce9b88a853?auto=format&fit=crop&w=1600&q=85",
                    IsActive = true,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                },

                new Banner
                {
                    Title = "Sức Mạnh Công Nghệ Không Giới Hạn",
                    Subtitle = "PROFESSIONAL WORKSTATION",
                    Image = "https://images.unsplash.com/photo-1593642632823-8f785ba67e45?auto=format&fit=crop&w=1600&q=85",
                    IsActive = true,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                }
            };

            await context.Banners.AddRangeAsync(banners);
            await context.SaveChangesAsync();
        }

    }
}
