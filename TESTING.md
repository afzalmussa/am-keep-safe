# Testing AM Keep Safe

This is how to test the app by hand without risking a PC you care about. The automated tests are covered in the [README](README.md#running-the-tests).

The order is always the same: try it in **test mode** first, then for real, and only ever for real on a PC you can throw away or roll back.

## 1. Get a copy to test

- **A release:** download `AMKeepSafe.exe` from the [Releases page](https://github.com/afzalmussa/am-keep-safe/releases).
- **A branch that isn't released yet:** open the branch's latest run on the [Actions page](https://github.com/afzalmussa/am-keep-safe/actions), scroll to **Artifacts** and download **AMKeepSafe-exe**. The same run has a **screenshots** artifact with a picture of every screen, including the 125% and 150% layout checks.
- **Pro without a key:** build it yourself in Debug (`dotnet build AMKeepSafe.sln`), set `AMKEEPSAFE_DEV_PRO=1`, then run `src\AMKeepSafe\bin\Debug\net10.0-windows\win-x64\AMKeepSafe.exe`. The header says "Pro (developer mode)". Release builds ignore the setting, so the downloaded app always needs a real key.

## 2. Choose where to test

### Windows Sandbox (quick, but limited)

Windows Sandbox is a throwaway copy of Windows that's wiped when you close it. It comes with Windows 10 and 11 Pro, Enterprise and Education.

1. Open **Turn Windows features on or off**, tick **Windows Sandbox**, click OK and restart.
2. Open **Windows Sandbox** from the Start menu.
3. Copy `AMKeepSafe.exe` from your PC and paste it into the Sandbox window.

The Sandbox is good for test mode, the layout, the licence window and the Scam help tab. It's not much use for the Browser check or app updates, because it has no Chrome, Firefox or winget, and some Safety check results will read "Couldn't check" there. That's worth checking in its own right: each one should say so calmly.

### A virtual machine (best for real changes)

Use Hyper-V (built into Windows Pro), VirtualBox or VMware with a fresh Windows 10 or 11 install.

1. Finish Windows setup inside the VM and sign in with a local account.
2. Install Chrome and Firefox, and a couple of apps through winget at an older version so there's something to update, for example `winget install 7zip.7zip --version 23.01`.
3. **Take a snapshot** (Hyper-V calls it a checkpoint). You'll go back to it after each real test.

## 3. Test mode first

Start the app in test mode from Command Prompt or PowerShell, in the folder with the file:

```powershell
.\AMKeepSafe.exe --dry-run
```

A yellow banner says test mode is on. Go through every tab and every button as if you meant it. Every preview should say it's test mode, nothing should actually change, and the log ("View log") should list each thing with "Would". If anything changes on the PC in test mode, that's a serious bug: please report it.

## 4. Then for real

In the VM, after taking a snapshot, start `AMKeepSafe.exe` normally and work through the checklists below. Go back to the snapshot whenever you want a clean start.

## Where the app keeps things

| What | Where |
| --- | --- |
| Logs (one file per day) | `C:\ProgramData\AMSoftware\KeepSafe\logs` |
| Changes it made, for Undo changes | `C:\ProgramData\AMSoftware\KeepSafe\undo-history.json` |
| Copies of browser settings taken before removing them | `C:\ProgramData\AMSoftware\KeepSafe\backups` |
| Saved licence (encrypted, only readable on this PC) | `C:\ProgramData\AMSoftware\KeepSafe\licence.dat` |
| History of Safety checks (Pro) | `C:\ProgramData\AMSoftware\KeepSafe\history.json` |
| Copy used by the weekly check (Pro) | `C:\Program Files\AM Software\KeepSafe\AMKeepSafe.exe` |
| The weekly check's scheduled task (Pro) | Task Scheduler, in the `AM Software` folder |
| Printable reports and saved scam reports | Your Documents folder |

To start again from scratch without a snapshot, turn off the weekly check, close the app and delete `C:\ProgramData\AMSoftware\KeepSafe`.

## Manual test checklist

Tick each one off in test mode, then again for real.

### Opening the app

- [ ] Windows asks for administrator permission when the app opens. Saying **No** closes it without an error.
- [ ] The header shows the logo, "Free version" and **Enter licence key**. **Get Pro** only shows when there's a checkout link.
- [ ] The footer shows "AM Software, amsoftware.uk", **Get help** (opens amsoftware.uk/contact), **Undo changes** and **View log**.
- [ ] Opening a second copy says AM Keep Safe is already open and closes the second copy.
- [ ] There are four tabs in this order: Safety check, Browser check, Scam help, Pro.

### Safety check

- [ ] **Check my PC** shows progress, then results with the most important first.
- [ ] On a healthy PC the headline is "No problems found in the things we checked", never "your PC is safe".
- [ ] Nothing on this tab mentions Pro, prices or upgrading, even next to red and amber results.
- [ ] Each result's buttons open the right Windows Settings page or web page.
- [ ] Make a standard (not administrator) account in the VM, sign in as it and set OneDrive to back up Documents. Open AM Keep Safe and approve the prompt with the administrator account. The Backups result says it could only see OneDrive for the administrator, and doesn't count OneDrive as backing up the standard account's files. With File History off it's blue (for information) and says it can't tell whether the standard account's files are backed up, rather than saying they aren't. Turn System Restore off and check again: it turns amber, for System Restore.
- [ ] Still signed in as the standard account, install AnyDesk for that account only (if the installer asks, don't install it for everyone), or use any remote control app from `data/remote-tools.json` that installs per account. Open AM Keep Safe and approve the prompt with the administrator account. The Remote control apps result lists it as installed, and Scam help shows it with the note that AM Keep Safe can't remove it itself. Close AnyDesk first, so it's found by its install and not only because it's open.
- [ ] In the VM, turn the firewall off for public networks, switch on Remote Desktop, and switch on SMB1 (**Turn Windows features on or off**, then **SMB 1.0/CIFS File Sharing Support**). Check again: each shows as worth a look, with a calm explanation.

### Fixes and undo

- [ ] **Fix this** on the firewall result shows a preview of exactly what will change and how it can be undone. **Cancel** is the default, so pressing Enter changes nothing.
- [ ] Confirming the preview fixes it, and the result turns green without running the whole check again.
- [ ] Fix Remote Desktop and SMB1 the same way. SMB1 says a restart is needed.
- [ ] **Undo changes** lists every change, newest first. Remote Desktop and SMB1 have **Undo**, which shows a preview and puts the setting back. The firewall has **Open Windows Settings** instead, because the app never switches protection off.
- [ ] **Run a quick scan with Microsoft Defender** starts a scan and says it can't be undone because nothing changes.

### Browser check

- [ ] **Check my browsers** lists Edge, Chrome and Firefox if they're installed, and says calmly if none are.
- [ ] In Chrome, set the search engine to something unusual and add an extension from outside the Web Store (developer mode, load unpacked). Both show as worth a look. The extension says "Do you recognise this?", never that it's dangerous.
- [ ] Add a browser policy, for example in PowerShell as administrator: `New-Item -Path HKLM:\SOFTWARE\Policies\Google\Chrome -Force; Set-ItemProperty -Path HKLM:\SOFTWARE\Policies\Google\Chrome -Name HomepageLocation -Value "https://example.com"`. Chrome shows "Managed by your organisation".
- [ ] **Remove these settings** asks to close Chrome first if it's open, shows a preview, saves a copy in the backups folder, then removes the policy. **Undo changes** puts it back from the copy.
- [ ] Each "Open ... settings" button opens the right page inside the browser. Check the Edge pages especially, as they haven't been tried on a real PC yet. If a page doesn't open, the app shows the address to type in.
- [ ] Notification permissions are listed for sites that have them.
- [ ] On a PC joined to a work or school network, policies are shown for information with no button to remove them.

### Scam help

- [ ] Each of the six situations shows calm, step-by-step advice and the right contacts. Report Fraud is for England, Wales and Northern Ireland, Police Scotland for Scotland.
- [ ] Install AnyDesk in the VM. Choosing "I let someone connect to my computer" finds it, and **Remove AnyDesk** shows a preview that says it can't be undone, then runs AnyDesk's own uninstaller.
- [ ] **See the report** shows the whole report before anything is sent. **Open it in my email**, **Copy it** and **Save it as a file** each work. Typing a card number in the notes removes it from the report.
- [ ] Nothing on this tab mentions Pro.

### Licence and Pro

Test the live store only with a 100% discount code, never a real card, and switch the code off afterwards. In Polar, the AM Keep Safe Pro benefit needs **Limit Activations** turned on and set to 3.

- [ ] **Enter licence key** with an AM Speed Up key says it's for a different product, and Polar still shows the same number of activations for that key.
- [ ] A real AM Keep Safe key switches on Pro. The header and Pro tab say so, and Polar shows one activation.
- [ ] Closing and opening the app keeps Pro on without asking again.
- [ ] With the internet off, Pro keeps working, and the licence window says when it was last checked.
- [ ] **Remove this PC** asks first, returns the app to free, and frees the activation in Polar. With the internet off it refuses and explains why.
- [ ] On the free version the Pro tab only describes Pro and its features are hidden.

### Pro features

- [ ] **Turn on the weekly check** explains what it does and asks first. Afterwards Task Scheduler has "AM Keep Safe weekly check" in the `AM Software` folder, and `C:\Program Files\AM Software\KeepSafe\AMKeepSafe.exe` exists.
- [ ] Turn the firewall off for public networks, close the app, then right-click the task in Task Scheduler and choose **Run**. After a minute a small window names the firewall. **Not now** closes it. Run it again and choose **Open AM Keep Safe**: the results show without checking again.
- [ ] Run the task again with nothing new wrong: no window appears, and the log says nothing new was found.
- [ ] Run the task while the app is open: nothing appears, and the log says the weekly check stepped aside.
- [ ] **Turn off the weekly check** removes the task and the copy in Program Files.
- [ ] Every Safety check appears in the history, describing what was worth a look by name. **Clear history** asks first.
- [ ] With the firewall, Remote Desktop and SMB1 all needing a fix, **Fix everything recommended** shows all three in one preview, fixes all three, and each appears in **Undo changes**. A remote control app is never included.
- [ ] **Look for app updates** lists the older 7-Zip with its versions. Untick one, then **Update the chosen apps** asks first, lists only the ticked apps and says it can't be undone. The update works and the list refreshes.
- [ ] An app whose name is long enough that winget cuts its id short is listed but can't be ticked.
- [ ] On a PC without App Installer, **Look for app updates** says where to get it.
- [ ] **Make a report** saves a page in Documents, opens it in the browser, and it prints cleanly with Ctrl and P.

### Scaling, keyboard and screen readers

- [ ] In **Settings > System > Display**, set **Scale** to 125%, then 150%. At each, every tab and window is readable, nothing is cut off, and long pages scroll.
- [ ] On a small laptop screen (1366 x 768), the main window fits on screen at both settings.
- [ ] Every button and tick box can be reached with the Tab key and has a visible focus outline. Enter never confirms a preview by accident.
- [ ] With Narrator on (Ctrl, Windows key and Enter), each tab's headings can be reached with H, and buttons read their names. Results read their status in words, not just by colour.
- [ ] Turn on a contrast theme (**Settings > Accessibility > Contrast themes**), try both a dark one (such as Night sky) and a light one (Desert), then open AM Keep Safe. Every window uses the theme's colours: text, links, buttons, the chosen tab, ticked boxes and result cards. The logo keeps its small dark tile and is still visible. Results are still told apart by their shapes and words.
- [ ] Turn a contrast theme on or off while the app is open. Nothing breaks, and the log says the change will apply next time. Close and reopen: the new colours are used.

### The log

- [ ] Every check, fix and undo you did today is in the log with whether it worked.
- [ ] Anything refused or skipped has a line saying why.
- [ ] Licence keys only ever appear with the middle hidden.
- [ ] Test mode runs are clearly marked as test mode.

## Still to confirm on a real PC

These couldn't be checked from the build machine:

- The `edge://` page addresses in `data/browser-check.json`, and whether Chrome and Edge open an internal page given on the command line.
- winget's real output, which the app reads by column position.

## Reporting a problem

[Open an issue](https://github.com/afzalmussa/am-keep-safe/issues) and attach the day's log file from `C:\ProgramData\AMSoftware\KeepSafe\logs`. Say what you clicked, what you expected and what happened. A screenshot helps.
