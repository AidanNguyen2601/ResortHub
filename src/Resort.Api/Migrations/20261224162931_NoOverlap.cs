using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Resort.Api.Migrations
{
    /// <inheritdoc />
    public partial class NoOverlap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Chặn trùng ngay trong cơ sở dữ liệu: phòng theo ngày, sảnh và nguồn lực theo giờ.
            migrationBuilder.Sql("""ALTER TABLE "Stays" ADD CONSTRAINT "EX_Stay_Room" EXCLUDE USING gist ("RoomId" WITH =, daterange("Arrival", "Departure") WITH &&) WHERE ("RoomId" IS NOT NULL AND "Status" IN ('Booked', 'InHouse'))""");
            migrationBuilder.Sql("""ALTER TABLE "Events" ADD CONSTRAINT "EX_Event_Venue" EXCLUDE USING gist ("VenueId" WITH =, tstzrange("Start", "End") WITH &&) WHERE ("VenueId" IS NOT NULL AND "Status" IN ('Tentative', 'Confirmed'))""");
            migrationBuilder.Sql("""ALTER TABLE "ServiceUses" ADD CONSTRAINT "EX_Use_Resource" EXCLUDE USING gist ("ResourceId" WITH =, tstzrange("Start", "End") WITH &&)""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""ALTER TABLE "Stays" DROP CONSTRAINT "EX_Stay_Room"; ALTER TABLE "Events" DROP CONSTRAINT "EX_Event_Venue"; ALTER TABLE "ServiceUses" DROP CONSTRAINT "EX_Use_Resource";""");
        }
    }
}
