# Join the public Testnet

**New operator? [Open the four-step in-app guide](https://kaspacell.cloud/?operator-guide=1#nodes).**

[Windows installer guide](../windows/README.md) · [Portuguese walkthrough](START_HERE.pt.md)

The guide has commands to copy, configuration downloads, expected results and a
public-only support summary. Open **Nodes → Connect a public node** and choose
**Install a new node** or **I already run a node**.

## Choose how to use your node

- **Public node.** Run a direct WSS endpoint, review storage permissions in the
  app, and register the public profile once. The app discovers registrations
  automatically. You can enable wallet-based uploads within your node limits.
- **Private node on this computer.** Follow the private guide under **Nodes**.
  Use the local app and a loopback address. Keep public uploads disabled,
  peers empty, and use the private operator token only in the local app.
  This setup needs no public registration, domain, or incoming ports.
  Files in public deployment format are not encrypted by this setup.


## Public node with a direct connection

If you already operate a node, go straight to [Connect an existing node](#connect-an-existing-node).

1. **Install:** Git, Node.js 24, pnpm 11.25.0, then clone and verify this repository.
2. **Prepare your endpoint:** use your own public hostname and HTTPS access. The
   app generates cellcloud-node.json and Caddyfile; save both in the node folder.
   Copy an existing configuration before replacing it. Do not run init over the download.
3. **Start and check:** keep the node and Caddy running. Run doctor in another
   terminal. Expect reachable:true, signedHandshake:true and network:testnet-10.
4. **Register:** copy the public nodeId into the guide, review the profile and
   submit the GitHub registration. It can take about two minutes to appear.

Registration does not require a wallet or payment. Running the software alone does
not configure your DNS/router. Active status is a fresh response, not a retention
guarantee. Mainnet remains disabled.

## Connect an existing node

<details>
<summary>Show connection and registration steps</summary>

1. Keep the service running. Use **Check connection** in the Windows program,
   or run `node bin/cellcloud-node.mjs doctor --config cellcloud-node.json` with
   the path your service uses. Confirm the network, WSS endpoint and Node ID.
2. If the node is already registered, check **Nodes → Network availability**.
   For first-time registration, open **Connect a public node → I already run a
   node** and submit its existing public profile.
3. To accept deployments, enable wallet-authorized community uploads in
   Windows or set `publicUploads.enabled` in the config and restart the service.
   Keep the same data directory and identity.

</details>

## Quick examples

| What you see | What it means | What to do |
| --- | --- | --- |
| verified:true | Package bytes match the source manifest | Continue to setup |
| mainnetPayments:false | Mainnet payments are disabled | Correct for this test |
| reachable:true and signedHandshake:true | The configured endpoint answered a verified handshake | Compare its public nodeId with startup |
| identityPinned:false on first setup | expectedNodeId is not set yet | Compare the two IDs, then save it in expectedNodeId |
| Registered, not responding | The profile exists but this browser did not get a valid response | Check process, DNS, certificate and allowed origin |
| Node active | A recent identity check succeeded | Keep it running; arrange separate upload/copy tests |

## Detailed setup

The public app is **https://kaspacell.cloud/#nodes**. Operators run their
own CellCloud storage processes. The app creator may also run a public node;
each operator remains independent and is verified separately.
Mainnet uploads and payments remain disabled. Operation is voluntary. Rounds can
pay nodes with valid sampled PoR and a signed payout, but there is no automatic
reward and no guarantee that a round happens.

## 1. Install the node

<details>
<summary>Show prerequisites and installation commands</summary>

Install Node.js 24 and pnpm at the version in `package.json`, then:

```sh
git clone https://github.com/bananaishere/Kaspa-CellCloud-Storage-Node.git
cd Kaspa-CellCloud-Storage-Node
pnpm install --frozen-lockfile --ignore-scripts
pnpm verify
node bin/cellcloud-node.mjs init --out cellcloud-node.json
```

</details>

## 2. Make your endpoint reachable

<details>
<summary>Show DNS, port forwarding and Caddy configuration</summary>

Use a hostname you control, pointing to the machine running your node. It can be
your own computer or a host you operate. DNS, incoming connections and HTTPS must
work from other networks. A `localhost` address cannot be registered publicly.

1. Point DNS to your public IPv4 address. For a changing IP, configure
   [DuckDNS](https://www.duckdns.org/install.jsp) or another dynamic DNS provider.
   Keep the update token private.
2. Find your PC's LAN IPv4 address and reserve it in the router's DHCP settings.
   Under **Port Forwarding**, add TCP 80 to 80 and TCP 443 to 443, targeting the
   PC. For start and end fields, enter the same port in both.
3. With two routers doing NAT, add both rules on both routers. On the ISP
   router, forward to the second router's WAN IPv4 address. On the second,
   forward to the PC's LAN address. If CGNAT or an ISP restriction blocks
   incoming connections, ask the ISP about inbound connectivity.
4. Test HTTPS from mobile data, then run the WSS diagnostic. A 404 at the
   hostname root is expected for a node with a valid HTTPS certificate.

The Windows installer includes and starts Caddy for a public node. With a
terminal install, start Caddy separately. The defaults 8080 for files and
8081 for k@sMail are local. Mail on the same hostname reuses public TCP 80
and 443.

Edit `cellcloud-node.json`, keeping the generated storage paths and quotas:

```json
{
  "network": "testnet-10",
  "host": "127.0.0.1",
  "port": 8080,
  "origins": ["https://kaspacell.cloud"],
  "viewerOrigins": ["https://{site}.kaspacell.cloud"],
  "publicUrl": "wss://YOUR-HOSTNAME/peer",
  "reverseProxyTls": true,
  "tls": null
}
```

These are fields to change in the generated file, **not a complete replacement**.
Replace `YOUR-HOSTNAME`. For example, an operator using [Caddy](https://caddyserver.com/docs/quick-starts/https)
can proxy the local process with this Caddyfile:

```caddyfile
YOUR-HOSTNAME {
    reverse_proxy 127.0.0.1:8080
}
```

Use your hostname, allow the incoming ports needed by your HTTPS setup, and run
Caddy following its official installation instructions. WebSocket upgrades are
handled by the reverse proxy. Do not disable certificate validation or publish
the node's private key or upload token. Direct node TLS is also supported; see
[operator configuration](OPERATOR_NODE.md).

</details>

## 3. Start and check

<details>
<summary>Show startup and diagnostic commands</summary>

```sh
node bin/cellcloud-node.mjs check --config cellcloud-node.json
node bin/cellcloud-node.mjs start --config cellcloud-node.json
```

For a public node using the generated proxy configuration, run Caddy in a
separate terminal from the same folder:

```sh
caddy run --adapter caddyfile --config Caddyfile
```

The startup log shows the public `nodeId`. Copy it into `expectedNodeId` in the
configuration, then use a second terminal:

```sh
node bin/cellcloud-node.mjs doctor --config cellcloud-node.json
```

Keep the process running. A successful local diagnostic is not proof that another
network can reach it; the public app performs its own signed handshake.

</details>

## 4. Register once

<details>
<summary>Show public registration steps</summary>

Open **Nodes → Connect a public node → I already run a node**. Enter your display
name, WSS endpoint and public `nodeId`. Save the profile, review the public-only
confirmation and select **Publish registration on GitHub**. Submit the resulting issue.

Alternatively use the repository's **Issues → New issue → Register Testnet node**
and paste the public JSON profile. Keep the issue open and use the exact title
format `[Testnet node] Your node name`. The profile must be in a fenced
`json` block. The GitHub form adds that formatting automatically:

```json
{
  "version": 1,
  "networkId": "testnet-10",
  "name": "My community node",
  "url": "wss://YOUR-HOSTNAME/peer",
  "nodeId": "YOUR-64-CHARACTER-PUBLIC-NODE-ID"
}
```

Only these five fields are accepted. Never include seeds, private identity files,
upload tokens, passwords, backups or logs. No transaction or wallet is required
to register a node. This repository is public: the profile is public too.

</details>

## 5. Automatic visibility

Visitors' browsers collect open `[Testnet node]` registrations roughly every two
minutes, and check node availability every 30 seconds while the app is visible.
The app verifies the pinned node identity before marking it active. Closing the
registration removes this discovery entry on the next successful registry refresh;
already known neighbours may still advertise that node.

Registration is discovery, not a storage trust grant. It does not authorize
replication, uploads or payments. When an operator enables public wallet uploads,
Deploy connects a pinned available node and requests a free wallet message only
when its upload session needs authorization. Users do not need an operator token
or a detour through Nodes. The session is wallet/socket-bound, kept in memory and
expires after one hour; a reload or reconnection needs a fresh message. Pending
publications resume on their original node without repeating payment. Private
nodes retain their separate operator-token access; never publish that token.
A node can be active for reads without accepting writes. Existing replication
still requires operator-configured peers; discovery does not enroll a node into
automatic storage replication.

### Troubleshoot your registration

- **Missing from the list:** Check that the issue was submitted and is open,
  that the title starts with `[Testnet node] ` and that the body has one
  fenced `json` block containing the public profile. Wait about two minutes
  or reload the Nodes page.
- **Listed as unavailable:** Check the running process, WSS address, TLS
  certificate, allowed app origin and the registered `nodeId`.
- **Online, available for reads:** Public uploads are optional. To accept
  community deployments, set `publicUploads.enabled` to `true`, keep a
  storage limit, and restart the node. Check available capacity. Keep the
  private upload token on your machine.

### Optional k@sMail service

The mail service can run on the same machine as the file node. Open the
[k@sMail service](https://kasmail.ramalholab.workers.dev/) and follow its
operator instructions to start the service at a public HTTPS endpoint ending in
`/kasmail/v1/`. Submit its separate public profile in an open GitHub issue
titled `[Testnet mail] Your node name`, with the profile in one fenced
`json` block. The operator directory lists the currently verified Testnet-10
mail nodes. A new mail registration makes the profile available for
verification.

When upgrading from a build that also served the legacy Vercel frontend, keep
the current-origin mailboxes by copying `mail-storage-cloudflare` into the
active `mail-storage` folder when the active folder has no mailbox for the
current k@sMail origin. The Windows assistant does this automatically on
startup and preserves the old folder.

If **Check k@sMail** or **Open mail registration** is greyed out, stop the node,
keep **Accept k@sMail** checked, start the node and wait for **Running**, then use
**Check k@sMail**. **Open mail registration** is enabled only after the check
succeeds and the app has a verified mail profile.

#### Roadmap: mail delivery across independent operators

The goal is for multiple Testnet-10 operators to serve the same mailboxes.
The current public pilot has one delivery node. Multi-operator delivery is
planned and still needs an Internet test.

1. **Verify and admit nodes.** Discover open `[Testnet mail]` profiles. Verify
   each node's signed challenge, public identity and approved pilot origin
   before adding it to the delivery network.
2. **Replicate encrypted mail.** Store copies of the same encrypted message on
   independent nodes and keep signed mailbox records and receipts consistent.
   Require two distinct signed storage acknowledgements
   for a replicated send. Keep messages pending when there are too few
   acknowledgements so a retry can continue with the same message ID.
3. **Test recovery.** With two independent operators, send a test message,
   take one node offline with its operator's cooperation, and read the message
   from the remaining copy. Add a third independent node to test completing
   new sends with the two required acknowledgements during one outage. Verify
   recovery and absence of duplicate messages after the node returns.
4. **Show mail availability in CellCloud.** Add an **Accepting k@sMail** card
   to **Nodes → Network availability**. Count online, verified nodes admitted
   for mail delivery. GitHub registrations alone do not count.

For serving app/site URLs, a separate publication-isolated HTTPS viewer is still
required; the node must allow its exact viewer origin templates. An entry marked
active proves a recent handshake, not retention or a completed external deployment.

The GitHub feed is an initial public contact channel, not a storage server. Known
nodes and their signed neighbour announcements can still be checked if that feed
is temporarily unavailable. Limits or feed outages are displayed separately from
node availability. The initial directory also remains available as another contact
source. Keep your node configuration and data backed up privately.

## Move an existing node to kaspacell.cloud

In the public node JSON, add `https://kaspacell.cloud` to `origins` and
`https://{site}.kaspacell.cloud` to `viewerOrigins`, then restart the node.
The viewer template grants read-only access to published sites. Keep any previous
origins you still use. The WSS endpoint, node ID, storage directory and GitHub
registration stay the same. With the Windows installer, stop and exit the old
app, install `windows-testnet.43`, then start the public node with the same storage
folder.

## Em português

Instala e inicia o nó na tua máquina, configura um endereço **WSS público** com
certificado válido e autoriza a origem `https://kaspacell.cloud`. Na app,
abre **Nós → Registar o meu nó**, preenche nome, endereço e identidade pública e
publica o formulário no GitHub. A app recolhe o registo automaticamente e verifica
se o nó responde. Mantém o programa ligado. Não publiques o token, chaves ou backups.

## Retention proofs

The node answers `retentionReceipt` with a nonce. It reads the cells it stores
(all cells, or only its assigned cells in a placement), signs a receipt with the
Merkle root and the read time, and returns it to the app. The result is complete
for a node holding the whole publication and partial for a placement node.

The proof is a dated observation; it does not guarantee future availability or
pay the operator automatically. Keep the disk healthy and the node online so the
monitor can renew the proof.

## Rewards and eligibility

The pool pays in rounds, not per upload. To be eligible for a Testnet-10 round a
node needs:

1. valid sampled PoR proofs inside the published policy window;
2. a public payout address signed by the node key, submitted as
   `payouts/<nodeId>.json`;
3. a stable public endpoint that the monitor can reach.

A round prepares `plan.json`, `payouts.csv` and a distribution manifest. A human
distributor sends the KAS and fills each `txId`. The verification report checks
the amount, the signed address and that the payout transaction has an input from
the pool. There is no automatic reward, no escrow and no guaranteed income.
`trycloudflare.com` quick tunnels are not stable enough for a paid round; use a
named tunnel or a DNS hostname. See [PAYOUTS.md](PAYOUTS.md),
[ROUND.md](ROUND.md) and [ROUND_CYCLE.md](ROUND_CYCLE.md).

## Protection and acceptable use

Public uploads are opt-in. Keep them off until you are ready to host public
content. The operator controls the quota, per-file and per-wallet limits, the
allowed app origin and read-only mode. The node caps 8 connections per IP and
128 upload challenges per minute per IP (using the first valid
`X-Forwarded-For` behind Caddy); the global cap is 16 connections. Add firewall
or proxy limits as well. A `blockedAuthors` array rejects future public uploads
from specific author keys:

```json
"blockedAuthors": ["<64 hexadecimal characters of the author public key>"]
```

This blocks new uploads; it does not delete existing data. The operator sees
public files, metadata, the authorising wallet, IP addresses and request times.
A Vault exposes only its encrypted blob, size and wallet to the node.

There is no automatic payment to operators, guaranteed retention or permanent
availability. Sampled PoR and scheduled rounds exist, but a node without proofs,
a signed payout address or a reachable endpoint is not paid. Define an
acceptable-use policy, respond to reports and keep the upload token private. To
remove one publication, stop the node and run:

```sh
node bin/cellcloud-node.mjs remove --config cellcloud-node.json --manifest <ROOT_MANIFEST_ID>
```

The command removes the root and its revisions, cells not shared by another
publication, the head chain and any conflict, and writes a tombstone that blocks
replication and re-upload of the same manifest. It does not delete copies on
other nodes, backups or content already downloaded by third parties.

- Acceptable use: <https://github.com/bananaishere/kaspacellcloud/blob/main/docs/ACCEPTABLE_USE.md>
- Security model: <https://github.com/bananaishere/kaspacellcloud/blob/main/docs/SECURITY_MODEL.md>
- Abuse report: `[Abuse]` in <https://github.com/bananaishere/Kaspa-CellCloud-Storage-Node/issues/new?template=abuse.yml>

## Common questions

### Do I need to buy a VPS?

No specific hosting company is required. Use a machine you control with enough
disk space and a reachable HTTPS endpoint. Home networks may require DNS and port
forwarding; CGNAT or blocked incoming connections require a different reachable
network or network arrangement. The app does not change those settings for you.

### Is this Kaspa mining?

No. This is separate CellCloud storage software. A Kaspa miner or RPC node does
not become a CellCloud storage node automatically.

### Will I earn KAS for starting it?

Not automatically. Testnet rounds can pay a node that has valid sampled PoR
proofs and a signed payout address, but there is no fixed rate, no guarantee that
a round happens and no automatic transfer. This is voluntary Testnet testing; do
not join on the assumption of income or promise permanent storage. See
[Retention evidence and rewards](REWARDS.md) and [Payments](PAYOUTS.md).

### Why do I still see zero nodes?

A node must be registered publicly and respond to the browser's signed handshake.
Saving a profile only in your browser does not publish it. Check that you submitted
the GitHub issue and left it open. Allow about two minutes for discovery, then the
next 30-second availability check. A registry outage is shown separately.

### How do I ask for help safely?

Use Copy support summary in the in-app guide. Add your operating system and exact
error. The summary contains only the step, network, valid public endpoint and public
node ID. Never send a seed, private key, upload token, full configuration or backup.

## Guia rápido em português

[Abrir o guia dentro da app](https://kaspacell.cloud/?operator-guide=1#nodes).
Tem quatro passos, comandos para copiar e os resultados esperados:

1. Instalar e verificar o programa.
2. Indicar o teu hostname público e descarregar os dois ficheiros de configuração.
3. Iniciar o nó e o Caddy, mantendo-os ligados, e executar o diagnóstico.
4. Registar nome, endereço público e nodeId; rever e publicar o formulário GitHub.

Sem hostname/HTTPS pronto, podes fazer a instalação e pedir ajuda no passo 2.
Não precisas de carteira nem de pagar para registar um nó. O espaço e o processo
pertencem à tua máquina. Os testes de leitura, retenção e replicação são posteriores
ao registo. Não confundas ativo com armazenamento garantido.
# Public wallet uploads (no shared token)

Available from **v0.2.0-testnet.4**. Existing nodes stay private by default.
The operator enables this once; users do not need the operator's private token.

## Operator: update and enable once

1. Stop your node normally (Ctrl+C in its terminal, or stop its existing service).
   Leave your data folder, identity, configuration and HTTPS proxy intact.
2. In your existing `Kaspa-CellCloud-Storage-Node` repository, run:

   ```sh
   git pull --ff-only
   pnpm install --frozen-lockfile --ignore-scripts
   pnpm verify
   ```

   If Git reports local changes, stop and review them. Do not reset or overwrite
   your identity, storage or custom configuration.
3. Add this **top-level property** to your existing `cellcloud-node.json`, keeping
   the other settings and valid JSON commas:

   ```json
   "publicUploads": {
     "enabled": true,
     "maxFileBytes": 52428800,
     "maxPendingBytes": 134217728,
     "maxPendingPerWallet": 2,
     "maxPendingTotal": 8
   }
   ```

   These conservative initial settings allow 50 MiB per publication, two unpaid
   or unconfirmed publications per wallet, eight across the node and 128 MiB of
   encoded pending cells across the node. They are operator capacity limits,
   separate from the application's pricing tiers. Raise the byte limits only if
   you intend to offer more capacity; erasure coding and ZIP contents also use
   storage. The overall node quota still applies. Signed, unconfirmed payments
   remain pending until verified; finish existing receipts rather than paying again.
4. Validate and start again with the same configuration:

   ```sh
   node bin/cellcloud-node.mjs check --config cellcloud-node.json
   node bin/cellcloud-node.mjs start --config cellcloud-node.json
   ```

5. In **Nodes → Community nodes**, expand the network options and select **Check nodes**. Your node should show
   **Public wallet uploads available — no operator token**. Its identity and
   registration do not change. Users connected before the update should reconnect.

**Do operators repeat this for every upload? No.** The setting is saved in the
configuration and survives restarts. Keep the node and its HTTPS proxy running.
Update the software when a new release is needed; do not reinitialize the node.
To stop new public admissions later, set `enabled` to `false` and restart normally.
Existing receipts and files remain on disk; private operator access remains available.

## User: authorize with the wallet

Connect KasWare, Kastle or Kaspire on **Testnet-10**, then prepare a file in
**Deploy**. The app selects a compatible public node and prompts for a storage
access signature when needed. This access message binds your account to the node
and app origin. Payment review, transaction signing, explicit submission,
independent confirmation and version authorization follow separately.

The access session lasts up to one hour on that connection. After a refresh,
disconnect, wallet change or session expiry, authorize again and resume the saved
publication. This does not initiate another payment. No private upload token is
stored in the browser, shared in a URL or posted to GitHub.

## Testnet limits

Wallet signatures identify an account, not a unique person. tKAS is not an
anti-abuse deposit, and multiple wallets can still exhaust the bounded pending
allowance. This release limits the damage; it does not provide Sybil resistance.
Abandoned pending uploads are retained for recovery and currently require operator
review if they fill the allowance. There is no automatic deletion of payment
receipts. Do not expose unlimited storage or promise permanent availability.
Mainnet payments remain disabled. The operator must activate this feature on
their own node; updating the Cloudflare frontend alone cannot enable a remote node.
