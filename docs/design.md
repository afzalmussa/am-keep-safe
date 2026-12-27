# AM Keep Safe: design decisions

The product brief is the spec. This file records the decisions made while turning it into a build plan, so they're not lost in chat history. Update it whenever a decision changes.

## Agreed before phase 1 (25 October 2026)

**Repository and branches.** `main` starts from the first commit. Each phase is pushed to a working branch for review. No pull requests unless asked for.

**Licence.** The same as AM Speed Up: PolyForm Noncommercial 1.0.0, plus extra permission for anyone, businesses included, to run unmodified official releases.

**Shape of the solution.** Follows AM Speed Up:

- `AMKeepSafe.Core`: logic, wording rules, licensing, undo and service interfaces. Targets plain `net10.0`, so it builds and tests on Linux. CI proves this with a separate Linux job.
- `AMKeepSafe.Windows`: the real Windows versions of the Core interfaces.
- `AMKeepSafe`: the WPF app.
- Test projects: `AMKeepSafe.Tests` (Core and repository files, any OS), `AMKeepSafe.UI.Tests` (Windows only). `AMKeepSafe.Windows.Tests` arrives in phase 2 with the first Windows services. The brief suggested one test project. It's split so the Core tests can run anywhere.

**Copied from AM Speed Up, not shared.** Logging, undo journal, settings, theme, workflows and (in phase 6) licensing are copied and adapted rather than moved into a shared package. A shared package would need its own versioning and publishing for two small apps.

**Polar.** AM Software sells licences through Polar (polar.sh), which replaced Lemon Squeezy during phase 6 (see below). The 3-PC limit is set on the product's License Keys benefit in the Polar dashboard. Same rules as Speed Up: check online every 7 days, 30 days of grace without a successful check.

**No AM Software prompt next to results.** A red result never shows "Contact AM Software". Paid help is offered only in the footer, Scam help and Send to AM Software.

**Actions that can't be undone.** Uninstalling a remote access tool, closing browsers, running a Defender scan and updating an app with winget can't be reversed. The preview says "This can't be undone" before the user confirms. Every setting change can be undone.

**Weekly check location.** As with Speed Up's monthly tune-up, the scheduled check runs from a copy of the app in Program Files, so it keeps working if the download is deleted.

**Assets.** `am-icon-512.png` and `am-logo-wide.png` were supplied by the owner. `am-icon-white-edge.ico` and `am-icon-on-dark.png` are generated from the 512px shield with a thin white outline, matching Speed Up's `logo-on-dark.png`, so the dark shield shows on the dark header and on dark taskbars. The header uses `am-icon-on-dark.png` rather than `am-icon-512.png` for that reason.

## Research that shaped the wording

**Windows 10 support (checked 25 October 2026).** Free consumer Extended Security Updates were extended in June 2026 to 12 October 2027. PCs not yet enrolled can still enrol and receive the updates they missed. Businesses can buy ESU to October 2028. To confirm on Microsoft's own page in phase 2. The dates go in `data/checks.json`, not in code.

**Reporting fraud in the UK.** Report Fraud (reportfraud.police.uk, 0300 123 2040) replaced Action Fraud in December 2025 for England, Wales and Northern Ireland. In Scotland, report to Police Scotland on 101. Scam texts can be forwarded free to 7726. To recheck before release.

## How the trust rules are enforced in code

| Rule | Where |
| --- | --- |
| 1 No scare tactics, 3 never over-promise | `Core/Wording/WordingRules.cs`. `RepositoryWordingTests` runs every screen, data file and string in the app through it. |
| 9 Log everything | `Core/Logging/FileAppLog.cs`, one file a day under `%ProgramData%\AMSoftware\KeepSafe\logs`. |
| 5 Record and undo | `Core/Undo/UndoJournal.cs`. `Add` throws if the record can't be saved, so a change never goes ahead without one. |
| 10 Safety features always free | `Core/Features/Feature.cs`. `FeatureCatalogTests` fails if a safety feature is ever marked Pro. |
| 11 Dry run | `--dry-run`, parsed in `Core/Configuration/AppOptions.cs`. Every log line is marked `[DRY RUN]`. Fixes honour it from phase 3. |

