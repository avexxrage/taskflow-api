using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TaskFlow.Api.Models;

namespace TaskFlow.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var task = modelBuilder.Entity<TaskItem>();
        task.Property(t => t.Title).HasMaxLength(120).IsRequired();
        task.Property(t => t.Description).HasMaxLength(1000);
        task.Property(t => t.Priority).HasConversion<string>();
        task.Property(t => t.Status).HasConversion<string>();
        task.HasIndex(t => t.Status);
        task.HasIndex(t => t.DueDate);

        // SQLite has no time zone type: store UTC and mark values as UTC when read back.
        var utc = new ValueConverter<DateTime, DateTime>(
            v => v.ToUniversalTime(), v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        task.Property(t => t.CreatedAt).HasConversion(utc);
        task.Property(t => t.UpdatedAt).HasConversion(utc);
    }
}
