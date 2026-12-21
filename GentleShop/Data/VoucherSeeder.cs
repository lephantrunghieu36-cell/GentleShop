using GentleShop.Models;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Data
{
    public static class VoucherSeeder
    {
        public static async Task SeedAsync(ApplicationDbContext context)
        {
            if (await context.Vouchers.AnyAsync())
                return;

            var now = DateTime.Now;

            Voucher Create(string code, string type, decimal value,
                           decimal minAmount, int quantity, int days) => new Voucher
                           {
                               Code = code,
                               Type = type,                
                               DiscountValue = value,
                               MinAmount = minAmount,
                               Quantity = quantity,
                               StartDate = now,
                               EndDate = now.AddDays(days),
                               Status = "active",
                               CreatedAt = now,
                               UpdatedAt = now
                           };

            var vouchers = new List<Voucher>
            {
                Create("WELCOME200K",  "fixed",     200_000m,  5_000_000m, 100, 90),
                Create("GENTLE500K",   "fixed",     500_000m, 15_000_000m,  50, 60),
                Create("LAPTOP1TR",    "fixed",   1_000_000m, 30_000_000m,  30, 45),
                Create("SALE5",        "percent",         5m, 10_000_000m, 100, 30),
                Create("GAMING7",      "percent",         7m, 25_000_000m,  40, 30),
                Create("VIP10",        "percent",        10m, 50_000_000m,  10, 30)
            };

            await context.Vouchers.AddRangeAsync(vouchers);
            await context.SaveChangesAsync();
        }
    }
}