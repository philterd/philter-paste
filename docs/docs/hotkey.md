# The Hotkey

The hotkey redacts the clipboard **from any app**, without opening Philter Paste's window. It's the
quickest way to use Philter Paste once you trust its settings.

## Using it

1. Select text in any app (an email, a patient note, a spreadsheet cell) and copy it with **Ctrl+C**.
2. Press **Ctrl+Shift+R**.
3. Paste with **Ctrl+V** wherever you're writing to the AI. What you paste is the redacted text.

The hotkey works whenever Philter Paste is running, including when its window is closed and it's waiting
in the notification area. You can also choose **Redact clipboard** from the notification-area icon's
menu.

The hotkey uses the same settings as the main window: the same kinds of information, and the same
[session](sessions.md), so a name redacted with the hotkey gets the same placeholder in the main window,
and the AI's reply can be restored there.

!!! warning "The hotkey skips the review step"
    In the main window you see the redacted text before you copy it. With the hotkey you don't, unless
    you click **Review**. Use the notification to check what was found, and review anything sensitive.
    Name detection in particular is best-effort.

## The notification

After the hotkey redacts the clipboard, a notification says what happened:

- **Clipboard redacted**, with a count and a summary such as *2 names, 1 phone number*. If Windows
  clipboard history is on, it adds that the original is still in clipboard history. It has two buttons:
    - **Review** opens the main window in **Redact** with your original text in **Your text** (replacing
      whatever was there), so you can see the redactions, undo any you don't want, and copy again.
      Clicking the notification itself does the same.
    - **Remove from history** appears when Windows clipboard history is on. Windows kept a copy of the
      original text when you copied it; this deletes that copy and leaves the redacted text on the
      clipboard. Windows only lets the app in front read clipboard history, so Philter Paste may bring
      its window to the front to do this. If the session has been cleared since, Philter Paste no longer
      has the original and asks you to remove it yourself (press **Windows+V**). See
      [Privacy and the Clipboard](privacy.md).
- **Nothing to redact**: Philter Paste found nothing to redact, so the clipboard is unchanged.
- **No text to redact**: the clipboard holds something other than text, such as a picture or a file.
- **The clipboard wasn't redacted**: another app was using the clipboard. Its contents are unchanged;
  try again.

Clicking any of the other notifications opens the main window. A new hotkey notification replaces the
previous one, so they don't pile up.

You can turn these notifications off in [Settings](settings.md#hotkey). Philter Paste still tells you
if the clipboard couldn't be redacted, and if your free trial has ended.

So that **Review** and **Remove from history** work, Philter Paste remembers the original text of your
last five hotkey redactions, **in memory only**. It forgets them when the session is cleared or Philter
Paste exits.

## Changing the hotkey

Open [Settings](settings.md#hotkey), click the **Redact clipboard** box, and press the shortcut you want.
A hotkey must use **Ctrl**, **Alt**, or the **Windows** key together with another key, for example
**Ctrl+Alt+P**. Shift alone isn't enough, because it would take over a key you type.

If another app already uses that shortcut, Philter Paste says so; choose a different one. **Reset**
goes back to **Ctrl+Shift+R**, and **Turn off** removes the hotkey altogether.
