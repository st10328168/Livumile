using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Livumile.Migrations
{
    /// <inheritdoc />
    public partial class UpdateConsultationService : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "Description", "Name", "Price" },
                values: new object[] { "A private one-on-one consultation with Khehla Manjoro. R500 per person.", "One-on-One Consultation", 500m });

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Description", "DurationMinutes", "Name", "Price" },
                values: new object[] { "A private online consultation with Khehla Manjoro. R550 per person.", 60, "Online Consultation", 550m });

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "Description", "DurationMinutes", "Name", "Price" },
                values: new object[] { "A private family consultation with Khehla Manjoro. R400 per person.", 60, "Family Consultation", 400m });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "Description", "Name", "Price" },
                values: new object[] { "A relaxing massage to relieve tension and stress.", "Relaxation Massage", 450m });

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Description", "DurationMinutes", "Name", "Price" },
                values: new object[] { "A refreshing facial treatment for your skin.", 45, "Facial Treatment", 350m });

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "Description", "DurationMinutes", "Name", "Price" },
                values: new object[] { "A full body massage designed to promote relaxation.", 90, "Full Body Massage", 650m });
        }
    }
}
