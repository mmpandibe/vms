using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Billing.Data;

/// <summary>The tables of schema "billing".</summary>
public sealed class BillingDbContext(DbContextOptions<BillingDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "billing";

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<InvoiceLine> Lines => Set<InvoiceLine>();

    public DbSet<InvoiceStateChange> Changes => Set<InvoiceStateChange>();

    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<Invoice>(e =>
        {
            e.ToTable("Invoice", "billing");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.RecordKey).HasColumnType("varchar(20)");
            e.HasIndex(x => x.RecordKey).IsUnique();
            e.HasIndex(x => new { x.VendorId, x.State });
            e.HasIndex(x => x.SubjectId);
            foreach (var code in new[] { nameof(Invoice.ServiceCode), nameof(Invoice.UnitCode), nameof(Invoice.RateSource), nameof(Invoice.CurrencyCode), nameof(Invoice.PaymentTermCode), nameof(Invoice.State) })
            {
                e.Property(code).HasColumnType("varchar(60)");
            }

            e.Property(x => x.RateEnc).HasColumnType("varbinary(1024)");
            e.Property(x => x.RowVersion).IsRowVersion();
        });
        modelBuilder.Entity<InvoiceLine>(e =>
        {
            e.ToTable("InvoiceLine", "billing");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.JobId).IsUnique();
            e.HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            foreach (var amount in new[] { nameof(InvoiceLine.AgreedUnits), nameof(InvoiceLine.SentUnits), nameof(InvoiceLine.Units) })
            {
                e.Property(amount).HasColumnType("decimal(18,4)");
            }
        });
        modelBuilder.Entity<InvoiceStateChange>(e =>
        {
            e.ToTable("InvoiceStateChange", "billing");
            e.Property(x => x.Id).ValueGeneratedNever();
            foreach (var code in new[] { nameof(InvoiceStateChange.FromState), nameof(InvoiceStateChange.ToState), nameof(InvoiceStateChange.ActionCode) })
            {
                e.Property(code).HasColumnType("varchar(60)");
            }

            e.Property(x => x.ReasonEnc).HasColumnType("varbinary(max)");
            e.HasIndex(x => new { x.InvoiceId, x.ChangedAt });
            e.HasIndex(x => x.SubjectId);
            e.HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Payment>(e =>
        {
            e.ToTable("Payment", "billing");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.ReferenceEnc).HasColumnType("varbinary(1024)");
            e.HasIndex(x => x.InvoiceId).IsUnique();
            e.HasIndex(x => x.SubjectId);
            e.HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
