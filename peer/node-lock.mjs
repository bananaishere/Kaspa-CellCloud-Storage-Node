import fs from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import {execFile} from 'node:child_process';
import {promisify} from 'node:util';

const LOCKED = 'NODE_DATA_DIRECTORY_ALREADY_LOCKED: verify the process before removing node.lock after an unclean shutdown.';
const bootTime = () => Date.now() - os.uptime() * 1000;
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
const execFileAsync = promisify(execFile);

async function processAlive(pid) {
  if (!Number.isInteger(pid) || pid <= 0) return false;
  try {
    process.kill(pid, 0);
    return true;
  } catch (error) {
    // EPERM means the process exists but belongs to another user.
    return error?.code === 'EPERM';
  }
}

async function processCommand(pid) {
  try {
    if (process.platform === 'linux') {
      return await fs.readFile(`/proc/${pid}/cmdline`, 'utf8');
    }
    if (process.platform === 'darwin') {
      const {stdout} = await execFileAsync('ps', ['-p', String(pid), '-o', 'command='], {timeout: 2500});
      return stdout;
    }
    if (process.platform === 'win32') {
      const script = `(Get-CimInstance Win32_Process -Filter "ProcessId=${pid}").CommandLine`;
      const {stdout} = await execFileAsync('powershell.exe',
        ['-NoProfile', '-NonInteractive', '-Command', script], {timeout: 3000, windowsHide: true});
      return stdout;
    }
  } catch {
    return null;
  }
  return null;
}

function looksLikeNode(command) {
  if (typeof command !== 'string' || !command.trim()) return false;
  const value = command.toLowerCase();
  return value.includes('operator.mjs') || value.includes('peer\\cli.mjs') ||
    value.includes('peer/cli.mjs') || value.includes('cellcloud-node');
}

async function readPid(file) {
  try {
    const text = await fs.readFile(file, 'utf8');
    const pid = Number.parseInt(text.trim(), 10);
    return Number.isInteger(pid) && pid > 0 ? pid : null;
  } catch {
    return null;
  }
}

// Acquire the single-writer node lock. A lock from before the current boot is
// always stale because no process can survive a reboot. A lock whose PID is no
// longer alive is stale after an unclean application shutdown. A live PID is
// never removed, so a second node cannot take over a store in use.
export async function acquireNodeLock(file, { pid = process.pid } = {}) {
  await fs.mkdir(path.dirname(file), { recursive: true, mode: 0o700 });
  for (let attempt = 0; attempt < 3; attempt++) {
    let handle;
    try {
      handle = await fs.open(file, 'wx', 0o600);
      await handle.writeFile(String(pid));
      let released = false;
      return {
        path: file,
        async release() {
          if (released) return;
          released = true;
          try { await handle.close(); } catch {}
          try { await fs.rm(file, { force: true }); } catch {}
        },
      };
    } catch (error) {
      if (error?.code !== 'EEXIST') throw error;
      let stat;
      try { stat = await fs.stat(file); }
      catch { continue; }
      if (stat.mtimeMs < bootTime() - 5000) {
        await fs.rm(file, { force: true });
        continue;
      }
      let existing = await readPid(file);
      if (existing === null && Date.now() - stat.mtimeMs < 2000) {
        // The creator may be between open() and write(). Give it one short
        // chance instead of deleting a lock that is being written right now.
        await sleep(150);
        existing = await readPid(file);
      }
      if (existing !== null && await processAlive(existing)) {
        const command = await processCommand(existing);
        // If the command line cannot be read, fail closed. A live PID that is
        // not one of our node/CLI processes is a reused PID, not our lock.
        if (command === null || looksLikeNode(command)) throw Error(LOCKED);
      }
      await fs.rm(file, { force: true });
    }
  }
  throw Error(LOCKED);
}
