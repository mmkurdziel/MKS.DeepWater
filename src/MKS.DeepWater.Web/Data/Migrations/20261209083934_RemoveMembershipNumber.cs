using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MKS.DeepWater.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveMembershipNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Members_MembershipNumber",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "MembershipNumber",
                table: "Members");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MembershipNumber",
                table: "Members",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Members_MembershipNumber",
                table: "Members",
                column: "MembershipNumber",
                unique: true);
        }
    }
}
