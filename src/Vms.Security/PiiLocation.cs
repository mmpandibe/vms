namespace Vms.Security;

/// <summary>
/// Where an encrypted value belongs. It is part of the encryption, so a value copied to another
/// row, column, person or group cannot be opened there.
/// </summary>
public readonly record struct PiiLocation(string Table, string Column, Guid RowId, Guid SubjectId, DataGroup Group);
