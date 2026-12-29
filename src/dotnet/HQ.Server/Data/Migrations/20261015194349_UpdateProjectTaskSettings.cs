using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HQ.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class UpdateProjectTaskSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "task_requirement",
                table: "projects",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Carry over the old boolean so projects that required a task don't silently become Disabled
            migrationBuilder.Sql(
                "UPDATE projects SET task_requirement = 2 WHERE require_task;");

            migrationBuilder.DropColumn(
                name: "require_task",
                table: "projects");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "require_task",
                table: "projects",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(
                "UPDATE projects SET require_task = (task_requirement = 2);");

            migrationBuilder.DropColumn(
                name: "task_requirement",
                table: "projects");
        }
    }
}