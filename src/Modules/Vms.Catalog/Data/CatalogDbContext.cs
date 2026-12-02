using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Catalog.Data;

/// <summary>The tables of schema "catalog".</summary>
public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "catalog";

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Title> Titles => Set<Title>();

    public DbSet<AllocationRule> Rules => Set<AllocationRule>();

    public DbSet<RuleVendor> RuleVendors => Set<RuleVendor>();

    public DbSet<VendorCustomerScope> Scopes => Set<VendorCustomerScope>();

    public DbSet<UploadRule> UploadRules => Set<UploadRule>();

    public DbSet<InvoiceSetup> InvoiceSetups => Set<InvoiceSetup>();

    public DbSet<ListItem> ListItems => Set<ListItem>();

    public DbSet<Holiday> Holidays => Set<Holiday>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<ListItem>(e =>
        {
            e.ToTable("CodeItem", "catalog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.ListCode, x.ItemCode }).IsUnique();
            e.Property(x => x.ListCode).HasColumnType("varchar(80)");
            e.Property(x => x.ItemCode).HasColumnType("varchar(80)");
            e.Property(x => x.Name).HasMaxLength(200);
        });
        modelBuilder.Entity<Holiday>(e =>
        {
            e.ToTable("Holiday", "catalog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.HolidayDate).IsUnique();
            e.Property(x => x.Name).HasMaxLength(200);
        });
        modelBuilder.Entity<Customer>(e =>
        {
            e.ToTable("Customer", "catalog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.BusinessUnitId);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Property(x => x.Code).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<Title>(e =>
        {
            e.ToTable("Title", "catalog", b => b.HasCheckConstraint("CK_Title_Complexity", "[ComplexityLevel] BETWEEN 1 AND 3"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.CustomerId, x.Code }).IsUnique();
            e.HasIndex(x => x.PmUserId);
            e.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.ThresholdValue).HasColumnType("decimal(18,4)");
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Property(x => x.ActivityCode).HasColumnType("varchar(60)");
            e.Property(x => x.Code).HasColumnType("varchar(60)");
            e.Property(x => x.ThresholdUnitCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<AllocationRule>(e =>
        {
            e.ToTable("AllocationRule", "catalog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.TitleId, x.ServiceCode }).IsUnique().HasFilter("[EffectiveTo] IS NULL").HasDatabaseName("UX_AllocationRule_Current");
            e.HasIndex(x => new { x.TitleId, x.ServiceCode, x.VersionNo }).IsUnique();
            e.HasOne<Title>().WithMany().HasForeignKey(x => x.TitleId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ServiceCode).HasColumnType("varchar(60)");
            e.Property(x => x.ModeCode).HasColumnType("varchar(60)");
            e.Property(x => x.PoolCode).HasColumnType("varchar(60)");
            e.Property(x => x.MethodCode).HasColumnType("varchar(60)");
            e.Property(x => x.QcModeCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<RuleVendor>(e =>
        {
            e.ToTable("RuleVendor", "catalog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.AllocationRuleId, x.VendorId }).IsUnique();
            e.HasIndex(x => x.VendorId);
            e.HasOne<AllocationRule>().WithMany().HasForeignKey(x => x.AllocationRuleId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<VendorCustomerScope>(e =>
        {
            e.ToTable("VendorCustomerScope", "catalog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.CustomerId, x.ServiceCode, x.VendorId }).IsUnique();
            e.HasIndex(x => x.VendorId);
            e.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ServiceCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<UploadRule>(e =>
        {
            e.ToTable("UploadRule", "catalog", b => b.HasCheckConstraint("CK_UploadRule_MaxBytes", "[MaxBytes] > 0"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.ServiceCode, x.CustomerId }).IsUnique().HasFilter(null);
            e.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.NamePattern).HasMaxLength(200);
            e.Property(x => x.AllowedTypes).HasMaxLength(200);
            e.Property(x => x.ServiceCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<InvoiceSetup>(e =>
        {
            e.ToTable("InvoiceSetup", "catalog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.TitleId).IsUnique();
            e.HasOne<Title>().WithOne().HasForeignKey<InvoiceSetup>(x => x.TitleId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.CycleCode).HasColumnType("varchar(60)");
        });
    }
}
