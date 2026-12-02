using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Vendors.Data;

/// <summary>The tables of schema "vendors".</summary>
public sealed class VendorsDbContext(DbContextOptions<VendorsDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "vendors";

    public DbSet<Vendor> Vendors => Set<Vendor>();

    public DbSet<Profile> Profiles => Set<Profile>();

    public DbSet<Contact> Contacts => Set<Contact>();

    public DbSet<TaxIdentity> TaxIdentities => Set<TaxIdentity>();

    public DbSet<VendorService> Services => Set<VendorService>();

    public DbSet<VendorSkill> Skills => Set<VendorSkill>();

    public DbSet<QuestionnaireAnswer> Answers => Set<QuestionnaireAnswer>();

    public DbSet<StaffNote> Notes => Set<StaffNote>();

    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();

    public DbSet<Capacity> Capacities => Set<Capacity>();

    public DbSet<Availability> Absences => Set<Availability>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

    public DbSet<RegistrationDraft> Drafts => Set<RegistrationDraft>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<Vendor>(e =>
        {
            e.ToTable("Vendor", "vendors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.RecordKey).HasColumnType("varchar(20)");
            e.HasIndex(x => x.RecordKey).IsUnique();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => x.UserId).IsUnique().HasFilter("[UserId] IS NOT NULL");
            e.Property(x => x.CountryCode).HasColumnType("char(2)");
            e.Property(x => x.VendorKind).HasColumnType("varchar(60)");
            e.Property(x => x.Route).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.Property(x => x.WorkTypeCode).HasColumnType("varchar(60)");
            e.Property(x => x.ExperienceYears).HasColumnType("decimal(18,4)");
            e.Property(x => x.RowVersion).IsRowVersion();
        });
        modelBuilder.Entity<Profile>(e =>
        {
            e.ToTable("Profile", "vendors");
            e.HasKey(x => x.VendorId);
            e.HasIndex(x => x.SubjectId);
            e.HasOne<Vendor>().WithOne().HasForeignKey<Profile>(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.FirstNameEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.MiddleNameEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.LastNameEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.CompanyNameEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.WebsiteEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.AlternateEmailEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.MobileEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.StateEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.CityEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.PinCodeEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.BirthDateEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.GenderEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.GenderSelfEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.TeamsIdEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.AddressEnc).HasColumnType("varbinary(max)");
            e.Property(x => x.EducationEnc).HasColumnType("varbinary(max)");
            e.Property(x => x.SummaryEnc).HasColumnType("varbinary(max)");
            e.Property(x => x.AdditionalInfoEnc).HasColumnType("varbinary(max)");
            e.Property(x => x.MobileFp).HasColumnType("binary(32)");
            e.HasIndex(x => x.MobileFp);
            e.Property(x => x.RowVersion).IsRowVersion();
        });
        modelBuilder.Entity<Contact>(e =>
        {
            e.ToTable("Contact", "vendors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => new { x.VendorId, x.PositionCode }).IsUnique();
            e.HasOne<Vendor>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.PositionCode).HasColumnType("varchar(60)");
            e.Property(x => x.NameEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.EmailEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.MobileEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.EmailFp).HasColumnType("binary(32)");
            e.HasIndex(x => x.EmailFp);
        });
        modelBuilder.Entity<TaxIdentity>(e =>
        {
            e.ToTable("TaxIdentity", "vendors");
            e.HasKey(x => x.VendorId);
            e.HasIndex(x => x.SubjectId);
            e.HasOne<Vendor>().WithOne().HasForeignKey<TaxIdentity>(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.PanEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.AadhaarMaskedEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.GstinEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.PanFp).HasColumnType("binary(32)");
            e.HasIndex(x => x.PanFp).IsUnique().HasFilter("[PanFp] IS NOT NULL");
            e.Property(x => x.PanTypeCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<VendorService>(e =>
        {
            e.ToTable("VendorService", "vendors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.VendorId, x.ServiceCode }).IsUnique();
            e.HasOne<Vendor>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ServiceCode).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<VendorSkill>(e =>
        {
            e.ToTable("VendorSkill", "vendors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => new { x.VendorId, x.ListCode, x.ItemCode }).IsUnique();
            e.HasOne<Vendor>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ListCode).HasColumnType("varchar(60)");
            e.Property(x => x.ItemCode).HasColumnType("varchar(60)");
            e.Property(x => x.OtherTextEnc).HasColumnType("varbinary(1000)");
        });
        modelBuilder.Entity<QuestionnaireAnswer>(e =>
        {
            e.ToTable("QuestionnaireAnswer", "vendors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.VendorId, x.QuestionCode }).IsUnique();
            e.HasOne<Vendor>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.QuestionCode).HasColumnType("varchar(60)");
            e.Property(x => x.AnswerCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<StaffNote>(e =>
        {
            e.ToTable("StaffNote", "vendors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasOne<Vendor>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.NoteEnc).HasColumnType("varbinary(max)");
        });
        modelBuilder.Entity<BankAccount>(e =>
        {
            e.ToTable("BankAccount", "vendors", b => b.HasCheckConstraint("CK_BankAccount_TwoPeople", "[ApprovedByUserId] IS NULL OR [ApprovedByUserId] <> [RequestedByUserId]"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => new { x.VendorId, x.State }).IsUnique().HasFilter("[State] IN ('Waiting', 'Active')");
            e.HasOne<Vendor>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.CurrencyCode).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            foreach (var name in new[] { nameof(BankAccount.HolderNameEnc), nameof(BankAccount.BankNameEnc), nameof(BankAccount.AccountNoEnc), nameof(BankAccount.IfscEnc), nameof(BankAccount.IbanEnc), nameof(BankAccount.SwiftBicEnc), nameof(BankAccount.RoutingNoEnc), nameof(BankAccount.AbaNoEnc), nameof(BankAccount.SortCodeEnc) })
            {
                e.Property<Security.EncryptedValue?>(name).HasColumnType("varbinary(1000)");
            }

            e.Property(x => x.ReasonEnc).HasColumnType("varbinary(max)");
        });
        modelBuilder.Entity<Capacity>(e =>
        {
            e.ToTable("Capacity", "vendors", b => b.HasCheckConstraint("CK_Capacity_UnitsPerDay", "[UnitsPerDay] > 0"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.VendorServiceId).IsUnique().HasFilter("[EffectiveTo] IS NULL");
            e.HasOne<VendorService>().WithMany().HasForeignKey(x => x.VendorServiceId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.UnitCode).HasColumnType("varchar(60)");
            e.Property(x => x.UnitsPerDay).HasColumnType("decimal(18,4)");
        });
        modelBuilder.Entity<Availability>(e =>
        {
            e.ToTable("Availability", "vendors", b => b.HasCheckConstraint("CK_Availability_Dates", "[ToDate] >= [FromDate]"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.VendorId, x.ToDate });
            e.HasOne<Vendor>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ReasonCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<Invitation>(e =>
        {
            e.ToTable("Invitation", "vendors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => x.EmailFp);
            e.HasIndex(x => x.BusinessUnitId);
            e.Property(x => x.Route).HasColumnType("varchar(60)");
            e.Property(x => x.VendorKind).HasColumnType("varchar(60)");
            e.Property(x => x.ServiceCode).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.Property(x => x.NameEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.EmailEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.EmailFp).HasColumnType("binary(32)");
            e.Property(x => x.TokenHash).HasColumnType("binary(32)");
        });
        modelBuilder.Entity<RegistrationDraft>(e =>
        {
            e.ToTable("RegistrationDraft", "vendors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => x.ExpiresAt);
            e.Property(x => x.StepCode).HasColumnType("varchar(60)");
            e.Property(x => x.DraftEnc).HasColumnType("varbinary(max)");
            e.Property(x => x.TaxEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.RowVersion).IsRowVersion();
        });
    }
}
