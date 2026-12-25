// YZ destekli (Claude Code): js/notifications.js zil kuralları (docs/NTF-Ortak-Olay-Sozlesmesi.md §6).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { compileScript } from './_load.mjs';

class Element {
  constructor(name) { this.name = name; this.attrs = {}; this.children = []; this.listeners = {}; this.textContent = ''; this.hidden = false; this.parent = null; }
  get childElementCount() { return this.children.length; }
  setAttribute(n, v) { this.attrs[n] = String(v); }
  getAttribute(n) { return this.attrs[n] ?? null; }
  hasAttribute(n) { return n in this.attrs; }
  removeAttribute(n) { delete this.attrs[n]; }
  append(...items) { for (const i of items) { i.parent = this; this.children.push(i); } }
  replaceChildren(...items) { this.children = []; this.append(...items); }
  remove() { this.parent.children = this.parent.children.filter(c => c !== this); }
  addEventListener(t, h) { this.listeners[t] = h; }
  querySelector(s) { return this.children.find(c => '.' + c.className === s) ?? null; }
  focus() { this.focused = true; }
}

const settle = async () => { for (let i = 0; i < 20; i++) await new Promise(r => setImmediate(r)); };

async function run({ items = [], unread = 0, post = () => 204 } = {}) {
  const requests = [], handlers = {}, hub = {};
  let tokens = 0;
  const parts = Object.fromEntries(['summary', '.app-bell-count', '.app-bell-status', 'ul', '[data-bell-all]', '[data-bell-more]'].map(s => [s, new Element(s)]));
  const bell = new Element('details');
  Object.assign(bell, { open: false, querySelector: s => parts[s], contains: t => t?.inside === true });
  const state = { bell, unread, next: null, items };
  const document = { getElementById: () => state.bell, createElement: n => new Element(n), addEventListener: (t, h) => { handlers[t] = h; } };
  const fetch = async (path, options) => {
    requests.push({ path, method: options.method ?? 'GET', headers: options.headers, keepalive: options.keepalive });
    if (options.method === 'POST') { const status = post(requests); return { ok: status < 300, status }; }
    const body = path.endsWith('antiforgery') ? { token: 't' + ++tokens } : path.endsWith('unread-count') ? { count: state.unread }
      : { items: state.items, nextCursor: state.next };
    return { ok: true, status: 200, json: async () => body };
  };
  const signalR = { LogLevel: { None: 6 }, HubConnectionBuilder: class {
    withUrl(u) { hub.url = u; return this; } withAutomaticReconnect() { return this; } configureLogging() { return this; }
    build() { return { on: (n, h) => { hub[n] = h; }, onreconnected: h => { hub.reconnected = h; }, start: async () => {}, stop: async () => { hub.stopped = true; } }; }
  } };
  const Blazor = { addEventListener: (t, h) => { handlers[t] = h; } };
  compileScript('js/notifications.js', ['window', 'document', 'fetch', 'signalR', 'Blazor'])({ signalR, Blazor }, document, fetch, signalR, Blazor);
  await settle();
  return { parts, bell, state, handlers, hub, requests, settle,
    posts: () => requests.filter(r => r.method === 'POST'),
    async open() { bell.open = true; bell.listeners.toggle({ target: bell }); await settle(); },
    async click(selector, element, extra = {}) {
      handlers.click({ target: { inside: true, closest: s => s === selector ? element : null }, ...extra }); await settle(); },
    link: i => parts.ul.children[i].children[0] };
}

const item = (id, extra = {}) => ({ id, type: 'grade_updated', title: '<b>x</b>', url: '/courses/1/my-grades', createdAt: '2026-12-25T10:00:00Z', read: false, ...extra });

test('the count is shown on load and capped, and is part of the accessible name', async () => {
  const page = await run({ unread: 120 });
  assert.equal(page.parts['.app-bell-count'].textContent, '99+');
  assert.equal(page.parts['.app-bell-count'].hidden, false);
  assert.equal(page.parts.summary.attrs['aria-label'], 'Notifications, 120 unread');
  assert.equal((await run()).parts['.app-bell-count'].hidden, true);
});

test('opening lists notifications as text and marks nothing as read', async () => {
  const page = await run({ items: [item(5)], unread: 1 });
  await page.open();
  assert.equal(page.link(0).children[0].textContent, '<b>x</b>');
  assert.equal(page.link(0).hasAttribute('data-unread'), true);
  assert.equal(page.posts().length, 0);
});

test('clicking an unread notification marks only that one, with the CSRF token and keepalive', async () => {
  const page = await run({ items: [item(5), item(4, { read: true })], unread: 1 });
  await page.open();
  await page.click('a[data-bell-id]', page.link(0));
  assert.deepEqual(page.posts().map(p => [p.path, p.headers['X-CSRF-TOKEN'], p.keepalive]), [['/api/v1/notifications/5/read', 't1', true]]);
  assert.equal(page.link(0).hasAttribute('data-unread'), false);
  await page.click('a[data-bell-id]', page.link(1));
  assert.equal(page.posts().length, 1);
});

test('mark all posts once and a stale token is retried once', async () => {
  let calls = 0;
  const page = await run({ items: [item(5)], unread: 1, post: () => (++calls === 1 ? 400 : 204) });
  await page.open();
  await page.click('[data-bell-all]', {});
  assert.deepEqual(page.posts().map(p => p.headers['X-CSRF-TOKEN']), ['t1', 't2']);
  const failing = await run({ items: [item(5)], unread: 1, post: () => 400 });
  await failing.open();
  await failing.click('[data-bell-all]', {});
  assert.equal(failing.posts().length, 2);
  assert.match(failing.parts['.app-bell-status'].textContent, /could not be updated/);
});

test('links stay inside the application', async () => {
  const urls = ['//evil.example', '/\\evil.example', 'https://evil.example', 'javascript:alert(1)'];
  const page = await run({ items: urls.map((url, i) => item(i + 1, { url })) });
  await page.open();
  urls.forEach((_, i) => assert.equal(page.link(i).href, '/'));
});

test('a hub signal refreshes the count, and an open list', async () => {
  const page = await run();
  assert.equal(page.hub.url, '/hubs/notifications');
  page.state.unread = 2;
  page.hub.changed();
  await page.settle();
  assert.equal(page.parts['.app-bell-count'].textContent, '2');
  await page.open();
  page.state.items = [item(9)];
  page.hub.reconnected();
  await page.settle();
  assert.equal(page.parts.ul.childElementCount, 1);
});

test('older pages are appended with the cursor', async () => {
  const page = await run({ items: [item(5)] });
  page.state.next = 5;
  await page.open();
  assert.equal(page.parts['[data-bell-more]'].hidden, false);
  page.state.items = [item(4)]; page.state.next = null;
  await page.click('[data-bell-more]', {});
  assert.equal(page.requests.at(-1).path, '/api/v1/notifications?limit=20&cursor=5');
  assert.equal(page.parts.ul.childElementCount, 2);
  assert.equal(page.parts['[data-bell-more]'].hidden, true);
});

test('signing out without a full reload stops the connection', async () => {
  const page = await run();
  page.state.bell = null;
  page.handlers.enhancednavigationend();
  await page.settle();
  assert.equal(page.hub.stopped, true);
});
