# Redaction Accuracy

**The information on this page is very important. If you have questions or would like clarification on
anything discussed here, please [contact us](mailto:support@philterd.ai) and we will be glad to help.**

Philter Paste is a careful first pass, not a guarantee. It helps you avoid sending private details to an
AI assistant, but **you** decide what to send, and you should read the redacted text before you send it.

## Two kinds of mistake

- **Missed details (false negatives).** Something private isn't redacted. For example, an unusual name
  that the name model doesn't recognize, or a phone number written in an unusual way. This is the
  mistake that matters most, because the detail reaches the AI.
- **Extra redactions (false positives).** Something that isn't private is redacted. For example, a
  five-digit invoice number that happens to be a real ZIP code, or a word like *IBAN* that the name model
  takes for a name. These are mostly a nuisance: the AI sees a placeholder instead of the word. You can
  [undo a redaction](redacting-text.md#undoing-a-redaction) with a click.

## Patterns are exact; names are best-effort

Philter Paste finds information in two ways, and they fail differently. See
[Supported Filters](supported-filters.md) for which kinds use which.

### Fixed patterns

Most kinds of information, such as phone numbers, SSNs, and credit card numbers, have a predictable
format. Philter Paste matches them with fixed rules, and checks the built-in checksum where there is
one (credit cards, bank routing numbers, IBANs). The same text is always redacted the same way.

Patterns miss details that are written in an unexpected way: a phone number with words in the middle, an
SSN with the digits run together inside other text, a date written as *the fourteenth of March*. They
can't find details that have no format at all.

### The on-device name model

Names have no format, so Philter Paste uses a small AI model that runs on your computer. It reads the
words around a possible name to decide whether it is one. Name detection is **best-effort**:

- It can **miss** names, especially names **without a sentence around them**, such as a list of
  attendees with one name per line, a signature block, or a table. Check these closely. It can also miss
  unusual names and nicknames.
- It can **redact words that aren't names**, especially capitalized words or abbreviations with little
  context around them.
- Small changes to the wording around a name can change whether it's caught.

That's why Philter Paste reminds you to check names in the main window, in Settings, and in the hotkey's
notifications.

## What Philter Paste doesn't look for at all

Some private details aren't covered by any filter: street addresses, medical record numbers, driver's
license numbers, passport numbers, account numbers other than routing numbers and IBANs, and details that
identify someone without naming them (*"the only cardiologist in town"*, *"my neighbor at number 12"*).
Remove these yourself. See [Supported Filters](supported-filters.md#what-philter-paste-doesnt-redact).

## What to do about mistakes

- **Read before you send.** Check the redacted text, paying particular attention to names.
- **Edit your text.** If a detail was missed, change it in **Your text** (delete it, or replace it with
  something generic like *the patient*). The redacted version updates as you type.
- **Undo extra redactions** by clicking the placeholder, if the word isn't private.
- **Turn on the filters you need.** If your text contains a kind of information that isn't being
  redacted, check that its switch is on in [Settings](settings.md#redact-these).
- **Tell us.** If Philter Paste regularly misses or wrongly redacts something in your kind of work, send
  feedback from **Settings → About → Send feedback**. Please don't include real private details in what
  you send.
