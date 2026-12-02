namespace Vms.Security;

/// <summary>A value cannot be read: its key was destroyed, or it was changed or moved. The message carries no PII.</summary>
public sealed class PiiUnavailableException : Exception
{
    public PiiUnavailableException()
    {
    }

    public PiiUnavailableException(string message)
        : base(message)
    {
    }

    public PiiUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>True when the key no longer exists, for example after a deletion.</summary>
    public bool KeyDestroyed { get; init; }
}
