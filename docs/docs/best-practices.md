# Best Practices

A few habits make Philter Paste much more effective.

## Before you send

- **Always read the redacted text.** Philter Paste is a first pass. Look especially at names, which are
  found on a best-effort basis. See [Redaction Accuracy](mistakes.md).
- **Check lists, signatures, and tables closely.** Names with no sentence around them, such as a list
  of attendees with one name per line, are the ones the name model most often misses.
- **Send only what the AI needs.** The safest detail is one you never paste. Trim your text to the part
  the AI actually needs to help you.
- **Remove what Philter Paste doesn't look for.** Street addresses, medical record numbers, and
  driver's license numbers aren't redacted. Delete them or replace them with something generic. See
  [What Philter Paste doesn't redact](supported-filters.md#what-philter-paste-doesnt-redact).
- **Watch for indirect details.** A rare job title, a small town, or a distinctive event can identify
  someone without naming them.

## Choosing what to redact

- **Start from the preset closest to your work** (Healthcare, Legal, Financial, or General), then adjust.
  See [Presets](supported-filters.md#presets).
- **Keep Names on.** It is the most important filter for most people.

## Working with an AI conversation

- **Use one session per task.** Placeholders stay consistent within a session, so a conversation about
  one patient or client stays coherent. When you move on to another, **clear the session** so the next
  starts fresh. See [Placeholders and Sessions](sessions.md).
- **Restore before you clear.** Once the session is cleared, replies that use its placeholders can't be
  restored.
- **Copy from Philter Paste, not from the screen.** Placeholders are remembered only when you copy the
  redacted text from Philter Paste (or use the hotkey).
- **Tell the AI to keep the placeholders.** If an AI rewrites `[PERSON-1]` as *the person*, the detail
  can't be restored. A line such as *"Keep placeholders like [PERSON-1] exactly as written"* helps.

## Using the hotkey safely

- **Click Review when it matters.** The hotkey doesn't show you the result before you paste. For anything
  sensitive, click **Review** in the notification and check it first. See [The Hotkey](hotkey.md).
- **Remove the original from clipboard history.** If Windows clipboard history is on, use **Remove from
  history** in the notification. See [Privacy and the Clipboard](privacy.md).

## Where you paste restored text

Restored text contains the private details again. Paste it into your own documents or systems, not back
into the AI assistant.
