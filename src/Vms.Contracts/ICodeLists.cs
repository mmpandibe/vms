namespace Vms.Contracts;

public sealed record CodeItem(string Code, string Name);

/// <summary>Lists people choose from. Until the real lists arrive they are placeholders (O-03).</summary>
public interface ICodeLists
{
    /// <summary>What can be chosen now.</summary>
    IReadOnlyList<CodeItem> Get(string list);

    /// <summary>The name, also of an item that is no longer offered. An unknown code is its own name.</summary>
    string Name(string list, string code);
}
