import fs from 'node:fs';
import path from 'node:path';

/**
 * Optional off-box persistence for hosts with an ephemeral filesystem (e.g. Render's free plan).
 *
 * When GITHUB_BACKUP_REPO and GITHUB_BACKUP_TOKEN are set, the SQLite database file is restored from
 * a (private) GitHub repository at startup and uploaded again whenever it changes. This keeps the
 * license data across restarts, deploys and idle spin-downs. Without the variables nothing changes:
 * the server simply uses the local file.
 *
 * Environment:
 *   GITHUB_BACKUP_REPO      "owner/repo" of the private state repository
 *   GITHUB_BACKUP_TOKEN     fine-grained token with Contents: Read and write on that repository
 *   GITHUB_BACKUP_PATH      file path inside the repository (default "licenses.db")
 *   GITHUB_BACKUP_BRANCH    branch (default "main")
 *   GITHUB_BACKUP_INTERVAL_MS  how often to check for local changes (default 10000)
 */

const API = 'https://api.github.com';

export function githubPersistenceFromEnv(env = process.env) {
  const repo = (env.GITHUB_BACKUP_REPO || '').trim();
  const token = (env.GITHUB_BACKUP_TOKEN || '').trim();
  if (!repo || !token) return null;
  return {
    repo,
    token,
    branch: (env.GITHUB_BACKUP_BRANCH || 'main').trim() || 'main',
    remotePath: (env.GITHUB_BACKUP_PATH || 'licenses.db').trim() || 'licenses.db',
    intervalMs: Number(env.GITHUB_BACKUP_INTERVAL_MS) > 0 ? Number(env.GITHUB_BACKUP_INTERVAL_MS) : 10_000
  };
}

export function createGitHubPersistence({ repo, token, branch = 'main', remotePath = 'licenses.db', dbPath, intervalMs = 10_000, log = console, fetchImpl = fetch }) {
  const url = `${API}/repos/${repo}/contents/${encodeURIComponent(remotePath).replace(/%2F/g, '/')}`;
  const headers = {
    Authorization: `Bearer ${token}`,
    Accept: 'application/vnd.github+json',
    'X-GitHub-Api-Version': '2022-11-28',
    'User-Agent': 'LogHunter-LicenseServer'
  };

  let lastSha = null;
  let lastStat = null; // { mtimeMs, size }
  let timer = null;
  let busy = false;

  async function getRemote() {
    const res = await fetchImpl(`${url}?ref=${encodeURIComponent(branch)}`, { headers });
    if (res.status === 404) return null;
    if (!res.ok) throw new Error(`GitHub backup GET failed: HTTP ${res.status}`);
    const json = await res.json();
    return { sha: json.sha, content: Buffer.from(json.content || '', 'base64') };
  }

  /** Downloads the database from the backup repository. Returns true when a file was restored. */
  async function restore() {
    const remote = await getRemote();
    if (!remote) return false;
    fs.mkdirSync(path.dirname(dbPath), { recursive: true });
    fs.writeFileSync(dbPath, remote.content);
    // Clear any stale WAL/SHM files left from a previous run.
    for (const suffix of ['-wal', '-shm']) {
      try { fs.rmSync(dbPath + suffix, { force: true }); } catch { /* ignore */ }
    }
    lastSha = remote.sha;
    try { lastStat = fs.statSync(dbPath); } catch { lastStat = null; }
    log.log(`[backup] restored ${remotePath} from ${repo}@${branch} (${remote.content.length} bytes, sha ${remote.sha.slice(0, 8)})`);
    return true;
  }

  async function put(content, sha, message) {
    const body = { message, content: content.toString('base64'), branch };
    if (sha) body.sha = sha;
    const res = await fetchImpl(url, { method: 'PUT', headers: { ...headers, 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
    if (res.ok) {
      const json = await res.json();
      return json?.content?.sha ?? sha;
    }
    if (res.status === 409 || res.status === 422) {
      // Someone else updated the file (or sha mismatch): fetch the current sha and retry once.
      const current = await getRemote();
      const retryBody = { message, content: content.toString('base64'), branch, ...(current ? { sha: current.sha } : {}) };
      const retry = await fetchImpl(url, { method: 'PUT', headers: { ...headers, 'Content-Type': 'application/json' }, body: JSON.stringify(retryBody) });
      if (!retry.ok) throw new Error(`GitHub backup PUT failed: HTTP ${retry.status}`);
      const json = await retry.json();
      return json?.content?.sha ?? null;
    }
    throw new Error(`GitHub backup PUT failed: HTTP ${res.status}`);
  }

  /** Uploads the database file if it changed since the last upload. */
  async function syncOnce(checkpoint) {
    if (busy) return false;
    busy = true;
    try {
      if (typeof checkpoint === 'function') {
        try { checkpoint(); } catch { /* database may be closed */ }
      }
      let stat;
      try { stat = fs.statSync(dbPath); } catch { return false; }
      if (lastStat && lastStat.mtimeMs === stat.mtimeMs && lastStat.size === stat.size && lastSha) return false;
      const content = fs.readFileSync(dbPath);
      if (lastSha && content.length === 0) return false;
      const sha = await put(content, lastSha, `License database snapshot (${new Date().toISOString()})`);
      lastSha = sha;
      lastStat = stat;
      log.log(`[backup] uploaded ${remotePath} (${content.length} bytes, sha ${String(sha).slice(0, 8)})`);
      return true;
    } catch (err) {
      log.warn?.('[backup] sync failed: ' + (err?.message || err));
      return false;
    } finally {
      busy = false;
    }
  }

  function start(checkpoint) {
    if (timer) return;
    timer = setInterval(() => { syncOnce(checkpoint).catch(() => {}); }, intervalMs);
    if (typeof timer.unref === 'function') timer.unref();
  }

  function stop() {
    if (timer) clearInterval(timer);
    timer = null;
  }

  return { restore, syncOnce, start, stop };
}
