namespace Vms.Security.Data;

/// <summary>Database roles with only the rights they need. Run after the tables exist.</summary>
public static class DatabaseRoles
{
    public const string DataScript = """
        IF DATABASE_PRINCIPAL_ID('vms_app') IS NULL CREATE ROLE [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[identity] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[privacy] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[shared] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[documents] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[assistant] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[vendors] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[onboarding] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[notifications] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[catalog] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[work] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[integration] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[feedback] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[performance] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[billing] TO [vms_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[support] TO [vms_app];
        GRANT SELECT, INSERT ON SCHEMA::[audit] TO [vms_app];
        DENY UPDATE, DELETE ON SCHEMA::[audit] TO [vms_app];
        """;

    public const string KeysScript = """
        IF DATABASE_PRINCIPAL_ID('vms_keys_app') IS NULL CREATE ROLE [vms_keys_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::[keys].[SubjectKey] TO [vms_keys_app];
        GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::[keys].[FileKey] TO [vms_keys_app];
        GRANT SELECT, INSERT, UPDATE ON OBJECT::[keys].[FingerprintKey] TO [vms_keys_app];
        GRANT SELECT, INSERT, UPDATE ON OBJECT::[keys].[MasterKeyVersion] TO [vms_keys_app];
        GRANT SELECT, INSERT ON OBJECT::[keys].[DestroyLog] TO [vms_keys_app];
        """;
}
