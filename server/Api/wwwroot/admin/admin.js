'use strict';
const $ = id => document.getElementById(id);
const vocations = ['Guardian', 'Hunter', 'Flamecaller', 'Shaman'];
let token = sessionStorage.getItem('admin') || '', tab = 'Overview', page = 0, search = '';

async function api(path, body) {
  const r = await fetch('/admin/api/' + path, { method: body ? 'POST' : 'GET', headers: { Authorization: 'Bearer ' + token, 'Content-Type': 'application/json' }, body: body ? JSON.stringify(body) : undefined });
  const data = await r.json().catch(() => ({}));
  if (r.status === 401 && path !== 'login') { signOut(); throw new Error('Please sign in again.'); }
  if (!r.ok) throw new Error(data.message || 'The server answered ' + r.status);
  return data;
}

// Text is always set with textContent, so player names can never become markup.
function el(name, props = {}, ...children) {
  const e = document.createElement(name);
  for (const [k, v] of Object.entries(props)) k.startsWith('on') ? e.addEventListener(k.slice(2), v) : k in e ? e[k] = v : e.setAttribute(k, v);
  e.append(...children.filter(c => c != null).map(c => c instanceof Node ? c : String(c)));
  return e;
}
const when = s => s ? new Date(s).toLocaleString() : '';
const show = v => v == null ? '' : typeof v === 'boolean' ? (v ? 'yes' : 'no') : typeof v === 'string' && /^\d{4}-\d\d-\d\dT/.test(v) ? when(v) : v;

function table(rows, columns, actions) {
  if (!rows.length) return el('p', {}, 'Nothing here yet.');
  return el('div', { className: 'scroll' }, el('table', {},
    el('thead', {}, el('tr', {}, ...columns.map(c => el('th', { scope: 'col' }, c)), actions ? el('th', { scope: 'col' }, 'Actions') : null)),
    el('tbody', {}, ...rows.map(r => el('tr', {}, ...columns.map(c => el('td', {}, show(c === 'vocation' ? vocations[r[c]] : r[c]))), actions ? el('td', {}, ...actions(r)) : null)))));
}
const facts = o => el('dl', {}, ...Object.entries(o).flatMap(([k, v]) => [el('dt', {}, k), el('dd', {}, show(v))]));
const button = (text, run) => el('button', { type: 'button', onclick: () => run().catch(e => $('message').textContent = e.message) }, text);

// Asks for new values and a reason, then sends the change.
function change(title, path, fields) {
  $('change-title').textContent = title;
  $('change-fields').replaceChildren(...fields.map(f => el('label', {}, f.label, f.options ? el('select', { name: f.name }, ...f.options.map(o => el('option', {}, o))) : el('input', { name: f.name, value: f.value || '', type: f.type || 'text' }))));
  $('change-reason').value = '';
  const d = $('change');
  d.returnValue = '';
  d.showModal();
  return new Promise((done, fail) => d.addEventListener('close', async () => {
    if (d.returnValue !== 'ok') return done();
    const body = { reason: $('change-reason').value };
    for (const i of $('change-fields').querySelectorAll('input, select')) body[i.name] = i.name === 'amount' ? Number(i.value) : i.value;
    try { await api(typeof path === 'function' ? path(body) : path, body); await open(tab); $('message').textContent = 'Saved.'; done(); } catch (e) { fail(e); }
  }, { once: true }));
}

