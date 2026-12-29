// The one place that starts a browser: every script here and in tools/benchmarks calls openBrowser, so none leaves a
// profile behind (up to 420 MB each) and none reads the user's own. The browser gets an empty profile folder of its own
// under the temp folder. It is removed when the browser closes, when the script throws or exits, and on Ctrl+C; what a
// killed run leaves, the next run removes.
//
// The browser is CHROME_PATH: chrome-headless-shell, Chromium or Chrome. Prefer the shell: on a Linux machine (2026-12-28)
// full Chromium with several pages stalled at each screenshot until the timeout, while the shell drew 569 pairs in 43 s.
// Microsoft Edge is refused, because it copies the user's browsing history and sign-ins into every new profile (--inprivate
// still does, --guest opens no tabs).
import { spawnSync } from 'node:child_process';
import { subscribe, unsubscribe } from 'node:diagnostics_channel';
import { existsSync, mkdtempSync, readdirSync, readlinkSync, rmSync } from 'node:fs';
import { rm } from 'node:fs/promises';
import { constants, setPriority, tmpdir } from 'node:os';
import path from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';

const prefix = 'diagramma-browser-';
/** The open browsers' profile folders, each with what finds its browser process (none before it is started). */
const open = new Map();

/** Throws when the path is Microsoft Edge's, on any system. */
export function refuseEdge(executablePath) {
  if (/msedge|microsoft-edge|microsoft edge/i.test(executablePath))
    throw new Error(`${executablePath} is Microsoft Edge, which copies your browsing data into each new profile. Set CHROME_PATH to chrome-headless-shell, Chromium or Chrome.`);
}

/** The browser to start: CHROME_PATH, or else Linux's google-chrome. */
export function findBrowser() {
  const found = process.env.CHROME_PATH || (existsSync('/usr/bin/google-chrome') ? '/usr/bin/google-chrome' : undefined);
  if (!found) throw new Error('Set CHROME_PATH to a chrome-headless-shell, Chromium or Chrome executable.');
  return found;
}

/**
 * Starts a headless browser with an empty profile, removed again by close(). `launcher` is the puppeteer module to use when
 * it is not this folder's puppeteer-core.
 */
export async function openBrowser({ executablePath = findBrowser(), args = [], launcher } = {}) {
  refuseEdge(executablePath);
  launcher ??= (await import('puppeteer-core')).default;
  removeAbandoned();
  const profile = mkdtempSync(path.join(tmpdir(), `${prefix}${process.pid}-`));
  // Puppeteer hands out the process only once the browser answers; an exit before that has to end it too.
  const children = [];
  const started = ({ process: child }) => children.push(child);
  open.set(profile, () => children.find(child => child.spawnargs?.some(argument => argument.includes(profile))));
  process.off('SIGINT', interrupt).on('SIGINT', interrupt);
  subscribe('child_process', started);
  let browser;
  try {
    browser = await launcher.launch({ executablePath, headless: true, userDataDir: profile, handleSIGINT: false, args: ['--no-first-run', '--disable-sync', ...args] });
  } catch (error) {
    await remove(profile);
    throw error;
  } finally {
    unsubscribe('child_process', started);
  }
  open.set(profile, () => browser.process());
  const close = browser.close.bind(browser);
  browser.close = async () => { try { await close(); } finally { await remove(profile); } };
  return browser;
}

// A killed process of the browser has its exit code at once, so process.kill(id, 0) calls it gone. But on a busy Windows
// machine its last thread can take many seconds more to finish, once over 60, and holds the profile's files until then. So the
// one sure sign that the whole tree has ended is that the folder can be deleted.
const limit = 180_000;
const pause = 100;
const isHeld = error => ['EPERM', 'EBUSY', 'EACCES', 'ENOTEMPTY'].includes(error.code);

async function remove(profile) {
  removeSocket(profile);
  for (const end = Date.now() + limit; ; await sleep(pause)) {
    try { await rm(profile, { recursive: true, force: true }); break; } catch (error) { if (!isHeld(error) || Date.now() > end) throw error; }
  }
  open.delete(profile);
}

/** The same without the event loop, which has stopped when a process exits. */
function removeNow(profile) {
  removeSocket(profile);
  const clock = new Int32Array(new SharedArrayBuffer(4));
  for (const end = Date.now() + limit; ; Atomics.wait(clock, 0, 0, pause)) {
    try { rmSync(profile, { recursive: true, force: true }); return; } catch (error) { if (!isHeld(error) || Date.now() > end) throw error; }
  }
}

/** Ends a browser with all its processes. */
function kill(running) {
  if (process.platform !== 'win32') {
    try { process.kill(-running.pid, 'SIGKILL'); } catch { running.kill('SIGKILL'); }
    return;
  }
  const { stdout } = spawnSync('taskkill', ['/PID', String(running.pid), '/T', '/F'], { encoding: 'utf8', windowsHide: true, timeout: limit });
  // It names each process that it ended, and the parent of each. A high priority lets them finish sooner: with 32 busy
  // processes on 16 logical processors (2026-12-28, 24 runs each) the folder was free after 0.9 s in the median, against 21 s.
  for (const id of new Set((stdout ?? '').match(/\d+/g)?.map(Number)))
    if (id > 0 && id !== process.pid) try { setPriority(id, constants.priority.PRIORITY_HIGH); } catch { /* gone already */ }
}

/** Removes the folder that Chromium keeps its socket in on Linux and macOS, beside the profile, which a killed one leaves behind. */
function removeSocket(profile) {
  let folder;
  try { folder = path.dirname(readlinkSync(path.join(profile, 'SingletonSocket'))); } catch { return; /* none, as on Windows */ }
  if (path.dirname(folder) === path.resolve(tmpdir()) && /^\.?(org\.chromium|com\.google)\./.test(path.basename(folder)))
    try { rmSync(folder, { recursive: true, force: true }); } catch { /* its browser still runs */ }
}

/** Removes the profiles of runs that were killed: their folder names the process, which is gone. */
function removeAbandoned() {
  for (const name of readdirSync(tmpdir())) {
    const owner = Number(name.startsWith(prefix) ? name.slice(prefix.length).split('-')[0] : NaN);
    if (!(owner > 0) || isRunning(owner)) continue;
    removeSocket(path.join(tmpdir(), name));
    try { rmSync(path.join(tmpdir(), name), { recursive: true, force: true }); } catch { /* its browser still runs */ }
  }
}

function isRunning(id) {
  try { process.kill(id, 0); return true; } catch (error) { return error.code === 'EPERM'; }
}

/** Ctrl+C: by way of the exit below. Puppeteer's own handler would end the browser first, and its processes would be unknown. */
const interrupt = () => process.exit(130);

// Runs when a script throws or calls process.exit, and on Ctrl+C.
process.on('exit', () => {
  for (const find of open.values()) {
    const running = find();
    if (running?.pid && running.exitCode === null) kill(running);
  }
  for (const profile of open.keys())
    try { removeNow(profile); } catch (error) { console.error(`${profile} is left: ${error.message}`); }
});
