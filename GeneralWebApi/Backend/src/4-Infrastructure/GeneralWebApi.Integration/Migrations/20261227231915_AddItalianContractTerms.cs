using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeneralWebApi.Integration.Migrations
{
    /// <inheritdoc />
    public partial class AddItalianContractTerms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CollectiveAgreement",
                table: "Contracts",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExtensionCount",
                table: "Contracts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "FixedTermReason",
                table: "Contracts",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FixedTermReasonDetails",
                table: "Contracts",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSeasonal",
                table: "Contracts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "JobLevel",
                table: "Contracts",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProbationLength",
                table: "Contracts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProbationUnit",
                table: "Contracts",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CollectiveAgreement",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "ExtensionCount",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "FixedTermReason",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "FixedTermReasonDetails",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "IsSeasonal",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "JobLevel",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "ProbationLength",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "ProbationUnit",
                table: "Contracts");
        }
    }
}
