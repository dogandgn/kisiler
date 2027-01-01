# Publishing a KİŞİLER update

These instructions are for maintainers of dogandgn/kisiler. Users do not need a GitHub account, signing key or SDK.

## Version numbering

Keep the current version during troubleshooting and local testing. Use a separate build directory for testing. Keep the desktop installation and release packages unchanged until the fixes are ready for use.

Choose the next version from the latest published stable release.

- For a substantial feature release, increment the second number and omit the patch number. Examples include `v1.6.5 → v1.7` and `v1.7.2 → v1.8`.
- For a small improvement or bug fix, increment the third number. Start at `.1` after each feature release. Examples include `v1.6.5 → v1.6.6`, `v1.7 → v1.7.1 → v1.7.2` and `v1.8.5 → v1.8.6`.
- Keep the dot before the patch number. The updater treats `v1.71` as a separate release series, which would sort above `v1.8`.

## Release checklist

1. Update Updates.Current and Kisiler.csproj together. Stable tags use v1.6 or v1.6.1 and preview tags use v1.6-beta.1. The app selects the highest newer matching tag from the first 30 published GitHub releases. A preview must be marked as a prerelease. A source commit alone does not announce an update.
2. Test the Windows x64 build and follow the publish command in the README. Package the self-contained KİŞİLER.exe at the root of the ZIP together with both user guides and the runtime notices. Name the file KISILER-1.6-win-x64.zip for v1.6. Keep the executable below 192 MiB. The updater replaces only that executable.
3. On the original publisher's Windows account, use PowerShell 7 to sign the final ZIP. Replace both notes and the filename for each release. Keep notes short enough to fit the update dialog.

```powershell
./tools/Sign-Release.ps1 -Zip ./KISILER-1.6-win-x64.zip -English "Describe changes here" -Turkish "Değişiklikleri buraya yaz"
```

4. Keep the old repository name reserved so that GitHub redirects old update requests. For clients on 1.4 and 1.5, also package the identical binary as HoverPrice.exe at the root of HoverPrice-1.6-win-x64.zip, substituting the current version. Sign that ZIP separately with the same script to produce HoverPrice-update.json. Never reuse a manifest across different ZIPs. Verify both signatures and check that both EXE hashes match.
5. Create a GitHub release draft at the tested commit. Upload the ZIP and its matching KISILER-update.json along with the two compatibility assets. Check the SHA-256 digest before publishing. Do not replace a published package in place. Publish a higher version for corrections.
6. Check the public release from an earlier build, including signature verification, installation in a writable folder and preservation of shortcuts, language, league and price units. Test startup failure and recovery on a disposable copy.

## Trust and recovery

The verification key is pinned in Updates.cs. The release key lives in the publisher's Windows user CNG store under HoverPrice-release-dogandgn-v1. Keep an encrypted offline backup before changing computers or Windows profiles. Never upload private keys. The signing script checks the public key before signing. The Initialize switch is only for initial provisioning. A newly generated key cannot sign updates for existing builds. Key migration requires an update authenticated by the old key or a manual install.

The manifest signs a version, byte count, ZIP and executable hashes and both sets of release notes with ECDSA P-256 and SHA-256. This is separate from Authenticode. Treat the first download as a manual trust decision.

Before switching versions, the helper verifies the signed metadata again, checks the current executable matches its own copy and uses a file replacement with a backup. The new process signals when its main window is shown. If it fails to signal, the helper attempts to restore the old executable. If Windows blocks restoration, retain the .hoverprice-* folder and previous.bak, close HoverPrice and reinstall from a trusted release. This protects against startup failures, not failures after startup.
