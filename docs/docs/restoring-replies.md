# Restoring AI Replies

When you send redacted text to an AI assistant, its reply refers to the placeholders: *"Here is a
referral letter for [PERSON-1]…"*. Philter Paste can put the real details back, so you get text you can
use.

## Restoring a reply

1. In the AI assistant, copy its reply.
2. In Philter Paste, choose **Restore** at the top of the window.
3. Paste the reply into **AI reply**, or click **Paste from clipboard**.
4. The right-hand pane, **With your details restored**, shows the reply with each placeholder replaced by
   the original text. Restored details are highlighted, and the count at the top right says how many
   were restored.
5. Click **Copy restored** (or press **Ctrl+Shift+C**) and paste it where you need it. To copy only part
   of it, select that part and press **Ctrl+C**, or right-click and choose **Copy**.

![The main window in Restore: an AI's reply with placeholders on the left, and on the right the same reply with the real names, date, phone number, and email address highlighted in their place](img/main-restore.png)

*Restoring an AI's reply. The session line at the top shows the seven placeholders that can be restored.*

Restoring works for placeholders in **any capitalization**, because AI assistants sometimes rewrite them:
`[Person-1]` and `[person-1]` are restored the same as `[PERSON-1]`.

## What can be restored

Philter Paste can restore a placeholder only if it is in the **current session**, which means:

- You **copied** the redacted text it came from (with **Copy redacted**, **Ctrl+C**, or the hotkey).
  Placeholders you only saw on screen aren't remembered.
- The session hasn't been **cleared** since. Clearing the session, an hour without use (if that's your
  setting), and exiting Philter Paste all clear it. See [Placeholders and Sessions](sessions.md).

A placeholder that isn't in the session is left as it is, and Philter Paste says so below the pane, for
example *[PERSON-3] isn't in this session, so it's left as is.* If the session has no placeholders at
all, Philter Paste reminds you to copy redacted text first.

## Restored text holds your private details again

The bottom of the window reminds you that **this text holds your private details again**. Paste it only
where those details belong, not back into the AI assistant.

Restored text is **always** kept out of Windows clipboard history and cloud clipboard sync, whatever your
settings say. See [Privacy and the Clipboard](privacy.md).
