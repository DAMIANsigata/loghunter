#!/usr/bin/env node
/**
 * Tiny Chrome DevTools Protocol helper for driving the running Opera browser (port 9222).
 * Usage:
 *   node cdp.mjs list                     - list open tabs (id, title, url)
 *   node cdp.mjs goto <url> [tabIndex]    - navigate the tab (or open a new tab)
 *   node cdp.mjs text [tabIndex]          - readable page text (first 6000 chars)
 *   node cdp.mjs eval "<js>" [tabIndex]   - evaluate JS in the page, print result
 *   node cdp.mjs shot <file> [tabIndex]   - screenshot the tab to a PNG
 */
const PORT = process.env.CDP_PORT || 9222;
const BASE = `http://127.0.0.1:${PORT}`;

async function targets() {
  const r = await fetch(`${BASE}/json`);
  return (await r.json()).filter(t => t.type === 'page');
}

function connect(wsUrl) {
  return new Promise((resolve, reject) => {
    const ws = new WebSocket(wsUrl);
    let id = 0;
    const pending = new Map();
    ws.addEventListener('open', () => resolve({
      send: (method, params = {}) => new Promise((res, rej) => {
        const msgId = ++id;
        pending.set(msgId, { res, rej });
        ws.send(JSON.stringify({ id: msgId, method, params }));
      }),
      close: () => ws.close()
    }));
    ws.addEventListener('message', (ev) => {
      const msg = JSON.parse(ev.data);
      if (msg.id && pending.has(msg.id)) {
        const { res, rej } = pending.get(msg.id);
        pending.delete(msg.id);
        if (msg.error) rej(new Error(msg.error.message)); else res(msg.result);
      }
    });
    ws.addEventListener('error', (e) => reject(new Error('ws error: ' + (e.message || 'failed'))));
    setTimeout(() => reject(new Error('ws connect timeout')), 5000);
  });
}

async function withTab(arg, fn) {
  const tabs = await targets();
  let tab = null;
  if (arg != null && arg !== '' && !/^\d+$/.test(String(arg))) {
    tab = tabs.find(t => t.url.includes(arg)) || null;
  } else {
    const idx = arg != null && arg !== '' ? Number(arg) : 0;
    tab = tabs[idx] || null;
  }
  if (!tab) throw new Error('tab not found for selector: ' + arg + ' (' + tabs.length + ' tabs)');
  const c = await connect(tab.webSocketDebuggerUrl);
  try { return await fn(c, tab); } finally { c.close(); }
}

const [cmd, a1, a2] = process.argv.slice(2);

try {
  if (cmd === 'list') {
    const tabs = await targets();
    tabs.forEach((t, i) => console.log(i, '|', t.title, '|', t.url));
  } else if (cmd === 'goto') {
    if (!a1) throw new Error('goto needs a url');
    const tabs = await targets();
    if (tabs.length === 0 || a2 === 'new') {
      await fetch(`${BASE}/json/new?${encodeURIComponent(a1)}`, { method: 'PUT' });
      console.log('opened new tab', a1);
    } else {
      await withTab(a2 ?? '0', async (c) => { await c.send('Page.navigate', { url: a1 }); console.log('navigated', a1); });
    }
  } else if (cmd === 'text') {
    const out = await withTab(a1, async (c) => {
      const r = await c.send('Runtime.evaluate', { expression: 'document.body ? document.body.innerText : ""', returnByValue: true });
      return r.result.value || '';
    });
    console.log(out.slice(0, 8000));
  } else if (cmd === 'eval') {
    if (!a1) throw new Error('eval needs JS');
    const out = await withTab(a2, async (c) => {
      const r = await c.send('Runtime.evaluate', { expression: a1, returnByValue: true, awaitPromise: true });
      if (r.exceptionDetails) return 'EXCEPTION: ' + (r.exceptionDetails.exception?.description || r.exceptionDetails.text);
      return typeof r.result.value === 'string' ? r.result.value : JSON.stringify(r.result.value);
    });
    console.log(out);
  } else if (cmd === 'shot') {
    if (!a1) throw new Error('shot needs a file');
    await withTab(a2, async (c) => {
      const r = await c.send('Page.captureScreenshot', { format: 'png' });
      const fs = await import('node:fs');
      fs.writeFileSync(a1, Buffer.from(r.data, 'base64'));
      console.log('saved', a1);
    });
  } else {
    console.log('usage: list | goto <url> [tab|new] | text [tab] | eval "<js>" [tab] | shot <file> [tab]');
  }
} catch (err) {
  console.error('CDP error:', err.message);
  process.exit(1);
}
