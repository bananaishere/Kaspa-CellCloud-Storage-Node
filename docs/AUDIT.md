# Release audit

`peer/audit.mjs` checks a published Windows release and the live app from the
outside. It needs only Node.js 24 and network access.

```sh
node peer/audit.mjs --release windows-testnet.42
node peer/audit.mjs --release windows-testnet.42 --full
```

`--full` downloads the installer and hashes the bytes. Without it, the audit
checks the published `.sha256` file and the asset digest reported by GitHub.

## What it checks

| Check | Meaning |
| --- | --- |
| `release-tag` | The GitHub release exists under the requested tag |
| `release-assets` | The installer and its `.sha256` file are both attached |
| `release-sha256-file` | The checksum file matches the installer asset digest |
| `release-download` | The download URL answers with the expected size |
| `release-download-hash` | With `--full`, the downloaded bytes match the checksum |
| `app-live` | `https://kaspacell.cloud/` answers |
| `app-points-to-release` | The live app bundle references the requested tag |
| `app-bundle-sha256` | Prints the hash of the live bundle for comparison |
| `disabled-worker-off` | `kaspacellcloud.ramalholab.workers.dev` returns 404 |
| `mail-worker-on` | `kasmail.ramalholab.workers.dev` returns 200 |
| `source-manifest` | The local `SOURCE_MANIFEST.json` is valid and mainnet-disabled |

The command prints JSON and exits non-zero if any check fails.

## What it does not prove

- That the installer was built from the published source. Byte hashes show that
  the download matches the published asset, not that the build is reproducible.
- That the code is free of defects, backdoors or unsafe behaviour.
- That a node stores data honestly, keeps it available or pays rewards.
- That the operator or the deployer can be identified.

Use `pnpm verify` as well to compare the working tree against
`SOURCE_MANIFEST.json`. A full independent audit still requires reading the
protocol and reproducing the build.

## Before mainnet

Create and publish a source bundle and a provenance record for each release. See
[REPRODUCIBILITY.md](REPRODUCIBILITY.md). They record the exact reviewed bytes and
the build inputs; they do not make the installer reproducible or replace an
independent audit.

Run the audit for every release, publish the output with the release notes, and
keep the previous audit outputs so a change in the live app can be compared.
