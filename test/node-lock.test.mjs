import test from 'node:test';
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {mkdtemp, readFile, writeFile, utimes, rm} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import path from 'node:path';
import {acquireNodeLock} from '../peer/node-lock.mjs';

async function tempLock() {
  const directory = await mkdtemp(path.join(tmpdir(), 'cellcloud-lock-'));
  return {directory, lock: path.join(directory, 'node.lock')};
}

test('acquires and releases the node lock', async () => {
  const {directory, lock} = await tempLock();
  const handle = await acquireNodeLock(lock);
  assert.equal((await readFile(lock, 'utf8')).trim(), String(process.pid));
  await handle.release();
  await assert.rejects(readFile(lock, 'utf8'), /ENOENT/);
  await handle.release();
  await rm(directory, {recursive: true, force: true});
});

test('rejects a live node process holding the lock', async () => {
  const {directory, lock} = await tempLock();
  const child = spawn(process.execPath, ['-e', 'setInterval(()=>{},1000)', 'peer/cli.mjs'], {
    stdio: 'ignore', windowsHide: true,
  });
  try {
    await new Promise(resolve => setTimeout(resolve, 250));
    await writeFile(lock, String(child.pid));
    await assert.rejects(() => acquireNodeLock(lock), /NODE_DATA_DIRECTORY_ALREADY_LOCKED/);
    assert.equal((await readFile(lock, 'utf8')).trim(), String(child.pid));
  } finally {
    child.kill();
    await new Promise(resolve => child.once('exit', resolve));
    await rm(directory, {recursive: true, force: true});
  }
});

test('replaces a lock whose PID was reused by an unrelated process', async () => {
  const {directory, lock} = await tempLock();
  // The test runner is alive but its command line is not a CellCloud node.
  await writeFile(lock, String(process.pid));
  const handle = await acquireNodeLock(lock);
  assert.equal((await readFile(lock, 'utf8')).trim(), String(process.pid));
  await handle.release();
  await rm(directory, {recursive: true, force: true});
});

test('replaces a lock whose PID is no longer alive', async () => {
  const {directory, lock} = await tempLock();
  await writeFile(lock, '2147483647');
  const handle = await acquireNodeLock(lock);
  assert.equal((await readFile(lock, 'utf8')).trim(), String(process.pid));
  await handle.release();
  await rm(directory, {recursive: true, force: true});
});

test('replaces an empty lock left between create and write', async () => {
  const {directory, lock} = await tempLock();
  await writeFile(lock, '');
  const handle = await acquireNodeLock(lock);
  assert.equal((await readFile(lock, 'utf8')).trim(), String(process.pid));
  await handle.release();
  await rm(directory, {recursive: true, force: true});
});

test('replaces a lock from before the current boot even if the PID was reused', async () => {
  const {directory, lock} = await tempLock();
  await writeFile(lock, String(process.pid));
  const old = new Date('2000-01-01T00:00:00Z');
  await utimes(lock, old, old);
  const handle = await acquireNodeLock(lock);
  assert.equal((await readFile(lock, 'utf8')).trim(), String(process.pid));
  await handle.release();
  await rm(directory, {recursive: true, force: true});
});
