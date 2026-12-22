# Licensing & Support

Philter Paste is made by **Philterd**, the company behind the
[Phileas](https://github.com/philterd/phileas-dotnet) redaction engine that powers it.

- **The source code is open source.** It's published under the **Apache License, Version 2.0**, so you
  (or your IT department) can inspect exactly what Philter Paste does and confirm that your text never
  leaves your computer.
- **Official builds** from the Microsoft Store and from Philterd are signed by Philterd and licensed
  under the **Philterd Commercial License Agreement**.
- **Free for personal use and for trying it out.** Work use needs a subscription for each person. Nothing
  is ever locked: without one, work users just see a reminder.
- **"Philter" is a trademark of Philterd.** Anyone may build the open-source code, but official builds
  are distributed under the Philter brand by Philterd.

For current pricing and terms, see **[philterd.ai/pricing](https://philterd.ai/pricing/)**.

## The license agreement

Philter Paste asks you to agree to the
[Philterd Commercial License Agreement](https://philterd.ai/philterd-eula/) the first time you open it.
Choose **Read the agreement in your browser** to open it on philterd.ai. In the same window, choose how
you'll use Philter Paste: **Personal use**, **Work use, and I'm trying it out**, or **Work use, and I
have a subscription**. **I Agree** becomes available once you've opened the agreement and answered.
Choosing **I Disagree**, or closing the window, closes Philter Paste.

Philter Paste doesn't download or keep a copy of the agreement: the page on philterd.ai is the
agreement. If Philterd updates the agreement, Philter Paste asks again the next time it starts. You can
read it at any time from **Settings → About → License agreement**.

Your agreement is recorded for your Windows user account, so each person who uses Philter Paste on a
shared PC agrees for themselves.

## When you need a subscription

- **Personal use (free):** redacting your own text, or your household's, outside of any work.
- **Trying it out (free):** using Philter Paste to decide whether to subscribe. There is no time limit,
  but trying it out ends once you use Philter Paste, or the text it redacts, in your work.
- **Work use (subscription):** anything connected to your job, your business, or your clients, patients,
  or customers, or done for an organization, including nonprofits and government. This applies even if
  you work alone and on your own computer.

Work use is covered by a **Philterd plan** (Solo, Practice, or Team) or a **Philter Paste
subscription**. See [philterd.ai/pricing](https://philterd.ai/pricing/), and the
[license agreement](https://philterd.ai/philterd-eula/) for the full definitions.

If you said you use Philter Paste for work and haven't entered a subscription, the main window shows a
**Work use needs a subscription** bar. Close it with its **×** to hide it until Philter Paste next
starts. It appears only in the window, never as a notification or when you use the hotkey. You can change
your answer at any time in **Settings → Work license**.

## How licensing works

- **A license is a short piece of text signed by Philterd.** It says who the subscription is for (its
  email), how many people it covers, and the date it runs through, which is the subscription's next
  billing date. Philter Paste checks Philterd's signature itself, without going online, so a license
  can't be edited or made up.
- **You get one in one of three ways:** by [entering your subscription](#entering-your-subscription)
  with an emailed code, by importing a license file downloaded from
  [account.philterd.ai](https://account.philterd.ai), or from a file your IT department
  [placed for everyone on the computer](#licensing-many-computers-at-once).
- **It's kept for your Windows user account**, in `%AppData%\Philterd\PhilterPaste`, so each person on
  a shared PC has their own. See [Citrix and Virtual Desktops](virtual-desktops.md) for roaming profiles.
- **It renews itself.** About once a month while your computer is online, Philter Paste sends the
  license to account.philterd.ai and gets back a new one with the next date, as long as the
  subscription is paid. A license that has ended is renewed the next time Philter Paste starts.
- **Being offline for a while is fine.** A license keeps working for 30 days after the date it runs
  through, so a missed renewal doesn't matter. A computer that's never online needs a new license file
  before then.
- **When a subscription ends or is refunded**, the next renewal removes the license from the computer.
  Philter Paste keeps working, and work users see the reminder again.
- **Nothing is locked or counted.** Every feature works with or without a license, and Philter Paste
  doesn't count how many people use one subscription: please use it only for the people it covers.

## Entering your subscription

There's no license key to type. Instead, Philter Paste confirms your subscription with the email address
you subscribed with:

1. Open **Settings → Work license**, or click **Enter subscription** in the main window's bar.
2. Enter the email address and click **Send code**. If that address has a subscription that includes
   Philter Paste, a code is emailed to it within a minute or so.
3. Enter the code and click **Verify**.

**Settings → Work license** then says **Licensed for work use**, with the email and the date the
license runs through, and **Settings → About** shows the same. From then on it
[renews itself](#how-licensing-works). **Remove license** removes it by hand.

**A computer that's never online:** sign in at **[account.philterd.ai](https://account.philterd.ai)** on
another computer, download the **Philter Paste** license file, copy it across, and choose **Import a
license file...** in **Settings → Work license**.

A subscription covers the number of people it's for. Philter Paste doesn't count or enforce seats;
please enter it only on computers used by people your subscription covers.

## Licensing many computers at once

To license Philter Paste for everyone on a computer without entering it per user (for example, when
deploying a plan to many PCs), download the Philter Paste license file from
**[account.philterd.ai](https://account.philterd.ai)** and place it in this folder:

```
%ProgramData%\Philterd\PhilterPaste\
```

It downloads as `philter-paste-license.txt`, which works as it is. You can also rename it to
`license.txt`. If both are there, the one whose license runs longer is used.

Each Windows user's copy of Philter Paste imports it the next time it starts, before the license
agreement window, so they're never asked whether they use it for personal use or work. From then on it
behaves like a license entered by hand, including the monthly check. A few details:

- **A different location.** To keep the file elsewhere, such as a network share, set this machine
  policy value to its path. Environment variables such as `%SystemDrive%` are expanded. The same value
  under `HKEY_CURRENT_USER` is ignored.

    ```
    HKEY_LOCAL_MACHINE\SOFTWARE\Policies\PhilterPaste
        LicenseFile  (String) = \\server\share\philter-paste-license.txt
    ```

- **You don't need to replace the file when your subscription renews**, as long as computers can reach
  account.philterd.ai. A file whose license has ended is renewed online when Philter Paste starts, for as
  long as the subscription is paid, so the same file keeps working, even for people who start using
  Philter Paste later. On computers that are never online, replace the file with a new one before each
  license runs out (its end date, plus 30 days).
- **Each file is imported once per user.** If a license from the file is later removed (for example, it
  was refunded and the monthly check removes it), the same file isn't imported again; a different file is.
- **A user's own license is kept** if it runs at least as long as the file's. One that ends sooner is
  replaced, and if a kept license is later removed, the file's license takes over.
- **Problems never stop Philter Paste from starting.** A missing, empty, or invalid file is skipped, an
  unreachable network path is given up on after a few seconds, and so is renewing a license that has
  ended if account.philterd.ai doesn't answer quickly (Philter Paste keeps trying every hour).

As with a license entered by hand, seats aren't counted or enforced: deploy the file only to computers
used by people your subscription covers.

## Network use

Redaction never uses the network. Philter Paste contacts **account.philterd.ai** only for a work
license, over HTTPS:

- **While you enter a subscription**, it sends the email address, and then the emailed code, to
  `https://account.philterd.ai/api/paste/license/`.
- **About once a month while online**, on computers where a license has been entered or imported, it
  sends the signed license to the same address to pick up renewals. It does the same when Philter Paste
  starts if the license has ended, such as a [license file](#licensing-many-computers-at-once) whose
  subscription has since renewed. A computer with no license never contacts it.

The requests' User-Agent header is `PhilterPaste/<version>`. No text you redact, and nothing about what
you redact, is ever sent. The account site keeps a log of these license events, with the IP address and
the subscriber's email, for support. See [Privacy and the Clipboard](privacy.md).

## Getting Philter Paste

Philter Paste is free to install from the **Microsoft Store**, which keeps it up to date. Businesses can
also get copies signed by Philterd: an App Installer link that keeps Philter Paste up to date, an
installer package, or a zip file. All of them are the same app and are licensed the same way. See
[Getting Started](getting-started.md#getting-philter-paste).

## Getting help

- **Email** [support@philterd.ai](mailto:support@philterd.ai), or choose **Settings → About → Send
  feedback**, which fills in your version for you.
- **Press F1** in the Philter Paste window to open Philter Paste's help on philterd.ai.

Please don't send real private details, such as text you were trying to redact. Describe the problem, or
use made-up details that show it.

## Third-party software

Philter Paste includes open-source software and an on-device name model, each under its own license.
**Settings → About → Third-party notices** lists them, with the full text of each license.
