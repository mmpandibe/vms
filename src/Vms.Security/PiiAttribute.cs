namespace Vms.Security;

/// <summary>Marks an encrypted property and names the key group that protects it.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class PiiAttribute(DataGroup group) : Attribute
{
    public DataGroup Group { get; } = group;
}