Rules 2, 4, 6, 7 and 8 get their enforcement as the features they apply to are built.

**Undo against rule 6 (decided after phase 1).** Undoing a fix that switched a protection on (firewall, User Account Control, Defender real-time protection, the Windows Update service) would switch it off again, which rule 6 forbids. For those, the undo screen explains the change and opens the right Windows Settings page, so the person can change it back themselves if they really need to. Every other change (Remote Desktop, SMB1, browser policies) undoes inside the app.

## Phase 2: the Safety check

**How a check works.** Each check gathers facts (from the registry, or from a PowerShell script in the Windows project) and passes them to a pure rule in Core that returns an outcome code, such as `firewall.someOff`. `data/checks.json` maps each code to a colour, words, steps and buttons. Thresholds and dates live there too. So the wording and the severity can both be changed without touching code, and every rule is unit-tested with plain facts.

**Registry reading lives in Core, behind `IRegistryReader`.** The Windows project only provides the reader. Which keys mean what is business logic, and keeping it in Core means it's tested on any computer with a fake registry. PowerShell scripts live in the Windows project, as the brief asks, with their output parsed in Core so the parsing is tested too.

**Choices made on wording and colour:**

- Encryption on is blue ("For your information"), with the recovery key reminder and a button to Microsoft's recovery key page. The brief says the key matters more than whether encryption is on, and an amber result on every encrypted PC would be noise.
- Windows 11 24H2 Home and Pro ended on 13 October 2026. That shows amber with free steps to move to 25H2, not red, because Windows Update normally offers it automatically.
- Windows 10 that's had updates in the last 45 days is green with a note about 12 October 2027, since that's the best available sign it's enrolled in Extended Security Updates. Windows doesn't offer a reliable way to read enrolment directly.
- SMB1 and Remote Desktop are amber, not red. Red is kept for antivirus off, firewall off, permission prompts off and updates not working.
- Remote control apps found are blue, never called harmful. The brief's "tell us" became "go to Scam help" to keep AM Software's paid help away from results, as agreed. The owner can change this in `checks.json`.
- Results are sorted with red first, then amber, couldn't check, information and green, so nobody has to scroll to find what needs doing. The headline never contains a number.

**Status colours.** Red `#A12A1E`, amber `#8A4B00`, green `#0B6E4A`, blue `#1F4E8C`, grey `#4A4C66`, each on its own light background. `ThemeContrastTests` checks every one is at least 4.5:1 against white and against its background. Every status also has its own icon shape (triangle for amber, circle for the rest), symbol and label.

## Phase 3: fixes, preview and undo

**One route for every change.** A fix plans a list of exact setting changes (`SettingChange`: this setting, from this value, to that value). The person sees them in a preview. `FixRunner` then makes each one, and is the only code that asks the Windows project to change anything. For each change it:

1. refuses anything that would weaken protection (`ProtectionGuard`, trust rule 6),
2. records the old value in the undo journal, and stops if it can't (trust rule 5),
3. makes the change,
4. reads the setting back to be sure it took. Tamper Protection, for example, can quietly ignore a Defender change. A change that didn't take is marked "not made" and left off the undo list,
5. logs every step (trust rule 9).

**Trust rule 4 is enforced by the types.** `FixRunner.ApplyAsync` and `UndoService.UndoAsync` only accept a `FixPreview` the person has confirmed, and they apply exactly the changes listed in it. An unconfirmed preview throws before anything is touched. In the preview, Cancel is the default button.

