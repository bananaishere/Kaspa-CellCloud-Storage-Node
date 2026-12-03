import test from 'node:test';
import assert from 'node:assert/strict';
import {mkdtemp, mkdir, writeFile, readFile, rm} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import path from 'node:path';
import {migrateLegacyMailStore} from '../windows/mail.mjs';

const origin = 'https://kasmail.ramalholab.workers.dev';
const legacyOrigin = 'https://kasmail-cellcloud-nodes-bananalab360.vercel.app';
const account = 'testnet-10:kaspatest:qtestmailbox';
const relay = origin => ({
  version: 1,
  certificates: {[account]: {data: {origin}}},
  certificateHistory: {},
  envelopes: {},
  receipts: {},
  storageAcks: {},
});

async function fixture(targetOrigin, legacyOriginValue) {
  const state = await mkdtemp(path.join(tmpdir(), 'cellcloud-mail-'));
  const target = path.join(state, 'mail-storage', 'mail-relay-v1.json');
  const legacy = path.join(state, 'mail-storage-cloudflare', 'mail-relay-v1.json');
  await mkdir(path.dirname(target), {recursive: true});
  await mkdir(path.dirname(legacy), {recursive: true});
  if (targetOrigin) await writeFile(target, JSON.stringify(relay(targetOrigin)));
  if (legacyOriginValue) await writeFile(legacy, JSON.stringify(relay(legacyOriginValue)));
  return {state, target, legacy};
}

test('copies the Cloudflare store when the active store is missing', async () => {
  const {state, target, legacy} = await fixture(null, origin);
  assert.equal(await migrateLegacyMailStore(state, origin), true);
  assert.deepEqual(JSON.parse(await readFile(target, 'utf8')), relay(origin));
  assert.deepEqual(JSON.parse(await readFile(legacy, 'utf8')), relay(origin));
  await rm(state, {recursive: true, force: true});
});

test('replaces an active store that only contains legacy-origin mailboxes', async () => {
  const {state, target} = await fixture(legacyOrigin, origin);
  assert.equal(await migrateLegacyMailStore(state, origin), true);
  assert.deepEqual(JSON.parse(await readFile(target, 'utf8')), relay(origin));
  await rm(state, {recursive: true, force: true});
});

test('keeps an active store that already contains current-origin mailboxes', async () => {
  const {state, target} = await fixture(origin, origin);
  assert.equal(await migrateLegacyMailStore(state, origin), false);
  assert.deepEqual(JSON.parse(await readFile(target, 'utf8')), relay(origin));
  await rm(state, {recursive: true, force: true});
});

test('does nothing when there is no legacy Cloudflare store', async () => {
  const {state, target} = await fixture(null, null);
  assert.equal(await migrateLegacyMailStore(state, origin), false);
  await assert.rejects(readFile(target, 'utf8'), /ENOENT/);
  await rm(state, {recursive: true, force: true});
});
