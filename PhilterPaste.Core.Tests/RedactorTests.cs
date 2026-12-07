using PhilterPaste.Core;

namespace PhilterPaste.Core.Tests;

public class RedactorTests
{
    // Pattern-based tests run without the name model; name tests need it (set PHEYE_MODEL_DIR).
    private static readonly Redactor PatternsOnly = new(nameModelDirectory: "does-not-exist");

    private static readonly RedactionKind[] PatternKinds =
        RedactionKindInfo.All.Where(k => k != RedactionKind.Names).ToArray();

    [Fact]
    public void ReplacesEmailAndPhoneWithNumberedPlaceholders()
    {
        var session = new RedactionSession();
        var result = PatternsOnly.Redact(
            "Reach her at (555) 014-2290 or m.alvarez@example.com.", PatternKinds, session);

        Assert.Equal("Reach her at [PHONE-1] or [EMAIL-1].", result.Text);
        Assert.Equal(2, result.Redactions.Count);
        Assert.Equal("1 email address, 1 phone number", result.Summary);
    }

    [Fact]
    public void PhoneNumberBeforeDrIsRedactedWhole()
    {
        // The street address filter (since removed) read "683-2291 about ... Dr" as an address and left
        // the area code behind.
        var result = PatternsOnly.Redact(
            "She called 412-683-2291 about her visit with Dr. Smith.", PatternKinds, new RedactionSession());

        Assert.Equal("She called [PHONE-1] about her visit with Dr. Smith.", result.Text);
    }

    [Fact]
    public void OffsetsPointAtOriginalAndPlaceholder()
    {
        var session = new RedactionSession();
        const string input = "Email a@example.com now";
        var result = PatternsOnly.Redact(input, [RedactionKind.EmailAddresses], session);

        var r = Assert.Single(result.Redactions);
        Assert.Equal("a@example.com", input[r.SourceStart..r.SourceEnd]);
        Assert.Equal("[EMAIL-1]", result.Text[r.OutputStart..r.OutputEnd]);
        Assert.Same(r, result.At(r.OutputStart));
        Assert.Null(result.At(0));
    }

    [Fact]
    public void SameValueGetsSamePlaceholderOnlyAfterCommit()
    {
        var session = new RedactionSession();
        var first = PatternsOnly.Redact("a@example.com", [RedactionKind.EmailAddresses], session);
        Assert.Equal("[EMAIL-1]", first.Text);
        Assert.Equal(0, session.PlaceholderCount);

        session.Commit(first);
        Assert.Equal(1, session.PlaceholderCount);

        var second = PatternsOnly.Redact("b@example.com and A@Example.com", [RedactionKind.EmailAddresses], session);
        Assert.Equal("[EMAIL-2] and [EMAIL-1]", second.Text);
    }

    [Fact]
    public void RepeatedValueInOneTextSharesPlaceholder()
    {
        var session = new RedactionSession();
        var result = PatternsOnly.Redact("a@example.com, b@example.com, a@example.com",
            [RedactionKind.EmailAddresses], session);

        Assert.Equal("[EMAIL-1], [EMAIL-2], [EMAIL-1]", result.Text);
    }

    [Fact]
    public void KeptValueIsLeftInTheText()
    {
        var session = new RedactionSession();
        session.Keep("a@example.com");
        var result = PatternsOnly.Redact("a@example.com and b@example.com", [RedactionKind.EmailAddresses], session);

        Assert.Equal("a@example.com and [EMAIL-1]", result.Text);
    }

    [Fact]
    public void DisabledKindIsNotRedacted()
    {
        var session = new RedactionSession();
        var result = PatternsOnly.Redact("a@example.com, 555-867-5309", [RedactionKind.PhoneNumbers], session);

        Assert.Equal("a@example.com, [PHONE-1]", result.Text);
    }

    [Fact]
    public void NoKindsReturnsInputUnchanged()
    {
        var result = PatternsOnly.Redact("a@example.com", [], new RedactionSession());
        Assert.Equal("a@example.com", result.Text);
        Assert.Empty(result.Redactions);
    }

    [Fact]
    public void DetectsSsnAndRoutingNumber()
    {
        var session = new RedactionSession();
        var result = PatternsOnly.Redact("SSN 123-45-6789, routing 021000021.", PatternKinds, session);

        Assert.Equal("SSN [SSN-1], routing [ROUTING-1].", result.Text);
        Assert.Equal("1 SSN, 1 routing number", result.Summary);
    }

