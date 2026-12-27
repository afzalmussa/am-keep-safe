<p align="center">
  <img src="assets/am-logo-wide.png" alt="AM Software: fixed, set up and kept safe" width="480">
</p>

# AM Keep Safe

AM Keep Safe checks whether your Windows PC is set up safely and explains what it finds in everyday words. It can fix common problems for you, always showing you exactly what will change first, and it can undo every change it makes. It can also tidy up a web browser that has been taken over by unwanted settings, and it gives calm, step-by-step help if you've been targeted by a scam.

AM Keep Safe is **not an antivirus**. It doesn't scan for viruses itself. It checks that the protection already built into Windows, such as Microsoft Defender and the firewall, is switched on and working.

<p align="center">
  <img src="assets/screenshots/safety-check.png" alt="The Safety check tab after a check. The firewall result needs attention and is opened to show two steps to fix it. The Windows version result is worth a look." width="720">
</p>

## Download

**[Download AM Keep Safe](https://github.com/afzalmussa/am-keep-safe/releases/latest/download/AMKeepSafe.exe)** (Windows 10 and 11, 64-bit)

It's a single file. There's nothing to install: double-click `AMKeepSafe.exe` to open it.

## Is it safe?

AM Keep Safe is made for people who are nervous about breaking something. These rules are built into the app itself, not just the screens, and the automated tests check them:

- **It looks before it touches.** The Safety check and the Browser check only read your settings. Browser profile files are never changed.
- **Nothing changes without your permission.** Every fix shows exactly what will change, and how it can be undone, before anything happens. Nothing changes until you click to confirm, and the safe choice is always the default button.
- **Everything can be undone.** Before changing a setting, AM Keep Safe records what it was. Before removing browser settings, it saves a copy. You can put things back from **Undo changes**. The few things that can't be undone, such as removing a remote control app, say so before you confirm.
- **It never switches off protection.** No feature turns off Microsoft Defender, the firewall, Windows Update, User Account Control or any other protection, and the app refuses any change that would.
- **It never handles your passwords.** It doesn't read, store or ask for passwords.
- **No scare tactics.** Results are written calmly, in everyday words. It never says your PC "is safe", only that no problems were found in the things it checked, because no app can promise more than that.
- **Fixes are free.** Every fix for every result is free, and Pro is never offered next to a problem.
- **Everything is written down.** Every check, fix and undo goes into a log you can open with **View log**. The logs are kept in `C:\ProgramData\AMSoftware\KeepSafe\logs`.

### The warnings you'll see when you open it

**"Windows protected your PC".** Windows SmartScreen shows this blue box for programs it hasn't seen many people use yet, especially ones without a digital code-signing certificate. AM Keep Safe doesn't have one yet, because they cost money every year. Until it does, click **More info**, check the file is called `AMKeepSafe.exe`, then click **Run anyway**. If you'd rather not, that's a sensible choice too. AM Software can run it for you.

**"Do you want to allow this app to make changes to your device?"** Some checks and every fix need administrator permission, so Windows asks every time AM Keep Safe opens. It will say "Unknown publisher" for the same reason as above. Click **Yes** to carry on.

**Checking your download.** Each release also has a file called `AMKeepSafe.exe.sha256`, which holds a fingerprint of the real file. To check yours matches, open PowerShell in your Downloads folder and run `Get-FileHash AMKeepSafe.exe`, then compare the long number with the one in the `.sha256` file. You don't need to do this, but you can.

## What it checks

Click **Check my PC** and AM Keep Safe looks at these things. It only looks: nothing is changed.

| Check | What it looks at |
| --- | --- |
| Windows updates | Whether Windows Update is switched on, when updates last installed, and whether any are waiting |
| Windows version | Whether this version of Windows still gets security updates, including Windows 10's Extended Security Updates |
| Antivirus | Which antivirus is on, whether Microsoft Defender is checking files as you use them, and how up to date it is |
| Firewall | Whether the firewall is on for home, work and public networks |
| Permission prompts | Whether Windows asks before apps make changes (User Account Control) |
| Drive encryption | Whether your drive is encrypted, and a reminder to know where your recovery key is |
| Backups | Is your stuff backed up? File History, OneDrive folder backup and System Restore |
| Remote Desktop | Whether other computers can connect to this one |
| Old file sharing (SMB1) | Whether a very old, weak way of sharing files is switched on |
| Remote control apps | Apps like AnyDesk and TeamViewer, listed so you can say whether you recognise them |
| Secure Boot and security chip | Shown for information only |
| Browsers | A summary of the Browser check below, with a button to see the details |

Each result is green ("Looks fine"), amber ("Worth a look"), red ("Needs your attention"), blue ("For your information") or grey ("Couldn't check"), with its own icon and words as well as its colour. Each one says what it means in a sentence or two, and red and amber results say how to fix them.

When nothing needs attention, AM Keep Safe says "No problems found in the things we checked." It never says your PC "is safe", because no checklist can promise that.

Every word the check uses, and the rules that decide each colour, are in [`data/checks.json`](data/checks.json). The list of remote control apps is in [`data/remote-tools.json`](data/remote-tools.json).

## Browser check

The **Browser check** tab looks at Microsoft Edge, Google Chrome and Firefox, in every profile, for:

- a search engine or start page that has been changed, and which add-on or setting changed it
- add-ons (also called extensions) that came from outside the official store, were put there by a setting on the PC, or are known to be harmful
- settings on the PC that control the browser, which is why a home browser might say "Managed by your organisation"
- websites allowed to send you notifications, the most common way fake virus warnings appear

It never edits a browser's own files. An add-on that isn't from the store is shown as "Do you recognise it?", never as harmful, because plenty of honest ones are installed that way.

If settings on the PC are controlling a browser, **Remove these settings** shows exactly what will be removed first and keeps a copy, so you can put them back from **Undo changes**. The browser then needs to close and open again. AM Keep Safe asks before closing it, and never forces it closed. On a PC looked after by a workplace or school, these settings are probably deliberate, so there's no button to remove them. Everything else opens the right page in that browser, with short steps to follow.

The words, the list of well-known search engines and the list of harmful add-ons are in [`data/browser-check.json`](data/browser-check.json), [`data/search-engines.json`](data/search-engines.json) and [`data/extensions-known-bad.json`](data/extensions-known-bad.json).

<p align="center">
  <img src="assets/screenshots/browser-check.png" alt="The Browser check tab for Google Chrome, showing a 'Managed by your organisation' result with a button to remove the settings, and a search engine that isn't recognised." width="720">
</p>

## Scam help

The **Scam help** tab is for when something has already happened. You choose what it was, for example "A pop-up says my computer has a virus" or "I let someone connect to my computer", and it shows calm steps in order, with who to contact and their phone numbers. It never tells you to hurry, and it never asks for a password.

**Remote control apps on this PC** lists apps such as AnyDesk and TeamViewer that let someone control the computer from somewhere else. If one is installed for everyone on the PC, **Remove** runs that app's own uninstaller, after a preview that says it can't be undone. The list is checked again afterwards, so you can see it has gone. Apps it won't remove itself (installed for one Windows account only, or with an uninstaller outside Program Files) have a button to Installed apps in Windows Settings instead.

**Send to AM Software** lets you describe what happened and see the whole report before it goes anywhere. You choose to open it in your email, copy it or save it as a file. AM Keep Safe never sends it by itself. You can leave out the check results, and anything that looks like a card number is removed.

The words, phone numbers and websites are in [`data/scam-help.json`](data/scam-help.json).

<p align="center">
  <img src="assets/screenshots/scam-help.png" alt="The Scam help tab with 'I let someone connect to my computer' chosen, showing five steps to take and who can help." width="720">
</p>

## Free and Pro

| | Free | Pro |
| --- | :---: | :---: |
| Safety check | Yes | Yes |
| Every individual fix | Yes | Yes |
| Undo | Yes | Yes |
| Browser check and clean-up | Yes | Yes |
| Scam help | Yes | Yes |
| Send a report to AM Software | Yes | Yes |
| Weekly check with a notification if something changes | | Yes |
| History of your results | | Yes |
| Fix everything recommended in one go | | Yes |
| Find and update out-of-date apps | | Yes |
| Printable safety report | | Yes |

Every safety feature is free and always will be.

The Pro features are all on the Pro tab:

- **Weekly check.** Once a week Windows starts AM Keep Safe with no window. It runs the Safety check and saves the results. If something has become worth a look since the week before, a small window says what and offers to open the app. It never changes anything. To keep working if the download is deleted, a copy of the app is kept in `C:\Program Files\AM Software\KeepSafe`, and it's removed when you turn the weekly check off. If the app is open when the weekly check is due, the check steps aside that week.
- **History.** Every Safety check, by hand or weekly, is saved in `%ProgramData%\AMSoftware\KeepSafe\history.json` while Pro is on. It stays on your PC and you can clear it.
- **Fix everything recommended.** Makes the fixes for every red and amber result from your last Safety check, shown together in one preview first. It only includes settings fixes that can be undone. Removing a remote control app, removing browser settings and running a Defender scan stay as their own buttons.
- **App updates.** Asks winget, the app installer that comes with Windows 10 and 11, which apps have a newer version. You choose which to update and confirm the list first. Updates can't be undone from AM Keep Safe.
- **Printable report.** Saves your last Safety check, and your earlier checks if you have Pro history, as a page in your Documents folder and opens it in your browser, ready to print.

**Pro licence terms:** buy once, works on 3 PCs, never expires. Moving to a new PC? Use "Remove this PC" on the old one to free up a space.

To switch on Pro, click **Enter licence key** at the top of the window and paste the key from your receipt email. AM Keep Safe checks the key online once a week. If it can't reach the licence server, for example with no internet, Pro keeps working for 30 days from the last good check. Checking sends only the key, AM Software's account number at Polar and a random label for the PC to Polar, who sell the licences. The licence is saved encrypted in `%ProgramData%\AMSoftware\KeepSafe\licence.dat`, so a copied file doesn't work on another PC. Every safety feature works the same with or without a key.

## Undoing changes

Some results have a **Fix this** button, and Microsoft Defender results have **Run a quick scan with Microsoft Defender**. Every fix is free.

Before anything changes, AM Keep Safe shows you exactly what it will do, including the precise setting under "Exactly what changes". Nothing happens until you click **Make the change**. Before it changes a setting, it writes down what the setting was, so the change can be reversed.

To undo a change, click **Undo changes** at the bottom of the window. You'll see everything AM Keep Safe has changed, newest first:

- Changes like turning off Remote Desktop or the old SMB1 file sharing have an **Undo** button. Undo shows you a preview too, and puts the setting back exactly as it was.
- Browser settings removed by **Remove these settings** have an **Undo** button too. AM Keep Safe kept a copy before removing them, in `%ProgramData%\AMSoftware\KeepSafe\backups`, and puts them back from that copy.
- Changes that switched a protection on, such as the firewall or Microsoft Defender's real-time protection, are never switched off again by AM Keep Safe. If you really need to change one back, **Open Windows Settings** takes you to the right page to do it yourself.
- Running a scan or updating virus information doesn't change any settings, so there's nothing to undo.
- Removing a remote control app on the Scam help tab can't be undone, and the preview says so. If you need the app again, you can install it again from its own website.

To see what a fix would do without changing anything, start the app with `--dry-run`. A yellow banner shows that test mode is on, and everything it would have done is written in the log.

<p align="center">
  <img src="assets/screenshots/preview.png" alt="The preview before a fix, showing exactly what will change and how to undo it, with Cancel and Make the change buttons." width="480">
</p>

## System requirements

- Windows 10 or Windows 11, 64-bit
- Administrator permission (Windows will ask when the app opens, because some checks need it)
- An internet connection only for licence key checks, and for app updates if you use them
- For app updates (Pro): App Installer, which comes with Windows 10 and 11 and is free from the Microsoft Store

## Privacy

AM Keep Safe has no tracking and no analytics. Nothing about you or your PC is sent anywhere, with two exceptions, both your choice:

- **Licence checks.** If you enter a Pro licence key, the app sends the key, AM Software's account number at Polar and a random label for your PC (like "AM Keep Safe PC 1A2B3C4D") to Polar, who sell the licences. It checks again about once a week.
- **Reports you choose to send.** On the Scam help tab you can send a report to AM Software. You see the whole report first, and it only leaves your PC if you send it yourself. Card numbers are taken out of it.

App updates are downloaded by winget from the places winget normally uses. Everything else, including the log, your history and your printable reports, stays on your PC.

## Help and support

Need a hand? Visit [amsoftware.uk/contact](https://www.amsoftware.uk/contact). AM Software is a small UK computer repair business and can look at your PC for you.

Found a problem in the app? [Tell us about it](https://github.com/afzalmussa/am-keep-safe/issues) and attach the day's log file from `C:\ProgramData\AMSoftware\KeepSafe\logs`.

## For developers

AM Keep Safe is written in C# with WPF on .NET 10.

```
src/AMKeepSafe            The WPF app
src/AMKeepSafe.Core       Check rules, licensing, undo and service interfaces. No UI and no Windows-only code.
src/AMKeepSafe.Windows    Windows versions of the service interfaces
tests/AMKeepSafe.Tests    Tests for Core and for the repo's own files. Run on any OS.
tests/AMKeepSafe.UI.Tests Tests for the app's windows and view models. Windows only.
tests/AMKeepSafe.Windows.Tests  Tests of the Windows code against a real PC. Windows only.
data                      Wording, check rules and lists, as editable JSON
assets                    Icon, logo and font
```

### Building from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet build AMKeepSafe.sln
```

To make the single-file app: `dotnet publish src/AMKeepSafe -c Release -o publish`.

### Running the tests

```
dotnet test AMKeepSafe.sln
```

On Linux or macOS, run only the Core tests: `dotnet test tests/AMKeepSafe.Tests`. To get a picture of every screen from the UI tests, set `SCREENSHOT_DIR` to a folder first. The GitHub Actions run does this and keeps them as the **screenshots** artifact.

The tests also check the repository itself: every piece of text people can see goes through the wording rules in `Core/Wording/WordingRules.cs` (no scare words, no promises that a PC is safe, no exclamation marks), and no safety feature may ever be marked as Pro.

To test the app by hand on a real PC, follow [TESTING.md](TESTING.md).

### Test mode and developer options

- `--dry-run` runs everything as normal but changes nothing, only writing to the log what it would have done. A yellow banner shows it's on.
- `--weekly-check` is what the weekly check's scheduled task runs. It shows no window unless something new is worth a look.
- In a Debug build, setting `AMKEEPSAFE_DEV_PRO=1` turns on Pro without a key. Release builds don't contain this switch.

### Setting up Pro sales with Polar

The ids are already in `src/AMKeepSafe.Core/Configuration/appsettings.json`. If they ever need changing:

1. In Polar, the AM Keep Safe product needs a **License Keys** benefit. On that benefit, turn on **Limit Activations** and set it to 3. The app needs this, because it activates each PC separately. Turning on **Enable user to deactivate instances via Polar** as well lets customers free a PC themselves.
2. `checkoutUrl` is the product's checkout link. While it's empty, the **Get Pro** button is hidden.
3. `polar.organizationId` is AM Software's organisation, from **Settings**, then **Identifiers**.
4. `polar.benefitId` is the licence key benefit's id. It's required: every AM Software app shares the organisation, so this is what stops an AM Speed Up key working here.
5. To try it without real money, set up the same thing on Polar's sandbox, use those ids and set `polar.sandbox` to `true` in a local build. A test fails if `sandbox` is `true`, so it can't be released that way by mistake.

### Releases

See [docs/releasing.md](docs/releasing.md). In short: push a tag like `v0.1.0` and the release workflow tests the code, builds `AMKeepSafe.exe` and attaches it to a GitHub Release with a SHA-256 checksum.

### Contributions

Thanks for your interest. Code contributions aren't being accepted at the moment, but bug reports and ideas are very welcome through [Issues](https://github.com/afzalmussa/am-keep-safe/issues).

## Licence and support

AM Keep Safe is © 2026 Afzal Mussa, trading as AM Software. The source code is public under the [PolyForm Noncommercial License 1.0.0](LICENSE), and anyone, including businesses, may download and use the official releases. You may not sell it or use the code commercially. Third-party parts are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Need help? Visit [amsoftware.uk/contact](https://www.amsoftware.uk/contact).
