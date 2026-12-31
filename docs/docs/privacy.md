# Privacy and the Clipboard

## Your text stays on your computer

Philter Paste does all of its work on your own computer, including name detection. It doesn't send your
text, the redacted text, or anything about what you redact to Philterd or to any other service, and it
works without an internet connection.

It also doesn't **keep** your text:

- The text in the window exists only while Philter Paste is running. It is never saved to a file.
- [Placeholders](sessions.md), and the details they stand for, are kept in memory only, and forgotten
  when the session clears or Philter Paste exits.
- The only files Philter Paste saves are its settings (which filters are on, your hotkey, and similar
  choices), a record of which version of the license agreement you accepted and whether you use Philter
  Paste for personal use or work, and your work license if you enter one. None of them contains any of
  your text.

The only times Philter Paste uses the network are:

- To check a work license with account.philterd.ai: while you enter a subscription, and about once a
  month on computers where a license has been entered or imported. A computer with no license never
  contacts it, and neither does one where IT set a [managed license](licensing.md#licensing-a-managed-deployment).
  See [Licensing & Support](licensing.md#network-use).
- To check for updates: about once a day it downloads `https://philterd.ai/philterpaste.json`, a small
  file that names the latest version and the current license agreement. You can turn this off in
  **Settings → About**. See [Licensing & Support](licensing.md#network-use).
- To install updates (Microsoft Store copies, and business copies installed from an App Installer link).
- When you open a link such as **Help** or **Privacy policy** in your browser.

## Windows clipboard history

Windows can keep a history of everything you copy (press **Windows+V** to see it), and can sync it to
your other devices. That history is useful, but it means private text you copy stays on your computer,
and possibly in the cloud, after you've pasted it.

### Text that Philter Paste copies

- **Redacted text** is kept out of clipboard history and cloud sync **by default**. You can change this in
  [Settings](settings.md#clipboard-history) if you want redacted text in your history.
- **Restored text** is **always** kept out of clipboard history and cloud sync, because it contains your
  private details again.

### Text you copied yourself

When you copy private text in another app before redacting it, **Windows** puts that original into
clipboard history, if history is turned on. Philter Paste can't stop that, but it can help remove it:

- After the [hotkey](hotkey.md) redacts the clipboard, its notification has a **Remove from history**
  button. It deletes the original from clipboard history and leaves the redacted text on the clipboard.
- You can also remove items yourself: press **Windows+V**, click **⋯** on an item, and choose
  **Delete**.

If you don't use clipboard history, you can turn it off in Windows **Settings → System → Clipboard**.

## Notifications

Hotkey notifications say how many details were redacted and what kinds, such as *2 names, 1 phone
number*. They never show the details themselves.
