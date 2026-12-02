# Banana Testnet-10 round — 2026-12-02

First public Testnet-10 reward round.

| Field | Value |
| --- | --- |
| Network | `testnet-10` |
| Node | `f311a58993c61c32bcb89fb6154cd2c3d806b072e768fcd7d938c681744fe12a` |
| Provider | `wss://cellcloud-banana.duckdns.org/peer` |
| PoR proofs | 2 (420 and 600 cells) |
| Policy | 24 h window, minimum 2 proofs, 288-proof cap |
| Pool | `kaspatest:qzqcp96z7vkmt47a9r7jtqqgvhahcp43a7ymdyu6a88q37dghj3hkd859mulf` |
| Payout | `kaspatest:qq4rqeh3dfex69687lcyddad0cltns97y920z0een9gsn6d8vn89zwj63wtmg` |
| Amount | 100 tKAS (`10000000000` sompi) |
| Transaction | `3265f350efb1bf13679d951831f1926d3d9a815c0b971264a4c25e500bb2d433` |
| Accepting block | `c0ad55a951f6773cd35d6150452df1723ffcfcfcc1142e952ff8d36a50ed3c2d` |
| Verification | `ok: true`, `paidSompi: 10000000000` |

## Verify

```sh
node peer/round.mjs verify --dir rounds/banana-2026-12
```

The report is in `report.json`. The distribution contains the signed payout-address
attestation and the transaction ID.

## Limits

- tKAS has no monetary value.
- **Historical round.** It used the old pool `qzqcp…`, which is abandoned. The
  current pool is `kaspatest:qq33w2hqc6te7t90vry9n2l4lylz8ktpp96tvn806hqccxjusgnzzdp9l4z38`
  and the second round is in `rounds/banana-2026-12-newpool`.
- The distributor is custodial; a round can be delayed or refused.
- 100 tKAS is a pilot amount, not a rate or a promise of future rounds.
