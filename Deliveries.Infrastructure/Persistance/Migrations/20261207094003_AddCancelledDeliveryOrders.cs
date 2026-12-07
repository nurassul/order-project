using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Deliveries.Infrastructure.Persistance.Migrations
{
    /// <inheritdoc />
    public partial class AddCancelledDeliveryOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CancelledDeliveryOrder",
                columns: table => new
                {
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CancelledDeliveryOrder", x => x.OrderId);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CancelledDeliveryOrder");
        }
    }
}
