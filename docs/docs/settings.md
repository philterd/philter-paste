# Settings

To open Settings, click the **gear** at the top right of the main window, or right-click the Philter
Paste icon in the notification area and choose **Settings**. Changes take effect immediately; there's
nothing to save. To go back, click the **back arrow** at the top left.

![The Settings page: the Preset list, the Redact these checkboxes with the Healthcare kinds ticked, the Hotkey section with Ctrl+Shift+R, and Start at sign-in](img/settings.png)

*The top of the Settings page. Scroll down for Clipboard history, Session, and About.*

## Preset

Picks a ready-made set of filters: **Healthcare**, **Legal**, **Financial**, or **General**. It's a
starting point: change any switch below afterwards. When the switches no longer match a preset, this
shows **Custom**. See [Presets](supported-filters.md#presets).

## Redact these

A checkbox for each kind of information Philter Paste can redact. Tick the ones you want. The
[Supported Filters](supported-filters.md) page describes each one.

When **Names** is ticked, a note explains that names are found by an on-device model on a best-effort
basis. If the name model is missing from your installation, a warning says so instead; reinstall
Philter Paste to restore it.

## Hotkey

- **Redact clipboard**: the shortcut that redacts the clipboard from any app. The default is
  **Ctrl+Shift+R**. To change it, click the box (it says **Press a shortcut**) and press the new
  shortcut. The keys you're holding show as you press them, and the new hotkey works as soon as you
  release. It must use **Ctrl**, **Alt**, or the **Windows** key with another key. Press **Esc** to
  leave the box without changing anything. While the box is selected, the hotkey is paused, so pressing
  it records it instead of redacting. If another app already uses the shortcut, Philter Paste says so.
    - **Turn off** removes the hotkey. The box then says **Off**.
    - **Reset** goes back to **Ctrl+Shift+R**.
- **Show a notification after redacting**: shows what the hotkey redacted, with **Review** and **Remove
  from history** buttons. On by default. Philter Paste still tells you if the clipboard couldn't be
  redacted when this is off.

See [The Hotkey](hotkey.md).

## Start at sign-in

**Start Philter Paste when I sign in to Windows**: Philter Paste starts in the notification area, ready
for the hotkey, without opening its window. Off by default.

You can also turn this on or off in Windows **Settings → Apps → Startup**. If you turned it off there,
Philter Paste can't turn it back on: the checkbox is greyed out and a note explains why; switch it on in
Windows Settings instead. If your organization manages this setting, the checkbox is greyed out and
says so.

## Clipboard history

**Keep redacted text out of Windows clipboard history and sync**: On by default. Restored text is always
kept out, whatever this says. See [Privacy and the Clipboard](privacy.md).

## Session

**Clear after**: when Philter Paste forgets its placeholders.

- **1 hour idle** (the default): an hour after you last copied redacted text or restored a reply, and
  whenever Philter Paste exits.
- **When Philter Paste exits**: only when Philter Paste exits, or when you click **Clear session**.

See [Placeholders and Sessions](sessions.md).

## Work license

Shows whether a work license is entered on this computer and, if so, the email it's for, its seats, and
the date it runs through. Philter Paste is free for personal use and for trying it out; work use needs a
subscription. Nothing is locked either way. From here you can:

- **Say how you use Philter Paste**: **Personal use** or **Work**. Only work use without a license shows
  the reminder bar in the main window.
- **Enter your subscription**: type the email address you subscribed with, click **Send code**, then
  enter the emailed code and click **Verify**.
- **Import a license file...**, for a computer that's never online.
- **Remove license**, once one is entered.
- Open **Plans and pricing** or **Your account** (account.philterd.ai, where you can download a license
  file) in your browser.

If your IT department set a [managed license](licensing.md#licensing-a-managed-deployment) for everyone
on the computer, this section shows the subscription's email and seats and says it was set by your IT
department, with nothing to enter, import, or remove.

See [Licensing & Support](licensing.md#entering-your-subscription).

## About

Shows the version of Philter Paste you have and your license: licensed for work use and through when,
personal use, or no work license. It also has links to:

- **Help and documentation**: opens Philter Paste's help on philterd.ai in your browser. You can also
  press **F1** in the Philter Paste window, or choose **Help** from the notification-area icon's menu.
- **Send feedback**: starts an email to support@philterd.ai in your email app, with your version in the
  subject. If no email app is set up, Philter Paste shows the address instead.
- **License agreement**: the Philterd Commercial License Agreement, on philterd.ai.
- **Privacy policy**: Philterd's privacy policy, on philterd.ai.
- **Third-party notices**: opens a text file, in your text editor, with the licenses of the open-source
  software and the name model that Philter Paste includes.

**Check for updates** asks philterd.ai for the latest version now and says whether you have it, with a
**Download** link when there's a newer one. **Check for updates and license agreement changes
automatically** (on by default) does the same about once a day, and asks you to agree again if Philterd
updates the license agreement. Your IT department can turn the automatic check off. See
[Licensing & Support](licensing.md#network-use).

**About Philter Paste** in the notification-area icon's menu opens this page at the About section.
