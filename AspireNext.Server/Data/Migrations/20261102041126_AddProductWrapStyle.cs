using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AspireNext.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProductWrapStyle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WrapStyle",
                table: "Products",
                type: "text",
                nullable: false,
                // Existing products keep image wrap - the print files already generated for them.
                defaultValue: "ImageWrap");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WrapStyle",
                table: "Products");
        }
    }
}