**Trust rule 6 is enforced by the guard, not the screens.** `ProtectionGuard` blocks firewall off, Defender real-time off, System Restore off, disabling the update and security services, and the registry values that switch off UAC, Defender, automatic updates or the firewall. Undo goes through the same guard. A test runs every fix from a worst-case PC and checks that nothing planned would weaken protection, that every change marked "undo in Windows Settings" is one the guard would refuse to reverse, and that every change promised an in-app undo is one it allows.

**Fixes in this phase:** firewall on, permission prompts back on, Defender real-time protection on, update Defender's virus information, Defender quick scan, Windows Update service back to Manual, Remote Desktop off, SMB1 off, System Restore on. Fixes plan only what's needed: "Fix this" on something already fixed says there's nothing to change.

**Left as "How to fix" steps for now:** resuming paused updates and removing the "updates turned off" policy (no in-app undo would be allowed under rule 6, and a policy may be deliberate on a work PC), resuming paused encryption, and the Windows 11 version upgrade. Uninstalling remote control apps comes with Scam help in phase 5.

**After a fix,** that one check runs again and its result is replaced in the same place, so nothing jumps around under the mouse.

**Wording** for fixes, the preview, results and the undo list is in `data/fixes.json`, checked by the same wording tests as `checks.json`.

## Phase 4: the Browser check

**Read only, apart from one fix.** The Browser check reads Microsoft Edge, Google Chrome and Firefox for the Windows account the app runs as: every profile, its search engine and start pages, its add-ons, and which websites may send notifications. Chrome and Edge profile files (`Local State`, `Preferences`, `Secure Preferences`, add-on manifests) are only ever read, never written. Firefox's settings are read from `prefs.js`, `extensions.json`, `extension-settings.json`, `search.json.mozlz4` (decoded by a small LZ4 reader in Core) and `permissions.sqlite`, which is copied to a temporary file first so a running Firefox never sees it opened. A test checks that reading a profile leaves its files byte for byte and timestamp for timestamp as they were.

**What gets flagged, and how.** A search engine not on `data/search-engines.json`, or a well-known one reached through another company's link (`/yhs/`, `hspart=`), is amber. A search engine or start page set by an add-on names that add-on. Add-ons from outside the official store, or forced on by a policy, are amber with "Do you recognise this?", never called harmful. Only an add-on on `data/extensions-known-bad.json` is red. Notification permissions are blue, with a note that a real virus warning never comes from a website.

**Fixes are either "Remove these settings" or the browser's own page.** "Managed by your organisation" policies (the registry keys under `SOFTWARE\Policies` for the whole PC and for this account, and Firefox's `distribution\policies.json`) can be removed in the app. Everything else opens the right page in that browser (`edge://`, `chrome://` or `about:` addresses in `data/browser-check.json`) with short steps. The app never edits a profile, so it can't break one.

**Removing policies, trust rules 5 and 6.** A whole key or file is a new kind of change. `FixRunner` backs it up before removing it, as readable JSON for a registry key (every value with its exact type, and every key under it) or a straight copy for a file, into `%ProgramData%\AMSoftware\KeepSafe\backups`. If the copy can't be made, nothing is removed. The undo list records where the copy is, and Undo puts it back from there, refusing a copy made for a different key. `ProtectionGuard.Allows` only lets whole keys or files be removed or restored at the three browser policy keys and a `policies.json` inside a Firefox install folder, so this power can't reach anything else.

**Closing the browser.** Policies only take effect when the browser restarts. After removing them, if the browser is open, the app asks first ("Not now" is the default button), then closes it the polite way, as if each window's close button were clicked, so the browser can offer to restore tabs. It never forces a browser closed. If it's still open after 15 seconds, the person is asked to close it themselves.

**Work and school PCs.** If the PC is joined to a domain, to Microsoft Entra (Azure AD) or to a device management service, policies are probably deliberate. They show as blue information with no button, and the person is asked to check with whoever looks after the PC.

**Decided: the wrong account's browsers (the open question from phase 3).** The app now detects when it is running as a different account from the person signed in to Windows (someone approved the administrator prompt with another account). The Browser check then says whose browsers it checked and how to check the right ones. It doesn't try to read the other account's profile, because that would mean reading another person's files.

