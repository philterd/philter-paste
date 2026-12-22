using PhilterPaste.Core.Licensing;

namespace PhilterPaste.Core.Tests.Licensing;

// The license an administrator sets in the machine policy value License, for managed deployments such as
// Citrix. It must be a genuine Philter Paste license, and its end date is deliberately ignored.
public class ManagedLicenseTests
{
    [Fact]
    public void AGenuineLicense_IsRead()
    {
        LicenseInfo? info = ManagedLicense.Read(TestLicenses.Valid, TestLicenses.Keys);
        Assert.Equal("jane@example.com", info?.Email);
        Assert.Equal(3, info?.Seats);
    }

    // No renewals in managed mode, so a license years past its end date still counts.
    [Fact]
    public void ALicenseLongPastItsEndDate_IsStillRead()
    {
        Assert.NotNull(ManagedLicense.Read(TestLicenses.Make(expires: "2020-01-01"), TestLicenses.Keys));
    }

    // As pasted into the registry: surrounding spaces or quotes, or wrapped onto several lines.
    [Theory]
    [InlineData("  {0}  ")]
    [InlineData("\"{0}\"")]
    [InlineData("{0}\r\n")]
    public void PastingNoise_IsIgnored(string format)
    {
        Assert.NotNull(ManagedLicense.Read(string.Format(format, TestLicenses.Valid), TestLicenses.Keys));
    }

    [Fact]
    public void ALicenseWrappedOntoSeveralLines_IsRead()
    {
        string token = TestLicenses.Valid;
        string wrapped = token[..40] + "\r\n" + token[40..80] + "\n" + token[80..];
        Assert.NotNull(ManagedLicense.Read(wrapped, TestLicenses.Keys));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1")]
    [InlineData("not a license")]
    public void NothingOrJunk_IsNoLicense(string? value)
    {
        Assert.Null(ManagedLicense.Read(value, TestLicenses.Keys));
    }

    [Fact]
    public void AnEditedLicense_IsNoLicense()
    {
        string token = TestLicenses.Valid;
        string tampered = token[..^4] + (token[^4] == 'A' ? "B" : "A") + token[^3..];
        Assert.Null(ManagedLicense.Read(tampered, TestLicenses.Keys));
    }

    [Fact]
    public void AnotherProductsLicense_IsNoLicense()
    {
        Assert.Null(ManagedLicense.Read(TestLicenses.Make(product: "philter-desktop"), TestLicenses.Keys));
    }

    [Fact]
    public void ATooLongValue_IsNoLicense()
    {
        Assert.Null(ManagedLicense.Read(new string('a', LicenseActivation.MaxLicenseFileBytes + 1), TestLicenses.Keys));
    }

    // Production keys only: a token signed with the test key doesn't count in a real build.
    [Fact]
    public void ATestKeyLicense_IsNoLicense_WithTheProductionKeys()
    {
        Assert.Null(ManagedLicense.Read(TestLicenses.Valid, LicenseToken.ProductionKeys));
    }

    [Fact]
    public void Describe_NamesTheSubscriberAndSeats_ButNoEndDate()
    {
        string text = ManagedLicense.Describe(ManagedLicense.Read(TestLicenses.Valid, TestLicenses.Keys)!);
        Assert.Equal("Licensed for work use by your organization, to jane@example.com (3 seats). Set by your IT department.", text);
    }

    [Fact]
    public void ThePolicyValue_IsNamedLicense_UnderThePolicyKey()
    {
        Assert.Equal("License", ManagedLicense.PolicyValueName);
        Assert.Equal(@"SOFTWARE\Policies\PhilterPaste", MachineLicenseFile.PolicyKeyPath);
    }
}
