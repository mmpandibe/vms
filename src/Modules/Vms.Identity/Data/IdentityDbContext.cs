using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Identity.Data;

/// <summary>The tables of schema "identity".</summary>
public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "identity";

    public DbSet<BusinessUnit> BusinessUnits => Set<BusinessUnit>();

    public DbSet<User> Users => Set<User>();

    public DbSet<StaffProfile> StaffProfiles => Set<StaffProfile>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<PermissionRule> PermissionRules => Set<PermissionRule>();

    public DbSet<MfaMethod> MfaMethods => Set<MfaMethod>();

    public DbSet<RecoveryCode> RecoveryCodes => Set<RecoveryCode>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<SignInAttempt> SignInAttempts => Set<SignInAttempt>();

    public DbSet<EmailCode> EmailCodes => Set<EmailCode>();

    public DbSet<RoleRequest> RoleRequests => Set<RoleRequest>();

    public DbSet<PendingSignUp> PendingSignUps => Set<PendingSignUp>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<RoleRequest>(e =>
        {
            e.ToTable("RoleRequest", "identity", b => b.HasCheckConstraint("CK_RoleRequest_TwoPeople", "[DecidedByUserId] IS NULL OR ([DecidedByUserId] <> [RequestedByUserId] AND [DecidedByUserId] <> [UserId])"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.RoleCode).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.HasIndex(x => x.State);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleCode).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<BusinessUnit>().WithMany().HasForeignKey(x => x.BusinessUnitId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<PendingSignUp>(e =>
        {
            e.ToTable("PendingSignUp", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.EmailEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.EmailFp).HasColumnType("binary(32)");
            e.HasIndex(x => x.EmailFp);
            e.Property(x => x.PasswordHash).HasColumnType("varchar(500)");
            e.Property(x => x.DetailsEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.IpEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.CodeHash).HasColumnType("binary(32)");
            e.HasIndex(x => x.ExpiresAt);
        });
        modelBuilder.Entity<BusinessUnit>(e =>
        {
            e.ToTable("BusinessUnit", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasColumnType("varchar(60)");
            e.Property(x => x.Name).HasMaxLength(200);
        });
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("User", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.Property(x => x.UserType).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.HasIndex(x => x.State);
            e.Property(x => x.EmailEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.SignUpDetailsEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.EmailFp).HasColumnType("binary(32)");
            e.HasIndex(x => x.EmailFp).IsUnique();
            e.Property(x => x.PasswordHash).HasColumnType("varchar(500)");
            e.Property(x => x.SecurityStamp).HasColumnType("varchar(60)");
            e.Property(x => x.RowVersion).IsRowVersion();
        });
        modelBuilder.Entity<StaffProfile>(e =>
        {
            e.ToTable("StaffProfile", "identity");
            e.HasKey(x => x.UserId);
            e.Property(x => x.UserId).ValueGeneratedNever();
            e.HasOne<User>().WithOne().HasForeignKey<StaffProfile>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.SubjectId);
            e.Property(x => x.NameEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.WorkPhoneEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.DepartmentCode).HasColumnType("varchar(60)");
            e.HasOne<BusinessUnit>().WithMany().HasForeignKey(x => x.BusinessUnitId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Role>(e =>
        {
            e.ToTable("Role", "identity");
            e.HasKey(x => x.RoleCode);
            e.Property(x => x.RoleCode).HasColumnType("varchar(60)");
            e.Property(x => x.Name).HasMaxLength(200);
        });
        modelBuilder.Entity<UserRole>(e =>
        {
            e.ToTable("UserRole", "identity", b => b.HasCheckConstraint("CK_UserRole_TwoPeople", "[ApprovedByUserId] <> [GrantedByUserId]"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.RoleCode).HasColumnType("varchar(60)");
            e.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleCode).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<BusinessUnit>().WithMany().HasForeignKey(x => x.BusinessUnitId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<PermissionRule>(e =>
        {
            e.ToTable("PermissionRule", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.RuleKind).HasColumnType("varchar(60)");
            e.Property(x => x.ItemCode).HasColumnType("varchar(60)");
            e.Property(x => x.RoleCode).HasColumnType("varchar(60)");
            e.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleCode).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.AccessCode).HasColumnType("varchar(60)");
            e.Property(x => x.ScopeCode).HasColumnType("varchar(60)");
            e.HasIndex(x => new { x.RuleKind, x.ItemCode, x.RoleCode, x.VersionNo }).IsUnique();
        });
        modelBuilder.Entity<MfaMethod>(e =>
        {
            e.ToTable("MfaMethod", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.SubjectId);
            e.Property(x => x.Kind).HasColumnType("varchar(60)");
            e.Property(x => x.SecretEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.CredentialIdHash).HasColumnType("binary(32)");
            e.Property(x => x.PublicKey).HasColumnType("varbinary(1024)");
        });
        modelBuilder.Entity<RecoveryCode>(e =>
        {
            e.ToTable("RecoveryCode", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.CodeHash).HasColumnType("binary(32)");
        });
        modelBuilder.Entity<Session>(e =>
        {
            e.ToTable("Session", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.SubjectId);
            e.Property(x => x.TokenHash).HasColumnType("binary(32)");
            e.Property(x => x.EndReason).HasColumnType("varchar(60)");
            e.Property(x => x.IpEnc).HasColumnType("varbinary(1000)");
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.Property(x => x.StageCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<SignInAttempt>(e =>
        {
            e.ToTable("SignInAttempt", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.EmailFp).HasColumnType("binary(32)");
            e.HasIndex(x => x.EmailFp);
            e.Property(x => x.ResultCode).HasColumnType("varchar(60)");
            e.Property(x => x.IpEnc).HasColumnType("varbinary(1000)");
        });
        modelBuilder.Entity<EmailCode>(e =>
        {
            e.ToTable("EmailCode", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.EmailFp).HasColumnType("binary(32)");
            e.HasIndex(x => x.EmailFp);
            e.Property(x => x.CodeHash).HasColumnType("binary(32)");
            e.Property(x => x.Purpose).HasColumnType("varchar(60)");
        });
    }
}
