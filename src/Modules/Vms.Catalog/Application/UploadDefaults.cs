using Vms.Catalog.Domain;

namespace Vms.Catalog.Application;

internal sealed record UploadDefault(string Pattern, string Types);

/// <summary>File names from Appendix 5, used until a BU Head saves another rule.</summary>
internal static class UploadDefaults
{
    public const long MaxBytes = 25 * SetupRules.Megabyte;

    public static UploadDefault Of(string service) => service switch
    {
        "CE" => new("{code}_ed", "docx,tex,pdf"),
        "EP" => new("{code}_pred", "docx,tex,pdf"),
        "ATW" or "ATR" => new("{code}_alt text", "xlsx,docx"),
        "IDX" or "IDXP" => new("{code}_Index", "docx,pdf"),
        "P2W" => new("{code}*", "docx"),
        "XML" => new("{code}*", "xml,zip"),
        "MATH" => new("{code}*", "docx,tex"),
        "ACC" => new("{code}*", "pdf,epub,pptx,xml,zip"),
        "GR" => new("{code}*", "png,jpg,pdf,zip"),
        _ => new("{code}*", "docx,pdf,zip"),
    };
}
