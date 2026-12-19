# Security policy

ZH Atlas is under development. Report issues against the latest build and include its version, Windows build, reproduction steps, observed result and expected behavior. Include a minimal synthetic example only if necessary. Keep private artwork, maps, player identities, secrets and local account paths out of reports.

For a local pre-release, contact the project owner privately through the channel that supplied the build. Once GitHub private vulnerability reporting has been enabled, use **Security → Report a vulnerability** on the official repository. Do not publish an exploit or attach a suspicious file to a public issue.

## Trust boundaries

Treat every external project, pack, archive and image as untrusted. Keep parsing bounded and validate file names, decompressed sizes, image dimensions, identifiers, versions and integrity before applying any content. A checksum can detect a mismatch, but anyone able to change an archive can also update its checksums. Obtain software and content from a trusted source.

An editable project or pack can contain full-resolution private images. Projects may also contain hidden layers, game master notes and backup data. Only share an inspected, flattened player export when a recipient should see public information.

## Before a release

- Review dependency updates, advisories and the native image decoder.
- Run archive and import regression tests. Include mismatched versions, oversized and duplicate entries, bad hashes and malformed images.
- Verify installation and removal in an isolated Windows account. Confirm user documents survive.
- Record SHA-256 digests after packaging. If signing is added, regenerate the digests after signing.
- Keep CI permissions read-only for source retrieval and separate any future release process from pull request builds.
