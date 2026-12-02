# Retention evidence and rewards

This page describes what exists today. It is not an offer of income.

## Current payment split

A Testnet-10 upload pays 10% to the platform treasury and 90% to the pool address.
Sending 90% to a pool does **not** pay storage nodes immediately. The pool is
distributed in rounds after PoR verification. There is no automatic payout per
upload, no escrow contract and no on-chain reward schedule.

## What exists now

1. A node signs a dated **retention proof** after re-reading the cells it stores.
2. The app verifies the signature, node identity, manifest, transaction, Merkle
   root, nonce and receipt age.
3. A completed check can be **exported as evidence**: a JSON file with the signed
   receipts, the node URLs and the publication binding.

The export is produced locally in the browser. It is a portable record that a
future distributor or auditor can verify with the node public keys. It is not a
payment instruction and it does not reserve funds.

## Dry-run reward planner

The node repository includes a planner that verifies exported receipts and
prints a **plan**, not a payment:

```sh
node peer/rewards.mjs --evidence por.json --pool 100000000 --window-hours 24
```

- It verifies every retention or PoR receipt signature and binding.
- It rejects receipts outside the window, duplicated challenges and receipts for
  another node.
- It weights each node by verified proofs in the window, capped at one proof per
  five minutes (maximum 288 per day).
- It splits the supplied pool in sompi and reports the undistributed remainder.

The planner never signs or broadcasts a transaction. It has no access to a wallet.
It can also read a monitor ledger directly (`--ledger por-ledger.jsonl`) and apply
a published policy (`--policy rewards-policy.json`). See
[REWARDS_POLICY.md](REWARDS_POLICY.md). A payout still needs a human distributor
with published rules and balances; the pilot has paid two rounds, but there is no
escrow or covenant.

## What is still missing

- Continuous 24/7 PoR coverage and independent challenge schedules; sampled PoR
  and a scheduled monitor already exist.
- An escrow or covenant that releases KAS only against valid proofs.
- A formal dispute window and appeal process; the policy and round process are public.
- Sybil resistance, so one machine cannot claim many node identities.
- Privacy for the deployer and operator before any reward is attached to an IP.

## Honest design sketch

A future phase could:

1. Sample publications on a schedule and require fresh signed proofs.
2. Aggregate proofs over a window into a per-node eligibility record.
3. Publish the reward formula and the eligible set before paying.
4. Release funds from an escrow or a covenant, or through a distributor whose
   rules and balances are public.
5. Keep a dispute window and a way to correct errors.

Until those exist, do not promise income, permanent retention or a reward rate.
Do not accept third-party files on the assumption of payment.