**The Safety check gets a "Browsers" row.** It runs the same browser check and shows one summary result, with a button that moves to the Browser check tab, where the full results are already waiting.

**Not yet confirmed: the known-bad add-on list.** The seven ids in `data/extensions-known-bad.json` came from search results quoting security reports, because the reports themselves couldn't be opened from the build environment. Each is marked `"confirmed": false`. They need checking against their source reports before release. Until then the list is short on purpose: a wrong id would call an honest add-on harmful. (All seven were confirmed later, and the list now holds every add-on both reports name: see "After 0.1.1".)

## Phase 5: Scam help

**The original brief text for this tab was lost, so it was drafted from the phase notes and agreed in outline.** Six situations, each with a short summary, numbered steps, who can help and buttons: a pop-up with a phone number, letting someone connect, giving bank details or sending money, being asked for gift cards or cryptocurrency, a phone call claiming to be Microsoft, a bank or the police, and a suspicious text or email. Everything the tab says is in `data/scam-help.json` and goes through the same wording tests as the rest of the app, so it can't say "urgent", "immediately" or "hacked". Steps say "as soon as you can" or "straight away" in their place.

**Removing a remote control app, trust rules 4 to 6.** This is a new kind of change, `Uninstall`, that runs the app's own uninstaller. Only two shapes of uninstall command are run: Windows Installer removing a product by its id (rebuilt as `msiexec.exe /x {id}` from System32, whatever the entry said), or a program inside Program Files or Program Files (x86). Anything else, including a path under AppData, a script, `cmd`, `rundll32` or extra Windows Installer options, is never run; the person gets a button to Installed apps instead. Only entries in the list of apps installed for everyone (`HKLM`) qualify, because an entry for one account could have been written by anyone using that account and the app runs as administrator. `ProtectionGuard.Allows` only lets an `Uninstall` change through for an `HKLM` uninstall entry, and only in the "removed" direction. Just before running, the changer reads the entry again and refuses if the command differs from the one shown in the preview. It counts as done only once the entry has gone from the list, waiting up to three minutes after the uninstaller closes because many hand over to a copy of themselves.

**It can't be undone, and says so.** There's no honest way to put an app back, so the preview says "This can't be undone", and the change isn't added to the undo list. It is in the log. A copy that's only open, not installed, gets "Restart your computer to close it" rather than being closed by the app.

**Send to AM Software, trust rules 7 and 8.** The person writes what happened, and can untick the check results. "See the report" shows the exact plain text, read-only. From there they choose: open it in their email (a `mailto:` link to the address in `appsettings.json`), copy it, or save it to Documents. A report too long for an email link is copied and the email asks for it to be pasted. The report holds only what they wrote, the situation they chose, the last Safety check and Browser check results from this session, any remote control apps found, and the app and Windows versions. No computer name, account name or file paths. Numbers of 13 to 19 digits that pass the card number check are replaced with "[card number removed]", and the form says not to include passwords, PINs or codes.

**AM Software's own help appears only here.** "Contact AM Software" is at the bottom of the Scam help tab, never next to a check result (agreed in phase 2). The text doesn't mention a price.

**The Safety check's remote control apps result gains an "Open Scam help" button**, and after an app is removed on Scam help, that result is checked again.

**Contacts confirmed, apart from 159.** On 27 December 2026 the National Cyber Security Centre's phishing pages confirmed Report Fraud (0300 123 2040, reportfraud.police.uk, for England, Wales and Northern Ireland), Police Scotland on 101, 7726 for scam texts and report@phishing.gov.uk for scam emails. Those contacts are marked `"checked": true`. The 159 bank line is from the phase notes: Stop Scams UK's site turns away automated requests, so it stays `"checked": false` until someone confirms it in a browser. (Confirmed later the same day: see Open questions.)

## Phase 6: licensing