const tabs = {
  async Overview() {
    const s = await api('status');
    return [facts({ 'Players online': s.online, 'Looking for a duel': s.searching, Accounts: s.accounts, 'Active today': s.activeToday, 'Memory (MB)': s.memoryMb, 'Uptime (minutes)': s.uptimeMinutes, Season: s.season.name, 'Season ends': s.season.endsAt }),
      el('h3', {}, 'Running fights'), table(s.matches.map(m => ({ ...m, players: m.players.join(' - ') })), ['mode', 'players', 'startedAt']),
      el('h3', {}, 'Online now'), table(s.players, ['name', 'vocation'])];
  },
  async Players() {
    const rows = await api(`players?search=${encodeURIComponent(search)}&page=${page}`);
    return [table(rows, ['name', 'vocation', 'level', 'runes', 'seen', 'bannedUntil'], r => [
      button('Open', async () => { const p = await api('players/' + r.id); $('title').textContent = r.name; $('content').replaceChildren(facts({ id: r.id, ...(p.save || {}) }), el('h3', {}, 'Runes'), table(p.transactions, ['amount', 'balance', 'reason', 'at']), el('h3', {}, 'Purchases'), table(p.purchases, ['title', 'state', 'at']), el('h3', {}, 'Duels'), table(p.matches, ['mode', 'foe', 'score', 'change', 'reason', 'at'])); }),
      button('Gift', () => change('Send a gift to ' + r.name, `players/${r.id}/gift`, [{ name: 'kind', label: 'What', options: ['Gold', 'Dust', 'Iron', 'Threads', 'Runes', 'Cosmetic'] }, { name: 'amount', label: 'Amount, or the number of the look', type: 'number' }])),
      button('Runes', () => change('Add or remove runes: ' + r.name, `players/${r.id}/runes`, [{ name: 'value', label: 'Change, for example 100 or -100', type: 'number' }])),
      button('Rename', () => change('Rename ' + r.name, `players/${r.id}/rename`, [{ name: 'value', label: 'New name', value: r.name }])),
      button('Ban', () => change('Ban ' + r.name, `players/${r.id}/ban`, [{ name: 'value', label: 'Days (0 lifts the ban)', type: 'number', value: '7' }]))])];
  },
  async Battles() { return [table(await api(`matches?mode=${encodeURIComponent(search)}&page=${page}`), ['mode', 'players', 'reason', 'at'])]; },
  async Rankings() {
    const parts = [];
    for (const c of ['overall', 'duel', 'squad', 'team', 'war', 'showdown', 'missions', 'hunt']) { const r = await api('rankings/' + c); parts.push(el('h3', {}, c), table(r.top.slice(0, 25), ['rank', 'name', 'vocation', 'score'])); }
    return parts;
  },
  async Season() {
    return [table(await api('seasons'), ['name', 'state', 'outcome', 'starts', 'ends', 'contribution', 'target']),
      button('Correct invasion points', () => change('Correct invasion points', 'invasion', [{ name: 'value', label: 'Points to add or remove', type: 'number' }])),
      button('End season now', () => change('End the season and pay rewards', 'seasons/end', []))];
  },
  async Balance() {
    const s = await api('status'), r = await api('rules');
    const edit = key => change('Change ' + key, 'config/' + encodeURIComponent('balance.' + key), [{ name: 'value', label: 'Multiplier 0.25 to 4 (empty = original)', value: '1' }]);
    const spells = list => list.flatMap(h => h.spells);
    return [el('p', {}, 'Numbers are the ones in use now. A change is a multiplier and works at once, also in running fights.'),
      table(s.config.filter(c => c.key.startsWith('balance.')), ['key', 'value']),
      el('h3', {}, 'Heroes, monsters and bosses'), table([...r.heroes, ...r.monsters], ['name', 'hp', 'damage', 'speed'], u => [button('Health', () => edit(u.name + '.hp')), button('Damage', () => edit(u.name + '.damage')), button('Speed', () => edit(u.name + '.speed'))]),
      el('h3', {}, 'Spells'), table([...spells(r.heroes), ...spells(r.monsters)], ['name', 'power', 'cooldown', 'mana'], a => [button('Power', () => edit(a.name + '.power')), button('Cooldown', () => edit(a.name + '.cooldown'))])];
  },
  async Content() { const r = await api('rules'); return [el('h3', {}, 'Missions'), table(r.missions, ['name', 'objective', 'level', 'gold', 'xp']), el('h3', {}, 'Items'), table(r.items, ['name', 'slot', 'rarity', 'level', 'price'])]; },
  async Shop() {
    const refund = p => p.state === 'granted' ? [button('Take back', () => change('Take back runes of order ' + p.order, `purchases/${p.id}/refund`, []))] : [];
    return [table(await api('products'), ['sku', 'title', 'runes', 'enabled', 'sold', 'refunded'], p => [button(p.enabled ? 'Hide' : 'Show', () => change((p.enabled ? 'Hide ' : 'Show ') + p.title, 'products/' + p.sku, [{ name: 'value', label: 'On sale', options: p.enabled ? ['false', 'true'] : ['true', 'false'] }]))]),
      el('h3', {}, 'Purchases'), table(await api(`purchases?state=${encodeURIComponent(search)}&page=${page}`), ['name', 'sku', 'state', 'order', 'at'], refund)];
  },
  async Economy() { const e = await api('economy'); return [el('h3', {}, 'Runes per day'), table(e.runes, ['day', 'made', 'spent']), el('h3', {}, 'Where runes come from and go'), table(e.reasons, ['reason', 'amount', 'count']), el('h3', {}, 'Looks sold'), table(e.looks, ['name', 'sold'])]; },
  async Server() {
    const s = await api('status'), value = k => (s.config.find(c => c.key === k) || {}).value || '';
    return [facts({ Maintenance: value('maintenance'), Announcement: value('announcement') || '(none)' }),
      button('Maintenance mode', () => change('Maintenance mode', 'config/maintenance', [{ name: 'value', label: 'Stop new fights', options: ['true', 'false'] }])),
      button('Announcement', () => change('Announcement for everybody', 'config/announcement', [{ name: 'value', label: 'Text (empty = none)', value: value('announcement') }])),
      button('Add administrator', () => change('Add or change an administrator', 'admins', [{ name: 'user', label: 'User name' }, { name: 'password', label: 'Password (12 or more letters)', type: 'password' }, { name: 'role', label: 'Role', options: ['viewer', 'support', 'manager', 'owner'] }]))];
  },
  async Log() { return [table(await api(`logs?search=${encodeURIComponent(search)}&page=${page}`), ['at', 'admin', 'action', 'target', 'before', 'after', 'reason'])]; }
};
const paged = ['Players', 'Battles', 'Shop', 'Log'];
const hints = { Players: 'Name or id', Battles: 'duel, squad, team, war, showdown or raid', Shop: 'granted, pending, refunded', Log: 'Player, admin or action' };

