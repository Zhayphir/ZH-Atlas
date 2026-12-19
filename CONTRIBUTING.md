# Contributing to ZH Atlas

ZH Atlas targets Windows 11 x64. Keep the editor and the saved project usable without an account or network access. Development requires a .NET 10 SDK, 64-bit PowerShell and network access for the first dependency restore unless the required packages are already cached.

## Local workflow

Run these commands from the repository root.

```powershell
.\scripts\build.ps1
.\scripts\test.ps1 -NoBuild
.\scripts\run.ps1 -Configuration Release -NoBuild
```

To focus a test run, use `.\scripts\test.ps1 -Filter "FullyQualifiedName~StorageTests"`. Test reports go in `artifacts/TestResults`. Keep failure cases small, reproducible and free of personal data. Add a regression test when fixing a bug. Include a screenshot for visual changes and check both languages as well as Windows display scaling.

## Distribution checks

`.\scripts\publish.ps1` builds the self-contained application in `dist/portable`. Closing the editor before replacing that output prevents file locks. Old generated application directories are preserved in `dist/.previous-*`. Keep maps outside build folders.

`.\scripts\package.ps1` publishes and builds the ZIP, installer and SHA-256 manifest. Use `-SkipPublish` to package a clean existing publication. The installer compiler comes from [NSIS 3.13](https://sourceforge.net/projects/nsis/files/NSIS%203/3.13/). The build checks its archived SHA-256 before use. An offline builder can place the official archive in `.tools/nsis-3.13.zip`. These are build-time dependencies only.

Validate the installer on a clean Windows 11 x64 test account, including default installation, optional desktop shortcut, opening a .zhatlas filename containing spaces, and uninstalling with an existing project. Confirm that a user-edited example survives. A successful installer compilation alone cannot verify this workflow.

## Review expectations

- Keep graphics and persistence independent from WPF. Update migrations and the compatibility tests when changing the project format.
- Record evidence in [docs/STATUS.md](docs/STATUS.md) and update [the feature matrix](docs/FEATURE_MATRIX.md) after a tested change.
- Never commit personal maps, private packs, tokens or extracted third-party proprietary artwork. Each distributable illustration needs the [asset metadata](docs/ASSET_LICENSES.md) and a redistribution grant.
- Review [the source license](LICENSE.md) and [third-party terms](THIRD_PARTY_NOTICES.md). Before a public release obtain approval from ZH Entertainment and check that the required notice and license accompany the distribution.
- Report security matters privately following [SECURITY.md](SECURITY.md).

## Before committing

Review the staged diff with `git diff --cached` and run `./scripts/verify-source.ps1` in PowerShell 7. This checks tracked paths, including the two official example maps and the two optional CC0 packs. Review file contents separately for private data and credentials. Run `./scripts/validate-assets.ps1` to check the artwork inventory.
