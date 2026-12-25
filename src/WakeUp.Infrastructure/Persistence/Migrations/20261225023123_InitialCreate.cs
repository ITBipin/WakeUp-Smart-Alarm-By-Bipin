using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WakeUp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Alarms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    AlarmDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    AlarmTime = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    YouTubeUrl = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    YouTubeVideoTitle = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    YouTubeThumbnailUrl = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Volume = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 80),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    RepeatType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    RepeatDays = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false, defaultValue: ""),
                    SnoozeDuration = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 10),
                    LastTriggeredAt = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    NextTriggerAt = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    CreatedAt = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    UpdatedAt = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Alarms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    Theme = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    StartupEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    MinimizeToTray = table.Column<bool>(type: "INTEGER", nullable: false),
                    DefaultVolume = table.Column<int>(type: "INTEGER", nullable: false),
                    DefaultSnoozeDuration = table.Column<int>(type: "INTEGER", nullable: false),
                    TimeFormat = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    DefaultAlarmSound = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    YouTubeAutoplayEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    UseFallbackOnFailure = table.Column<bool>(type: "INTEGER", nullable: false),
                    UpdatedAt = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AlarmHistory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    AlarmId = table.Column<Guid>(type: "TEXT", nullable: true),
                    AlarmTitleSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    YouTubeVideoTitleSnapshot = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    TriggeredAt = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    StoppedAt = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlarmHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AlarmHistory_Alarms_AlarmId",
                        column: x => x.AlarmId,
                        principalTable: "Alarms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.InsertData(
                table: "ApplicationSettings",
                columns: new[] { "Id", "DefaultAlarmSound", "DefaultSnoozeDuration", "DefaultVolume", "MinimizeToTray", "StartupEnabled", "Theme", "TimeFormat", "UpdatedAt", "UseFallbackOnFailure", "YouTubeAutoplayEnabled" },
                values: new object[] { 1, "ClassicChime", 10, 80, true, false, "Dark", "TwelveHour", "2026-01-01T00:00:00.000Z", true, true });

            migrationBuilder.CreateIndex(
                name: "IX_AlarmHistory_AlarmId",
                table: "AlarmHistory",
                column: "AlarmId");

            migrationBuilder.CreateIndex(
                name: "IX_AlarmHistory_TriggeredAt",
                table: "AlarmHistory",
                column: "TriggeredAt");

            migrationBuilder.CreateIndex(
                name: "IX_Alarms_IsEnabled_NextTriggerAt",
                table: "Alarms",
                columns: new[] { "IsEnabled", "NextTriggerAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AlarmHistory");

            migrationBuilder.DropTable(
                name: "ApplicationSettings");

            migrationBuilder.DropTable(
                name: "Alarms");
        }
    }
}
