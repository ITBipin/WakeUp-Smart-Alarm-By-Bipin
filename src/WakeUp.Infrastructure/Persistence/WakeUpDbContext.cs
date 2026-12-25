using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WakeUp.Core.Entities;
using WakeUp.Core.Enums;

namespace WakeUp.Infrastructure.Persistence;

public sealed class WakeUpDbContext : DbContext
{
    public WakeUpDbContext(DbContextOptions<WakeUpDbContext> options) : base(options)
    {
    }

    public DbSet<Alarm> Alarms => Set<Alarm>();
    public DbSet<AlarmHistory> AlarmHistories => Set<AlarmHistory>();
    public DbSet<ApplicationSettings> ApplicationSettings => Set<ApplicationSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var dateTimeOffsetConverter = new ValueConverter<DateTimeOffset, string>(
            v => v.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
            v => DateTimeOffset.Parse(v, null, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal));

        var nullableDateTimeOffsetConverter = new ValueConverter<DateTimeOffset?, string?>(
            v => v.HasValue ? v.Value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ") : null,
            v => string.IsNullOrEmpty(v) ? null : DateTimeOffset.Parse(v, null, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal));

        var dateOnlyConverter = new ValueConverter<DateOnly, string>(
            v => v.ToString("yyyy-MM-dd"),
            v => DateOnly.ParseExact(v, "yyyy-MM-dd"));

        var timeOnlyConverter = new ValueConverter<TimeOnly, string>(
            v => v.ToString("HH:mm:ss"),
            v => TimeOnly.ParseExact(v, "HH:mm:ss"));

        modelBuilder.Entity<Alarm>(entity =>
        {
            entity.ToTable("Alarms");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(200);
            entity.Property(e => e.AlarmDate).HasConversion(dateOnlyConverter).IsRequired().HasMaxLength(10);
            entity.Property(e => e.AlarmTime).HasConversion(timeOnlyConverter).IsRequired().HasMaxLength(8);
            entity.Property(e => e.YouTubeUrl).HasMaxLength(500);
            entity.Property(e => e.YouTubeVideoTitle).HasMaxLength(300);
            entity.Property(e => e.YouTubeThumbnailUrl).HasMaxLength(500);
            entity.Property(e => e.Volume).IsRequired().HasDefaultValue(80);
            entity.Property(e => e.IsEnabled).IsRequired().HasDefaultValue(true);
            entity.Property(e => e.RepeatType).HasConversion<string>().IsRequired().HasMaxLength(32);
            entity.Property(e => e.RepeatDays).IsRequired().HasMaxLength(64).HasDefaultValue(string.Empty);
            entity.Property(e => e.SnoozeDuration).IsRequired().HasDefaultValue(10);
            entity.Property(e => e.LastTriggeredAt).HasConversion(nullableDateTimeOffsetConverter).HasMaxLength(32);
            entity.Property(e => e.NextTriggerAt).HasConversion(nullableDateTimeOffsetConverter).HasMaxLength(32);
            entity.Property(e => e.CreatedAt).HasConversion(dateTimeOffsetConverter).IsRequired().HasMaxLength(32);
            entity.Property(e => e.UpdatedAt).HasConversion(dateTimeOffsetConverter).IsRequired().HasMaxLength(32);

            entity.HasIndex(e => new { e.IsEnabled, e.NextTriggerAt });
        });

        modelBuilder.Entity<AlarmHistory>(entity =>
        {
            entity.ToTable("AlarmHistory");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.AlarmTitleSnapshot).IsRequired().HasMaxLength(200);
            entity.Property(e => e.YouTubeVideoTitleSnapshot).HasMaxLength(300);
            entity.Property(e => e.TriggeredAt).HasConversion(dateTimeOffsetConverter).IsRequired().HasMaxLength(32);
            entity.Property(e => e.StoppedAt).HasConversion(nullableDateTimeOffsetConverter).HasMaxLength(32);
            entity.Property(e => e.Status).HasConversion<string>().IsRequired().HasMaxLength(32);
            entity.Property(e => e.Notes).HasMaxLength(500);

            entity.HasOne(e => e.Alarm)
                .WithMany(a => a.HistoryEntries)
                .HasForeignKey(e => e.AlarmId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(e => e.TriggeredAt);
        });

        modelBuilder.Entity<ApplicationSettings>(entity =>
        {
            entity.ToTable("ApplicationSettings");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Theme).HasConversion<string>().IsRequired().HasMaxLength(16);
            entity.Property(e => e.TimeFormat).HasConversion<string>().IsRequired().HasMaxLength(24);
            entity.Property(e => e.DefaultAlarmSound).IsRequired().HasMaxLength(64);
            entity.Property(e => e.UpdatedAt).HasConversion(dateTimeOffsetConverter).IsRequired().HasMaxLength(32);

            entity.HasData(new ApplicationSettings
            {
                Id = Core.Entities.ApplicationSettings.SingletonId,
                Theme = AppTheme.Dark,
                StartupEnabled = false,
                MinimizeToTray = true,
                DefaultVolume = 80,
                DefaultSnoozeDuration = 10,
                TimeFormat = TimeFormatPreference.TwelveHour,
                DefaultAlarmSound = "ClassicChime",
                YouTubeAutoplayEnabled = true,
                UseFallbackOnFailure = true,
                UpdatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
            });
        });
    }
}
