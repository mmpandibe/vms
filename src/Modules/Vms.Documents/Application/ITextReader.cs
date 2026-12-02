namespace Vms.Documents.Application;

/// <summary>Reads the plain text of one file type.</summary>
public interface ITextReader
{
    string ContentType { get; }

    string? Read(byte[] content, int maxLength);
}
