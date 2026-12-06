import test from 'node:test';
import assert from 'node:assert/strict';
import {normalizeHostname, publicSettingsError} from '../windows/public-settings.mjs';

test('normalizes pasted public hostnames', () => {
  assert.equal(normalizeHostname('kaspanode.duckdns.org'), 'kaspanode.duckdns.org');
  assert.equal(normalizeHostname('  KASPA NODE.duckdns.org  '), 'kaspa node.duckdns.org');
  assert.equal(normalizeHostname('https://kaspanode.duckdns.org/peer'), 'kaspanode.duckdns.org');
  assert.equal(normalizeHostname('wss://kaspanode.duckdns.org/peer?x=1'), 'kaspanode.duckdns.org');
  assert.equal(normalizeHostname('kaspanode.duckdns.org/'), 'kaspanode.duckdns.org');
  assert.equal(normalizeHostname('kaspanode.duckdns.org.'), 'kaspanode.duckdns.org');
});

test('accepts the screenshot case after normalization', () => {
  assert.equal(publicSettingsError({name: 'kakaroto', hostname: 'kaspanode.duckdns.org/peer'}), null);
});

test('rejects empty or overlong public names', () => {
  assert.equal(publicSettingsError({name: '', hostname: 'kaspanode.duckdns.org'})?.code, 'PUBLIC_NAME_REQUIRED');
  assert.equal(publicSettingsError({name: 'x'.repeat(61), hostname: 'kaspanode.duckdns.org'})?.code, 'PUBLIC_NAME_TOO_LONG');
});

test('rejects public hostnames that cannot map to a public WSS endpoint', () => {
  assert.equal(publicSettingsError({name: 'node', hostname: ''})?.code, 'PUBLIC_HOSTNAME_REQUIRED');
  assert.equal(publicSettingsError({name: 'node', hostname: 'localhost'})?.code, 'PUBLIC_HOSTNAME_INVALID');
  assert.equal(publicSettingsError({name: 'node', hostname: 'node.local'})?.code, 'PUBLIC_HOSTNAME_LOCAL');
  assert.equal(publicSettingsError({name: 'node', hostname: 'node.test'})?.code, 'PUBLIC_HOSTNAME_LOCAL');
  assert.equal(publicSettingsError({name: 'node', hostname: '192.168.1.10'})?.code, 'PUBLIC_HOSTNAME_IP');
  assert.equal(publicSettingsError({name: 'node', hostname: 'node.example.com:8080'})?.code, 'PUBLIC_HOSTNAME_PORT');
  assert.equal(publicSettingsError({name: 'node', hostname: 'nodot'})?.code, 'PUBLIC_HOSTNAME_INVALID');
});