**Copied from AM Speed Up and renamed**, as agreed before phase 1: `LicenceManager`, `PolarLicenceService`, `LicenceText` and `DeveloperMode` in Core, `DpapiLicenceStore` in the Windows project, and the licence window. The tests came across too. Phase 6 was first built for Lemon Squeezy, then moved to Polar when AM Software did (Lemon Squeezy stops taking payments on 31 March 2027, and its replacement has no licence keys). Speed Up had already moved and was tested end to end against the live Polar account, so its Polar code was copied rather than written again.

**How keys are checked.** Polar's customer portal licence endpoints (`https://api.polar.sh/v1/customer-portal/license-keys/activate`, `validate` and `deactivate`) are made for desktop apps and need no access token, so there's no secret in the app. Every request is a JSON POST with `Polar-Version: 2026-10`. A key is activated once per PC, because Polar counts every activation as another device even on the same PC, and the activation id is saved. After that it's only validated. It's checked online when the app opens if 7 days have passed, without holding up the window. No answer never counts against the customer: Pro keeps working for 30 days from the last good check, then pauses until a check succeeds. Only a clear answer from Polar (not found, expired, no longer active) ends Pro straight away. A busy or broken server, a timeout, no internet, or a page that isn't from Polar (a wi-fi login page, say) is never taken as an answer about the key, and nor is a request Polar rejects as malformed (400, 401, 422), since that's a problem with the app, not the customer. "Activation limit already reached" tells the customer the key is on as many PCs as it allows. "Does not support activations" means Limit Activations is off on the benefit, which is a setup problem and is shown as one. "Remove this PC" gives the activation back, and refuses to forget the key while offline, so a PC space is never lost.

**Only AM Keep Safe keys count.** All AM Software apps share one Polar organisation, so a key must also have been issued by AM Keep Safe Pro's License Keys benefit (`a7bcfc37-1206-4c92-828c-e2ffe1da0b56`). Unlike Speed Up, where the benefit is optional, Keep Safe needs it: with no benefit id set, nothing is sent and the app shows a setup problem. A genuine key for another benefit, AM Speed Up's included, is refused, and its activation is given straight back so the customer doesn't lose a PC space. Tests pin the shipped organisation id, benefit id and checkout link, check that AM Speed Up's benefit and checkout link never appear, and fail if the shipped settings point at Polar's test site (`sandbox-api.polar.sh`). The product id (`d8485ebe-d4ad-4a5a-af22-716c38156010`) is noted in `appsettings.json` for reference only, since Polar's answers name the benefit, not the product.

**To check in the Polar dashboard.** The AM Keep Safe Pro benefit needs Limit Activations turned on (set to 3), and ideally "Enable user to deactivate instances via Polar". Test on the live account with a 100% discount code, never a real card, and disable the code afterwards.

**Privacy, trust rule 8.** Checking a licence sends only the key, AM Software's Polar organisation id and a random label such as "AM Keep Safe PC 1A2B3C4D". Keys are never written to the log in full, only the first and last four characters. The saved licence is encrypted with Windows' data protection for this PC.

**Developer mode.** A Debug build with `AMKEEPSAFE_DEV_PRO=1` set acts as Pro without a key, for testing phase 7. Release builds don't contain the switch.

**The Pro tab** now says where the licence stands and has "Your licence" and "Get AM Keep Safe Pro" buttons. The Pro features themselves come in phase 7.

## Phase 7: Pro features

**Everything Pro is on the Pro tab.** No Pro button or wording appears next to a result (trust rule 2), and the existing tests that scan the Safety check, Browser check and Scam help tabs for Pro still pass. On the free version the Pro tab only describes Pro; the features themselves are hidden. Each command checks `FeatureCatalog` again before it runs, so a licence that ends while the app is open stops the next click, not one already running. Turning the weekly check off is always allowed, so nothing is left scheduled after Pro ends.

