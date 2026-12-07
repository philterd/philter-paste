using PhilterPaste.Core;

namespace PhilterPaste.Core.Tests;

public class RestorerTests
{
    private static readonly Redactor PatternsOnly = new(nameModelDirectory: "does-not-exist");

    private static RedactionSession SessionWith(string text, params RedactionKind[] kinds)
    {
        var session = new RedactionSession();
        session.Commit(PatternsOnly.Redact(text, kinds, session));
        return session;
    }

    [Fact]
    public void PutsOriginalsBackInAReply()
    {
        var session = SessionWith("Email Maria.Alvarez@Example.com or call (555) 014-2290.",
            RedactionKind.EmailAddresses, RedactionKind.PhoneNumbers);

        var result = Restorer.Restore("I'll write to [EMAIL-1] and then call [PHONE-1].", session);

        Assert.Equal("I'll write to Maria.Alvarez@Example.com and then call (555) 014-2290.", result.Text);
        Assert.Equal(2, result.Restorations.Count);
        Assert.Empty(result.Unknown);

        var r = result.Restorations[0];
        Assert.Equal("Maria.Alvarez@Example.com", result.Text[r.OutputStart..r.OutputEnd]);
        Assert.Equal(RedactionKind.EmailAddresses, r.Kind);
    }

    [Fact]
    public void MatchesPlaceholdersInAnyCaseAndRepeated()
    {
        var session = SessionWith("a@example.com", RedactionKind.EmailAddresses);

        var result = Restorer.Restore("[email-1], [Email-1] and [EMAIL-1]", session);

        Assert.Equal("a@example.com, a@example.com and a@example.com", result.Text);
    }

    [Fact]
    public void LeavesUnknownPlaceholdersAndListsThemOnce()
    {
        var session = SessionWith("a@example.com", RedactionKind.EmailAddresses);

        var result = Restorer.Restore("[EMAIL-1], [PERSON-3], [person-3], [NOTOURS-1]", session);

        Assert.Equal("a@example.com, [PERSON-3], [person-3], [NOTOURS-1]", result.Text);
        Assert.Equal(["[PERSON-3]"], result.Unknown);
    }

    [Fact]
    public void DraftPlaceholdersAreNotRestored()
    {
        var session = new RedactionSession();
        PatternsOnly.Redact("a@example.com", [RedactionKind.EmailAddresses], session); // never copied

        var result = Restorer.Restore("[EMAIL-1]", session);

        Assert.Equal("[EMAIL-1]", result.Text);
        Assert.Equal(["[EMAIL-1]"], result.Unknown);
    }

    [Fact]
    public void ClearingTheSessionForgetsOriginals()
    {
        var session = SessionWith("a@example.com", RedactionKind.EmailAddresses);
        session.Clear();

        Assert.Equal("[EMAIL-1]", Restorer.Restore("[EMAIL-1]", session).Text);
    }
}
