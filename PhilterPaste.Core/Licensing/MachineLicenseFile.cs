// Copied from PhilterDesktop/MachineLicenseFile.cs. Differences: Philter Paste's path and policy key, and
// no retry or logging helpers (Philter Paste looks for the file once per start and has no log). Carry
// fixes between the two.

using System.Runtime.Versioning;
using Microsoft.Win32;

namespace PhilterPaste.Core.Licensing;

/// <summary>What happened to the machine-wide license file at startup.</summary>
public enum MachineLicenseImport
{
    /// <summary>No file at the path.</summary>
    NoFile,

    /// <summary>The file couldn't be read in time, or is too big to be a license.</summary>
    Unreadable,

    Empty,

    /// <summary>This file was already handled for this user.</summary>
    AlreadyHandled,

    Invalid,

    Expired,

    /// <summary>The user's own current license runs at least as long.</summary>
    KeptExisting,

    Imported,
}

/// <summary>
/// A license file an administrator places for every user of a computer, at
/// <c>%ProgramData%\Philterd\PhilterPaste\license.txt</c> or the path in the machine policy value
/// <c>HKLM\SOFTWARE\Policies\PhilterPaste\LicenseFile</c>. Each user's copy imports it at startup.
/// </summary>
public static class MachineLicenseFile
{
    public const string PolicyKeyPath = @"SOFTWARE\Policies\PhilterPaste";
    public const string PolicyValueName = "LicenseFile";

    /// <summary>How long startup waits for the file (it may be on an unreachable share).</summary>
    public static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(3);

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Philterd", "PhilterPaste", "license.txt");

    /// <summary>The policy path (quotes trimmed, environment variables expanded) if set, else the default.</summary>
    public static string ResolvePath(string? policyValue, string defaultPath)
    {
        string value = policyValue?.Trim().Trim('"').Trim() ?? string.Empty;
        return value.Length == 0 ? defaultPath : Environment.ExpandEnvironmentVariables(value);
    }

    /// <summary>The machine policy value only; a per-user (HKCU) value is deliberately ignored.</summary>
    [SupportedOSPlatform("windows")]
    public static string? ReadPolicyValue()
    {
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(PolicyKeyPath, writable: false);
            return key?.GetValue(PolicyValueName) as string;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Reads the file within <paramref name="timeout"/>. Returns found=false when there's no file, and
    /// found=true with null text when it can't be read in time, fails, or is too big. Never throws.
    /// </summary>
    public static (bool Found, string? Text) Read(string path, TimeSpan timeout) => Read(path, timeout, ReadCore);

    /// <summary>With the file read tests can replace.</summary>
    internal static (bool Found, string? Text) Read(string path, TimeSpan timeout, Func<string, (bool, string?)> readFile)
    {
        try
        {
            // Run even the existence check off-thread: a dead UNC path can block for a long time.
            Task<(bool, string?)> read = Task.Run(() => readFile(path));
            return read.Wait(timeout) ? read.Result : (true, null);
        }
        catch
        {
            return (true, null);
        }
    }

    private static (bool, string?) ReadCore(string path)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists)
            {
                return (false, null);
            }
            return file.Length > LicenseActivation.MaxLicenseFileBytes ? (true, null) : (true, File.ReadAllText(path));
        }
        catch
        {
            return (true, null);
        }
    }

    /// <summary>Finds, reads, and imports the file for this user. Never throws.</summary>
    public static MachineLicenseImport ImportAtStartup(WorkLicense license, string path, TimeSpan timeout, DateTime nowUtc)
    {
        (bool found, string? text) = Read(path, timeout);
        if (!found)
        {
            return MachineLicenseImport.NoFile;
        }
        if (text is null)
        {
            return MachineLicenseImport.Unreadable;
        }
        try
        {
            return license.ImportMachineFile(text, nowUtc);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // This user's profile can't be written; try again at the next start.
            return MachineLicenseImport.Unreadable;
        }
    }
}