**Weekly check.** Copied from AM Speed Up's monthly tune-up: the same scheduled task set-up (runs as the signed-in person with full rights, no stored password, catches up if the PC was off), the same copy of the app in Program Files so the task can't be pointed at a file anyone could swap, and the same update of that copy when a newer version opens. It runs weekly at noon on the day it was turned on, starting a week later. It runs on battery too, since a check is light. With `--weekly-check` the app shows no window, checks the licence if due, runs the Safety check, saves it, and only shows a window if a result became worse than last time (good to amber or red, amber to red). "Couldn't check" never counts as a change either way, so a slow Windows Update answer doesn't cause a notice. The window says which checks, with "Open AM Keep Safe" and "Not now" (the default). Opening shows those results without checking again. If the app is already open, the weekly check steps aside rather than interrupt. Without Pro it logs why and does nothing.

**History.** Saved only while Pro is on, newest first, up to 150 checks (about two years of weekly checks plus ones run by hand). Each entry keeps the check id, title, status and summary. It's described by name ("Worth a look: Firewall, Backups"), never by a count. A broken file is logged and starts again rather than stopping the app.

**Fix everything recommended.** One preview with every change, one confirmation, then the same fix runner as "Fix this": guard, journal, backup, read back, log. It picks the first fix `fixes.json` lists for each red or amber result, and only from the settings fixes (firewall, UAC, Defender real-time and updates, Windows Update service, Remote Desktop, SMB1, System Restore). Left out on purpose: the Defender scan (slow, changes nothing), removing a remote control app (can't be undone, needs judgement) and removing browser settings (the browser has to be closed first). The Safety check runs again afterwards.

**App updates.** `winget upgrade` is read by column position from the header line, so it works in any language winget prints. An id that winget cut short with "..." is listed but can't be chosen, and only ids made of letters, digits, dots, dashes, plus signs and underscores are passed back. Arguments go to winget one by one, never as a command line. Updates run with `--exact --silent` and winget's agreement flags. If App Installer isn't on the PC, the tab says where to get it. In test mode updates are only logged. The confirmation lists every app and its versions and says the update can't be undone.

**Printable report.** A self-contained HTML page with print styles, saved in Documents as "AM Keep Safe report yyyy-MM-dd HHmm.html" and opened with the default browser. Every piece of text is HTML-encoded. It includes the headline, every result most important first with what to do for red and amber ones, a line saying it only covers what AM Keep Safe checks, and up to 10 earlier checks from the history.

**Words.** All the Pro text is in `Core/Pro/ProText.cs`, so the wording tests check it with everything else.

## Phase 8: documentation, accessibility and releases

**Documentation.** The README now has the full "Is it safe?" section, the SmartScreen and administrator warnings, a privacy section and the developer notes (tests, test mode, Polar set-up, releases). `TESTING.md` is the hand-test checklist for a real PC, tab by tab, with the things still to confirm. `docs/releasing.md` is the release checklist.

**Accessibility.** The heading styles now mark headings for screen readers (`AutomationProperties.HeadingLevel`), so Narrator users can jump between them. New window tests check every heading is marked and every button and tick box on the Pro tab has a name. The history rows on the Pro tab are no longer separate Tab stops, since they don't do anything. High contrast themes were left for later (see "After 0.1.2").

**Releases.** Unchanged workflow: a `v*` tag tests, builds, checksums and publishes `AMKeepSafe.exe`. The README's screenshots are in `assets/screenshots`, cropped from the CI screenshots artifact.

## After 0.1.0: OneDrive on the wrong account

The open question from phase 4 is decided. OneDrive is set up per Windows account, so when a standard user approves the administrator prompt with another account, the app can only see the administrator's OneDrive. The Backups result now asks which account it's running as (the same check the Browser check uses, asked once per session and remembered). On a different account it doesn't count OneDrive at all, so someone else's backup can never show as the person's own, and it adds a note saying whose OneDrive it could see and how to check theirs. File History and System Restore still count, because they cover the whole PC. If the account can't be told, the result works as before.

When File History is off as well, the app can't tell whether the person's files are backed up, so it doesn't say they aren't. It shows `oneDriveNotChecked` (blue, for information) instead of the amber "no file backup" result, or `oneDriveNotCheckedRestoreOff` (amber) when System Restore is off, since that part it can see.

## After 0.1.1: the full known-bad add-on list

The list now holds all 34 add-ons the two source reports name: GitLab's 16 and Koi Security's 18 (11 Chrome, 7 Edge). Each id and name was copied from the report itself (Koi's through eSentire's republished indicators, since Koi's post no longer opens) and checked against the downloaded page character by character. GitLab says all 16 were taken down from the Chrome Web Store and were taken over from their original developers, so there's no honest version to protect. eSentire doesn't say whether Koi's were removed, so every id was also looked up in its store on 27 December 2026: all 27 Chrome ids are gone from the Chrome Web Store and all 7 Edge ids from Microsoft Edge Add-ons. That keeps the app's wording, "removed from the store after it was found to be harmful", true for every entry. A 17th id GitLab mentions in passing isn't in its list of harmful add-ons, so it's left out.

## After 0.1.2: Windows contrast themes

When a Windows contrast theme is on, the app now uses the theme's own colours instead of the brand's. `Theme/HighContrast.xaml` gives every brush in `Theme/Colors.xaml` one of Windows' system colours, and `AppTheme` swaps it in at startup, before any window opens (the styles look their colours up once, so the swap can't happen later). The brand's mint and dark pair become the theme's Highlight and HighlightText, so main buttons, the chosen tab and ticked boxes still stand out; everything else becomes Window, WindowText, HotTrack for links and GrayText for disabled text. The white header logo sits on a small dark tile of its own so it can't disappear on a light theme, and the symbol inside each result's shape gets its own brush instead of a fixed white.

`HighContrastThemeTests` reads both files and checks that every brush has a contrast colour and that every text colour the app puts on a background becomes a pair Windows designs to be readable. A window test checks that the swap reaches the styles themselves. A theme turned on or off while the app is open is logged and used the next time it opens.

## After 0.1.3: remote control apps on the wrong account

The Remote tools check and Scam help read apps installed for everyone and for the account the app runs as. When another account approved the administrator prompt, an app installed only for the signed-in person was missed, and AnyDesk is often installed that way. Unlike OneDrive, this can be fixed rather than only explained: Windows keeps a signed-in person's own settings loaded under HKEY_USERS, so `WindowsAccountAppsReader` reads their list of installed apps from there, read only. `SignedInPersonAppsReader` only does this when the app runs as a different account from the person at the screen, using the same account check as the Backups result.

Apps found this way are listed like any other. Scam help shows them but never removes them, for the same reason it doesn't run any one account's uninstaller with administrator permission, and says to remove them from Installed apps. If the person's list can't be read, the check doesn't claim nothing was found: it gives a blue result, or a note under the found list, saying it couldn't see apps installed only for them. Open programs were already seen for every account, so nothing changes there.

## Open questions

- **winget output on a real PC.** The table reader is tested against sample output. Check it against `winget upgrade` on a real Windows 10 and 11 PC, including one with an app whose name is long enough to be cut short.
- **Browser page addresses.** The `edge://` addresses in `data/browser-check.json`, and whether Chrome and Edge open an internal page when it's given on the command line, need checking on a real PC. If one doesn't open, the app shows the address so the person can type it in.
- **The 159 bank line** was confirmed on 27 December 2026 on Stop Scams UK's 159 page. The page doesn't say 159 works from every phone (at launch some networks didn't carry it), so "from any UK phone" was taken out.
- **Windows 11 support dates** in `checks.json` were checked on 27 December 2026 against Microsoft's release health and lifecycle pages. The dates already listed all matched. 26H2 and 26H1 were added. The two pages differ by a day on 26H2 Home and Pro (9 or 10 October 2028); the release health date is used. Recheck before each release.
