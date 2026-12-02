using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Onboarding.Data;
using Vms.Security;

namespace Vms.Onboarding.Application;

internal sealed class Rates(OnboardingDbContext db, IPiiProtector pii) : IRates
{
    private const string TermType = "onboarding.CommercialTerm";

    public async Task<VendorRate?> OfAsync(Guid vendorId, string service, CancellationToken ct)
    {
        var found = await (from c in db.Contracts.AsNoTracking()
                           join a in db.Applications.AsNoTracking() on c.ApplicationId equals a.Id
                           join t in db.Terms.AsNoTracking() on c.Id equals t.ContractId
                           where c.VendorId == vendorId && a.ServiceCode == service && c.Kind == DocumentKind.Sow && c.State == ContractState.Signed && !t.IsReplaced
                           orderby c.SignedAt descending
                           select t).FirstOrDefaultAsync(ct);
        return found is null ? null : new VendorRate(
            found.UnitCode,
            decimal.Parse(await pii.UnprotectAsync(found.RateEnc, new PiiLocation(TermType, "RateEnc", found.Id, found.SubjectId, DataGroup.Contracts), ct), CultureInfo.InvariantCulture),
            found.CurrencyCode,
            await pii.UnprotectAsync(found.PaymentTermEnc, new PiiLocation(TermType, "PaymentTermEnc", found.Id, found.SubjectId, DataGroup.Contracts), ct));
    }
}
