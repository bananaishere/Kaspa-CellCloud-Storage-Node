# Economics

This page defines the pilot split and prices. It is a policy, not a promise of
income.

## Split

Every confirmed public publication or paid update pays:

- **90% to the storage pool** (`pool` address);
- **10% to the platform treasury** (`treasury` address);
- the network fee separately;
- any change back to the payer.

The payment is a native Kaspa transaction with three outputs. It is only counted
after the app observes the transaction in an accepted chain with at least 10
blocks. The pool is **not** an immediate per-node payment.

## From pool to operators

The pool is distributed in rounds:

1. A monitor challenges nodes with PoR and writes a ledger.
2. A published policy sets the window, minimum proofs, per-node cap and optional
   minimum payout balance.
3. The planner verifies every receipt and prints a dry-run plan.
4. Operators sign their payout address with the node key.
5. A public distributor sends the KAS and fills each `txId`.
6. Anyone verifies the distribution against the plan and the Testnet-10 indexer.

The distributor is custodial. There is no escrow or covenant yet, so a round can
be delayed or refused. See [REWARDS.md](REWARDS.md),
[REWARDS_POLICY.md](REWARDS_POLICY.md), [DISTRIBUTION.md](DISTRIBUTION.md) and
[ROUND.md](ROUND.md).

## Prices

Current pilot prices in KAS. The split is applied to the price, not to the fee.

| Tier | Limit | Price | 90% pool | 10% platform |
| --- | --- | ---: | ---: | ---: |
| MICRO | 5 MiB | 50 | 45 | 5 |
| STANDARD | 50 MiB | 100 | 90 | 10 |
| HEAVY | 500 MiB | 250 | 225 | 25 |
| SUPER_HEAVY | 1 GiB | 500 | 450 | 50 |
| ENTERPRISE | 2 GiB | 800 | 720 | 80 |
| ENTERPRISE_PLUS | above 2 GiB | 1000 + 200/GiB | 900 + 180/GiB | 100 + 20/GiB |
| UPDATE | up to 100 MiB | 10 | 9 | 1 |
| UPDATE | up to 500 MiB | 50 | 45 | 5 |
| UPDATE | up to 1 GiB | 100 | 90 | 10 |
| UPDATE | up to 2 GiB | 150 | 135 | 15 |
| UPDATE | above 2 GiB | 150 + 50/GiB | 135 + 45/GiB | 15 + 5/GiB |

Review notes:

- The per-MiB price falls sharply from MICRO to ENTERPRISE, which rewards larger
  publications without making the entry tier free.
- UPDATE at 10 KAS for 100 MiB is intentionally cheap. The platform keeps 1 KAS
  per small update; volume, not price, is the revenue source.
- Testnet uses tKAS with no monetary value. Mainnet keeps the same table until
  real storage cost data exists; the split does not change.

## Private node

Publishing to your own private node is **free** in this pilot. It uses your disk,
your bandwidth and your operator token, so charging the community pool would be
misleading. The platform earns from public publications and paid updates.

A flat 10 KAS private-node fee is not active. It would need a separate
treasury-only payment path and would add friction for self-hosters. If it is ever
introduced, it must be announced as a new policy, not applied retroactively.

## Testnet incentives

Testnet rewards are a rehearsal, not income:

- each confirmed public payment adds 90% to the Testnet-10 pool;
- a round distributes the pool after PoR verification;
- the policy, plan, distribution and report are public;
- a node with no valid proofs receives nothing;
- tKAS has no monetary value.

The current Testnet-10 pool is
`kaspatest:qq33w2hqc6te7t90vry9n2l4lylz8ktpp96tvn806hqccxjusgnzzdp9l4z38`.
Its balance can be checked at
`https://api-tn10.kaspa.org/addresses/kaspatest:qq33w2hqc6te7t90vry9n2l4lylz8ktpp96tvn806hqccxjusgnzzdp9l4z38/balance`.

The platform treasury is
`kaspatest:qrcr94cg97wttesqe666c0tedchgsla8v0t0xtz36h0kq4c9sra7sg874r00y`.

This is how operators gain confidence before mainnet. It does not create a
contractual right, a fixed rate or a guarantee that a round will happen.

## Published rounds

On 2 December 2026 the first Testnet-10 round paid **100 tKAS** to the Banana
node after two PoR proofs. That round used the old test pool `qzqcp…` and is kept
as a historical record: [rounds/banana-2026-12](../rounds/banana-2026-12/README.md).

The second round paid another **100 tKAS** from the current pool:

- pool: `kaspatest:qq33w2hqc6te7t90vry9n2l4lylz8ktpp96tvn806hqccxjusgnzzdp9l4z38`;
- transaction `64758ba97aa64a786e15528e9ff65765262440ad20bb8fcfa8afda6610c130fe`;
- report: `ok: true`, `paidSompi: 10000000000`, `sourceFromPool: true`;
- public record: [rounds/banana-2026-12-newpool](../rounds/banana-2026-12-newpool/README.md).

The old pools `qzjc…` and `qzqcp…` are historical and abandoned. New payments must
use the current pool and the 90/10 split. Distribution verification checks the
amount, the signed payout address and that each payout transaction has an input
from the pool.

## Mainnet

The same 90/10 split and price table are intended for mainnet. Mainnet payments
remain disabled until the blockers in [MAINNET_READINESS.md](MAINNET_READINESS.md)
are closed. Do not advertise mainnet income or accept real funds.
