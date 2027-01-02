# Citrix and Virtual Desktops

Philter Paste runs separately in each user's session, and keeps everything it saves in that user's
profile. It never writes anywhere machine-wide, and never writes to the folder it's installed in. That
makes it a good fit for Citrix Virtual Apps and Desktops, Azure Virtual Desktop, Remote Desktop Services,
and other shared or non-persistent desktops. This page covers licensing, what to keep in users' profiles,
which copy to install, update checks, and how the clipboard behaves.

## Licensing

On shared desktops, license Philter Paste for everyone with one registry value on the session hosts: the
machines where users' sessions, and Philter Paste, run. Users' own devices don't need it.

1. Sign in at [account.philterd.ai](https://account.philterd.ai) and download the **Philter Paste**
   license file. It's a single line of text.
2. On the session hosts, set this machine policy value to the file's text:

    ```
    HKEY_LOCAL_MACHINE\SOFTWARE\Policies\PhilterPaste
        License  (String) = <the text of philter-paste-license.txt>
    ```

    Set it in the golden image, or with a computer Group Policy (*Computer Configuration → Preferences →
    Windows Settings → Registry*) or Citrix WEM targeting the session hosts. Group Policy is reapplied at
    every start, so it survives non-persistent hosts being reset, and is easy to change later.

That's all. Philter Paste reads it each time it starts, and while it holds a genuine Philter Paste
license:

- **Everyone on the host is licensed for work use**, with nothing kept in their profiles.
- **Users aren't asked to agree to the license agreement**, or whether they use Philter Paste for personal
  use or work: your organization accepted the agreement when it subscribed.
- **Nothing is renewed, and Philter Paste never contacts account.philterd.ai**, and it doesn't check
  philterd.ai for updates on its own, so hosts need no internet access for it. The license's end date
  isn't checked: it keeps working for as long as the value is set.
- **Settings → Work license** shows the subscription's email and seats, and says it was set by your IT
  department. Users can't remove or replace it.

Use it only on hosts used by people your subscription covers, and remove it if your subscription ends.
Philter Paste doesn't count seats or check whether the subscription is still paid. A value that isn't a
genuine Philter Paste license is ignored, and Philter Paste behaves as if it weren't set. Changes take
effect the next time Philter Paste starts. See
[Licensing a managed deployment](licensing.md#licensing-a-managed-deployment).

## What to keep in each user's profile

| What | Where |
|---|---|
| Settings (filters, preset, hotkey) | `%AppData%\Philterd\PhilterPaste` |
| The same, for the installer package (MSIX) | `%LocalAppData%\Packages\Philterd.PhilterPaste_*` |
| Start at sign-in (zip copy) | The `PhilterPaste` value under `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run` |

None of these contains any text the user redacted: that is only ever in memory. With the
[License value](#licensing) set, licensing needs nothing from the profile. If these aren't kept between
sessions, nothing breaks, but users' settings go back to the defaults each time they sign in. (Without the
License value, users would also be asked to agree to the license agreement at every sign-in.)

- **FSLogix profile containers** keep the whole profile, so there's nothing to configure.
- **Citrix Profile Management** and other folder-based profile tools: make sure
  `AppData\Roaming\Philterd\PhilterPaste` is kept. For the installer package, also include
  `AppData\Local\Packages\Philterd.PhilterPaste_*`, since Windows keeps an MSIX app's files there.

## Which copy to install

Philterd's copies for businesses come as an App Installer link, an installer package
(`.msixbundle`), or a zip file. See [Getting Started](getting-started.md#from-philterd-businesses). The
App Installer link installs Philter Paste for each user separately and keeps it up to date, so it suits
persistent desktops better than shared images; on a shared image, use one of these:

- **The zip file** is the simplest choice on a shared image. Extract it to a folder on the image, such as
  `C:\Program Files\Philter Paste`. The folder can be read-only: Philter Paste saves nothing there, only
  in `%AppData%` as above. To start Philter Paste in the notification area when users sign in, run
  `PhilterPaste.exe --background` from a sign-in script, or let users turn on
  [Start at sign-in](settings.md#start-at-sign-in).
- **The installer package** works with MSIX app attach or when installed in the image. Keep its folder
  under `%LocalAppData%\Packages` in users' profiles, as above.

Each user's session runs its own copy of Philter Paste, including its on-device name model, so allow for
that in each host's memory when sizing it.

## Update checks

Philter Paste checks philterd.ai for a new version and a new license agreement when it starts and about
once a day (see [Network use](licensing.md#network-use)). With the [License value](#licensing) set, it
doesn't check on its own. Without it, each user's session checks, and the zip copy tells users when a
newer version is out, which they can't install on a session host. To turn the check off for everyone on
the host, set this machine policy value the same way as the License value:

```
HKEY_LOCAL_MACHINE\SOFTWARE\Policies\PhilterPaste
    DisableUpdateCheck  (DWORD) = 1
```

Users can still choose **Settings → About → Check for updates**. To update Philter Paste, replace the copy
on the image. Without the License value, users are then asked to agree to the license agreement
version that copy was released with.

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
