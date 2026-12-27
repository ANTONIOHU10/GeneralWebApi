using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeneralWebApi.Integration.Migrations
{
    /// <inheritdoc />
    public partial class AddDataRetention : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FormerEmployeeId",
                table: "Users",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AnonymizedAt",
                table: "Employees",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DataHoldReason",
                table: "Employees",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PersonalDataCleanedAt",
                table: "Employees",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_FormerEmployeeId",
                table: "Users",
                column: "FormerEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_DeletedAt",
                table: "Employees",
                column: "DeletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_TerminationDate",
                table: "Employees",
                column: "TerminationDate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_FormerEmployeeId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Employees_DeletedAt",
                table: "Employees");

            migrationBuilder.DropIndex(
                name: "IX_Employees_TerminationDate",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "FormerEmployeeId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "AnonymizedAt",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "DataHoldReason",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "PersonalDataCleanedAt",
                table: "Employees");
        }
    }
}
