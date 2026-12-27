# Releasing AM Keep Safe

How to publish a new version. The release workflow does the building, so a release is mostly checking.

## Before you release

1. Make sure `main` has everything you want in the release, and the latest **Build and test** run on `main` is green on the [Actions page](https://github.com/afzalmussa/am-keep-safe/actions).
2. Download **AMKeepSafe-exe** from that run and work through [TESTING.md](../TESTING.md) on a virtual machine: test mode first, then for real. For a small fix, the sections it touches are enough. For the first release, do all of it, including "Still to confirm on a real PC".
3. Check the shipped settings in `src/AMKeepSafe.Core/Configuration/appsettings.json`: the Polar organisation id, the AM Keep Safe Pro benefit id and the Polar checkout link. `sandbox` must be `false`. The tests check all of this too.
4. In Polar, check the AM Keep Safe Pro benefit has **Limit Activations** on and set to 3.
5. If the screens have changed a lot, update the README's pictures in `assets/screenshots`. They're cropped from the **screenshots** artifact of the same Actions run.

## Choosing the version number

Versions look like `0.1.0`: the first number for big changes, the second for new features, the last for fixes. A version with a dash, like `0.2.0-beta.1`, is published as a pre-release, which the "latest download" link skips.

You don't need to change any file to set the version. The workflow takes it from the tag and builds it into the app, where it shows at the bottom of the window and in the log.

## Publishing

From a terminal in the repository, on an up-to-date `main`:

```
git tag v0.1.0
git push origin v0.1.0
```

Or on GitHub, open **Releases**, then **Draft a new release**, type `v0.1.0` in **Choose a tag** and pick **Create new tag on publish**, keep the target as `main`, and click **Publish release** (not **Save draft**: a draft doesn't create the tag). Either way the **Release** workflow:

1. checks the tag looks like `v1.2.3` or `v1.2.3-beta.1`,
2. runs every test,
3. builds the single-file `AMKeepSafe.exe`,
4. writes `AMKeepSafe.exe.sha256` with its fingerprint,
5. attaches both files to the release. If the release was made on the Releases page, its notes are kept; if it was made by pushing a tag, the workflow creates it with notes generated from the merged pull requests.

A release made on the Releases page has no files for the few minutes the workflow takes, so the download link only works once the run on the [Actions page](https://github.com/afzalmussa/am-keep-safe/actions) has finished.

The file is always called `AMKeepSafe.exe`, so [the download link](https://github.com/afzalmussa/am-keep-safe/releases/latest/download/AMKeepSafe.exe) in the README always gets the newest release.

## After it's published

1. Open the release page and check both files are there.
2. Download `AMKeepSafe.exe` with the README's download link, run `Get-FileHash AMKeepSafe.exe` in PowerShell and check it matches the `.sha256` file.
3. Open it on a clean PC. Windows SmartScreen will show "Windows protected your PC" until the app is code-signed or enough people have run it. That's expected.
4. Edit the release notes if you want to explain anything in everyday words.

PCs with the weekly check turned on keep running the copy in Program Files until someone opens the new download with Pro on. The app then replaces that copy if it's older.

## If something goes wrong

- **The release has no files.** Check the [Actions page](https://github.com/afzalmussa/am-keep-safe/actions) for a **Release** run. If there isn't one, GitHub didn't start it (this happened with a release first saved as a draft). Open **Release** on the left, click **Run workflow**, type the release's tag (for example `v0.1.4`) and click the green **Run workflow** button. It builds that tag and adds the files to the release, keeping its notes. Running it again for the same tag replaces the files with a fresh build.

- **The workflow failed.** Nothing is published. Open the run, fix the problem on `main`, delete the tag (`git push origin :refs/tags/v0.1.0` and `git tag -d v0.1.0`) and tag again.
- **A bad release went out.** Don't change it in place. Fix it on `main` and release the next fix version, for example `v0.1.1`. If it's serious, mark the bad release as a pre-release on GitHub so the download link goes back to the one before.

## Code signing

The app isn't code-signed yet. When there's a certificate, signing goes in the release workflow after **Publish single-file app** and before the checksum is written, so the checksum matches the signed file.
