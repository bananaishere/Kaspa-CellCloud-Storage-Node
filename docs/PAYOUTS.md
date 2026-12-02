# Payout addresses

A payout address is chosen by the node operator and **signed by the node key**. It
is public, it contains no private key, and the distributor cannot redirect it.

## 1. The operator signs

On the node machine, from the repository or the installed `.25` app:

```sh
node peer/payout.mjs \
  --config cellcloud-node.json \
  --address kaspatest:<operator address> \
  > node-payout.json
```

The operator should use a dedicated Testnet-10 address, not the pool, the treasury
or a mainnet wallet. The attestation expires after 90 days by default.

## 2. The operator submits it

For the pilot, use one of these:

- open a **[Payout]** issue with the JSON and public details;
- open a pull request adding `payouts/<nodeId>.json`;
- send the JSON to the platform operator out of band.

The platform verifies:

1. `nodeId` is 64 hex characters;
2. the signature verifies against the node public key;
3. the address has a valid `kaspatest:` checksum;
4. the node profile URL and identity match;
5. the attestation has not expired.

Only then is the file copied to `payouts/<nodeId>.json`.

## 3. The round builds a payout sheet

```sh
node peer/round.mjs prepare \
  --plan plan.json \
  --policy rewards-policy.json \
  --attestation payouts/<nodeId>.json \
  --pool kaspatest:... \
  --out rounds/<round>
```

The round writes `distribution.json` with the address, amount and signed
attestation. Export the manual payment sheet:

```sh
node peer/round.mjs export --dir rounds/<round>
```

`payouts.csv` contains:

```text
nodeId,address,amountSompi,amountKas,txId
```

Send each line from the pool wallet, then record the transaction:

```sh
node peer/round.mjs mark-paid \
  --dir rounds/<round> \
  --node <nodeId> \
  --txid <transaction id>
```

`mark-paid` verifies the transaction on the Testnet-10 indexer, writes the
`txId` and updates `report.json`.

## Safety

- Never ask for or send a seed phrase or private key.
- The address is public on-chain; use a dedicated testnet wallet.
- A signed attestation is not a promise of payment, a rate or retention.
- A payout also needs valid PoR proofs inside the policy window and a stable
  public endpoint; an online node without proofs is not paid.
- If an address changes, the operator signs a new attestation; do not edit JSON
  by hand.
- A policy may require a minimum balance per address; it is a cost signal, not
  Sybil resistance.
