import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

import { createGitHubPersistence, githubPersistenceFromEnv } from '../src/persistence.js';

function fakeGitHub() {
  const store = { file: null, sha: null, puts: [] };
  const fetchImpl = async (url, options = {}) => {
    const method = (options.method || 'GET').toUpperCase();
    if (method === 'GET') {
      if (!store.file) return { status: 404, ok: false, json: async () => ({}) };
      return {
        status: 200,
        ok: true,
        json: async () => ({ sha: store.sha, content: store.file.toString('base64') })
      };
    }
    if (method === 'PUT') {
      const body = JSON.parse(options.body);
      const content = Buffer.from(body.content, 'base64');
      if (body.sha && body.sha !== store.sha) return { status: 409, ok: false, json: async () => ({}) };
      store.file = content;
      store.sha = 'sha-' + store.puts.length;
      store.puts.push({ message: body.message, size: content.length, branch: body.branch });
      return { status: 200, ok: true, json: async () => ({ content: { sha: store.sha } }) };
    }
    throw new Error('unexpected method ' + method);
  };
  return { store, fetchImpl };
}

const silentLog = { log() {}, warn() {} };

test('githubPersistenceFromEnv returns null without configuration', () => {
  assert.equal(githubPersistenceFromEnv({}), null);
  assert.equal(githubPersistenceFromEnv({ GITHUB_BACKUP_REPO: 'a/b' }), null);
  const p = githubPersistenceFromEnv({ GITHUB_BACKUP_REPO: 'a/b', GITHUB_BACKUP_TOKEN: 't' });
  assert.equal(p.repo, 'a/b');
  assert.equal(p.branch, 'main');
  assert.equal(p.remotePath, 'licenses.db');
});

test('restore is a no-op when the backup repository has no database yet', async () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'loghunter-persist-'));
  const dbPath = path.join(dir, 'licenses.db');
  const { fetchImpl } = fakeGitHub();
  const p = createGitHubPersistence({ repo: 'a/b', token: 't', dbPath, fetchImpl, log: silentLog });
  assert.equal(await p.restore(), false);
  assert.equal(fs.existsSync(dbPath), false);
});

test('database is uploaded when it changes and restored on a fresh machine', async () => {
  const { store, fetchImpl } = fakeGitHub();
  const dir1 = fs.mkdtempSync(path.join(os.tmpdir(), 'loghunter-persist-src-'));
  const dbPath1 = path.join(dir1, 'licenses.db');
  fs.writeFileSync(dbPath1, 'v1-database');
  const p1 = createGitHubPersistence({ repo: 'a/b', token: 't', dbPath: dbPath1, fetchImpl, log: silentLog });

  assert.equal(await p1.syncOnce(), true);
  assert.equal(store.puts.length, 1);
  assert.equal(store.file.toString(), 'v1-database');

  // no local change -> no second upload
  assert.equal(await p1.syncOnce(), false);
  assert.equal(store.puts.length, 1);

  // changed file -> uploaded again with the previous sha
  fs.writeFileSync(dbPath1, 'v2-database-larger');
  assert.equal(await p1.syncOnce(), true);
  assert.equal(store.puts.length, 2);
  assert.equal(store.file.toString(), 'v2-database-larger');

  // fresh machine: restore brings the latest snapshot back
  const dir2 = fs.mkdtempSync(path.join(os.tmpdir(), 'loghunter-persist-dst-'));
  const dbPath2 = path.join(dir2, 'nested', 'licenses.db');
  const p2 = createGitHubPersistence({ repo: 'a/b', token: 't', dbPath: dbPath2, fetchImpl, log: silentLog });
  assert.equal(await p2.restore(), true);
  assert.equal(fs.readFileSync(dbPath2, 'utf8'), 'v2-database-larger');
});

test('a sha conflict is retried with the current sha', async () => {
  const { store, fetchImpl } = fakeGitHub();
  store.file = Buffer.from('remote-v1');
  store.sha = 'sha-remote';
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'loghunter-persist-conflict-'));
  const dbPath = path.join(dir, 'licenses.db');

  const p = createGitHubPersistence({ repo: 'a/b', token: 't', dbPath, fetchImpl, log: silentLog });
  assert.equal(await p.restore(), true); // remembers sha-remote
  assert.equal(fs.readFileSync(dbPath, 'utf8'), 'remote-v1');

  // someone else updates the file remotely, and locally we have newer data
  store.file = Buffer.from('remote-v2-other');
  store.sha = 'sha-remote-2';
  fs.writeFileSync(dbPath, 'local-newer');

  assert.equal(await p.syncOnce(), true);
  assert.equal(store.file.toString(), 'local-newer');
});
