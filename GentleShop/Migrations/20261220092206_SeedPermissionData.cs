using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GentleShop.Migrations
{
    /// <inheritdoc />
    public partial class SeedPermissionData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Permissions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    GroupName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserPermissions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    PermissionId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPermissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserPermissions_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserPermissions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "GroupName", "Name" },
                values: new object[,]
                {
                    { 1, "Category.View", "Xem danh sách danh mục sản phẩm", "Category", "Xem danh sách danh mục" },
                    { 2, "Category.Create", "Tạo danh mục sản phẩm mới", "Category", "Thêm danh mục" },
                    { 3, "Category.Edit", "Cập nhật thông tin danh mục", "Category", "Sửa danh mục" },
                    { 4, "Category.Delete", "Xóa danh mục sản phẩm", "Category", "Xóa danh mục" },
                    { 5, "Brand.View", "Xem danh sách thương hiệu", "Brand", "Xem danh sách thương hiệu" },
                    { 6, "Brand.Create", "Tạo thương hiệu mới", "Brand", "Thêm thương hiệu" },
                    { 7, "Brand.Edit", "Cập nhật thương hiệu", "Brand", "Sửa thương hiệu" },
                    { 8, "Brand.Delete", "Xóa thương hiệu", "Brand", "Xóa thương hiệu" },
                    { 9, "Product.View", "Xem danh sách sản phẩm", "Product", "Xem danh sách sản phẩm" },
                    { 10, "Product.Create", "Tạo sản phẩm mới", "Product", "Thêm sản phẩm" },
                    { 11, "Product.Edit", "Cập nhật thông tin sản phẩm", "Product", "Sửa sản phẩm" },
                    { 12, "Product.Delete", "Xóa sản phẩm", "Product", "Xóa sản phẩm" },
                    { 13, "Variant.View", "Xem danh sách biến thể và tồn kho", "Variant", "Xem tồn kho" },
                    { 14, "Variant.Create", "Tạo biến thể hoặc phiếu nhập kho", "Variant", "Tạo phiếu nhập" },
                    { 15, "Variant.Edit", "Cập nhật thông tin biến thể và tồn kho", "Variant", "Cập nhật tồn kho" },
                    { 16, "Variant.Delete", "Xóa biến thể sản phẩm", "Variant", "Xóa biến thể" },
                    { 17, "Order.View", "Xem danh sách và chi tiết đơn hàng", "Order", "Xem đơn hàng" },
                    { 18, "Order.Edit", "Cập nhật trạng thái và thông tin đơn hàng", "Order", "Cập nhật đơn hàng" },
                    { 19, "Voucher.View", "Xem danh sách mã giảm giá", "Voucher", "Xem danh sách voucher" },
                    { 20, "Voucher.Create", "Tạo mã giảm giá mới", "Voucher", "Thêm voucher" },
                    { 21, "Voucher.Edit", "Cập nhật mã giảm giá", "Voucher", "Sửa voucher" },
                    { 22, "Voucher.Delete", "Xóa mã giảm giá", "Voucher", "Xóa voucher" },
                    { 23, "Blog.View", "Xem danh sách bài viết", "Blog", "Xem danh sách blog" },
                    { 24, "Blog.Create", "Tạo bài viết mới", "Blog", "Thêm blog" },
                    { 25, "Blog.Edit", "Chỉnh sửa bài viết", "Blog", "Sửa blog" },
                    { 26, "Blog.Delete", "Xóa bài viết", "Blog", "Xóa blog" },
                    { 27, "Banner.View", "Xem danh sách banner", "Banner", "Xem danh sách banner" },
                    { 28, "Banner.Create", "Tạo banner mới", "Banner", "Thêm banner" },
                    { 29, "Banner.Edit", "Cập nhật banner", "Banner", "Sửa banner" },
                    { 30, "Banner.Delete", "Xóa banner", "Banner", "Xóa banner" },
                    { 31, "Review.View", "Xem danh sách đánh giá sản phẩm", "Review", "Xem bình luận" },
                    { 32, "Review.Delete", "Xóa bình luận vi phạm", "Review", "Xóa bình luận" },
                    { 33, "Report.User.View", "Xem báo cáo thống kê người dùng", "Report", "Thống kê người dùng" },
                    { 34, "Report.Revenue.View", "Xem báo cáo doanh thu", "Report", "Thống kê doanh thu" },
                    { 35, "User.View", "Xem danh sách tài khoản", "User", "Xem danh sách người dùng" },
                    { 36, "User.Create", "Tạo tài khoản nhân viên", "User", "Thêm người dùng" },
                    { 37, "User.Edit", "Cập nhật thông tin tài khoản", "User", "Sửa người dùng" },
                    { 38, "User.Delete", "Xóa hoặc khóa tài khoản", "User", "Xóa người dùng" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_Code",
                table: "Permissions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_PermissionId",
                table: "UserPermissions",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_UserId_PermissionId",
                table: "UserPermissions",
                columns: new[] { "UserId", "PermissionId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserPermissions");

            migrationBuilder.DropTable(
                name: "Permissions");
        }
    }
}
