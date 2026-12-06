# Kaspa CellCloud Storage Node

**EXPERIMENTAL · TESTNET-10 ONLY · MAINNET PAYMENTS DISABLED**

Release: **v0.2.0-testnet.42**. Use tKAS and non-essential test files only.

Standalone Testnet-10 storage daemon for CellCloud operators. This repository
contains the node runtime, shared protocol, Kaspa WASM bindings and node tests.
It does not contain the React dApp, browser wallet extensions or laboratory data.

## Join the public Testnet

**[Start here — four-step guide in the app](https://kaspacell.cloud/?operator-guide=1#nodes)** · **[Detailed guide and troubleshooting](docs/PUBLIC_TESTNET.md)**

**[Guia passo a passo em português](docs/START_HERE.pt.md)** · **[Windows installer guide](windows/README.md)** · **[Releases](https://github.com/bananaishere/Kaspa-CellCloud-Storage-Node/releases)**

**[Download the Windows x64 test installer](https://github.com/bananaishere/Kaspa-CellCloud-Storage-Node/releases/download/windows-testnet.42/CellCloud-Node-Testnet-0.2.0-testnet.42-Windows-x64.exe)** ·
[Release notes and SHA-256](https://github.com/bananaishere/Kaspa-CellCloud-Storage-Node/releases/tag/windows-testnet.42)

The Windows app ships with a dark theme and a light theme toggle in the header.

Run the node on your own machine. For a public node, configure a reachable WSS endpoint and register its profile once through the app or this repository's issue form. For private use, connect through the local app. The app
automatically collects registrations and checks which nodes are active. Each
operator runs an independent process; the app creator's node is just one
participant. A profile contains no upload token or private key.

## Orbit: private app database

Orbit is a self-hosted database for apps that need a wallet login and encrypted
user records. The app owner creates a project on their node, publishes the
frontend and copies the public project configuration into it. Users sign in with
KasWare, Kastle or Kaspire; records are encrypted in the browser and the node
stores ciphertext and metadata only. The owner sees counts, sizes and dates, not
the content.

- Testnet price: **250 tKAS per project for 6 months** (100% platform).
- Mainnet price: **250 KAS for 6 months** (mainnet payments disabled).
- Each new project starts with a six-month pilot licence.
- Limits: 64 KiB per record, 10,000 records per user, 10,000 users and 256 MiB
  per project, 8 projects per node.

Operator guide: **[docs/ORBIT.md](docs/ORBIT.md)**. The app integration SDK is
`src/orbit-client.js` in the app repository.

## Public wallet uploads (no shared token)

Version **v0.2.0-testnet.4** adds opt-in wallet admission. Existing installations
remain private until their operator enables it. Follow the [one-time activation
and update instructions](docs/PUBLIC_TESTNET.md#public-wallet-uploads-no-shared-token).
Never publish your private upload token.

## Install and run

Requirements: Node.js **24.x**, and the pnpm version in `package.json`.

```sh
git clone https://github.com/bananaishere/Kaspa-CellCloud-Storage-Node.git
cd Kaspa-CellCloud-Storage-Node
pnpm install --frozen-lockfile --ignore-scripts
pnpm verify
node bin/cellcloud-node.mjs init --out cellcloud-node.json
node bin/cellcloud-node.mjs check --config cellcloud-node.json
node bin/cellcloud-node.mjs start --config cellcloud-node.json
```

`init` creates configuration only, refuses to overwrite an existing file and
does not create an identity or open a port. The default node listens only on
`127.0.0.1:8080`, with a new data directory and a 1 GiB disk quota.
Stop it with Ctrl+C. Restarting uses the same directory and identity.

## Connect it to the dApp

- **Public node:** Open **Nodes → Connect a public node** and complete the guide.
  Start the node behind a reachable WSS endpoint, pin its public `nodeId`
  in `expectedNodeId`, and register the public profile on GitHub.
  To accept public deployments, enable `publicUploads.enabled` in the node config.
  The dApp automatically selects a compatible node in **Deploy**. Users can
  authorize storage with KasWare, Kastle or Kaspire on Testnet-10.
- **Private node:** In the local app on your computer, connect your Testnet-10 wallet
  and open **Nodes → My private node**. Enter the local endpoint, check its
  identity and authorize with your private upload token. Keep the token private.
- **Replication:** Configure mutually pinned `peers` in each operator's config.
  Public registration helps the app discover nodes. It does not grant replication trust.

The node must stay online. A localhost address works only on its computer.
For remote access, use a reachable WSS endpoint with valid TLS, exact allowed
frontend origins and publication-isolated viewer origins. Installation does not
configure DNS, NAT, firewall ports or certificates and does not enrol the node
in a public network. See [operator configuration](docs/OPERATOR_NODE.md).

## Diagnostic and backup

```sh
node bin/cellcloud-node.mjs doctor --config cellcloud-node.json
node bin/cellcloud-node.mjs backup .local/cellcloud-node .local/private-backup-new
node bin/cellcloud-node.mjs restore .local/private-backup-new .local/private-restore-new
pnpm test
```

The template resolves paths relative to the configuration file. Use the actual
resolved `data` path shown by `check` if you move or edit that configuration.

`doctor` verifies the signed handshake, network and pinned identity without
reading wallet funds, uploading or submitting a payment. Restores go only into
a new directory and remain payment-verification-only until reconciled. A backup
contains private identity, grants and signed receipts: keep it private, encrypted
outside this repository. Never run a restored copy alongside its original as
if they had separate identities.

## Pilot status (December 2026)

CellCloud is running a **Testnet-10 pilot**. Mainnet storage and payments remain
disabled.

Working today:

- 128 KiB cell storage, Merkle verification, Reed–Solomon 10/30 reconstruction.
- Signed node identity, public wallet uploads, private nodes and pinned replication.
- Sampled Proof of Retrievability, a scheduled monitor and a JSONL proof ledger.
- Public 90/10 split: 90% storage pool, 10% platform treasury.
- Published rounds with signed payout addresses and manual KAS sends.
- Distribution verification against the Testnet-10 indexer, including **source of
  funds**: each payout must have an input from the storage pool.
- Windows app with dark and light themes, accordion help and a scheduled round cycle.

Current limits:

- One node (Banana) has a signed payout attestation and paid rounds.
- A second community node is online but is not yet eligible: it needs a signed
  payout attestation, a stable endpoint and PoR proofs.
- Payouts are custodial and manual. There is no escrow, no covenant and no
  guaranteed retention or income.
- The network is not Sybil-resistant and has not had an independent security audit.

To operate a node, install the current Windows or CLI release, keep it online,
and follow [PUBLIC_TESTNET.md](docs/PUBLIC_TESTNET.md). To receive a round
payment, sign a payout address with [PAYOUTS.md](docs/PAYOUTS.md).

## What is implemented

- Disk storage of 128 KiB cells, Merkle checks, RS 10/30 reconstruction and quotas.
- Signed node identity, authenticated operator uploads and pinned peer replication.
- Independent Testnet payment verification and author-signed CREATE/UPDATE/ROLLBACK.
- Persistent receipts, restart recovery, fork rejection and private backups.
- Sampled PoR receipts, scheduled monitoring, reward plans, public distributions
  and source-of-funds verification.

Mainnet uploads/payments remain disabled. Testnet support is not proof of a
production-ready public network. Kaspa RPC nodes/miners do not automatically
store CellCloud cells. Files are stored by CellCloud operators, not inside Kaspa
L1 blocks. A payment to the pool does not pay a node automatically: rounds
require verified PoR proofs and a signed payout address, and a round can be
delayed or refused. There is no guaranteed retention or income.

## Provenance and release status

`SOURCE_MANIFEST.json` identifies the source commit and SHA-256 of exported
files. The CLI runs the same source modules as the dApp repository, preserving
relative paths for the shared engine. No separate fork of payment rules is used.
`pnpm verify` checks the recorded bytes; it is not independent authentication
of a release. Git attributes preserve those bytes across Windows/Linux checkouts.

This is an experimental Testnet release. `private:true` prevents accidental npm
publication; it does not change the public GitHub repository. CellCloud's own
exported code is licensed under [MIT](LICENSE). The bundled Kaspa SDK retains
its ISC licence and provenance files under `vendor/kaspa`.

The same repository is intended to support both networks when Mainnet is ready.
For now Mainnet storage/payment operations remain blocked. Separate networks
must use separate operator configurations, data directories and peer links;
running both on one computer also requires separate listening ports. Changing
the network string does not enable Mainnet payments.

Read [SECURITY.md](SECURITY.md) before operating a node.
