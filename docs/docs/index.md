# Philter Paste

**[Philter Paste](https://philterd.ai/philter-paste/)** is a Windows app that takes private details out
of text **before you paste it into an AI assistant** such as ChatGPT, Claude, Gemini, or Copilot. You
paste or type your text, and Philter Paste gives you a copy with names, phone numbers, email addresses,
Social Security numbers, and other details replaced by placeholders like `[PERSON-1]` and `[PHONE-1]`.
You send that copy to the AI. When the AI answers, Philter Paste can put the real details back into its
reply.

Everything happens **on your own computer**. Your text is not uploaded anywhere, and Philter Paste does
not send it to Philterd or to any other service.

!!! note "This documentation is for the latest version of Philter Paste"
    These pages describe the **newest release** of Philter Paste. To see which version you have, open
    **Settings** (the gear at the top right of the window) and look under **About**.

## A note on the word "redaction"

This guide uses the word **redaction** to mean **removing or hiding private information** so that text
can be shared more safely. The private details Philter Paste looks for are often called **personally
identifiable information**, or **PII**: information that could identify a specific person, such as a
name, a phone number, a Social Security number, or a bank account.

## What Philter Paste does for you

- **It redacts as you type.** Paste text into the window and the redacted version appears beside it,
  with every placeholder highlighted so you can check it at a glance.
- **It works from anywhere with a hotkey.** Copy text in any app, press **Ctrl+Shift+R**, and the
  clipboard now holds the redacted text, ready to paste. See [The Hotkey](hotkey.md).
- **It keeps placeholders consistent.** The same person is `[PERSON-1]` every time they come up, in every
  piece of text you redact, until the session is cleared. A conversation with an AI that spans several
  messages stays coherent. See [Placeholders and Sessions](sessions.md).
- **It puts the details back.** Paste the AI's reply and Philter Paste replaces each placeholder with
  the original text, so you get an answer you can use. See [Restoring AI Replies](restoring-replies.md).
- **It keeps sensitive text out of clipboard history.** By default, text Philter Paste copies is kept
  out of Windows clipboard history and cloud clipboard sync. See
  [Privacy and the Clipboard](privacy.md).

## How it works, in three steps

1. **Redact.** Paste your text into **Your text**, or copy it anywhere and press the hotkey.
2. **Check, then send.** Read the redacted text, then copy it and paste it into the AI assistant.
3. **Restore.** Switch to **Restore**, paste the AI's reply, and copy the result with your details back
   in place.

## What a redaction looks like

![Philter Paste's main window: a referral request on the left, and on the right the same text with the names, age, date, phone number, email address, and ZIP code replaced by highlighted placeholders](img/main-redact.png)

*The main window: your text on the left, the redacted text on the right, and a list of what was found
below it.*

> **Your text:** Please write a referral letter for Maria Alvarez. She saw Dr. Owen Hartley on
> 3/14/2025. You can reach her at (412) 683-2291 or maria.alvarez@example.com.

> **Redacted, ready to paste:** Please write a referral letter for [PERSON-1]. She saw Dr. [PERSON-2] on
> [DATE-1]. You can reach her at [PHONE-1] or [EMAIL-1].

The AI writes its letter about `[PERSON-1]` and `[PERSON-2]`, and Philter Paste turns those back into
Maria Alvarez and Owen Hartley when you restore the reply.

!!! warning "Always check the redacted text"
    Automated redaction can miss things. Names in particular are found by an on-device AI model on a
    **best-effort** basis. Read the redacted text before you send it. See
    [Redaction Accuracy](mistakes.md).

## Who Philter Paste is for

Philter Paste is for anyone who wants help from an AI assistant without handing it private details:
clinicians and practice staff drafting letters, paralegals and attorneys summarizing correspondence,
finance and HR teams writing up cases, and individuals asking for help with their own paperwork.

## What Philter Paste is **not**

- **It is not a document redaction tool.** It works on text you paste or copy, not on Word documents or
  PDFs. For documents, see [Philter Desktop](https://philterd.ai/philter-desktop/).
- **It is not a guarantee.** It is a careful first pass that you review. You decide what to send.
- **It is not a connection to any AI.** Philter Paste never talks to an AI assistant itself. You paste
  the redacted text wherever you choose.

## Where to go next

- **[Getting Started](getting-started.md)**: install Philter Paste and redact your first text.
- **[Redacting Text](redacting-text.md)**: the main window, in detail.
- **[Supported Filters](supported-filters.md)**: what Philter Paste finds, and how.
- **[Citrix and Virtual Desktops](virtual-desktops.md)**: profiles, licensing, and the clipboard on shared desktops.
- **[Licensing & Support](licensing.md)**: when you need a subscription, entering it, and getting help.
