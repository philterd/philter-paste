# Getting Started

This page covers installing Philter Paste, redacting your first text, and removing the app again.

## What you need

- A computer running **Windows 10 (version 1809 or later) or Windows 11**.
- An **Intel/AMD (x64)** PC or a **Windows on ARM (ARM64)** PC, such as a Copilot+ PC or a
  Snapdragon-based laptop. Philter Paste runs natively on both.

You do **not** need administrator rights, and Philter Paste does not need an internet connection to
redact.

## Getting Philter Paste

There are two ways to get Philter Paste. Both are the same app, and both are free to install: it's free
for personal use and for trying it out, and work use needs a subscription. See
[Licensing & Support](licensing.md#when-you-need-a-subscription).

### From the Microsoft Store

1. Search for **Philter Paste** in the Microsoft Store app.
2. Choose **Get** (it's free).
3. When it has installed, open it from the Start menu.

The Store keeps Philter Paste up to date automatically.

### From Philterd (businesses)

Businesses can also get copies signed by Philterd, as one of these:

- **An App Installer link** (a file ending in `.appinstaller`). Open the link and click **Install**.
  Windows installs Philter Paste and **keeps it up to date** from then on: it checks for a new version
  when Philter Paste starts and in the background, and updates it without asking.
- **An installer package** (a file ending in `.msixbundle`). Double-click it and click **Install**.
  This copy does not update itself; install a newer package over it to update.
- **A zip file**, for PCs where apps can't be installed. Extract it anywhere and run
  `PhilterPaste.exe`. Nothing is installed, and the app does not update itself, but it shows a
  notification when a newer version is out. To start it in the notification area without opening its
  window (for example, from a sign-in script), run
  `PhilterPaste.exe --background`.

The App Installer link and the installer package work on both kinds of PC: Windows installs the version
that matches yours. For the zip file, choose the one that matches your PC: `x64` for Intel/AMD PCs,
`arm64` for Windows on ARM.

## Your first time opening Philter Paste

The first time you open Philter Paste, it asks you to agree to the **Philterd Commercial License
Agreement**:

1. Choose **Read the agreement in your browser** to open it.
2. Choose how you'll use Philter Paste: **Personal use**, **Work use, and I'm trying it out**, or **Work
   use, and I have a subscription**. Personal use and trying it out are free; work use needs a
   subscription.
3. Choose **I Agree** to continue (it becomes available once you've done both), or **I Disagree** to
   close the app (closing the window disagrees too).

If you chose **Work use, and I have a subscription**, Settings opens at **Work license** next, so you can
[enter it](licensing.md#entering-your-subscription). Philter Paste does nothing at all, not even the
hotkey, until you have agreed. If Philterd updates the agreement, Philter Paste asks again once its
daily update check finds the new version. See [Licensing & Support](licensing.md#the-license-agreement). (If your IT department set a
[managed license](licensing.md#licensing-a-managed-deployment), you won't see this window.)

![The license agreement window, with a Read the agreement in your browser button, the personal or work use choices, and I Disagree and I Agree buttons](img/license-agreement.png)

*The license agreement, shown before Philter Paste does anything.*

Then the main window opens. It has two panes: **Your text** on the left and **Redacted, ready to paste**
on the right.

## Redacting your first text

1. Copy some text that contains a name, a phone number, or an email address.
2. Click **Paste from clipboard** at the bottom of the window (or click in **Your text** and press
   **Ctrl+V**).
3. The redacted version appears on the right, with each placeholder highlighted. Below it, Philter
   Paste lists what it found, such as *1 name* and *1 phone number*.
4. **Read the redacted text.** If something private was missed, don't send it; see
   [Redaction Accuracy](mistakes.md).
5. Click **Copy redacted** (or press **Ctrl+Shift+C**) and paste it into your AI assistant.

That's it. To put the details back into the AI's answer, see
[Restoring AI Replies](restoring-replies.md).

## Philter Paste keeps running in the notification area

Closing the window doesn't exit Philter Paste. It keeps running as an icon in the **notification area**
(next to the clock), so the [hotkey](hotkey.md) keeps working. The first time you close the window,
a notification reminds you of this.

- **Click the icon** to open the window again. Hovering over it shows the current hotkey.
- **Right-click the icon** for a menu:
    - **Open Philter Paste**
    - **Redact clipboard**, the same as pressing the [hotkey](hotkey.md), which is shown beside it
    - **Redact for**, to choose a [preset](supported-filters.md#presets)
    - **Clear session**, to forget the session's [placeholders](sessions.md) (greyed out when there's
      nothing to clear)
    - **Settings**, **Help**, and **About Philter Paste**
    - **Exit**, which closes Philter Paste completely and clears the session

If the icon is hidden, click the **^** arrow next to the clock to find it. You can drag it onto the
taskbar to keep it visible.

Only one copy of Philter Paste runs at a time. If you open it again from the Start menu while it's
running, the window of the copy that's already running comes to the front. This is true even if you have
more than one installed, such as a Store copy and a zip copy.

When Philter Paste is updated while it's running, Windows closes it to install the update and then starts
it again in the notification area, so the hotkey keeps working.

To have Philter Paste start whenever you sign in to Windows, turn on **Start at sign-in** in
[Settings](settings.md#start-at-sign-in).

## Uninstalling Philter Paste

1. Open the Windows **Settings** app and go to **Apps → Installed apps** (on Windows 10, **Apps &
   features**).
2. Find **Philter Paste** in the list.
3. Click it (or the **⋯** menu next to it), choose **Uninstall**, and confirm.

Uninstalling removes the app and its settings. Philter Paste never stores the text you redact, so there
is nothing else to clean up. If you used the zip file, exit Philter Paste and delete the folder you
extracted. To remove its settings too, delete `%AppData%\Philterd\PhilterPaste`, which holds your
settings, the record that you agreed to the license, and your work license if you entered one. Earlier
versions kept settings in `%LocalAppData%\Philterd\PhilterPaste`; delete that too if it's there.
