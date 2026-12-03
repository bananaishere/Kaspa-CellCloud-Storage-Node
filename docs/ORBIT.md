# Orbit

Orbit is the private app database that runs inside a CellCloud storage node.
It is the self-hosted alternative to Supabase or Firebase for apps that need a
wallet login and encrypted user records.

Status: Testnet-10 pilot. Mainnet payments are disabled.

## What it does

- The app owner creates an Orbit project on their own node.
- The owner publishes a frontend on CellCloud and copies the public project
  configuration into it.
- Each end user signs in with a Kaspa wallet.
- Records are encrypted in the browser with a key derived from a wallet
  signature. The node stores ciphertext and metadata only.
- The owner sees aggregate metadata, never the record contents.

```
Browser (app + orbit-client.js)
  wallet signature -> login session + local AES-256-GCM key
  plaintext -> encrypt -> ciphertext + IV
        |
        | WSS /peer  (orbitChallenge, orbitAuth, orbitPut, orbitGet, ...)
        v
CellCloud node
  OrbitStore -> project + user index + encrypted record files
  owner dashboard: counts, sizes, dates, licence; no plaintext
```

## Price and licence

| Network | Price | Period | Split |
| --- | --- | --- | --- |
| Testnet-10 | 250 tKAS per project | 6 months | 100% platform |
| Mainnet (disabled) | 250 KAS per project | 6 months | 100% platform |

Each new project receives a six-month pilot licence. A paid licence is a
CellCloud-signed token. The private signing key stays offline; only
`ORBIT_LICENSE_PUBLIC_KEY` is in `protocol/orbit.js`.

Testnet treasury:
`kaspatest:qrcr94cg97wttesqe666c0tedchgsla8v0t0xtz36h0kq4c9sra7sg874r00y`

The Orbit dashboard can build and submit this payment with the owner wallet.
The owner signs a Testnet-10 transaction with exactly **250 tKAS** to the
treasury and the project ID in the payload
(`cellcloud-orbit-licence:<projectId>`). The node checks the signed transaction,
the treasury output, the payload and the on-chain acceptance before activating
the licence. The manual signed-token flow remains available as a fallback.

Issue a paid licence after verifying the payment:

```bash
node bin/cellcloud-node.mjs orbit-license issue \
  --key .local/orbit/license.key \
  --project <projectId> \
  --owner <kaspatest:...> \
  --months 6 > licence.json
```

Paste the JSON into **Orbit → Licença paga → Ativar licença**. Verify a licence:

```bash
node bin/cellcloud-node.mjs orbit-license verify --license licence.json
```

## Owner setup

1. Update the node to a release that includes Orbit.
2. Make sure the published app origin is allowed in the node `origins` list.
3. Open **Orbit** in the app, enter the node WSS URL and the operator token.
4. Confirm the nodeId and trust the node.
5. Create a project with:
   - a name;
   - the owner Testnet-10 wallet;
   - the exact app origin (for example `https://kaspacell.cloud`).
6. Copy the public configuration into the app:

```json
{
  "url": "wss://node.example/peer",
  "network": "testnet-10",
  "projectId": "32 hex characters",
  "appKey": "64 hex characters",
  "nodeId": "64 hex characters"
}
```

The `appKey` is public. It identifies the project; it is not an admin key.
Admin operations require the node operator token.

## User login and encryption

The SDK asks the wallet for two signatures:

1. **Login challenge** — random nonce, expires after five minutes. The node
   verifies the signature and returns a one-hour session token.
2. **Key derivation** — a fixed domain-separated message. The signature is used
   as HKDF-SHA-256 input to derive an AES-256-GCM key in the browser. The key
   never reaches the node.

The fixed message is:

```
CellCloud Orbit encryption key v1
Project: <projectId>
Wallet: <address>
This signature derives a local encryption key. It does not authorise a payment or a transaction.
```

Losing the wallet means losing the ability to decrypt the records. There is no
server-side recovery, password reset or key escrow.

## SDK

`src/orbit-client.js` in the app repository is dependency-free and can be
bundled into a published frontend.

```js
import {createOrbit} from './orbit-client.js';

const orbit = createOrbit({
  url: 'wss://node.example/peer',
  networkId: 'testnet-10',
  projectId,
  appKey,
  nodeId,
  wallet: {address, publicKey, signMessage}
});

await orbit.signIn();
await orbit.profile.put('me', {name: 'Ana'});
const profile = await orbit.profile.get('me');
await orbit.collection('notes').put('n1', {text: 'Olá'});
const page = await orbit.collection('notes').list({limit: 50});
```

`signMessage` must return a 128-character hex Schnorr message signature. With
KasWare, use the same normalization as the CellCloud app.

## Protocol operations

| Operation | Auth | Purpose |
| --- | --- | --- |
| `orbitInfo` | none | version, network, pricing and limits |
| `orbitChallenge` | app key + origin | wallet login challenge |
| `orbitAuth` | wallet signature | session token |
| `orbitPut` | session | upsert an encrypted record |
| `orbitGet` | session | read one encrypted record |
| `orbitList` | session | paginate encrypted records |
| `orbitRemove` | session | delete one record |
| `orbitProjectList` | operator token | owner project list and stats |
| `orbitProjectCreate` | operator token | create a project |
| `orbitProjectStats` | operator token | aggregate metadata |
| `orbitProjectDelete` | operator token | delete a project and its data |
| `orbitLicenseActivate` | operator token | install a signed licence |
| `orbitActivatePayment` | operator token | verify a 250 tKAS transaction and activate six months |

The session token is returned only once and stored hashed in memory. It expires
after one hour of inactivity. Challenges expire after five minutes.

## Data stored on disk

```
<data>/<network>/orbit/projects/<projectId>.json
<data>/<network>/orbit/projects/<projectId>/users/<walletHash>.json
<data>/<network>/orbit/projects/<projectId>/records/<walletHash>/<collection>/<id>.json
```

A record file contains:

```json
{
  "version": 1,
  "id": "me",
  "projectId": "…",
  "wallet": "kaspatest:…",
  "collection": "profile",
  "ciphertext": "base64 AES-256-GCM",
  "iv": "base64 12-byte IV",
  "createdAt": 0,
  "updatedAt": 0
}
```

There is no plaintext, no key and no seed on the node. Backups include only the
ciphertext and metadata.

## Backup and restore

`node bin/cellcloud-node.mjs backup SOURCE NEW_DESTINATION` includes Orbit
project files, user indexes and encrypted records. `restore` validates the
project files and reports the number of Orbit projects, users, records and
bytes. The restored ciphertext still needs the original user wallet to
decrypt; the backup does not contain a recovery key.

## Limits

- 64 KiB per record.
- 10,000 records per user.
- 10,000 users per project.
- 256 MiB per project.
- 8 projects per node.
- Key-value collections; no SQL, joins or server-side search over encrypted
  content.
- Public app origin must match the project origin exactly.
- The owner can delete a project, which deletes its encrypted records.

## Privacy boundary

The owner sees:

- project name, id, origin and owner wallet;
- licence status and expiry;
- user count, collection names, record counts, sizes and dates.

The owner does not see:

- record contents or profile fields;
- the individual wallet list;
- the derived key, seed or private key.

The node sees the user wallet, collection, record id, size and timestamps. The
published app code is the user's trust boundary: a malicious app could ask for
data or signatures. Publish the app on a verified origin and review the code.

## Tests

```bash
node --test test/orbit.test.mjs
```

The test covers licence binding, wallet challenge/auth, encrypted CRUD,
metadata-only stats, origin denial, record removal and restart persistence.
