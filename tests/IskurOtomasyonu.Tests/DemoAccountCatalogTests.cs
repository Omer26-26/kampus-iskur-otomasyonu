using IskurOtomasyonu.Security;
using Xunit;

namespace IskurOtomasyonu.Tests;

public sealed class DemoAccountCatalogTests
{
    [Fact]
    public void QuickLoginAllowsOnlyListedSeedAccounts()
    {
        Assert.Equal(6, DemoAccountCatalog.Accounts.Count);
        Assert.Equal(RoleNames.Student, DemoAccountCatalog.Find("ELIF.YILMAZ@OGR.SELCUK.EDU.TR")?.Role);
        Assert.Equal(RoleNames.Advisor, DemoAccountCatalog.Find("danisman@selcuk.edu.tr")?.Role);
        Assert.Null(DemoAccountCatalog.Find("other@ogr.selcuk.edu.tr"));
        Assert.Null(DemoAccountCatalog.Find(null));
    }

    [Fact]
    public void EveryQuickLoginAccountHasDistinctEmailAndExpectedRole()
    {
        var accounts = DemoAccountCatalog.Accounts;
        Assert.Equal(accounts.Count, accounts.Select(x => x.Email).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(accounts, account => Assert.Contains(account.Role,
            new[] { RoleNames.Student, RoleNames.Coordinator, RoleNames.Advisor,
                RoleNames.DepartmentHead, RoleNames.FacultySecretary, RoleNames.DeanOffice }));
    }
}
