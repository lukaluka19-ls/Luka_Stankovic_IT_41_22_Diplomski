using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Igraonica.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationNumberSequence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Ranije je sekvencu pravio seeder, pa na postojecim bazama vec moze da postoji.
            migrationBuilder.Sql("CREATE SEQUENCE IF NOT EXISTS reservation_number_seq START WITH 1 INCREMENT BY 1;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropSequence(
                name: "reservation_number_seq");
        }
    }
}
