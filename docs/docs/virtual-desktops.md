# Citrix and Virtual Desktops

Philter Paste runs separately in each user's session, and keeps everything it saves in that user's
profile. It never writes anywhere machine-wide, and never writes to the folder it's installed in. That
makes it a good fit for Citrix Virtual Apps and Desktops, Azure Virtual Desktop, Remote Desktop Services,
and other shared or non-persistent desktops. This page covers what to keep in users' profiles, which copy
to install, licensing, and how the clipboard behaves.

## What to keep in each user's profile

| What | Where |
|---|---|
| Settings, the license agreement and personal-or-work answer, and the work license | `%AppData%\Philterd\PhilterPaste` |
| The same files, for the installer package (MSIX) | `%LocalAppData%\Packages\Philterd.PhilterPaste_*` |
| Start at sign-in (zip copy) | The `PhilterPaste` value under `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run` |

None of these contains any text the user redacted: that is only ever in memory. If they aren't kept
between sessions, nothing breaks, but each user is asked to agree to the license agreement every time
they sign in, their settings go back to the defaults, and a work license entered by hand is lost (a
[machine-wide license file](#licensing) is imported again each time).

- **FSLogix profile containers** keep the whole profile, so there's nothing to configure.
- **Citrix Profile Management** and other folder-based profile tools: make sure
  `AppData\Roaming\Philterd\PhilterPaste` is kept. For the installer package, also include
  `AppData\Local\Packages\Philterd.PhilterPaste_*`, since Windows keeps an MSIX app's files there.

## Which copy to install

Philterd's copies for businesses come as an App Installer link, an installer package (`.msix`), or a zip
file. See [Getting Started](getting-started.md#from-philterd-businesses). The App Installer link installs
Philter Paste for each user separately and keeps it up to date, so it suits persistent desktops better
than shared images; on a shared image, use one of these:

- **The zip file** is the simplest choice on a shared image. Extract it to a folder on the image, such as
  `C:\Program Files\Philter Paste`. The folder can be read-only: Philter Paste saves nothing there, only
  in `%AppData%` as above. To start Philter Paste in the notification area when users sign in, run
  `PhilterPaste.exe --background` from a sign-in script, or let users turn on
  [Start at sign-in](settings.md#start-at-sign-in).
- **The installer package** works with MSIX app attach or when installed in the image. Keep its folder
  under `%LocalAppData%\Packages` in users' profiles, as above.

Each user's session runs its own copy of Philter Paste, including its on-device name model, so allow for
that in each host's memory when sizing it.

## Licensing

To license everyone at once, put the Philter Paste license file from
[account.philterd.ai](https://account.philterd.ai) in the image, in
`%ProgramData%\Philterd\PhilterPaste\`. It downloads as `philter-paste-license.txt`, which works as it
is, or you can rename it to `license.txt`. Or set the `LicenseFile` machine policy value to a
copy on a network share. Philter Paste only reads it, and imports it into each user's profile when it
starts, so users are never asked whether they use it for personal use or work. See
[Licensing many computers at once](licensing.md#licensing-many-computers-at-once).

About once a month, Philter Paste checks a license with `https://account.philterd.ai` to pick up
renewals. You don't need to replace the file when the subscription renews: once the file's license has
ended, each session renews it online when Philter Paste starts, for as long as the subscription is paid.
On profiles that aren't kept between sessions, that means a renewal at each sign-in, so allow HTTPS to
`account.philterd.ai` from your hosts. If they can't reach it, the license still works until the date it
runs through, plus 30 days; replace the file with a new one before then. Redaction itself never uses the
network. See [Network use](licensing.md#network-use).

## The clipboard and the hotkey

- **Each session has its own clipboard and its own [hotkey](hotkey.md).** The hotkey works while the
  session has the keyboard: in a full desktop, whenever the user is in it; with published apps, while one
  of that session's apps is active.
- **Citrix copies the clipboard between the session and the user's own device**, if your policies allow
  it. That means text copied on the device can be redacted in the session, and the result pasted back on
  the device.
- **Clipboard history on the user's device.** Philter Paste asks Windows in the session to keep text it
  copies out of clipboard history (see [Privacy and the Clipboard](privacy.md#windows-clipboard-history)).
  That request may not reach the user's own device when Citrix copies the clipboard across, so the
  device's clipboard history can keep it. This matters most for text **restored** from an AI reply, which
  contains the real details. If that's a concern, turn off clipboard history on users' devices, or limit
  clipboard copying in your Citrix policies.
