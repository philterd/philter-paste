# Supported Filters

This page lists every kind of information Philter Paste can redact. Each one is a **filter** that you
turn on or off in [Settings](settings.md#redact-these), or all at once with a [preset](#presets).

## How each kind is found

Philter Paste finds information in two ways:

- **Fixed patterns.** Most kinds have a predictable format, and many include a built-in check, such as
  the checksum every credit card number carries. Philter Paste matches these exactly: the same text is
  always redacted the same way, and a number that fails the check is left alone.
- **An on-device AI model.** Names have no fixed format, so Philter Paste uses a small AI model that runs
  entirely on your computer. It reads the words around a possible name to decide. This is
  **best-effort**: it catches most names in ordinary sentences, but it can miss some, especially names
  with no sentence around them, such as a list with one name per line. See
  [Redaction Accuracy](mistakes.md#the-on-device-name-model).

## The filters

| Filter | Placeholder | What it finds | How |
|---|---|---|---|
| **Names** | `[PERSON-1]` | People's names, such as *Maria Alvarez* or *Dr. Owen Hartley* | On-device AI model (best-effort) |
| **Dates** | `[DATE-1]` | Dates such as *3/14/2025* or *March 14, 2025* | Pattern; only real calendar dates |
| **Ages** | `[AGE-1]` | Ages stated as such, such as *54 years old* (a bare number, as in *she is 54*, isn't redacted) | Pattern |
| **Email addresses** | `[EMAIL-1]` | Addresses such as *maria@example.com* | Pattern |
| **Phone numbers** | `[PHONE-1]` | Phone numbers, such as *(412) 683-2291*, *412-683-2291*, *555-1234*, and international numbers written with a country code, such as *+44 20 7946 0958* | Pattern |
| **Zip codes** | `[ZIP-1]` | US ZIP and ZIP+4 codes, such as *15213* or *15213-3890* | Pattern; only ZIP codes that exist |
| **SSNs** | `[SSN-1]` | Social Security numbers and ITINs, such as *123-45-6789* | Pattern |
| **IP addresses** | `[IP-1]` | IPv4 and IPv6 addresses | Pattern |
| **Credit card numbers** | `[CARD-1]` | Card numbers, with or without spaces | Pattern; must pass the card checksum (Luhn) |
| **Bank routing numbers** | `[ROUTING-1]` | US ABA routing numbers, such as *021000021* | Pattern; must pass the ABA checksum |
| **IBANs** | `[IBAN-1]` | International bank account numbers, such as *GB82 WEST 1234 5698 7654 32*, with or without spaces | Pattern; must pass the IBAN checksum |
| **URLs** | `[URL-1]` | Web addresses | Pattern |

A few things worth knowing:

- **Zip codes** are checked against the list of real US ZIP codes, so a number like *Order 54321* is left
  alone. A number that happens to be a real ZIP code, such as *Invoice 48213*, is still redacted.
- **Bank routing numbers**, **IBANs**, and **credit card numbers** must pass their checksums, so a
  mistyped number, or an ordinary number of the same length, isn't redacted.
- Text Philter Paste has already redacted keeps its placeholders. Redacting the same text twice doesn't
  redact the placeholders themselves.

## Presets

A preset turns on a ready-made set of filters for a kind of work. Choose one under **Redact for** in the
main window, in [Settings](settings.md#preset), or from the notification-area icon's menu. You can then
change any switch; the preset shows **Custom** when the switches no longer match it.

| Filter | Healthcare | Legal | Financial | General |
|---|:-:|:-:|:-:|:-:|
| Names | ✓ | ✓ | ✓ | ✓ |
| Dates | ✓ | ✓ | ✓ | |
| Ages | ✓ | ✓ | | |
| Email addresses | ✓ | ✓ | ✓ | ✓ |
| Phone numbers | ✓ | ✓ | ✓ | ✓ |
| Zip codes | ✓ | ✓ | ✓ | |
| SSNs | ✓ | ✓ | ✓ | ✓ |
| IP addresses | ✓ | | | ✓ |
| Credit card numbers | | | ✓ | ✓ |
| Bank routing numbers | | ✓ | ✓ | |
| IBANs | | ✓ | ✓ | |
| URLs | | | | |

**Healthcare** is the preset Philter Paste starts with.

## What Philter Paste doesn't redact

Philter Paste does not look for street addresses, medical record numbers, driver's license numbers,
passport numbers, or account numbers other than routing numbers and IBANs. Their formats vary too much
to match them reliably without redacting a lot of ordinary text. Check for them yourself, and remove
them before you send your text.