    [Theory]
    [InlineData("Routing 021000022.")] // Fails the ABA checksum.
    [InlineData("Order 123456789 shipped.")]
    [InlineData("MRN: 00482913.")] // Medical record numbers are no longer redacted.
    [InlineData("Order A1234567 shipped.")] // Nor driver's license numbers, which matched this.
    public void LeavesNumbersThatAreNotRoutingNumbers(string input)
    {
        var result = PatternsOnly.Redact(input, [RedactionKind.BankRoutingNumbers], new RedactionSession());

        Assert.Equal(input, result.Text);
    }

    [Theory]
    [InlineData("Pittsburgh, PA 15213", "Pittsburgh, PA [ZIP-1]")]
    [InlineData("Pittsburgh, PA 15213-3890", "Pittsburgh, PA [ZIP-1]")]
    [InlineData("Order 54321 shipped", "Order 54321 shipped")] // Not a real ZIP code.
    [InlineData("Invoice 99999 totals $50.", "Invoice 99999 totals $50.")]
    [InlineData("Invoice 00000 totals $50.", "Invoice 00000 totals $50.")]
    public void RedactsOnlyRealZipCodes(string input, string expected)
    {
        var result = PatternsOnly.Redact(input, [RedactionKind.ZipCodes], new RedactionSession());

        Assert.Equal(expected, result.Text);
    }

    [Theory]
    [InlineData("Pay to GB82WEST12345698765432 today.", "Pay to [IBAN-1] today.")]
    [InlineData("Pay to GB82 WEST 1234 5698 7654 32 today.", "Pay to [IBAN-1] today.")]
    [InlineData("Pay to GB82WEST12345698765433 today.", "Pay to GB82WEST12345698765433 today.")] // Bad checksum.
    public void RedactsOnlyValidIbans(string input, string expected)
    {
        var result = PatternsOnly.Redact(input, [RedactionKind.Ibans], new RedactionSession());

        Assert.Equal(expected, result.Text);
    }

    [Fact]
    public void FinancialAndLegalPresetsIncludeIbans()
    {
        Assert.Contains(RedactionKind.Ibans, Presets.Financial.Kinds);
        Assert.Contains(RedactionKind.Ibans, Presets.Legal.Kinds);
        Assert.DoesNotContain(RedactionKind.Ibans, Presets.Healthcare.Kinds);
        Assert.DoesNotContain(RedactionKind.Ibans, Presets.General.Kinds);
    }

    [Fact]
    public void WarmUpUsesNoPlaceholderNumbers()
    {
        var redactor = new Redactor(nameModelDirectory: "does-not-exist");
        redactor.WarmUp(PatternKinds);

        var session = new RedactionSession();
        Assert.Equal("[EMAIL-1]", redactor.Redact("a@example.com", PatternKinds, session).Text);
        Assert.Equal(0, session.PlaceholderCount);
    }

    [Fact]
    public void ClearRestartsNumbering()
    {
        var session = new RedactionSession();
        session.Commit(PatternsOnly.Redact("a@example.com", [RedactionKind.EmailAddresses], session));
        session.Clear();

        var result = PatternsOnly.Redact("b@example.com", [RedactionKind.EmailAddresses], session);
        Assert.Equal("[EMAIL-1]", result.Text);
        Assert.Equal(0, session.PlaceholderCount);
    }

    [SkippableNameModelFact]
    public void DetectsNamesWithTheOnDeviceModel()
    {
        var redactor = new Redactor();
        Assert.True(redactor.CanDetectNames, $"The name model isn't in '{NameModel.DefaultDirectory}'.");
        var session = new RedactionSession();
        var result = redactor.Redact(
            "Please write a referral letter for Maria Alvarez. She saw Dr. Owen Hartley last week.",
            Presets.Healthcare.Kinds, session);

        Assert.DoesNotContain("Maria Alvarez", result.Text);
        Assert.DoesNotContain("Owen Hartley", result.Text);
        Assert.Contains("[PERSON-1]", result.Text);
        Assert.Contains("[PERSON-2]", result.Text);
    }
}

/// <summary>
/// A fact that needs the name model. Skipped when <c>PHEYE_MODEL_DIR</c> isn't set and the model isn't
/// beside the tests. When <c>PHEYE_MODEL_DIR</c> is set (build.ps1 sets it), it always runs, so a wrong
/// path fails instead of passing by skipping.
/// </summary>
public sealed class SkippableNameModelFactAttribute : FactAttribute
{
    public SkippableNameModelFactAttribute()
    {
        var required = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PHEYE_MODEL_DIR"));
        if (!required && !NameModel.HasModelFiles(NameModel.DefaultDirectory))
        {
            Skip = "Name model not found; set PHEYE_MODEL_DIR to run.";
        }
    }
}
