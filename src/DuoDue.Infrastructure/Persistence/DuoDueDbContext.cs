using Microsoft.EntityFrameworkCore;

namespace DuoDue.Infrastructure.Persistence;

public sealed class DuoDueDbContext(DbContextOptions<DuoDueDbContext> options) : DbContext(options)
{
    public DbSet<Participant> Participants => Set<Participant>();

    public DbSet<ExpenseEntry> ExpenseEntries => Set<ExpenseEntry>();

    public DbSet<DebtBalance> DebtBalances => Set<DebtBalance>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Participant>(entity =>
        {
            entity.ToTable("Participants", table => table.HasCheckConstraint(
                "CK_Participants_DisplayName_NotEmpty",
                "char_length(trim(\"DisplayName\")) > 0"));
            entity.HasKey(participant => participant.Id);
            entity.Property(participant => participant.DisplayName).HasMaxLength(100).IsRequired();
            entity.HasIndex(participant => participant.DisplayName).IsUnique();
            entity.HasData(
                new { Id = Guid.Parse("11111111-1111-1111-1111-111111111111"), DisplayName = "Effro" },
                new { Id = Guid.Parse("22222222-2222-2222-2222-222222222222"), DisplayName = "Seb" });
        });

        modelBuilder.Entity<ExpenseEntry>(entity =>
        {
            entity.ToTable("ExpenseEntries", table =>
            {
                table.HasCheckConstraint("CK_ExpenseEntries_Amount_Positive", "\"Amount\" > 0");
                table.HasCheckConstraint(
                    "CK_ExpenseEntries_Description_NotEmpty",
                    "char_length(trim(\"Description\")) > 0");
            });
            entity.HasKey(entry => entry.Id);
            entity.Property(entry => entry.Description).HasMaxLength(50).IsRequired();
            entity.Property(entry => entry.Amount).HasPrecision(12, 2);
            entity.Property(entry => entry.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(entry => entry.OccurredAt).IsRequired();
            entity.HasOne(entry => entry.PaidBy)
                .WithMany()
                .HasForeignKey(entry => entry.PaidById)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(entry => entry.OccurredAt);
        });

        modelBuilder.Entity<DebtBalance>(entity =>
        {
            entity.ToTable("DebtBalances", table => table.HasCheckConstraint("CK_DebtBalances_Singleton", "\"Id\" = 1"));
            entity.HasKey(balance => balance.Id);
            entity.Property(balance => balance.Amount).HasPrecision(12, 2).IsRequired();
            entity.Property(balance => balance.UpdatedAt).IsRequired();
            entity.HasData(new
            {
                Id = (short)1,
                Amount = 0m,
                UpdatedAt = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero)
            });
        });
    }
}
