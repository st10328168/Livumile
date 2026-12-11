using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Livumile.Migrations
{
    /// <inheritdoc />
    public partial class AddUniquePayFastPaymentId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Payments_PayFastPaymentId",
                table: "Payments",
                column: "PayFastPaymentId",
                unique: true,
                filter: "\"PayFastPaymentId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payments_PayFastPaymentId",
                table: "Payments");
        }
    }
}
