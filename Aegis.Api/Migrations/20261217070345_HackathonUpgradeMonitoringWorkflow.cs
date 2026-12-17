using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Aegis.Api.Migrations
{
    /// <inheritdoc />
    public partial class HackathonUpgradeMonitoringWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "AvailabilityPercent",
                table: "Servers",
                type: "float",
                nullable: false,
                defaultValue: 100.0);

            migrationBuilder.AddColumn<string>(
                name: "HealthStatus",
                table: "Servers",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Healthy");

            migrationBuilder.AddColumn<double>(
                name: "NetworkLatencyMs",
                table: "Servers",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "PacketLossPercent",
                table: "Servers",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "ResponseTimeMs",
                table: "Servers",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<string>(
                name: "Role",
                table: "Servers",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "GENERAL");

            migrationBuilder.AddColumn<string>(
                name: "AIAnalysisSource",
                table: "Incidents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AIAnalyzedAt",
                table: "Incidents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AcknowledgedAt",
                table: "Incidents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ClosedAt",
                table: "Incidents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DetectionKey",
                table: "Incidents",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MetricSnapshot",
                table: "Incidents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PriorityOverridden",
                table: "Incidents",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PriorityReason",
                table: "Incidents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ResolvedAt",
                table: "Incidents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SeverityOverridden",
                table: "Incidents",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SeverityReason",
                table: "Incidents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "Incidents",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Manual");

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Incidents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "IncidentActivities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IncidentId = table.Column<int>(type: "int", nullable: false),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Actor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IncidentActivities", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Incidents_DetectionKey",
                table: "Incidents",
                column: "DetectionKey");

            migrationBuilder.CreateIndex(
                name: "IX_IncidentActivities_IncidentId",
                table: "IncidentActivities",
                column: "IncidentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IncidentActivities");

            migrationBuilder.DropIndex(
                name: "IX_Incidents_DetectionKey",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "AvailabilityPercent",
                table: "Servers");

            migrationBuilder.DropColumn(
                name: "HealthStatus",
                table: "Servers");

            migrationBuilder.DropColumn(
                name: "NetworkLatencyMs",
                table: "Servers");

            migrationBuilder.DropColumn(
                name: "PacketLossPercent",
                table: "Servers");

            migrationBuilder.DropColumn(
                name: "ResponseTimeMs",
                table: "Servers");

            migrationBuilder.DropColumn(
                name: "Role",
                table: "Servers");

            migrationBuilder.DropColumn(
                name: "AIAnalysisSource",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "AIAnalyzedAt",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "AcknowledgedAt",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "DetectionKey",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "MetricSnapshot",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "PriorityOverridden",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "PriorityReason",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "ResolvedAt",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "SeverityOverridden",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "SeverityReason",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Incidents");
        }
    }
}
