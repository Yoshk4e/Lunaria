using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lunaria.Game.Player.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleLoginMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_roles_name",
                table: "roles");

            migrationBuilder.AddColumn<DateTime>(
                name: "last_login_at",
                table: "roles",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "name_code",
                table: "roles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<long>(
                name: "next_rename_time",
                table: "roles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "next_second_rename_time",
                table: "roles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.Sql("UPDATE roles SET name_code = 1 WHERE initialized = 1;");

            migrationBuilder.CreateIndex(
                name: "IX_roles_name_name_code",
                table: "roles",
                columns: new[] { "name", "name_code" },
                unique: true,
                filter: "initialized = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_roles_name_name_code",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "last_login_at",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "name_code",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "next_rename_time",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "next_second_rename_time",
                table: "roles");

            migrationBuilder.CreateIndex(
                name: "IX_roles_name",
                table: "roles",
                column: "name",
                unique: true,
                filter: "initialized = 1");
        }
    }
}
