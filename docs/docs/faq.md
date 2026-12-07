# Frequently Asked Questions

Common questions about Philter Paste. Follow the links for more detail.

## Does my text leave my computer?

No. Philter Paste redacts on your computer, including name detection, and doesn't send your text
anywhere. You choose where to paste the redacted text. See [Privacy and the Clipboard](privacy.md).

## Does Philter Paste work with ChatGPT, Claude, Gemini, or Copilot?

Yes, with any of them, and with any other app or website. Philter Paste doesn't connect to an AI
assistant itself: it gives you redacted text to paste, and turns the reply back into readable text.

## Is it guaranteed to catch everything?

No. Patterns such as SSNs, credit card numbers, and routing numbers are matched exactly, but names are
found by an AI model on a best-effort basis, and some kinds of information, such as street addresses,
aren't redacted at all. Always read the redacted text before you send it. See
[Redaction Accuracy](mistakes.md).

## Why wasn't a name redacted?

Name detection is best-effort: the model can miss names with no sentence around them, such as a list
with one name per line, and some unusual names.
Check that **Names** is on in [Settings](settings.md#redact-these). If the main window says **Names are
not being redacted**, the name model is missing; reinstall Philter Paste.

## Why was something redacted that isn't private?

Some patterns also match ordinary text. For example, a five-digit number can be a real ZIP code. Click
the placeholder to [undo the redaction](redacting-text.md#undoing-a-redaction).

## Why does the AI's reply still show [PERSON-1] after I restore it?

The placeholder isn't in the current session. Either the session was cleared (after an hour without use,
when you clicked **Clear session**, or when Philter Paste exited), or the placeholder came from text that
you didn't copy from Philter Paste. See [Restoring AI Replies](restoring-replies.md#what-can-be-restored).

## Can I keep my placeholders for tomorrow?

No. Placeholders are kept in memory only, and never saved, so they're gone when Philter Paste exits.
Setting **Clear after** to **When Philter Paste exits** keeps them for as long as Philter Paste is running.
See [Placeholders and Sessions](sessions.md).

## The hotkey doesn't do anything.

Check that Philter Paste is running (its icon is in the notification area) and that a hotkey is set in
[Settings](settings.md#hotkey). If another app uses the same shortcut, Settings says so; choose a
different one. If your free trial has ended, the hotkey tells you so with a notification.

## Where did the window go when I closed it?

Philter Paste keeps running in the notification area, next to the clock, so the hotkey keeps working.
Click its icon to open the window, or right-click it and choose **Exit** to close Philter Paste. See
[Getting Started](getting-started.md#philter-paste-keeps-running-in-the-notification-area).

## I started Philter Paste, but no window opened.

When Philter Paste starts at sign-in, or after an update, it starts in the notification area without
opening its window. Click its icon next to the clock to open it. If it was already running, opening it
again brings its window to the front.

## Does Philter Paste redact Word documents or PDFs?

No. Philter Paste works on text you paste or copy. For documents, see
[Philter Desktop](https://philterd.ai/philter-desktop/).

## Does Philter Paste work in languages other than English?

Philter Paste is designed for English text. Patterns such as email addresses, IBANs, and credit card
numbers are found in any language, but name detection is trained on English.

## Is it open source?

Yes. The source code is published under the Apache License 2.0, so you can check exactly what Philter
Paste does. Official builds from the Microsoft Store and from Philterd are licensed under the Philterd
Commercial License Agreement. See [Licensing & Support](licensing.md).

## How do I get help?

Choose **Settings → About → Send feedback**, or email [support@philterd.ai](mailto:support@philterd.ai).
Please don't include real private details. See [Licensing & Support](licensing.md).
