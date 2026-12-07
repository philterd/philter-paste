# Placeholders and Sessions

Philter Paste replaces each private detail with a **placeholder**: a label in square brackets that says
what kind of detail it was, plus a number, such as `[PERSON-1]`, `[PHONE-2]`, or `[IBAN-1]`. The
[Supported Filters](supported-filters.md) page lists every label.

## The same value gets the same placeholder

Within a **session**, Philter Paste remembers which placeholder it gave each value. If Maria Alvarez is
`[PERSON-1]` in the first message you redact, she is `[PERSON-1]` in the second, the third, and in text
you redact with the hotkey. This matters when a conversation with an AI spans several messages: the AI
can tell that `[PERSON-1]` in your follow-up question is the same person it wrote about before.

Differences in **capitalization and spacing** don't count: *Maria Alvarez*, *MARIA ALVAREZ*, and
*Maria  Alvarez* all get the same placeholder. When restored, a placeholder becomes the value as it was
first written.

Numbering is counted separately for each kind, so the first name is `[PERSON-1]` and the first phone
number is `[PHONE-1]`.

## Placeholders are remembered when you copy

The placeholders you see in the main window are a preview until you **copy** the redacted text. Copying
(with **Copy redacted**, **Ctrl+C**, or the hotkey) is what saves them to the session. That way, typing
and editing your text doesn't use up numbers, and only placeholders that have actually left Philter Paste
can be restored later.

## When the session is cleared

A session is kept **in memory only**. Philter Paste never writes placeholders, or the details they stand
for, to disk. The session is cleared, and numbering starts again at 1, when:

- you click **Clear session** in the main window, or choose it from the notification-area icon's menu;
- an **hour has passed** since you last copied redacted text or restored a reply (the default; you can
  change this in [Settings](settings.md#session)); or
- Philter Paste **exits**, including when you sign out or restart Windows.

The **Session** line at the top of the main window shows how many placeholders are remembered and when
they'll be forgotten.

!!! tip "Clear the session between unrelated tasks"
    If you move on to a different patient, client, or case, clear the session. Then the new conversation
    starts at `[PERSON-1]` again, and nothing from the old one can be restored into it by mistake.

Once a session is cleared, the AI replies that refer to its placeholders can no longer be restored.
Restore a reply before clearing the session.

## Values you chose to keep

When you [undo a redaction](redacting-text.md#undoing-a-redaction), Philter Paste leaves that value
unredacted for the rest of the session. Clearing the session redacts those values again.
