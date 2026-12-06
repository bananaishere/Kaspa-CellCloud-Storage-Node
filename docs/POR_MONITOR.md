# PoR monitor

`peer/por-monitor.mjs` challenges configured nodes on a schedule, verifies the
sampled proofs and appends every result to a JSONL ledger. It is an independent
observer, not part of the node and not part of the app.

## Configuration

```json
{
  "version": 1,
  "network": "testnet-10",
  "origin": "https://kaspacell.cloud",
  "intervalMs": 300000,
  "timeoutMs": 20000,
  "ledger": "por-ledger.jsonl",
  "targets": [
    {
      "url": "wss://node.example/peer",
      "nodeId": "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
      "manifestIds": ["abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789"]
    }
  ]
}
```

- `origin` must be an origin the target node allows. Public nodes usually allow
  the app origin. It is sent as the WebSocket `Origin` header.
- `nodeId` is pinned. A node that changes identity is rejected.
- `intervalMs` is between 1 minute and 1 hour.
- `manifestIds` lists the publications to challenge. Use one target per node.
- `ledger` is written as JSONL, one result per line.

## Run

```sh
node peer/por-monitor.mjs --config por-monitor.json --once
node peer/por-monitor.mjs --config por-monitor.json
```

The first form runs one pass and exits. The second runs until `Ctrl+C`. On
Windows, Task Scheduler can run the `--once` form every five minutes.

Each ledger line contains the node, URL, publication, transaction, Merkle root,
`checkedAt`, cell count, sample count and the signed receipt when the proof is
valid. Failures contain an error code and no receipt.

## Rewards

The planner can read the ledger directly:

```sh
node peer/rewards.mjs --ledger por-ledger.jsonl --policy rewards-policy.json
```

The planner verifies every receipt again. The ledger is evidence, not a payment.

## Troubleshooting

| Ledger error | Meaning |
| --- | --- |
| `UPLOAD_AUTHORIZATION_REQUIRED` at stage `por` | The node is running an older build where PoR is still behind upload auth. Update it to `windows-testnet.42` or the current repository. |
| `UNKNOWN_PEER_OPERATION` | The node predates the PoR operation. Update it. |
| `PEER_IDENTITY_CHANGED` | The pinned `nodeId` does not match the node. Check the endpoint and identity. |
| `POR_RATE_LIMIT` | More than eight PoR requests on one connection. Wait and retry. |

The ledger includes the failing `stage` (`connect`, `manifest` or `por`).

## Limits

- The monitor needs an allowed origin on the target node.
- It does not authenticate as a replica and does not copy data.
- It keeps no wallet and cannot pay anyone.
- Four sampled cells per publication per pass. Increase the frequency to improve
  coverage, within the node's rate limit.
- A single monitor can be lied to only if the node can answer the challenge with
  valid bytes and proofs; it still does not prove the rest of the publication.
