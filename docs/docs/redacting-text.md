# Redacting Text

The main window is where you redact text, check the result, and copy it. This page goes through it from
top to bottom.

![The main window in Redact: Redact and Restore at the top left, the Healthcare preset, the session line, Your text on the left, the redacted text with highlighted placeholders on the right, and Paste from clipboard and Copy redacted at the bottom](img/main-redact.png)

*The main window in **Redact**, with the **Healthcare** preset.*

## The top of the window

- **Redact / Restore** switches the window between its two jobs. **Redact** (the default) takes private
  details out of your text. **Restore** puts them back into an AI's reply; see
  [Restoring AI Replies](restoring-replies.md). Each keeps its own text, so you can switch back and
  forth without losing anything.
- **Redact for** picks a **preset**: a ready-made choice of what to redact, such as **Healthcare** or
  **Financial**. See [Presets](supported-filters.md#presets).
- The link beside it, such as **8 kinds of information on**, opens [Settings](settings.md), where you can
  turn each kind on or off. If you change the switches so they no longer match a preset, **Redact for**
  shows **Custom**. Changing the preset redacts your text again straight away.
- The **Session** line says how many placeholders Philter Paste is remembering and when it will forget
  them. **Clear session** forgets them now. See [Placeholders and Sessions](sessions.md).

## Your text

Paste or type the text you want to send to an AI assistant. Click **Paste from clipboard** at the bottom
to paste what you've copied, or click in the box and press **Ctrl+V**. **Paste from clipboard** replaces
anything already in the box, and then selects **Copy redacted**, so you can press **Enter** to copy once
you've checked the result.

Philter Paste redacts as you type: a moment after you stop, the redacted version updates. The text you
type stays in the window only. It's never saved to a file.

## Redacted, ready to paste

The right-hand pane shows your text with every private detail replaced by a placeholder, such as
`[PERSON-1]` or `[EMAIL-2]`. Placeholders are **highlighted** so you can see each one at a glance, and the
count at the top right says how many there are.

Below the pane, Philter Paste lists what it found, such as *2 names, 1 phone number, 1 email address*.

### Undoing a redaction

Sometimes Philter Paste redacts something you want to keep, such as the name of a public figure or a
company phone number. **Click the placeholder** to undo it: the original text comes back, and Philter
Paste leaves that value alone for the rest of the session, everywhere it appears.

To redact the undone values again, click **Redact the 1 undone value again** (or **…the N undone values
again**) below the pane. Clearing the session does the same.

## Checking and copying

The bottom of the window reminds you to **check the redacted text before you copy it**. Do read it:
automated redaction can miss things, and names in particular are found on a best-effort basis. See
[Redaction Accuracy](mistakes.md).

When it looks right, click **Copy redacted**, or press **Ctrl+Shift+C**. The button briefly says
**Copied**. You can also select part of the redacted text and press **Ctrl+C** (or right-click and
choose **Copy**) to copy just that part.

Copying is what makes the placeholders stick. Until you copy, the placeholders on screen are only a
preview, so typing and deleting doesn't use up numbers. Once you copy, Philter Paste remembers each
placeholder for the session, so the same values get the same placeholders next time, and the AI's reply
can be restored.

By default, the copied text is kept out of Windows clipboard history and cloud clipboard sync. See
[Privacy and the Clipboard](privacy.md).

## If the window shows a warning

- **Names are not being redacted**: the on-device name model is missing from your installation, so
  Philter Paste can't detect names. Reinstall Philter Paste to restore it, and check names yourself
  until then. Every other kind of information is still redacted.
- **Work use needs a subscription**: you said you use Philter Paste for work, and no subscription is
  entered. Everything still works. Click **Enter subscription** to enter yours, or close the bar to hide
  it until Philter Paste next starts. See [Licensing & Support](licensing.md#when-you-need-a-subscription).
- **The text could not be redacted**, in place of the redacted text: something went wrong while
  redacting. Nothing has been copied. Try editing the text or pasting it again, and if it keeps happening,
  [contact support](licensing.md#getting-help).
