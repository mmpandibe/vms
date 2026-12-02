using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security;
using Vms.Vendors.Data;

namespace Vms.Vendors.Application;

internal sealed class VendorProfiles(VendorsDbContext db, IPiiProtector pii) : IVendorProfiles
{
    public async Task<VendorHeader?> OfUserAsync(Guid userId, CancellationToken ct)
    {
        var row = await (from v in db.Vendors.AsNoTracking() join p in db.Profiles.AsNoTracking() on v.Id equals p.VendorId where v.UserId == userId select new { V = v, P = p }).SingleOrDefaultAsync(ct);
        if (row is null)
        {
            return null;
        }

        async Task<string?> Open(EncryptedValue? value, string column) => value is null ? null : await pii.UnprotectAsync(value, new PiiLocation("vendors.Profile", column, row.P.VendorId, row.P.SubjectId, DataGroup.Profile), ct);
        var name = row.V.VendorKind == "company"
            ? await Open(row.P.CompanyNameEnc, "CompanyNameEnc") ?? string.Empty
            : Join(" ", await Open(row.P.FirstNameEnc, "FirstNameEnc"), await Open(row.P.MiddleNameEnc, "MiddleNameEnc"), await Open(row.P.LastNameEnc, "LastNameEnc"));
        var address = Join(", ", await Open(row.P.AddressEnc, "AddressEnc"), await Open(row.P.CityEnc, "CityEnc"), await Open(row.P.StateEnc, "StateEnc"), await Open(row.P.PinCodeEnc, "PinCodeEnc"), row.V.CountryCode);
        return new VendorHeader(row.V.Id, row.V.SubjectId, row.V.VendorKind, row.V.CountryCode, name, address);
    }

    private static string Join(string with, params string?[] parts) => string.Join(with, parts.Where(p => !string.IsNullOrEmpty(p)));
}