async function open(name) {
  if (name !== tab) { page = 0; search = ''; }
  tab = name;
  $('title').textContent = name;
  $('message').textContent = 'Loading…';
  for (const b of $('tabs').children) b.textContent === name ? b.setAttribute('aria-current', 'page') : b.removeAttribute('aria-current');
  const go = d => { page = Math.max(0, page + d); return open(name); };
  $('filters').replaceChildren(...(paged.includes(name) ? [
    el('input', { type: 'search', placeholder: hints[name], value: search, 'aria-label': 'Search', onchange: e => { search = e.target.value; page = 0; open(name); } }),
    button('Previous', () => go(-1)), button('Next', () => go(1))] : []));
  try { $('content').replaceChildren(...await tabs[name]()); $('message').textContent = ''; }
  catch (e) { $('message').textContent = e.message; }
}

function signOut() { token = ''; sessionStorage.removeItem('admin'); $('app').hidden = true; $('login').hidden = false; }
function start() {
  $('login').hidden = true;
  $('app').hidden = false;
  $('tabs').replaceChildren(...Object.keys(tabs).map(t => el('button', { type: 'button', onclick: () => open(t) }, t)), el('button', { type: 'button', onclick: signOut }, 'Sign out'));
  open('Overview');
}
$('login').addEventListener('submit', async e => {
  e.preventDefault();
  const f = new FormData(e.target);
  try { token = (await api('login', { user: f.get('user'), password: f.get('password') })).token; sessionStorage.setItem('admin', token); $('login-error').textContent = ''; start(); }
  catch (x) { $('login-error').textContent = x.message; }
});
if (token) start();
