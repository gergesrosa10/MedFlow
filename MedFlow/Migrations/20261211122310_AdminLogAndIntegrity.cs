using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MedFlow.Migrations
{
    /// <inheritdoc />
    public partial class AdminLogAndIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_HospitalPublicSettings_OrganizationID",
                table: "HospitalPublicSettings");

            migrationBuilder.DropIndex(
                name: "IX_DonorResponses_RequestID",
                table: "DonorResponses");

            migrationBuilder.DropIndex(
                name: "IX_DonorProfiles_UserID",
                table: "DonorProfiles");

            migrationBuilder.DropIndex(
                name: "IX_BloodInventories_OrganizationID",
                table: "BloodInventories");

            migrationBuilder.AddColumn<string>(
                name: "LicenseNumber",
                table: "Organizations",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "OrganizationBloodRequests",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.CreateTable(
                name: "AdminActionLogs",
                columns: table => new
                {
                    AdminActionLogID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminUserID = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Target = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminActionLogs", x => x.AdminActionLogID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HospitalPublicSettings_OrganizationID",
                table: "HospitalPublicSettings",
                column: "OrganizationID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DonorResponses_RequestID_DonorProfileID",
                table: "DonorResponses",
                columns: new[] { "RequestID", "DonorProfileID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DonorProfiles_UserID",
                table: "DonorProfiles",
                column: "UserID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BloodInventories_OrganizationID_BloodTypeID",
                table: "BloodInventories",
                columns: new[] { "OrganizationID", "BloodTypeID" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdminActionLogs");

            migrationBuilder.DropIndex(
                name: "IX_HospitalPublicSettings_OrganizationID",
                table: "HospitalPublicSettings");

            migrationBuilder.DropIndex(
                name: "IX_DonorResponses_RequestID_DonorProfileID",
                table: "DonorResponses");

            migrationBuilder.DropIndex(
                name: "IX_DonorProfiles_UserID",
                table: "DonorProfiles");

            migrationBuilder.DropIndex(
                name: "IX_BloodInventories_OrganizationID_BloodTypeID",
                table: "BloodInventories");

            migrationBuilder.DropColumn(
                name: "LicenseNumber",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "OrganizationBloodRequests");

            migrationBuilder.CreateIndex(
                name: "IX_HospitalPublicSettings_OrganizationID",
                table: "HospitalPublicSettings",
                column: "OrganizationID");

            migrationBuilder.CreateIndex(
                name: "IX_DonorResponses_RequestID",
                table: "DonorResponses",
                column: "RequestID");

            migrationBuilder.CreateIndex(
                name: "IX_DonorProfiles_UserID",
                table: "DonorProfiles",
                column: "UserID");

            migrationBuilder.CreateIndex(
                name: "IX_BloodInventories_OrganizationID",
                table: "BloodInventories",
                column: "OrganizationID");
        }
    }
}
