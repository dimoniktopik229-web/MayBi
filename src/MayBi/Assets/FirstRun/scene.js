/* MayBi first run, the page of the approved prototype, version 7. It lies as a clear layer over the live desk: the question, its drops
   and Spark are drawn here, everything else on the screen is real. A panel is drawn here only while it flies: a still of the real one
   covers it, the glass takes over, moves to the new place, and the real panel stands there already when the glass fades.
   Colour never floods the screen: beads carry it into every panel. */
(function () {
'use strict';
/* what MayBi tells the page: the programs of this PC, its desk, its hardware (host.js) */
const HOST = window.MB_HOST || {}, send = (type, data) => { const w = window.chrome && window.chrome.webview; if (w) w.postMessage(Object.assign({ type }, data)); };
const frames = n => new Promise(ok => { const f = () => n-- > 0 ? requestAnimationFrame(f) : ok(); f(); });
const $ = s => document.querySelector(s), $$ = s => document.querySelectorAll(s), el = (c, h, t) => { const e = document.createElement(t || 'div'); if (c) e.className = c; if (h != null) e.innerHTML = h; return e; };
const ic = (n, s) => { const g = MB_ICONS[n]; return `<svg class="i" viewBox="0 0 ${g[0]} ${g[0]}" width="${s || 24}" height="${s || 24}" aria-hidden="true"><path d="${g[1]}"/></svg>`; };
const clamp = (v, a, b) => v < a ? a : v > b ? b : v, mix = (a, b, t) => a + (b - a) * t, ease = t => t < .5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2;
const esc = t => String(t).replace(/[&<>"]/g, c => '&#' + c.charCodeAt(0) + ';');
const hex = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16) / 255);
const now = () => { const d = new Date(); return d.getHours() + ':' + ('0' + d.getMinutes()).slice(-2); };

/* ---------- choices ---------- */
const LOOKS = {
  wall:  { name: 'По обоям', t: [.13, .15, .17, .34], m: [.98, .93, 1.15, 1.35], d: [[.40, .46, .50], .30] },
  warm:  { name: 'Тёплое', t: [.40, .285, .215, .62], m: [.92, .88, .95, 1.1], d: [[.60, .42, .31], .84] },
  graph: { name: 'Графит', t: [.165, .185, .215, .84], m: [.9, .9, .7, 1], d: [[.29, .32, .37], .90] },
  black: { name: 'Чёрное', t: [.022, .022, .030, .94], m: [.8, 1, .62, .9], d: [[.022, .022, .030], .94] },
  white: { name: 'Белое', t: [.955, .948, .935, .95], m: [1.1, 1, .8, 1], light: 1, d: [[.955, .948, .935], .92] },
  win:   { name: 'Как в Windows', d: [[.35, .36, .40], .78] }
};
{ const l = matchMedia('(prefers-color-scheme: light)').matches, b = l ? LOOKS.white : LOOKS.black; Object.assign(LOOKS.win, { t: b.t, m: b.m, light: l }); }
const ACC = [['#F2A07C', 'Персик'], ['#D9CCFF', 'Сирень'], ['#9FD3FF', 'Небо'], ['#8FE3C0', 'Мята'], ['#F1DBAD', 'Песок'], ['#FF9DB5', 'Роза']];
const FIN = { caps: ['Наш', 'Две капсулы рядом с островом.'], line: ['Полоса', 'Прозрачная: только значки и текст поверх обоев.'], wings: ['Крылья', 'Растут из острова и раскрываются под мышью.'], plates: ['Сборная', 'Две плашки у краёв. Значки потом можно переставить.'], win: ['Windows', 'Обычная панель задач внизу, как сейчас.'], none: ['Без него', 'Сверху только остров, внизу док.'] };
const DESK = [['dock', 'Док'], ['stage', 'Окна сбоку'], ['note', 'Заметка'], ['corner', 'Углы']];
const PLACE = { corner: ['В углу', 'corner1', 'Значок в углу, Пуск вырастает прямо из угла.'], dock: ['В доке', 'dock', 'Стоит первым в доке и открывается широким.'], finder: ['В финдере', 'finder', 'Стоит на финдере и открывается под ним.'], side: ['Сбоку', 'side', 'Ручка на краю экрана, Пуск выезжает сбоку. Тяните её вдоль края.'] };
// Windows Start: its icon stands where MayBi Start's would; Windows itself opens the window only at the left or in the middle
const PLACEW = { corner: 'Значок Windows стоит в углу экрана.', dock: 'Значок Windows стоит первым в доке.', finder: 'Значок Windows стоит на финдере.', side: 'Значок на краю, его можно тянуть.' };
const ALIGN = { keep: 'Пуск откроется где обычно.', left: 'Пуск откроется слева внизу.', mid: 'Пуск откроется внизу посередине.' };
const winLeft = () => S.ver === 'win' && S.walign === 'left', pnote = k => S.ver === 'win' ? PLACEW[k] : PLACE[k][2];
const WIN = [['winkey', 'Клавиша Win', 'keyboard'], ['vol', 'Громкость', 'vol'], ['notif', 'Уведомления', 'bell'], ['run', 'Выполнить', 'run'], ['menu', 'Меню стола', 'menu']];
// three Windows things have a choice of their own; 0 means Windows keeps it
const SUB = {
  notif: { win: ['Windows', 'Справа внизу, как сейчас.'], isl: ['В острове', 'Остров раскроется и покажет сообщение.'], card: ['Карточкой', 'Отдельная карточка под островом.'] },
  run: { win: ['Windows', 'Обычное окно Windows.'], mb: ['Окно MayBi', 'Подсказки по мере ввода, цвет из вашей темы.'], mod: ['Из мода', 'Недавние команды и три вида окна.'] },
  menu: { win: ['Windows', 'Обычное меню Windows.'], classic: ['Тёмное', 'Меню MayBi, сплошной тёмный фон.'], glass: ['Стеклянное', 'Меню MayBi, сквозь него видно обои.'] }
};
const pv = id => { const v = S.step === id && S.subPrev || S.win[id] || 'win'; return v === 'win' ? 0 : v; };
const LIFE = [['music', 'Музыка'], ['chat', 'Сообщения'], ['sun', 'Погода'], ['focus', 'Фокус'], ['down', 'Загрузки'], ['clip', 'Буфер']];
const AIR = [['snow', 'Снег', 0], ['rain', 'Дождь', 1], ['flower', 'Сакура', 2], ['leaf', 'Листья', 3], ['fire', 'Светлячки', 4], ['glow', 'Рамка']];
// the three steps of the slider «Красота или скорость» are MayBi's own (SettingsPerformanceCards.Mix): glass, animation ms, ambient light, wallpaper frames
const SPEED = [
  { name: 'Красиво', rate: 1, fps: 60, f: ['Есть', 'Обычные', 'Движется', '60 кадров'] },
  { name: 'Поровну', rate: 1.9, fps: 30, f: ['Есть', 'Короче', 'Без движения', '30 кадров'] },
  { name: 'Быстро', rate: 1, fps: 15, f: ['Нет', 'Нет', 'Без движения', '15 кадров'] }
];
const PC = HOST.pc || { text: '', best: 0 };
const AI = { chat: ['Чат', 'chat', 'Сервис или модель подключите потом, в настройках.'], voice: ['Голос', 'mic', 'Сервис и микрофон подключите потом, в настройках.'], off: ['Не нужен', 'hc_None', 'Включить его можно в любой момент в настройках.'] };
const STEPS = ['look', 'fin', 'desk', 'start', 'win', 'life', 'air', 'speed', 'ai'];
const DOCK = (HOST.apps || []).slice(0, 6);
const HC = { Start: 'Пуск', TaskView: 'Все окна', Library: 'Библиотека', ShowDesktop: 'Рабочий стол', Note: 'Новая заметка', Assistant: 'May Ai', Media: 'Пауза и музыка', Screenshot: 'Снимок области', Notifications: 'Уведомления', QuickSettings: 'Быстрые настройки', Lock: 'Блокировка', None: 'Выключено' };
const SPOTS = { tl: [0, 0], tr: [1, 0], bl: [0, 1], br: [1, 1], l: [0, .5], r: [1, .5] };
const spotAt = k => [SPOTS[k][0] * W, SPOTS[k][1] * H], midSpot = k => k.length === 1;
const spotOk = k => !(k.length === 1 && !isBar() && S.edge === (k === 'l' ? 'left' : 'right'));
const hotSpot = () => S.on.corner && Object.keys(SPOTS).find(k => S.hc[k] === 'Start') || null;

let calmUser = false, gl, W = 1920, H = 1080, U = 1, Z = 1, T = 0, S, ev = [], calm = false, mouse = [0, 0], ptr = null, cap = 1.6, nar = false, drag = null;
const V = {}, sp = {}, dom = {}, coarse = () => matchMedia('(hover:none)').matches;
/* ---------- springs ---------- */
function spring(x, w, z) { return { x, v: 0, to: x, w: w || 12, z: z || .8 }; }
function shape(n, o) { o = o || {}; return sp[n] = { n, x: spring(W / 2, o.w, o.z), y: spring(-40, o.w, o.z), w: spring(0, o.w, o.z), h: spring(0, o.w, o.z), r: spring(18, 12, 1), k: spring(8, 9, 1), wob: spring(0, 3.2, 1), sel: spring(0, 14, 1), own: spring(0, 7, 1), tint: [0, 0, 0, 0], f: null, ox: 0, ow: 0, oy: 0, oh: 0 }; }
function aim(n, o) { const s = sp[n]; for (const k in o) { s[k].to = o[k]; if (calm) { s[k].x = o[k]; s[k].v = 0; } } }
function put(n, o) { const s = sp[n]; for (const k in o) { s[k].x = s[k].to = o[k]; s[k].v = 0; } }
const after = (d, f, tag) => calm ? (d > 1.4 ? ev.push({ t: T + d * .5, f, tag }) : f()) : ev.push({ t: T + d, f, tag });
const drop = tag => ev = ev.filter(e => e.tag !== tag);
const DROPS = ['d0', 'd1', 'd2', 'd3', 'd4', 'd5', 'p0', 'p1', 'p2'];
const SHAPES = ['isl', 'finL', 'finR', 'dock', 'start', 'note', 'ctl', 'ctr', 'cbl', 'cbr', 'cl', 'cr', 'tip', 'fall', 'd0', 'd1', 'd2', 'd3', 'd4', 'd5', 'p0', 'p1', 'p2', 'b0', 'b1', 'b2', 'b3', 'b4', 'b5'];

function reset() {
  ev = []; S = { step: 'none', open: false, look: 'wall', from: 'wall', to: 'wall', acc: ACC[0][0], fin: 'caps', finPrev: null, on: { dock: false, stage: false, note: false, corner: false }, ver: 'mb', walign: 'keep', speed: PC.best, ai: HOST.ai || 'off', aiPrev: null, solo: false, place: 'corner', corner: 'br', side: null, win: { winkey: 1, vol: 1, notif: 0, run: 0, menu: 0 }, nlook: 'glow', rlook: 'classic', subPrev: null, placePrev: null, order: LIFE.map(d => d[0]), ld: null, showW: 'winkey', popup: null, life: { music: 1, chat: 1, sun: 1, focus: 0, down: 1, clip: 0 }, show: 'music', edge: 'bottom', wall: HOST.we ? 'we' : 'mb', fx: null, fxPrev: null, glow: false, setup: false, hat: 0, off: true, bare: true, drops: [], pills: [], hov: null, demo: null, spot: 'tl', hc: { tl: 'TaskView', tr: 'Library', bl: 'None', br: 'ShowDesktop', l: 'None', r: 'None' }, low: 0 };
  V.theme = V.early = null; V.rings = {}; still();
  SHAPES.forEach(n => shape(n, /^[dpb]\d/.test(n) ? { w: 13, z: .62 } : n === 'isl' ? { w: 13, z: .74 } : n === 'dock' ? { w: 9, z: .74 } : n.startsWith('fin') ? { w: 10, z: .80 } : { w: 11, z: .76 }));
  sp.dock.tint = [.10, .105, .12, .86]; put('isl', { x: W / 2, y: -30, w: 30, h: 40, r: 16, k: 26 });
  for (const k in SPOTS) { const [x, y] = spotAt(k); put('c' + k, { x, y, w: 0, h: 0, r: 20, k: 20 }); }
  for (const k of PANELS) sp['s_' + k] = spring(0, 26, 1); sp.s_isl = spring(1, 26, 1);
  sp.flat = spring(0, 7, 1); sp.dim = spring(0, 4, 1); sp.px = spring(0, 4, 1); sp.py = spring(0, 4, 1); sp.date = spring(1, 9, 1); sp.pic = spring(1, 11, 1); sp.zoom = spring(Z, 9, 1);
  sp.clk = { x: spring(0, 9, .86), y: spring(0, 9, .86), s: spring(1, 10, .86) }; sp.logo = { x: spring(0, 9, .86), y: spring(0, 9, .86), s: spring(26, 10, .86) };
  for (let i = 0; i < ICONS; i++) sp['i' + i] = { x: spring(W / 2, 10, .76), y: spring(H - 24, 10, .76), s: spring(0, 11, .76) };
  Object.assign(spark, { x: W / 2, y: -60, vy: 0, vx: 0, mode: 'hidden', face: 1, scale: 1, walk: 0, happy: 0, wave: 0, land: 0, look: 0, top: null, hop: null, crouch: 0 });
  dom.pane = null; Object.values(dom.panes).forEach(p => p.classList.remove('on')); popups(); layout(true); paintChoices(); accent();
}

/* ---------- the real panels ---------- */
const GROUP = { finL: 'fin', finR: 'fin', dock: 'dock', start: 'start', note: 'note' }, PANELS = Object.keys(GROUP), ICONS = 26;
// real: where the panels stand, as MayBi told last; want/applied: the chosen desk and the one that is in place; still: a panel waits under its still
const live = { id: 0, wait: {}, real: {}, known: {}, icons: {}, faces: {}, desk: null, applied: '', key: '', at: 0, busy: false, sync: true, still: false, held: new Set(), until: [], shots: [], wave: null, w: null };
const ask = (type, data) => new Promise(ok => { const id = ++live.id; const from = performance.now(); live.wait[id] = a => { if (HOST.perf) { const q = perf['wait ' + type] || (perf['wait ' + type] = { n: 0, sum: 0, max: 0, slow: 0 }), ms = performance.now() - from; q.n++; q.sum += ms; q.max = Math.max(q.max, ms); } ok(a); }; send(type, Object.assign({ id, groups: [] }, data)); setTimeout(() => { if (live.wait[id]) { delete live.wait[id]; ok({}); } }, 9000); });
const box = a => a && { x: (a[0] + a[2] / 2) * W, y: (a[1] + a[3] / 2) * H, w: a[2] * W, h: a[3] * H };
const until = (c, max) => new Promise(ok => live.until.push({ c, end: T + max, ok }));
function told(type, m) {
  if (type === 'answer') { const ok = live.wait[m.id]; delete live.wait[m.id]; if (ok) ok(m.answer || {}); }
  else if (type === 'mouse') { ptr = [m.x * W, m.y * H]; mouse = [m.x * 2 - 1, m.y * 2 - 1]; if (drag) pulling(m.end); if (m.outside) for (const n of DROPS) if (sp[n].hot) dom[n].hot(false); }
  else if (type === 'drag') pull(m.kind);
  else if (type === 'feed') { if (!m.on) feed.to = 0; }
  else if (type === 'finished') { V.over = true; send('dim', { to: 0 }); dom.stage.classList.add('bye'); setTimeout(() => send('gone'), calm ? 30 : 340); }
}
// while the corners are chosen, Start steps out of its corner
const aside = () => S.step === 'corners' && hasLogo() && !isBar() && place() === 'corner' ? (S.corner[1] === 'r' ? -180 : 180) * Z : 0;
// the desk as it should stand now: the choices, what the mouse points at, and what the falling drop is about to bring
function wanted() {
  const d = Object.assign(deskNow(), { bare: S.bare || S.off }); d.on = { ...S.on };
  if (S.finPrev) { d.on.dock = S.finPrev !== 'win' && (S.fin === 'win' || S.on.dock); d.fin = S.finPrev; } if (S.placePrev) d.place = S.placePrev;
  if (S.fxPrev === 'glow') d.glow = true; else if (S.fxPrev) d.fx = S.fxPrev; else if (S.step === 'speed' && !S.fx) d.fx = 'snow'; if (aside()) d.aside = 1; if (drag && drag.k === 'start') d.drag = 1; return Object.assign(d, V.early);
}
const onBar = d => !d || d.bare || d.fin === 'win' || !d.on.dock;
function changed(a, b) {
  const g = new Set(), ne = k => JSON.stringify(a[k]) !== JSON.stringify(b[k]); if (!a) a = { ...b, bare: true };
  if (a.bare && b.bare) return g; if (a.bare !== b.bare) { for (const k of ['fin', 'dock', 'start', 'note']) g.add(k); return g; }
  if (ne('fin')) g.add('fin'); if (ne('aside') || ne('drag')) g.add('start'); if (onBar(a) !== onBar(b) || ne('edge')) { g.add('dock'); g.add('start'); }
  if (ne('place') || ne('corner') || ne('side') || ne('hc') || ne('ver') || a.on.corner !== b.on.corner || g.has('fin') && (a.place === 'finder' || b.place === 'finder')) { const w = [a.place, b.place]; if (ne('hc') && !(Object.values(a.hc).includes('Start') || Object.values(b.hc).includes('Start')) && !ne('place')) ; else { g.add('start'); if (w.includes('dock')) g.add('dock'); if (w.includes('finder')) g.add('fin'); } }
  if (a.on.note !== b.on.note) g.add('note'); return g;
}
/* one change of the desk from start to end; what is chosen meanwhile is taken up on the way, without a stop */
async function change() {
  live.busy = true;
  for (;;) {
    const want = wanted(), key = JSON.stringify(want), last = live.desk, g = changed(last, want), from = onBar(last), to = onBar(want), fly = live.held.size > 0 || g.size > 0;
    const fresh = [...g].filter(k => !live.held.has(k)), wave = live.wave && !fly, bar = g.has('dock') && from && !live.held.has('dock');
    if (g.has('start') || g.has('dock')) send('start', { open: false });
    if (fresh.length) {
      const a = await ask('snap', { groups: bar ? [...fresh, 'bar'] : fresh }); live.still = true; live.sync = false; if (bar) { learn(a.real); seed(); await barIn(a.shots); } else if (fresh.includes('dock')) await pictures(a.real); take(a.real || {}, fresh, last);
      await cover((a.shots || []).filter(q => q.g !== 'bar')); await ask('hold', { groups: bar ? [...fresh, 'bar'] : fresh }); fresh.forEach(k => live.held.add(k)); live.still = false; uncover(); layout();
    } else if (wave) { const a = await ask('snap', { groups: ['fin', 'dock', 'start', 'note', 'stage'] }); learn(a.real); layout(); await cover(a.shots || [], true); }
    // Windows brings its taskbar back at once, so the drawn one has to lie there first
    if (to && !from) await until(() => !onBar(wanted()) || isBar() && Math.abs(sp.dock.w.x - sp.dock.w.to) < 6 && Math.abs(sp.dock.y.x - sp.dock.y.to) < 1.5 && sp.pic.x > .97, 2.5);
    if (to && !from && !onBar(wanted())) continue;
    const mine = d => JSON.stringify({ ...d, aside: 0, drag: 0 }), b = last && mine(last) === mine(want) ? { real: live.real } : await ask('apply', { groups: [...live.held], desk: want, bare: !!want.bare }); live.desk = want; live.applied = key; live.sync = JSON.stringify(wanted()) === key;
    if (to && !from && live.bar) for (let i = 0; i < 25 && !(b.real && b.real.bar); i++) { await new Promise(ok => setTimeout(ok, 60)); b.real = (await ask('snap', {})).real; }
    await pictures(b.real, from); learn(b.real); layout(); if (wave && live.wave) live.wave.ready = true; else if (live.wave) live.wave = null;
    if (JSON.stringify(wanted()) !== key) continue;
    if (live.held.size) {
      await until(() => JSON.stringify(wanted()) !== key || rest(), 3.2); if (JSON.stringify(wanted()) !== key) continue;
      // a program may have opened or closed on the way; the drawn panel goes to the new place before the real one is shown
      for (let i = 0; i < 2 && moved((await ask('hold', { groups: [] })).real); i++) { const r = (await ask('snap', {})).real; await pictures(r); learn(r); layout(); await until(rest, 1.2); }
      if (JSON.stringify(wanted()) !== key) continue;
      const go = [...live.held].filter(k => k !== 'start' || !want.aside && !want.drag); if (go.length) await ask('release', { groups: go }); for (const k of go) live.held.delete(k); for (const k of PANELS) if (go.includes(GROUP[k])) { sp['s_' + k].to = 0; if (calm) sp['s_' + k].x = 0; }
    }
    break;
  }
  live.busy = false;
}
const moved = r => r && (['dock', 'start', 'note'].some(k => live.held.has(k) && (!r[k] !== !live.real[k] || r[k] && r[k].some((v, i) => Math.abs(v - live.real[k][i]) * (i % 2 ? H : W) > 1.5))) || live.held.has('dock') && (r.icons || []).length !== (live.real.icons || []).length);
const near = (o, ks, d) => ks.every(k => Math.abs(o[k].x - o[k].to) < d && Math.abs(o[k].v) < d * 14);
const rest = () => !sp.fall.fly && !ev.some(e => /^ico/.test(e.tag || '')) && !V.early && !S.noteFly && PANELS.every(k => sp['s_' + k].to < .5 || near(sp[k], ['x', 'y', 'w', 'h'], .6)) && (sp.s_dock.to < .5 || Object.values(live.icons).every(q => near(sp['i' + q.i], ['x', 'y', 's'], .6))) && near(sp.logo, ['x', 'y', 's'], .7) && Math.abs(sp.pic.x - sp.pic.to) < .02;
// the drawn panels take the places of the real ones, unseen under the stills
function take(real, fresh, last) {
  live.sync = false; learn(real);
  for (const k of PANELS) { if (!fresh.includes(GROUP[k])) continue; const b = k === 'dock' && onBar(last) ? box(real.bar) || barBox() : box(real[k]), s = sp[k];
    if (b && !(k.startsWith('fin') && last && last.fin === 'line')) { const t = formed(k, b, last && !last.bare ? last.fin : 'none', k === 'dock' && onBar(last)); put(k, t); } else if (k !== 'note' || !S.noteFly) put(k, home(k));
    const q = live.faces[k]; if (q) Object.assign(q, { old: true, t: 1e9, dx: b ? b.x - s.x.x : 0, dy: b ? b.y - s.y.x : 0 }); sp['s_' + k].x = sp['s_' + k].to = 1; sp['s_' + k].v = 0; }
  if (fresh.includes('dock')) { const bar = onBar(last); sp.pic.x = sp.pic.to = sp.date.x = sp.date.to = bar ? 1 : 0; for (const n in live.icons) { const q = live.icons[n], o = sp['i' + q.i], a = bar ? button(q.n) : q.at && box(q.at), t = a ? { x: a.x, y: a.y, s: bar ? Math.min(a.w, a.h) * .55 : a.w } : { x: sp.dock.x.x, y: sp.dock.y.x, s: 0 }; for (const k in t) { o[k].x = o[k].to = t[k]; o[k].v = 0; } } }
  const l = startNow(last); if (l) for (const k in l) { sp.logo[k].x = sp.logo[k].to = l[k]; sp.logo[k].v = 0; }
}
const button = n => { const q = (live.real.buttons || []).find(b => b.n.toLowerCase().startsWith(n.toLowerCase())); return q && box(q.at); };
// a taskbar that hides itself is not there: its glass waits under the edge of the screen
const barBox = () => box(live.bar) || { x: W / 2, y: H + 26, w: W, h: 48 };
function startNow(d) { if (onBar(d)) { const b = button('start'); return b && { x: b.x, y: b.y, s: Math.min(b.w, b.h) * .55 }; } const q = (live.real.icons || []).find(i => i.k === 'start'), b = q && box(q.at); return b && { x: b.x, y: b.y, s: b.w }; }
// with no taskbar in sight its programs rise from under the edge together with the glass
function under() { const l = ['start', ...(HOST.apps || []).filter(a => a.pin !== false).map(a => a.name)].slice(0, ICONS); return l.map((n, i) => ({ n, at: [.5 + ((i - l.length / 2) * 46) / W, 1 + 4 / H, 44 / W, 44 / H] })); }
// what MayBi told about the places is kept for the next time; panels beside the island are kept by their distance to it
function learn(real) {
  if (!real) return; if (real.bar) live.bar = real.bar; if (!(real.buttons || []).length && live.real.buttons) real.buttons = live.real.buttons; if (!live.bar && !(real.buttons || []).length) real.buttons = under(); live.real = real; real.iw = live.w || (real.isl ? real.isl[2] * W : sp.isl.w.to);
}
// small pictures that fly with the glass: the icons of the dock, the words of the finder, the note
async function pictures(real, from) {
  if (!real) return; const list = [], get = src => { const i = new Image(); i.src = src; list.push(i.decode().catch(() => { })); return i; };
  const ics = (real.icons || []).filter(q => q.k !== 'start' && (q.pic || live.icons[q.k] || seeded(q.n))), st = (real.icons || []).find(q => q.k === 'start' && q.pic), set = [];
  for (const q of ics) { if (q.pic) get(q.pic); set.push(q); } if (st) get(st.pic); for (const k of ['finL', 'finR', 'note']) if (real.faces && real.faces[k]) get(real.faces[k]); await Promise.all(list);
  const keep = {}; for (const q of set) { let o = live.icons[q.k] || live.icons[seeded(q.n)]; if (!o) { const used = new Set([...Object.values(live.icons), ...Object.values(keep)].map(a => a.i)); let i = 0; while (used.has(i)) i++; if (i >= ICONS) continue; o = { i }; const b = from && button(q.n), p = sp['i' + i], t = b ? { x: b.x, y: b.y, s: Math.min(b.w, b.h) * .55 } : { x: sp.dock.x.x, y: sp.dock.y.x, s: 0 }; for (const k in t) { p[k].x = p[k].to = t[k]; p[k].v = 0; } } o.n = q.n; o.at = q.at; keep[q.k] = o; const im = dom['i' + o.i]; if (q.pic && im.src !== q.pic) im.src = q.pic; }
  if (set.length) { for (const k in live.icons) if (!Object.values(keep).includes(live.icons[k])) { drop('ico' + live.icons[k].i); sp['i' + live.icons[k].i].s.to = 0; } live.icons = keep; } if (V.shot) { gl.picture(V.shot, empty(V.shot, ['start', ...set.map(q => q.n)])); V.shot = null; } if (st) { dom.logo.lastChild.src = st.pic; V.logo = true; }
  for (const k of ['finL', 'finR', 'note']) { const f = real.faces && real.faces[k], b = box(real[k]), e = dom[k].firstChild; if (!f || !b) continue; e.src = f; e.style.width = b.w + 'px'; e.style.height = b.h + 'px'; live.faces[k] = { t: T }; }
}
// stills of the panels, laid over them before anything moves
async function cover(list, wave) {
  const jobs = [];
  const im = list.map(q => { const i = new Image(); i.src = q.pic; i.className = 'shot'; const b = box(q.at), c = sp.isl.w.x / 2, l = b.x - b.w / 2; i.style.cssText = `left:${q.at[0] * W}px;top:${q.at[1] * H}px;width:${b.w}px;height:${b.h}px`; const a = box(live.real[q.g]) || b, al = a.x - a.w / 2, at = a.y - a.h / 2, cut = [at - b.y + b.h / 2, b.x + b.w / 2 - Math.min(al + a.w, q.g === 'finL' ? W / 2 - c : W), b.y + b.h / 2 - at - a.h, Math.max(al, q.g === 'finR' ? W / 2 + c : 0) - l], rr = q.g === 'stage' ? 0 : (formed(q.g, a, fin()).r * .8).toFixed(1); i.style.clipPath = `inset(${cut.map(v => v.toFixed(2) + 'px').join(' ')} round ${at < 3 ? `0 0 ${rr}px ${rr}px` : rr + 'px'})`; jobs.push(i.decode().catch(() => { })); return { g: q.g, i, b }; });
  await Promise.all(jobs); for (const q of im) { dom.shots.append(q.i); if (!wave) live.shots.push(q); } if (wave) { if (live.wave) live.wave.shots = im; else im.forEach(q => q.i.remove()); } await frames(2);
}
// the taskbar lies in the glass before the drawn one is seen; its icons stay on it until they can fly as pictures
async function barIn(all) {
  const q = (all || []).find(q => q.g === 'bar'), i = new Image(); V.shot = null; if (!q) return; i.src = q.pic; try { await i.decode(); } catch { return; } V.pic = box(q.at); V.shot = i; gl.picture(i, empty(i, ['start', ...Object.values(live.icons).map(q => q.n)]));
}
// MayBi needs a moment to make its dock; the programs on the taskbar are known before, so they fly at once and get the look of the dock on the way
function seed() {
  if (Object.keys(live.icons).length) return; (HOST.apps || []).filter(a => a.pin !== false && button(a.name)).slice(0, ICONS).forEach((a, i) => { live.icons['app:' + a.name] = { i, n: a.name }; dom['i' + i].src = a.icon; });
}
const seeded = n => Object.keys(live.icons).find(k => k.startsWith('app:') && k.slice(4).toLowerCase() === (n || '').toLowerCase());
// the taskbar without its icons: each place is filled with the bar beside it
function empty(i, names) {
  const c = document.createElement('canvas'), x = c.getContext('2d'), b = V.pic, k = i.width / b.w; c.width = i.width; c.height = i.height; x.drawImage(i, 0, 0);
  const l = names.map(button).filter(Boolean).map(a => [Math.round((a.x - a.w / 2 - b.x + b.w / 2) * k), Math.round(a.w * k)]).sort((a, q) => a[0] - q[0]); const from = Math.max(0, (l[0] || [4])[0] - 3); for (const [a, w] of l) x.drawImage(i, from, 0, 1, i.height, a - 1, 0, w + 2, i.height); return c;
}
function uncover() { for (const k in live.faces) if (live.faces[k].old) live.faces[k].t = T; const l = live.shots; live.shots = []; l.forEach(q => q.i.classList.add('out')); setTimeout(() => l.forEach(q => q.i.remove()), 260); }
/* while an open window lies under the glass, the glass bends what the screen shows. MayBi starts it; the pictures go from the screen to
   the graphics card and nowhere else. If the page gets slower by it, it ends for good and the still of the desk stays */
const feed = { a: 0, to: 0, video: null, at: null, slow: 0, off: false };
async function watchScreen(at) {
  if (calm) return 'calm'; if (feed.off) return 'off'; feed.to = 1; if (feed.video) return 'on'; feed.slow = 0;
  try {
    const s = await navigator.mediaDevices.getDisplayMedia({ audio: false, video: { frameRate: { ideal: 30, max: 30 }, cursor: 'never' } }), v = feed.video = document.createElement('video'); v.muted = true; v.srcObject = s; await v.play();
    // the picture may hold all screens side by side
    const wide = Math.abs(v.videoWidth / v.videoHeight - W / H) > .02; feed.at = wide ? at : [0, 0, 1, 1];
    const next = () => { if (feed.video !== v) return; feed.fresh = true; v.requestVideoFrameCallback(next); }; v.requestVideoFrameCallback(next); return v.videoWidth + 'x' + v.videoHeight;
  } catch (e) { feed.off = true; feed.to = 0; return String(e); }
}
function unwatch() { const v = feed.video; feed.video = null; if (v && v.srcObject) v.srcObject.getTracks().forEach(t => t.stop()); }
function bend(dt) {
  if (!feed.video || !feed.at) return; const a = feed.a; feed.a = clamp(a + (feed.to ? dt : -dt) / .3, 0, 1);
  if (dt > .025) { if (++feed.slow > 14) { feed.off = true; feed.to = 0; send('note', { text: 'The screen in the glass was too slow' }); } } else feed.slow = Math.max(0, feed.slow - .12);
  if (feed.fresh || feed.a !== a) { gl.feed(feed.fresh ? feed.video : null, feed.at, feed.a); feed.fresh = false; } if (!feed.to && feed.a === 0) { unwatch(); feed.at = null; send('fed', {}); }
}
/* ---------- where everything stands ---------- */
const isBar = () => S.finPrev ? S.finPrev === 'win' || S.fin !== 'win' && !S.on.dock : !S.on.dock, fin = () => { const f = S.bare || S.off ? 'none' : S.finPrev || S.fin; return f === 'win' ? 'none' : f; }, strip = f => f === 'line' || f === 'wings' || f === 'plates', hung = () => fin() === 'caps' || fin() === 'wings';
const hasLogo = () => !hotSpot();
const place = () => { const p = S.placePrev || S.place; return p === 'finder' && !strip(fin()) ? 'corner' : p; };
const sideHome = () => !isBar() && S.edge === 'right' ? [0, S.on.stage ? .91 : .62] : S.on.stage || S.on.corner && S.hc.r !== 'None' ? [1, .29] : [1, .5];
const SIZE = { hello: [500, 148, 0, 152], look: [560, 146, 0, 146], fin: [560, 116, 0, 204], desk: [560, 146, 0, 156], corners: [640, 256, 0, 312], start: [560, 172, 0, 190], startw: [560, 226, 0, 250], win: [560, 256, 0, 276], notif: [560, 282, 0, 282], run: [560, 172, 0, 190], menu: [560, 116, 0, 130], life: [560, 256, 0, 276], air: [600, 186, 0, 216], speed: [600, 268, 0, 318], ai: [560, 262, 0, 276], done: [500, 140, 0, 160], back: [420, 112, 0, 128] };
const islSize = () => { const z = S.open && SIZE[S.step === 'start' && S.ver === 'win' ? 'startw' : S.step] || null; if (!z) { const r = live.real.isl; return S.off ? [30, 0] : r ? [r[2] * W, (r[1] + r[3]) * H] : [232, 41]; } return nar ? [W - 20, z[3] || z[1]] : [z[0] * Z, z[1] * Z]; };
const keyOf = k => k === 'dock' ? [k, S.edge, hasLogo() && place() === 'dock'].join() : k === 'start' ? [k, place(), S.corner, S.side || '', hotSpot() || '', S.edge].join() : k === 'note' ? k : [k, fin(), hasLogo() && place() === 'finder'].join();
// does the panel stand on the chosen desk: told by MayBi once the desk is in place, before that by its rules
const has = k => { if (k === 'start' && drag && drag.k === k) return true; const r = k === 'dock' || (k === 'start' ? !isBar() && hasLogo() && (place() === 'corner' || place() === 'side') : k === 'note' ? S.on.note && !S.bare : fin() !== 'none'); return r && (!live.sync || !live.applied || k === 'dock' || !!live.real[k]); };
function where(k) {
  if (k === 'start' && drag && drag.k === k) return { x: drag.x, y: drag.y, w: 54, h: 54 };
  const iw = sp.isl.w.to / 2, L = W / 2 - iw, R = W / 2 + iw, b0 = live.sync && live.applied && box(live.real[k]); if (b0) { if (GROUP[k] === 'fin' && hung()) b0.off = k === 'finL' ? W / 2 - live.real.iw / 2 - b0.x : b0.x - W / 2 - live.real.iw / 2; live.known[keyOf(k)] = b0; }
  const q = live.known[keyOf(k)]; if (q) return q.off == null ? q : { ...q, x: k === 'finL' ? L - q.off : R + q.off };
  if (k === 'note') return { x: W - 132, y: 150, w: 216, h: 136 };
  if (k === 'dock') { const o = Object.keys(live.known).find(a => a.startsWith('dock')), b = o && live.known[o], n = Math.max(1, Object.keys(live.icons).length || DOCK.length), len = b ? Math.max(b.w, b.h) : n * 50 + 22, th = b ? Math.min(b.w, b.h) : 62; return S.edge === 'bottom' ? { x: W / 2, y: H - 12 - th / 2, w: len, h: th } : { x: S.edge === 'left' ? 12 + th / 2 : W - 12 - th / 2, y: H / 2, w: th, h: len }; }
  if (k === 'start') { const [x, y] = logoAt(); return { x, y, w: 54, h: 54 }; }
  const l = k === 'finL', f = fin(), w = f === 'caps' ? l ? 104 : 150 : l ? 190 : 170; if (f === 'caps') return { x: l ? L - 27 - w / 2 : R + 27 + w / 2, y: 20, w, h: 40 }; if (f === 'wings') return { x: l ? L - w / 2 : R + w / 2, y: 20, w, h: 41 }; return { x: l ? 12 + w / 2 : W - 12 - w / 2, y: f === 'line' ? 17 : 21, w, h: 30 };
}
// the shape that the glass takes over a panel: what hangs from an edge of the screen goes on behind it
function formed(k, b, f, bar) {
  if (k === 'dock') return bar ? { ...b, r: 0, k: 20, own: 1 } : { ...b, r: Math.min(24, Math.min(b.w, b.h) * .4), k: 12, own: 0 }; if (k === 'note') return { ...b, r: 22, k: 10 };
  const iw = sp.isl.w.to / 2, low = b.y + b.h / 2;
  if (k === 'start') { const l = b.x - b.w / 2 < 3, r = b.x + b.w / 2 > W - 3; return { x: b.x + (l ? -12 : r ? 12 : 0), y: b.y, w: b.w + (l || r ? 24 : 0), h: b.h, r: 18, k: l || r ? 30 : 10 }; }
  if (f === 'wings') { const a = k === 'finL' ? b.x - b.w / 2 : W / 2 + iw - 40, c = k === 'finL' ? W / 2 - iw + 40 : b.x + b.w / 2; return { x: (a + c) / 2, y: (low - 10) / 2, w: c - a, h: low + 10, r: 17, k: 12 }; }
  return b.y - b.h / 2 < 3 ? { x: b.x, y: (low - 20) / 2, w: b.w, h: low + 20, r: 17, k: 20 } : { ...b, r: Math.min(16, b.h / 2), k: 4 };
}
// where a panel that is not on the desk comes out of
function home(k) { const iw = sp.isl.w.to / 2; if (k === 'finL' || k === 'finR') return { x: W / 2 + (k === 'finL' ? 40 - iw : iw - 40), y: 0, w: 0, h: 0 }; if (k === 'note') return { w: 0, h: 0 }; const [x, y] = k === 'dock' ? [W / 2, H + 40] : logoAt(); return { x, y, w: 0, h: 0 }; }
function logoAt() {
  if (drag && drag.k === 'start') return [drag.x, drag.y, 30];
  if (isBar()) { const b = button('start'); return b ? [b.x, b.y, Math.min(b.w, b.h) * .55] : [W / 2 - 120, H - 24, 26]; } if (!hasLogo()) return [W / 2, H - 45, 0];
  const q = live.sync && live.applied && startNow(live.desk); if (q) return [q.x, q.y, q.s]; const p = place();
  if (p === 'dock') { const d = where('dock'), v = S.edge !== 'bottom', t = Math.min(d.w, d.h); return [v ? d.x : d.x - d.w / 2 + t / 2, v ? d.y - d.h / 2 + t / 2 : d.y, t * .7]; } if (p === 'finder') { const b = where('finL'); return [b.x - b.w / 2 + 17, b.y, 29]; }
  if (p === 'side') { const q = S.side || sideHome(), l = q[0] > 0; return [l ? W - 24 : 24, clamp(q[1] * H, 100, H - 100), 30]; } const c = S.corner; return [c[1] === 'r' ? W - 41 : 41, c[0] === 'b' ? H - 41 : 41, 30];
}
function layout(hard) {
  const f = hard ? put : aim, sf = (o, t) => { for (const k in t) { o[k].to = t[k]; if (hard || calm) { o[k].x = t[k]; o[k].v = 0; } } }, bar = isBar(), [iw, ih] = islSize(), L = W / 2 - iw / 2;
  f('isl', { x: W / 2, y: S.off ? -34 : ih / 2 - 10, w: iw, h: S.off ? 40 : ih + 20, r: ih > 60 ? 30 : 17, k: 26 }); sp.zoom.to = S.open ? Z : 1;
  if (!live.still) {
    const F = fin(); for (const k of ['finL', 'finR', 'start']) f(k, has(k) && !(F === 'line' && k !== 'start') ? formed(k, where(k), F) : home(k));
    if (aside()) f('start', { x: sp.start.x.to + aside() }); f('dock', bar ? formed('dock', barBox(), F, true) : formed('dock', where('dock'), F)); sp.pic.to = bar ? 1 : 0;
    if (!S.noteFly || hard || !S.on.note) f('note', has('note') ? formed('note', where('note')) : { w: 0, h: 0 });
    icons(hard, bar); const at = logoAt(); sf(sp.logo, { x: at[0] + aside(), y: at[1], s: at[2] }); sf({ a: sp.date }, { a: bar ? 1 : 0 });
  }
  const z = S.open ? Z : 1, hov = S.hov || S.demo; sf(sp.clk, { x: L + 20 * z, y: 20 * z, s: z });
  const cs = S.step === 'corners';
  for (const k in SPOTS) { const n = 'c' + k, [x, y] = spotAt(k), liv = S.hc[k] !== 'None', on = S.on.corner && spotOk(k), rad = !on ? 0 : cs ? (S.spot === k || hov === n ? 58 : liv ? 48 : 36) * Z : liv && hov === 'corner' ? 50 : 0; f(n, { x, y, w: rad * 2, h: rad * 2, r: rad, k: rad ? 22 : 6, sel: cs && S.spot === k ? 1 : 0 }); }
  sp.flat.to = S.speed === 2 ? 1 : 0; if (hard) sp.flat.x = sp.flat.to; drops(hard); sp.dim.to = S.open ? 1 : 0;
}
function icons(hard, bar) {
  const d = bar ? barBox() : where('dock'), ok = live.sync && live.applied, old = live.desk && !onBar(live.desk) && live.dbox, v = S.edge !== 'bottom'; if (ok && !bar) live.dbox = { ...d, v };
  Object.values(live.icons).forEach((q, i) => { const o = sp['i' + q.i]; let t; if (bar) { const b = button(q.n); t = b ? { x: b.x, y: b.y, s: Math.min(b.w, b.h) * .55 } : { x: o.x.to, y: d.y, s: 0 }; } else { const b = box(q.at); if (!b) { const n = Object.keys(live.icons).length, off = (i - (n - 1) / 2) * 50; t = { x: v ? d.x : d.x + off, y: v ? d.y + off : d.y, s: 46 }; } else if (ok || !old) t = { x: b.x, y: b.y, s: b.w }; else { const off = old.v ? b.y - old.y : b.x - old.x; t = { x: v ? d.x : d.x + off, y: v ? d.y + off : d.y, s: b.w }; } } stagger(o, t, hard, q.i, i); });
}
function stagger(o, t, hard, n, i) { const tag = 'ico' + n, set = () => { for (const k in t) o[k].to = t[k]; }; if (near({ a: { x: o.x.to, to: t.x, v: 0 }, b: { x: o.y.to, to: t.y, v: 0 } }, ['a', 'b'], .5) && o.s.to === t.s) return; drop(tag); if (hard || calm) { for (const k in t) { o[k].x = o[k].to = t[k]; o[k].v = 0; } } else after(i * .028, set, tag); }
/* ---------- drops and buttons under the island ---------- */
function rows() { const k = S.drops.length, n = nar ? k === 4 ? 2 : 3 : 6, w = nar ? k === 4 ? 150 : 114 : 92, h = nar ? 80 : 88, g = nar ? 10 : 13; return { n, w: w * Z, h: h * Z, g: g * Z, bw: w, bh: h }; }
function drops(hard) {
  const f = hard ? put : aim, [iw, ih] = islSize(), q = rows(), k = S.drops.length, hold = S.hold; let y = ih + 24 * Z;
  for (let i = 0; i < 6; i++) { const n = 'd' + i; if (i < k && !hold) { if (sp[n].gone) continue; const r = Math.floor(i / q.n), c = i % q.n, near = sp[n].hot || i > 0 && sp['d' + (i - 1)].hot; if (S.ld && S.ld.i === i) { f(n, { x: S.ld.x, y: S.ld.y, w: q.w * 1.1, h: q.h * 1.1, r: 31 * Z, k: 34 }); continue; } const inrow = Math.min(q.n, k - r * q.n), big = sp[n].hot ? 1.07 : 1; f(n, { x: W / 2 + (c - (inrow - 1) / 2) * (q.w + q.g), y: y + q.h / 2 + r * (q.h + q.g), w: q.w * big, h: q.h * big, r: 29 * Z, k: near ? 26 : 9 }); } else f(n, { x: sp[n].x.to, y: ih - 24, w: 0, h: 0, k: 34 }); }
  y += k ? Math.ceil(k / q.n) * (q.h + q.g) + 8 * Z : 2;
  const ps = hold ? [] : S.pills, vertical = nar && ps.length > 2, gp = 12 * Z, tw = ps.reduce((a, p) => a + p.w * Z, 0) + gp * (ps.length - 1); let x = W / 2 - tw / 2; S.low = y + 48 * Z;
  for (let i = 0; i < 3; i++) { const n = 'p' + i, p = ps[i]; if (p && !sp[n].gone) { const b = sp[n].hot ? 1.05 : 1, w = p.w * Z; f(n, vertical ? { x: W / 2, y: y + 24 + i * 58, w: 236 * b, h: 48 * b, r: 24, k: 10 } : { x: x + w / 2, y: y + 24 * Z, w: w * b, h: 48 * Z * b, r: 24 * Z, k: sp[n].hot || i > 0 && sp['p' + (i - 1)].hot ? 22 : 10 }); x += w + gp; } else if (!p) f(n, { x: sp[n].x.to, y: ih - 24, w: 0, h: 0, k: 30 }); }
}
function pour(list, pills) { // old drops are drunk by the island, new ones squeeze out of it
  S.hold = true; drops(); drop('pour');
  after(S.fresh ? .05 : .26, () => {
    S.hold = false; S.drops = list; S.pills = pills; S.fresh = false; const [, ih] = islSize(), q = rows();
    list.forEach((d, i) => { const c = i % q.n, n = 'd' + i; sp[n].gone = sp[n].hot = false; put(n, { x: W / 2 + (c - (Math.min(q.n, list.length) - 1) / 2) * (q.w + q.g) * .8, y: ih - 20, w: 20, h: 20, k: 36, sel: 0 }); });
    pills.forEach((p, i) => { sp['p' + i].gone = sp['p' + i].hot = false; put('p' + i, { x: W / 2 + (i - (pills.length - 1) / 2) * 90 * Z, y: ih - 20, w: 20, h: 20, k: 34 }); });
    fillDrops(); drops(); paintChoices();
  }, 'pour');
}
const WMINI = (s, id) => `<span class="mini wm" data-w="${s}-${id}"><i></i><i></i></span>`;
const FMINI = id => `<span class="mini fm" data-f="${id}"><i></i><i></i><i></i></span>`;
function fillDrops() {
  const q = rows();
  for (let i = 0; i < 6; i++) { const b = dom['d' + i], d = S.drops[i]; b.hidden = !d; if (!d) continue; b.style.width = (b.w0 = q.bw) + 'px'; b.style.height = (b.h0 = q.bh) + 'px'; b.dataset.id = d.id; b.innerHTML = (d.look ? `<span class="mini" data-l="${d.id}"></span>` : d.fin ? FMINI(d.id) : d.sub ? WMINI(d.sub, d.id) : ic(d.i || d.id, d.st ? 25 : 28)) + `<span class="${d.name.length > 9 ? 'sm' : ''}">${d.name}</span>${d.st ? '<small></small>' : ''}<i class="tick">${ic('check', 12)}</i>`; }
  for (let i = 0; i < 3; i++) { const b = dom['p' + i], p = S.pills[i]; b.hidden = !p; if (!p) continue; const v = nar && S.pills.length > 2; b.style.width = (b.w0 = v ? 236 : p.w) + 'px'; b.style.height = (b.h0 = 48) + 'px'; b.textContent = p.name; b.dataset.id = p.id; b.classList.toggle('main', !!p.main); sp['p' + i].tint = p.main ? [...hex(S.acc), .96] : [0, 0, 0, 0]; put('p' + i, { own: p.main ? 1 : 0 }); }
}
const can = id => S.step !== 'start' || (id === 'dock' ? S.on.dock : id === 'finder' ? strip(S.fin) : S.on.dock || id === 'corner' && S.ver === 'mb');
function isOn(id) { const s = S.step; return s === 'look' ? S.look === id : s === 'fin' ? S.fin === id : s === 'desk' ? S.on[id] : s === 'start' ? hasLogo() && !isBar() && place() === id : s === 'win' ? !!S.win[id] : SUB[s] ? (S.win[s] || 'win') === id : s === 'life' ? !!S.life[id] : s === 'air' ? id === 'glow' ? S.glow : S.fx === id : s === 'ai' ? S.ai === id : false; }
function paintChoices() {
  S.drops.forEach((d, i) => { const on = !!isOn(d.id), n = 'd' + i; sp[n].sel.to = on ? 1 : 0; dom[n].setAttribute('aria-pressed', on); dom[n].classList.toggle('on', on); dom[n].classList.toggle('dis', !can(d.id)); dom[n].setAttribute('aria-disabled', !can(d.id));
    const L = d.look && LOOKS[d.id]; sp[n].tint = L ? [...L.d[0], L.d[1]] : [0, 0, 0, 0]; put(n, { own: L ? 1 : 0 }); });
  $$('[data-acc]').forEach(b => b.setAttribute('aria-pressed', b.dataset.acc === S.acc));
  $$('[data-edge]').forEach(b => { b.setAttribute('aria-pressed', b.dataset.edge === S.edge && S.on.dock); b.disabled = !S.on.dock; });
  $$('[data-wall]').forEach(b => b.setAttribute('aria-pressed', b.dataset.wall === S.wall)); $$('[data-ver]').forEach(b => b.setAttribute('aria-pressed', b.dataset.ver === S.ver)); $$('[data-al]').forEach(b => b.setAttribute('aria-pressed', b.dataset.al === S.walign)); $('#alrow').hidden = S.ver !== 'win';
  const k = S.step === 'win' ? 'w_' + S.showW : S.step === 'notif' ? 'w_notif' : S.step === 'ai' ? 'a_' + (S.aiPrev || S.ai) : S.show; $$('.demo').forEach(d => { d.classList.toggle('on', d.dataset.demo === k); });
  dom.demos.classList.toggle('offd', S.step === 'win' && (S.showW === 'winkey' || S.showW === 'vol') ? !S.win[S.showW] : S.step === 'life' && !S.life[S.show]);
  $$('[data-hc]').forEach(b => b.setAttribute('aria-pressed', b.dataset.hc === S.hc[S.spot])); for (const k in SPOTS) { const e = dom['c' + k], a = S.hc[k]; if (e.dataset.a !== a) { e.dataset.a = a; e.innerHTML = ic('hc_' + a, 24); dom['l' + k].textContent = HC[a]; dom['l' + k].w0 = 0; } e.setAttribute('aria-label', HC[a]); dom['l' + k].classList.toggle('sel', S.spot === k); }
  $('#finnote').textContent = FIN[S.finPrev || S.fin][1]; dom.fbig.dataset.f = S.finPrev || S.fin; if (!S.why) $('#startnote').textContent = (S.ver === 'win' ? ALIGN[S.walign] + ' ' : '') + (hotSpot() ? S.ver === 'win' ? 'Его вызывает угол, значка нет.' : 'Открывается из угла, значка нет. Выберите место, и он вернётся.' : isBar() ? S.ver === 'win' ? 'Значок остаётся на панели задач.' : 'Док выключен, поэтому Пуск стоит на панели задач.' : pnote(place()));
  dom.demos.dataset.n = pv('notif') || 'win'; $('#w_run').textContent = SUB.run[pv('run') || 'win'][1]; $('#w_menu').textContent = SUB.menu[pv('menu') || 'win'][1];
  $('#runnote').textContent = SUB.run[pv('run') || 'win'][1]; $('#menunote').textContent = SUB.menu[pv('menu') || 'win'][1];
  $$('[data-nl]').forEach(b => { b.setAttribute('aria-pressed', !!pv('notif') && b.dataset.nl === S.nlook); b.disabled = !pv('notif'); }); $$('[data-rl]').forEach(b => { b.setAttribute('aria-pressed', pv('run') === 'mod' && b.dataset.rl === S.rlook); b.disabled = pv('run') !== 'mod'; }); $$('.nt').forEach(e => e.dataset.k = S.nlook);
  if (S.step === 'win') S.drops.forEach((d, i) => { const e = dom['d' + i].querySelector('small'), v = S.win[d.id], t = !v ? 'Windows' : SUB[d.id] ? SUB[d.id][v][0] : 'MayBi'; if (e && e.textContent !== t) e.textContent = t; });
  if (S.step === 'life') { let q = 0; S.drops.forEach((d, i) => { const e = dom['d' + i].querySelector('.tick'); if (S.life[d.id]) q++; if (e) e.textContent = S.life[d.id] ? q : ''; }); }
  $('#ainote').textContent = AI[S.aiPrev || S.ai][2];
  { const q = SPEED[S.speed], e = $('#sprange'); e.value = S.speed; e.style.setProperty('--p', S.speed * 50 + '%'); e.setAttribute('aria-valuetext', q.name); $$('[data-sp]').forEach(b => b.setAttribute('aria-pressed', +b.dataset.sp === S.speed)); $$('#facts b').forEach((b, i) => { if (b.textContent !== q.f[i]) b.textContent = q.f[i]; }); $('#facts').dataset.k = S.speed; }
  $('#wallnote').textContent = S.wall === 'we' ? 'Ваши обои останутся как есть.' : 'Картинки, видео и сцены без других программ.';
  { const L = LOOKS[S.look], c = L.t.map(v => Math.round(v * 255)); dom.stage.style.setProperty('--pb', `rgba(${c[0]},${c[1]},${c[2]},.94)`); ink(dom.runw, L.light); ink(dom.ctx, L.light && pv('menu') === 'glass'); }
  $$('.dots i').forEach((d, i) => d.classList.toggle('on', i === STEPS.indexOf(S.step === 'corners' ? 'desk' : SUB[S.step] ? 'win' : S.step)));
}
function accent() { const c = hex(S.acc); V.acc = c; for (let i = 0; i < 3; i++) if (S.pills[i] && S.pills[i].main) sp['p' + i].tint = [...c, .96]; $('#stage').style.setProperty('--acc', S.acc); }

/* ---------- steps ---------- */
function open(step) { S.step = step; S.open = true; S.finPrev = S.fxPrev = S.demo = S.popup = S.why = S.subPrev = S.placePrev = S.aiPrev = S.ld = null; coach(null); dom.stage.dataset.step = step; popups(); pane(step); layout(); }
function pane(n) { if (dom.pane && dom.pane !== dom.panes[n]) { dom.pane.classList.remove('on'); dom.pane.inert = true; } const p = dom.pane = dom.panes[n] || null; if (p) { p.inert = false; const d = p.querySelector('.slot'); if (d) d.append(dom.demos); requestAnimationFrame(() => { if (dom.pane === p) p.classList.add('on'); }); if (calm || window.QSTEST) p.classList.add('on'); } const st = STEPS.includes(n) || n === 'corners' || !!SUB[n]; dom.head.classList.toggle('on', st); dom.head.inert = !st; }
const nav = (b, n, t) => [{ id: 'go:' + b, name: 'Назад', w: 104 }, { id: 'go:' + n, name: t || 'Дальше', w: 148, main: 1 }];
const ROUTE = {
  hello() { S.fresh = true; S.off = false; S.setup = true; S.step = 'hello'; layout(); after(.5, () => { open('hello'); sparkIn(); }); after(.95, () => pour([], [{ id: 'begin', name: 'Начать', w: 128, main: 1 }, { id: 'ready', name: 'Сразу готовый стол', w: 188 }, { id: 'load', name: 'Мои настройки', w: 152 }])); },
  look() { gather(); open('look'); pour(Object.keys(LOOKS).map(k => ({ id: k, name: LOOKS[k].name, look: 1 })), [{ id: 'mix', name: 'Удивите меня', w: 150 }, { id: 'go:fin', name: 'Дальше', w: 148, main: 1 }]); },
  fin() { gather(); open('fin'); pour(Object.keys(FIN).map(k => ({ id: k, name: FIN[k][0], fin: 1 })), nav('look', 'desk')); },
  desk() { gather(); open('desk'); pour(DESK.map(d => ({ id: d[0], name: d[1] })), nav('fin', 'start')); },
  corners() { gather(); S.on.corner = true; open('corners'); pour([], [{ id: 'cornersoff', name: 'Без углов', w: 124 }, { id: 'go:desk', name: 'Готово', w: 148, main: 1 }]); },
  start() { gather(); open('start'); pour(Object.keys(PLACE).map(k => ({ id: k, name: PLACE[k][0], i: PLACE[k][1] })), nav('desk', 'win')); if (!S.seenStart) after(1.3, () => { hotSpot() ? coach(coarse() ? 'Нажмите на угол' : 'Подведите мышь сюда', 'spot') : coach('Нажмите на Пуск', 'logo'); }, 'coach'); },
  win() { gather(); open('win'); pour(WIN.map(d => ({ id: d[0], name: d[1], i: d[2], st: 1 })), nav('start', 'life')); },
  notif() { sub('notif'); }, run() { sub('run'); }, menu() { sub('menu'); },
  life() { gather(); open('life'); S.show = S.order[0]; paintChoices(); pour(S.order.map(k => ({ id: k, name: LIFE.find(d => d[0] === k)[1] })), nav('win', 'air')); },
  air() { gather(); open('air'); pour(AIR.map(d => ({ id: d[0], name: d[1] })), nav('life', 'speed')); },
  speed() { gather(); open('speed'); pour([], nav('air', 'ai')); },
  ai() { gather(); open('ai'); pour(Object.keys(AI).map(k => ({ id: k, name: AI[k][0], i: AI[k][1] })), nav('speed', 'done', 'Готово')); if (!nar) after(1.5, () => { if (S.step === 'ai' && spark.mode === 'free') { spark.happy = 1.8; jump(300); coach('Позовёте меня в помощники?', 'spark'); } }, 'coach'); },
  done() { finale(); },
  undo() { undo(); }, free() { free(); }
};
/* the end: everything of the setup leaves, for two seconds there is only the new desk, a ring of light runs over it and Spark waves */
function finale() {
  gather(); pane(null); popups(); S.solo = true; S.open = false; S.step = 'finale'; dom.stage.dataset.step = 'finale'; S.hold = false; S.drops = []; S.pills = []; S.finPrev = S.fxPrev = S.placePrev = S.demo = S.popup = null; layout(); drops(); paintChoices();
  const list = ['isl', ...PANELS].filter(k => k === 'isl' || has(k) && !(k === 'dock' && isBar())), ring = k => { const b = k === 'isl' ? { x: W / 2, y: sp.isl.y.to } : where(k), s = sp[k], w = k === 'isl' ? sp.isl.w.to : b.w, h = k === 'isl' ? sp.isl.h.to : b.h; V.rings[k] = { dx: 0, dy: -h / 2, t: 0, far: Math.hypot(w / 2, h) + 30 }; if (sp['s_' + k].to) s.wob.x = k === 'isl' ? 1.1 : 1.5; };
  after(.75, () => { spark.happy = 2.8; jump(360); send('sweep'); }, 'fin'); if (!calm) list.forEach((k, i) => after(.55 + i * .13, () => ring(k), 'fin'));
  // the real island answers the mouse for these two seconds too
  if (!calm) { after(.7, () => ask('release', { groups: ['isl'] }).then(() => { if (S.step === 'finale') sp.s_isl.to = 0; }), 'fin'); after(2.85, () => { sp.s_isl.to = 1; }, 'fin'); }
  after(3.1, () => { if (S.step !== 'finale') return; V.rings = {}; $('#donetext').textContent = (S.win.winkey && S.ver === 'mb' ? 'Клавиша Win открывает Пуск. ' : '') + 'Остров оживает, когда к нему подводят мышь.'; S.fresh = true; holdIsl(); open('done'); spark.happy = 2.2; pour([], [{ id: 'try', name: 'Попробовать', w: 150, main: 1 }, saved() ? SAVED : { id: 'save', name: 'Сохранить как мой стол', w: 224 }, { id: 'undo', name: 'Вернуть Windows', w: 172 }]); }, 'fin');
}
function holdIsl() { sp.s_isl.to = 1; if (calm) sp.s_isl.x = 1; ask('hold', { groups: ['isl'] }); }
/* «Мой стол»: in MayBi this is a preset, a copy of every setting */
const KEEP = ['look', 'acc', 'fin', 'on', 'ver', 'walign', 'place', 'corner', 'side', 'win', 'nlook', 'rlook', 'order', 'life', 'edge', 'wall', 'fx', 'glow', 'hc', 'hat', 'speed', 'ai'], SAVED = { id: 'saved', name: 'Мой стол сохранён ✓', w: 204 };
const deskNow = () => Object.fromEntries(KEEP.map(k => [k, S[k]]));
// the two tips that MayBi shows on the real desk: first the island, then Start
const realTips = () => [['Наведите на остров', 'isl'], hotSpot() ? ['Подведите мышь сюда', 'spot'] : [S.win.winkey || S.ver === 'win' ? 'Нажмите Win или сюда' : 'Нажмите сюда', 'logo']].map(([text, at]) => { const q = tipAt(text, at); return { text, x: q.a[0] / W, y: q.a[1] / H, fx: q.f[0] / W, fy: q.f[1] / H }; });
const copyDesk = () => JSON.stringify(KEEP.map(k => S[k])), saved = () => V.saved === copyDesk();
function saveDesk(n) { V.saved = copyDesk(); send('save', { desk: deskNow() }); S.pills[1] = SAVED; fillDrops(); drops(); sp[n].k.x = 36; sp[n].w.v = -420; spark.happy = 1.6; jump(300); $('#donetext').textContent = 'Он лежит в пресетах, вернуть можно одной кнопкой.'; }
function bringDesk() { const q = JSON.parse(V.saved); KEEP.forEach((k, i) => S[k] = q[i]); S.from = S.to = S.look; S.setup = S.gathered = true; S.off = S.bare = false; still(); accent(); hat(); V.early = null; splash(); layout(); after(1.1, free); }

/* beauty or speed: the desk answers at once. Windows open again at the new speed, the glass turns solid on the last step */
function setSpeed(v) {
  v = clamp(v, 0, 2); if (v === S.speed) return; S.speed = v; still(); paintChoices(); layout(); if (calm) return;
  send('sweep', { again: v }); sp.isl.wob.x = 1.2; sp.dock.wob.x = 1.6; jump(260);
}
function still() { calm = calmUser || S.speed === 2; if (dom.stage) { dom.stage.classList.toggle('calm', calm); dom.stage.classList.toggle('eco', S.speed === 2); } }

function sub(s) { gather(); open(s); S.popup = s; popups(); pour(Object.keys(SUB[s]).map(k => ({ id: k, name: SUB[s][k][0], sub: s })), [{ id: 'go:win', name: 'Готово', w: 148, main: 1 }]); }
function gather() { if (S.gathered) { S.off = false; return; } S.setup = S.gathered = true; S.off = S.bare = false; S.on.dock = true; layout(); if (spark.mode === 'hidden') sparkIn(); }
function go(n) { S.noteFly = 0; S.solo = false; V.rings = {}; if (S.step === 'finale') holdIsl(); drop('fin'); finishTheme(); ev = ev.filter(e => /^ico/.test(e.tag || '')); for (const k in sp) sp[k].gone = false; coach(null); if (n === 'hello' || n === 'intro') { reset(); after(.45, ROUTE.hello); mark(n); return; } if (S.off) { S.off = false; S.fresh = true; } if (n === 'undo' && !S.on.dock && !S.gathered) gather(); if (spark.mode === 'head') sparkOut(); S.hold = false; ROUTE[n](); mark(n); }
const perf = {};
function mark(n) { send('step', { step: n, perf: HOST.perf ? perf : undefined }); }

/* ---------- colour: beads leave the chosen drop, and each one fills the panel it hits ---------- */
function finishTheme() { if (!V.theme) return; S.from = S.to; V.theme = null; drop('theme'); if (live.wave) { const q = live.wave; live.wave = null; q.over = true; (q.shots || []).forEach(a => { a.i.style.maskImage = ''; a.i.classList.add('out'); setTimeout(() => a.i.remove(), 260); }); } for (const n of SHAPES) sp[n].f = null; for (let i = 0; i < 6; i++) { sp['b' + i].fl = null; put('b' + i, { w: 0, h: 0 }); } }
function theme(id, n) {
  finishTheme(); S.look = id; paintChoices(); if (calm) { S.from = S.to = id; layout(); return; }
  const d = sp[n], L = LOOKS[id], x0 = d.x.x, y0 = d.y.x; S.to = id; V.theme = { t: 0 }; d.k.x = 38; d.w.v = d.h.v = -620; d.wob.x = 1.6; live.wave = { ready: false, shots: null };
  const list = ['isl', ...PANELS].filter(k => sp[k].w.to > 8 && !(k === 'dock' && isBar())); if (S.on.stage && live.real.stage) list.push('stage'); let last = 0;
  list.forEach((k, i) => {
    const s = panel(k), hw = s.w.to / 2, hh = s.h.to / 2, hx = clamp(x0, s.x.to - hw * .72, s.x.to + hw * .72), hy = k === 'isl' ? s.y.to + hh - 4 : clamp(y0, s.y.to - hh + 6, s.y.to + hh - 6), far = Math.hypot(hx - x0, hy - y0), b = sp['b' + i], t = .30 + far / 2300, t0 = .05 * i; last = Math.max(last, t0 + t);
    const go = () => { put('b' + i, { x: x0, y: y0, w: 30 * Z, h: 30 * Z, r: 15 * Z, k: 30, own: 1 }); b.k.to = 16; b.tint = [...L.d[0], Math.max(.7, L.d[1])]; b.fl = { k, x0, y0, hx, hy, t: 0, d: t, lift: k === 'isl' ? 0 : (hy < y0 ? -1 : 1) * Math.min(90, far * .16), side: (i % 2 ? 1 : -1) * 30 }; };
    i ? after(t0, go, 'theme') : go();
  });
  const end = () => { if (live.wave && !live.wave.ready && T < V.theme.end) after(.15, end, 'theme'); else if (live.wave && !live.wave.ended) { live.wave.ended = true; after(.75, end, 'theme'); } else { finishTheme(); layout(); } }; V.theme.end = T + last + 6; after(last + .15, end, 'theme');
}
// MayStage has no glass of its own here, only its place
const panel = k => { if (k !== 'stage') return sp[k]; const b = box(live.real.stage), s = V.stage || (V.stage = { x: spring(0), y: spring(0), w: spring(0), h: spring(0), wob: spring(0) }); for (const q of ['x', 'y', 'w', 'h']) s[q].x = s[q].to = b[q]; return s; };
function hit(b) { const q = b.fl, s = panel(q.k); b.fl = null; b.w.to = b.h.to = 0; fill(q.k, q.hx, q.hy); s.wob.x = q.k === 'isl' ? 1.3 : 1.7; if (q.k === 'dock') { s.y.v += 70; if (spark.mode === 'free' && !spark.hop) { spark.vy = -230; spark.happy = Math.max(spark.happy, .8); } } if (q.k === 'isl') { s.h.v += 90; for (const n of SHAPES) if (/^[dp]\d|tip|^c/.test(n) && sp[n].w.x > 4) fill(n, sp[n].x.x, sp[n].y.x - sp[n].h.x / 2); } }
function fill(k, x, y) { const s = panel(k); s.f = { dx: x - s.x.x, dy: y - s.y.x, t: 0, far: Math.hypot(Math.abs(x - s.x.x) + s.w.x / 2, Math.abs(y - s.y.x) + s.h.x / 2) + 30 }; }
const fr = f => f ? f.far * ease(Math.min(1, f.t / (.45 + f.far / 2600))) : -999;
function lit(n, x, y) { const s = sp[n], t = V.theme && s.f && Math.hypot((x == null ? 0 : x - s.x.x) - s.f.dx, (y == null ? 0 : y - s.y.x) - s.f.dy) < fr(s.f) ? S.to : S.from; return LOOKS[t].light; }

/* a drop that falls on the Windows taskbar and melts it into the dock */
function throwDrop(from, rgb, a, early, then) {
  V.early = early; const s = sp[from], f = sp.fall, hitY = live.bar ? H - barBox().h + 2 : H - 8, land = () => { V.early = null; then(s.x.x, hitY); }; put('fall', { x: s.x.x, y: s.y.x, w: Math.min(s.w.x, 64), h: Math.min(s.h.x, 52), r: 24, k: 34, own: 1, wob: 2 }); f.tint = [...rgb, a]; f.w.to = 40; f.h.to = 54; f.r.to = 20; f.fly = { vy: -150, hitY, then: land, x: s.x.x };
  put(from, { w: 0, h: 0 }); if (calm) { f.fly = null; put('fall', { w: 0, h: 0 }); land(); }
}
function splash() { const d = sp.dock; d.wob.x = isBar() ? 5 : 2.4; d.y.v += isBar() ? 60 : 210; if (spark.mode === 'free' && spark.y > H - 120) { spark.vy = -300; spark.happy = Math.max(spark.happy, 1); } }

/* ---------- pointing at a drop shows the thing at once ---------- */
function hint(id, on) {
  const s = S.step; if (!id || id.includes(':')) return;
  if (s === 'fin' && FIN[id]) { S.finPrev = on ? id : null; paintChoices(); layout(); }
  else if (s === 'desk') { S.demo = on && S.on[id] ? id : null; if (S.demo === 'dock') send('sweep'); if (S.demo === 'corner') sp.ctl.wob.x = .9; layout(); }
  else if (s === 'start' && PLACE[id]) { const w = S.ver === 'win' && !S.on.dock ? 'Пока видна панель задач, значок Пуска остаётся на ней.' : id === 'dock' ? 'Сначала включите док на прошлом шаге.' : id === 'finder' ? 'Нужен финдер «Полоса», «Крылья» или «Сборная».' : 'Сначала включите док на прошлом шаге.'; S.why = on && !can(id) ? w : on ? pnote(id) : null; if (S.why) $('#startnote').textContent = S.why; else paintChoices(); S.demo = on && can(id) && isOn(id) ? 'logo' : null; S.placePrev = on && can(id) && hasLogo() && id !== S.place ? id : null; layout(); }
  else if (SUB[s]) { S.subPrev = on ? id : null; popups(); paintChoices(); }
  else if (s === 'win') { if (on) S.showW = id; S.popup = on && SUB[id] ? id : null; popups(); paintChoices(); }
  else if (s === 'life' && on) { if (S.show !== id) { S.show = id; sp.isl.wob.x = Math.max(sp.isl.wob.x, .7); } paintChoices(); }
  else if (s === 'air') { S.fxPrev = on ? id : null; layout(); }
  else if (s === 'ai' && AI[id]) { S.aiPrev = on ? id : null; if (on && !calm) sp.isl.wob.x = .7; paintChoices(); }
}
function popups() {
  const p = S.popup, n = pv('notif'), r = pv('run'), m = pv('menu'), c = (e, k, v) => e.classList.toggle(k, !!v);
  c(dom.runw, 'on', p === 'run' && r !== 'mod'); c(dom.runw, 'old', !r); c(dom.runm, 'on', p === 'run' && r === 'mod'); dom.runm.dataset.k = S.rlook;
  c(dom.ctx, 'on', p === 'menu'); c(dom.ctx, 'old', !m); c(dom.ctx, 'glass', m === 'glass'); { const q = box(live.real.start); dom.toast.style.setProperty('--up', (q && q.x + q.w / 2 > W - 388 && q.y > H - 200 ? H - q.y + q.h / 2 + 2 : 64) + 'px'); } c(dom.toast, 'on', p === 'notif' && !n); c(dom.ncard, 'on', p === 'notif' && n === 'card');
}

function act(id, n) {
  if (!id) return; if (id.startsWith('go:')) return go(id.slice(3));
  if (id === 'begin' || id === 'ready') { const next = id === 'begin' ? 'look' : 'done'; S.pills.forEach((p, i) => { sp['p' + i].gone = true; }); S.open = false; pane(null); S.step = 'melt'; layout(); S.pills.forEach((p, i) => { if ('p' + i !== n) aim('p' + i, { w: 0, h: 0, y: 10 }); }); throwDrop(n, hex(S.acc), .96, { bare: false, on: { ...S.on, dock: true } }, () => { splash(); aim(n, { w: 0, h: 0 }); gather(); after(.95, () => { S.fresh = true; go(next); }); }); return; }
  if (id === 'load') { send('load'); return; } if (id === 'close') { send('close'); return; }
  if (id === 'mix') { const ks = Object.keys(LOOKS).filter(k => k !== S.look && k !== 'win'), k = ks[Math.random() * ks.length | 0], cs = ACC.filter(a => a[0] !== S.acc); S.acc = cs[Math.random() * cs.length | 0][0]; accent(); spark.happy = 1.2; jump(320); return act(k, 'd' + Object.keys(LOOKS).indexOf(k)); }
  if (id === 'cornersoff') { S.on.corner = false; return go('desk'); }
  if (id === 'save') return saveDesk(n); if (id === 'saved') return; if (id === 'mine') { S.pills.forEach((p, i) => { if ('p' + i !== n) aim('p' + i, { w: 0, h: 0, y: 10 }); }); S.open = false; pane(null); S.step = 'melt'; layout(); { const q = JSON.parse(V.saved); throwDrop(n, hex(S.acc), .96, { ...Object.fromEntries(KEEP.map((k, i) => [k, q[i]])), bare: false }, bringDesk); } return; } if (id === 'try') { free(); return; } if (id === 'undo') return undo(); if (id === 'again') return go('hello');
  const s = S.step, d = sp[n];
  if (s === 'look') { if (S.look !== id) theme(id, n); }
  else if (s === 'fin') { if (id === 'win') { S.fin = id; S.on.dock = false; } else if (S.fin === 'win') S.on.dock = true; S.fin = id; if (S.place === 'finder' && !strip(id)) S.place = 'corner'; d.y.v = -420; d.k.x = 36; sp.isl.wob.x = 1; sp.finL.wob.x = sp.finR.wob.x = 1; paintChoices(); layout(); }
  else if (s === 'desk') { if (id === 'corner') { d.w.v = d.h.v = -560; d.k.x = 38; S.on.corner = true; for (const k in SPOTS) sp['c' + k].wob.x = 1.2; paintChoices(); layout(); after(.16, () => go('corners')); } else toggle(id, n); }
  else if (s === 'start') { if (!can(id)) { d.wob.x = 2; hint(id, 1); return; } d.w.v = d.h.v = -420; d.k.x = 34; S.why = null; setPlace(id); }
  else if (SUB[s]) { S.win[s] = id === 'win' ? 0 : id; S.subPrev = null; d.y.v = -420; d.k.x = 36; if (s === 'notif' && id === 'isl') { sp.isl.wob.x = 1.3; sp.isl.h.v = 130; } popups(); paintChoices(); }
  else if (s === 'win' && SUB[id]) { d.w.v = d.h.v = -560; d.k.x = 38; S.showW = id; after(.14, () => go(id)); }
  else if (s === 'win') { const on = S.win[id] = S.win[id] ? 0 : 1; d.y.v = on ? -520 : 160; d.k.x = 40; sp.isl.wob.x = .9; S.showW = id; paintChoices(); }
  else if (s === 'life') { const on = S.life[id] = S.life[id] ? 0 : 1; S.show = id; paintChoices(); d.y.v = on ? -520 : 160; d.k.x = 40; sp.isl.wob.x = on ? 1.3 : .5; sp.isl.h.v = on ? 130 : -60; }
  else if (s === 'ai') { S.ai = id; S.aiPrev = null; d.y.v = -420; d.k.x = 36; coach(null); if (id !== 'off') { spark.happy = 2; jump(340); } paintChoices(); }
  else if (s === 'air') { d.w.v = d.h.v = -420; d.k.x = 34; if (id === 'glow') S.glow = !S.glow; else S.fx = S.fx === id ? null : id; if (!(id === 'glow' ? S.glow : S.fx)) S.fxPrev = null; paintChoices(); layout(); }
}
function toggle(id, n) {
  const on = S.on[id] = !S.on[id], d = sp[n]; S.demo = null; paintChoices(); d.k.x = 38; d.w.v = d.h.v = on ? -560 : 260;
  if (id === 'note') S.noteFly = 0;
  if (on) { if (id === 'note') { put('note', { x: d.x.x, y: d.y.x + 6, w: 62, h: 62, r: 26, k: 34 }); sp.note.wob.x = 2; sp.s_note.x = sp.s_note.to = 1; } if (id === 'dock') { S.on.dock = false; throwDrop(n, hex(S.acc), .9, { on: { ...S.on, dock: true }, fin: S.fin === 'win' ? 'caps' : S.fin }, () => { splash(); S.on.dock = true; if (S.fin === 'win') S.fin = 'caps'; layout(); paintChoices(); after(1.5, () => send('sweep'), 'sweep'); }); layout(); return; } }
  else if (id === 'dock') { sp.dock.wob.x = 5; spark.happy = 0; }
  if (on && id === 'note' && !calm) S.noteFly = 1; layout();
  if (on && id === 'note' && !calm) { const t = formed('note', where('note')), low = S.low + 40; drop('note'); aim('note', { x: d.x.x, y: low, w: 62, h: 70, k: 14 }); after(.17, () => aim('note', { x: t.x }), 'note'); after(.52, () => { S.noteFly = 0; layout(); }, 'note'); }
  if (!on && id === 'note') { drop('note'); aim('note', { x: d.x.to, y: d.y.to, w: 0, h: 0, k: 34 }); } paintChoices(); spark.look = on ? 1.4 : 0;
  if (on && id === 'corner') after(.9, () => { S.demo = id; layout(); after(.7, () => { if (S.demo === id && !sp[n].hot) { S.demo = null; layout(); } }, 'demo'); }, 'demo');
}
function setEdge(e) { if (!S.on.dock || S.edge === e) return; S.edge = e; sp.dock.wob.x = 3.4; layout(); paintChoices(); }
/* the real dock and the real icon of Start are dragged by hand: the glass goes with the pointer and lands where it is let go */
function pull(k) { if (calm && k === 'start' || k === 'dock' && !S.on.dock || k === 'start' && (S.step !== 'start' || isBar() || !hasLogo()) || !ptr) return; drag = { k, x: ptr[0], y: ptr[1] }; if (k === 'start') { coach(null); drop('auto'); layout(); } }
function pulling(end) {
  const [x, y] = ptr; if (drag.k === 'dock') { const l = x / W, b = (H - y) / H, q = b < .2 ? 'bottom' : l < .22 ? 'left' : l > .78 ? 'right' : null; if (end) drag = null; if (q) setEdge(q); return; }
  drag.x = x; drag.y = y; if (!end) { layout(); if (sp.s_start.to) { sp.logo.x.x = x; sp.logo.y.x = y; } return; }
  const d = sp.dock, top = y < H / 2, c = (top ? 't' : 'b') + (x < W / 2 ? 'l' : 'r'); drag = null;
  if (S.on.dock && Math.abs(x - d.x.x) < d.w.x / 2 + 26 && Math.abs(y - d.y.x) < d.h.x / 2 + 26) return setPlace('dock'); if (y < 62 && strip(fin())) return setPlace('finder');
  if (Math.hypot(Math.min(x, W - x), Math.min(y, H - y)) < 130 && !(top && (strip(fin()) || S.on.corner))) return setPlace('corner', { corner: c }); setPlace('side', { side: [x < W / 2 ? 0 : 1, y / H] });
}
function setWall(w) { S.wall = w; paintChoices(); }
function setPlace(p, o) { const hs = hotSpot(); if (hs) S.hc[hs] = 'None'; coach(null); Object.assign(S, { place: p, placePrev: null }, o); if (p === 'dock') sp.dock.wob.x = 1.8; if (p === 'finder') sp.finL.wob.x = 1.4; paintChoices(); layout(); if (S.step === 'start') after(.55, () => showStart(), 'auto'); }
function setVer(v) { S.ver = v; S.why = null; drop('auto'); coach(null); paintChoices(); layout(); if (v === 'win') after(.1, () => showStart(), 'auto'); }

function setAlign(a) { S.walign = a; S.why = null; coach(null); paintChoices(); layout(); drop('auto'); after(.1, () => showStart(), 'auto'); }

/* ---------- the end: the drops leave, Spark jumps into the island, and the page gives way to the desk ---------- */
function free() { S.solo = false; finishTheme(); S.pills = []; S.drops = []; S.open = false; S.step = 'free'; S.popup = S.demo = S.fxPrev = S.finPrev = null; popups(); pane(null); layout(); drops(); mark('free'); sparkHome(); after(1.15, over); }
function over() { if (live.busy || V.theme) { ev.push({ t: T + .1, f: over }); return; } send('finish', { desk: deskNow(), tips: realTips() }); setTimeout(() => { if (!V.over) go('done'); }, 9000); }
// where a tip stands (a), where it grows from (f) and how wide it is
function tipAt(t, at) { const w = t.length * 7.7 + 36, q = logoAt(), up = q[1] > 120, hs = at === 'spot' && hotSpot() && spotAt(hotSpot()), a = at === 'spark' ? [clamp(spark.x, w / 2 + 14, W - w / 2 - 14), spark.y - 104] : hs ? [hs[0] < W / 2 ? w / 2 + 64 : W - w / 2 - 64, clamp(hs[1], 76, H - 40)] : at === 'isl' ? [W / 2, 78] : [clamp(q[0], w / 2 + 14, W - w / 2 - 14), up ? q[1] - (isBar() ? 56 : place() === 'dock' ? 76 : 62) : q[1] + 52]; return { w, a, f: at === 'spark' ? [spark.x, spark.y - 60] : hs || (at === 'isl' ? [W / 2, 20] : [q[0], q[1]]) }; }
function coach(t, at) { const d = dom.tip; if (!t) { aim('tip', { w: 0, h: 0 }); S.tip = null; return; } d.textContent = t; S.tip = at; const { w, a, f } = tipAt(t, at); d.style.width = (d.w0 = w) + 'px'; put('tip', { x: f[0], y: f[1], w: 10, h: 10, r: 17, k: 30 }); aim('tip', { x: a[0], y: a[1], w, h: 36, k: 8 }); }
/* Start is the real one: the page only asks for it, once it stands where it was sent */
function showStart() { if (S.step !== 'start') return; if (live.busy || JSON.stringify(wanted()) !== live.applied) { after(.12, () => showStart(), 'auto'); return; } coach(null); S.seenStart = true; send('start', { open: true }); }
function undo() {
  S.solo = false; finishTheme(); S.pills = []; S.drops = []; S.open = false; S.step = 'melt'; pane(null); S.popup = S.finPrev = S.fxPrev = S.demo = null; popups(); S.glow = false; S.fx = null; S.on.stage = S.on.note = S.on.corner = false; S.wall = HOST.we ? 'we' : 'mb'; if (spark.mode === 'head') sparkOut(); layout(); drops();
  after(.45, () => { S.on.dock = false; S.bare = true; S.gathered = false; sp.dock.wob.x = 5; layout(); });
  after(1.7, () => { S.fresh = true; open('back'); $('#backtext').textContent = V.saved ? 'Ваш стол ждёт в пресетах.' : 'Windows на месте, MayBi ничего не оставил.'; pour([], V.saved ? [{ id: 'mine', name: 'Вернуть мой стол', w: 180, main: 1 }, { id: 'again', name: 'Собрать снова', w: 150 }, { id: 'close', name: 'Закрыть', w: 110 }] : [{ id: 'again', name: 'Собрать снова', w: 164, main: 1 }, { id: 'close', name: 'Закрыть', w: 110 }]); });
}


/* hot corners: pick a place on the desk, then what it does. Start can live there too, and then its icon is gone everywhere else */
function pickSpot(k) { if (S.step !== 'corners') return; S.spot = k; sp['c' + k].wob.x = 1.4; paintChoices(); layout(); }
function setHot(a) { const k = S.spot; if (a === 'Start') { for (const q in S.hc) if (S.hc[q] === 'Start') S.hc[q] = 'None'; spark.look = 1.2; } S.hc[k] = a; const s = sp['c' + k]; s.wob.x = 1.8; s.w.v = s.h.v = 420; paintChoices(); layout(); $('#cornernote').textContent = hotSpot() ? 'Пуск откроется отсюда, его значок убран со стола.' : 'Нажмите на место у края, потом на действие.'; }
/* the order of what the island shows: a drop is dragged along its row, or moved with the arrow keys */
function moveDrop(i, j) {
  if (i === j || j < 0 || j >= S.drops.length) return; const ks = ['x', 'y', 'w', 'h', 'r', 'k', 'sel'], snap = S.drops.map((_, a) => ks.map(k => ({ ...sp['d' + a][k] }))), mv = a => { const q = a.splice(i, 1)[0]; a.splice(j, 0, q); };
  mv(S.drops); mv(snap); snap.forEach((q, a) => { ks.forEach((k, b) => Object.assign(sp['d' + a][k], q[b])); sp['d' + a].hot = false; }); S.order = S.drops.map(d => d.id); fillDrops(); paintChoices(); drops();
}
function slotAt(x, y) { const q = rows(), k = S.drops.length, [, ih] = islSize(), r = clamp(Math.floor((y - ih - 24 * Z) / (q.h + q.g)), 0, Math.ceil(k / q.n) - 1), inrow = Math.min(q.n, k - r * q.n); return r * q.n + clamp(Math.round((x - W / 2) / (q.w + q.g) + (inrow - 1) / 2), 0, inrow - 1); }
/* ---------- Spark: one robot, drawn from its own layers ---------- */
const HATS = ['NewYear', 'Winter', 'Sunglasses', 'Party', 'Witch', 'Crown', 'Flower', ''];
const HATBOX = { NewYear: [['Head', 2, -13, 41, 20]], Winter: [['Head', 1, -14, 36, 18], ['Neck', 4, 28, 31, 16]], Sunglasses: [['Head', 2, -3, 35, 10]], Party: [['Head', 12, -16, 20, 20]], Witch: [['Head', -1, -20, 41, 25]], Crown: [['Head', 7, -11, 25, 15]], Flower: [['Tip', -2, -17, 10, 9]] };
const spark = { x: 0, y: 0, vx: 0, vy: 0, mode: 'hidden' };
function sparkSvg() {
  const im = (f, x, y, w, h, e) => `<image href="a/${f}.webp" x="${(x / 12.78).toFixed(2)}" y="${(y / 12.3).toFixed(2)}" width="${(w / 12.78).toFixed(2)}" height="${(h / 12.3).toFixed(2)}" preserveAspectRatio="none" ${e || ''}/>`;
  const arm = '<image href="a/arm-broad.webp" x="64.5" y="71.4" width="12.8" height="15.3" preserveAspectRatio="none"/>';
  return `<svg viewBox="0 -14 100 114" width="100" height="114"><g class="low"><g class="fl">${im('left-foot', 391, 1017, 229, 168)}</g><g class="fr">${im('right-foot', 624, 1017, 244, 168)}</g></g><g class="up"><g class="low"><rect x="43" y="68" width="14" height="6" rx="1" fill="#777D88"/><g transform="translate(100 0) scale(-1 1)"><g class="al">${arm}</g></g><g class="ar">${arm}</g>${im('body', 378, 861, 513, 163)}<g class="neck"></g></g>${im('faceplate', 253, 258, 765, 609)}<g class="ant">${im('antenna', 230, 70, 191, 193)}<g class="tip"></g></g><rect x="33" y="34.7" width="34" height="26.6" rx="5" fill="#151618"/><g class="eyes" fill="#FFC86F"></g><g class="head"></g></g></svg>`;
}
function hat() { const q = 765 / 39, ux = q / 12.78, uy = q / 12.3, ox = 253 / 12.78, oy = 258 / 12.3, n = HATS[S.hat]; for (const c of ['neck', 'tip', 'head']) dom.spark.querySelector('.' + c).innerHTML = ''; for (const [p, x, y, w, h] of HATBOX[n] || []) dom.spark.querySelector('.' + p.toLowerCase()).innerHTML = `<image href="a/${n}_${p}.png" x="${ox + x * ux}" y="${oy + y * uy}" width="${w * ux}" height="${h * uy}" preserveAspectRatio="none" style="image-rendering:pixelated"/>`; }
const dockTop = () => sp.dock.y.x - sp.dock.h.x / 2 + 1, sideDock = () => !isBar() && S.edge !== 'bottom' && Math.abs(sp.dock.x.x - sp.dock.x.to) < 5 && Math.abs(sp.dock.h.x - sp.dock.h.to) < 14;
const floorAt = x => { if (spark.top) return dockTop(); const d = sp.dock; if (d.w.x > W * .95) return Math.min(H - 3, d.y.x - d.h.x / 2); return Math.abs(x - d.x.x) < d.w.x / 2 - 8 && d.y.x > H * .8 ? d.y.x - d.h.x / 2 + 1 : H - 3; };
function sparkIn() { if (calm) { Object.assign(spark, { mode: 'free', top: null, hop: null, x: sparkGoal(), y: floorAt(sparkGoal()), vy: 0, scale: 1 }); return; } Object.assign(spark, { mode: 'free', top: null, hop: null, x: W / 2 + (nar ? 90 : 190), y: 60, vy: 40, scale: .5, happy: 0 }); sp.isl.wob.x = 1.2; }
function sparkOut() { Object.assign(spark, { mode: 'free', top: null, hop: null, vy: -60, scale: .5 }); }
function sparkHome() { const s = spark; if (s.mode !== 'free') return; s.mode = 'leap'; s.top = s.hop = null; s.t = 0; s.x0 = s.x; s.y0 = s.y; s.happy = 2; }
function jump(v) { if (spark.mode === 'free' && !spark.hop && !calm) spark.vy = -v; }
function sparkGoal() { if (S.solo && !isBar() && S.edge === 'bottom') return W / 2; if (isBar()) return W * .30; if (S.edge === 'bottom') return W / 2 + sp.dock.w.to / 2 - 40; const d = sp.dock; return S.edge === 'left' ? d.x.to + d.w.to / 2 + 74 : d.x.to - d.w.to / 2 - 74; }
function stepSpark(dt) {
  const s = spark; s.happy = Math.max(0, s.happy - dt); s.look = Math.max(0, s.look - dt); s.land = Math.max(0, s.land - dt * 5); s.scale += (1 - s.scale) * Math.min(1, dt * 7);
  if (s.top && (isBar() || S.edge !== s.top)) { s.top = null; s.vy = -260; } // the dock left: he falls and runs after it
  if (s.hop) { // up onto the side dock: over its top, then down on it
    const h = s.hop; if (isBar() || S.edge !== h.e) { s.hop = null; s.vy = 0; } else { h.t += dt / h.d; const e = Math.min(1, h.t), y1 = dockTop(), x1 = sp.dock.x.x, up = 86; s.x = mix(h.x, x1, e * e * (3 - 2 * e)); const g = h.y - y1 + up, a = Math.sqrt(g) / (Math.sqrt(g) + Math.sqrt(up)); s.y = e < a ? h.y - g * (1 - Math.pow(1 - e / a, 2)) : y1 - up + up * Math.pow((e - a) / (1 - a), 2); s.vy = e < a ? -500 : 300; s.vx = (x1 - h.x) * .6; s.walk = 0; if (e >= 1) { s.hop = null; s.top = h.e; s.y = y1; s.vy = s.vx = 0; s.land = 1; s.happy = 1.5; sp.dock.y.v += 190; sp.dock.wob.x = 1.6; } return; }
  }
  if (s.mode === 'free' && s.top) { const fl = dockTop(); s.x = sp.dock.x.x; s.vx = 0; s.walk = 0; s.vy += 1900 * dt; s.y += s.vy * dt; if (s.y >= fl || s.vy >= 0 && fl - s.y < 16) { if (s.vy > 420) s.land = 1; s.y = fl; s.vy = 0; } }
  else if (s.mode === 'free') {
    if (!isBar() && S.edge !== 'bottom' && sideDock() && Math.abs(sparkGoal() - s.x) < 14 && s.y > H - 12) { if (calm) { s.top = S.edge; return; } s.crouch += dt; s.land = Math.min(1, s.crouch * 7); s.look = .3; s.vx = 0; if (s.crouch > .24) { s.crouch = 0; s.hop = { t: 0, d: .52 + Math.sqrt(Math.max(0, s.y - dockTop())) / 62, x: s.x, y: s.y, e: S.edge }; } return; } s.crouch = 0;
    const fl = floorAt(s.x); s.vy += 1900 * dt; s.y += s.vy * dt; const air = s.y < fl - 2; if (s.y >= fl) { if (s.vy > 420) s.land = 1; s.y = fl; s.vy = Math.min(0, s.vy); if (fl < H - 60 && s.vy === 0) s.vy = 0; }
    const g = sparkGoal(), dx = g - s.x, want = Math.abs(dx) < 5 ? 0 : Math.sign(dx) * clamp(Math.abs(dx) * 3, 60, !isBar() && S.edge !== 'bottom' ? 560 : 250); s.vx += (want - s.vx) * Math.min(1, dt * 9); s.x += s.vx * dt; s.walk = Math.abs(s.vx) > 14 && !air ? s.walk + Math.abs(s.vx) * dt * .085 : 0;
    if (!air && floorAt(s.x + Math.sign(s.vx) * 26) < s.y - 20 && Math.abs(s.vx) > 20) s.vy = -720;
  } else if (s.mode === 'leap') { s.t += dt / (calm ? .001 : .78); const e = Math.min(1, s.t), q = e * e * (3 - 2 * e), x1 = homeX(), y1 = HEADY; s.x = mix(s.x0, x1, q); s.y = mix(s.y0, y1, e) - Math.sin(e * Math.PI) * (nar ? 60 : 110); s.scale = mix(1, HEADK, q); if (e >= 1) { s.mode = 'head'; sp.isl.wob.x = 1.4; sp.isl.y.v = -120; } }
  else if (s.mode === 'head') { s.x = homeX(); s.scale = HEADK; }
}
const HEADK = .645, HEADY = 45.8;
const homeX = () => sp.isl.x.x + sp.isl.w.x / 2 - 32;
function drawSpark() {
  const s = spark, e = dom.spark, b = .62; e.style.visibility = s.mode === 'hidden' ? 'hidden' : 'visible'; if (s.mode === 'hidden') return;
  const head = s.mode === 'head', k = b * (head ? HEADK : s.scale), y = head ? HEADY + Math.sin(T * 1.7) * .5 : s.y; e.classList.toggle('inisl', head); dom.sparkClip.classList.toggle('inisl', head);
  const sq = 1 - s.land * .10 + clamp(-s.vy / 4200, -.06, .09) * (head ? 0 : 1); e.style.transform = `translate(${(s.x - 50 * k).toFixed(2)}px,${(y - 111 * k).toFixed(2)}px) scale(${(k * (2 - sq)).toFixed(4)},${(k * sq).toFixed(4)})`;
  const w = s.walk, st = w ? Math.sin(w * 3.1) : 0, q = e.Q, R = (g, a, x, yy, ty) => g.setAttribute('transform', `translate(0 ${ty || 0}) rotate(${a.toFixed(1)} ${x} ${yy})`), hp = s.happy > 0;
  R(q.fl, st * 9, 40, 83, -Math.max(0, st) * 5); R(q.fr, st * 9, 60, 83, -Math.max(0, -st) * 5); R(q.ar, hp ? -60 + 14 * Math.sin(T * 13) : st * 14, 68, 74); R(q.al, -st * 14, 68, 74); R(q.ant, hp ? Math.sin(T * 16) * 9 : Math.sin(T * 1.3) * 1.6 + clamp(s.vx * -.03, -8, 8), 30, 21);
  q.up.setAttribute('transform', `translate(0 ${(w ? -Math.abs(st) * 1.3 : .6 * Math.sin(T * 2.2)).toFixed(2)})`);
  const bl = (T + .7) % 4.1 < .12, ex = ptr ? clamp((ptr[0] - s.x) / 120, -2.6, 2.6) : clamp(s.vx * .02, -2.4, 2.4), ey = s.look > 0 ? -2.6 : ptr ? clamp((ptr[1] - y + 40) / 160, -2, 1.6) : 0, r = (x, yy, a, h) => `<rect x="${(x + ex).toFixed(2)}" y="${(yy + ey).toFixed(2)}" width="${a}" height="${h}"/>`; let o = '';
  for (const x of [45, 55]) o += hp ? r(x - 2.5, 47.5, 1.1, 2) + r(x - 1.4, 46.3, 2.8, 1.2) + r(x + 1.4, 47.5, 1.1, 2) : bl ? r(x - 2, 47.2, 4, 1) : s.vy > 200 ? r(x - 2, 43.8, 4, 7.4) : r(x - 1.6, 44.7, 3.2, 5.6) + r(x - 2.1, 45.5, 4.2, 4);
  q.eyes.innerHTML = o + r(49, 54, 2, 1.1);
}

/* ---------- time ---------- */
function stepS(s, dt) { const a = s.w * s.w * (s.to - s.x) - 2 * s.z * s.w * s.v; s.v += a * dt; s.x += s.v * dt; }
function step(dt) {
  dt = Math.min(dt, .05); const n = Math.max(1, Math.ceil(dt / .009)), h = dt / n * (S ? SPEED[S.speed].rate : 1); T += dt;
  for (let j = 0; j < 30; j++) { const i = ev.findIndex(e => e.t <= T); if (i < 0) break; const e = ev.splice(i, 1)[0]; e.f(); }
  for (let j = 0; j < n; j++) { for (const k in sp) { const o = sp[k]; if (o.to !== undefined) stepS(o, h); else for (const q in o) if (o[q] && o[q].to !== undefined) stepS(o[q], h); } const f = sp.fall; if (f.fly) { f.fly.vy += 3000 * h; f.y.x = f.y.to += f.fly.vy * h; f.y.v = 0; f.h.to = clamp(46 + f.fly.vy * .020, 40, 84); f.w.to = clamp(46 - f.fly.vy * .008, 28, 46); if (f.y.x >= f.fly.hitY) { const g = f.fly; f.fly = null; f.w.to = 0; f.h.to = 0; f.y.to = g.hitY + 14; g.then(f.x.x, g.hitY); } } }
  for (let i = 0; i < 6; i++) { const b = sp['b' + i], q = b.fl; if (!q) continue; q.t += dt; const t = Math.min(1, q.t / q.d), e = t * t * (1.9 - .9 * t), a = Math.sin(Math.PI * t); put('b' + i, { x: mix(q.x0, q.hx, e) + a * q.side, y: mix(q.y0, q.hy, e) - a * q.lift }); if (t >= 1) hit(b); }
  for (const k of [...SHAPES, 'stage']) { const s = k === 'stage' ? V.stage : sp[k]; if (s && s.f && (k === 'isl' || !GROUP[k] && k !== 'stage' || !live.wave || live.wave.ready)) s.f.t += dt; }
  for (const k in V.rings) V.rings[k].t += dt;
  sp.px.to = mouse[0]; sp.py.to = mouse[1]; pointing(); stepSpark(dt); desk();
}
/* the chosen desk goes to MayBi as soon as it differs from the one in place */
function desk() {
  live.until = live.until.filter(q => { if (T < q.end && !q.c()) return true; q.ok(); return false; });
  if (V.over || S.step === 'none') return; const key = JSON.stringify(wanted()); live.sync = key === live.applied;
  if (key !== live.key) { live.key = key; live.at = T + (S.finPrev || S.placePrev || S.fxPrev || live.peek ? .09 : 0); live.peek = !!(S.finPrev || S.placePrev || S.fxPrev); }
  if (!live.busy && !live.sync && T >= live.at && live.ready) change().catch(e => { live.busy = false; live.still = false; console.error(e); });
  const w = S.open ? sp.isl.w.x : S.step === 'hello' || S.off ? sp.isl.w.to : sp.isl.w.x, last = V.sentW; if (S.step === 'finale' || S.step === 'free') { if (last !== null) { V.sentW = null; live.w = null; send('width', { w: null }); } } else if (last == null || Math.abs(w - last) >= .5) { V.sentW = live.w = w; send('width', { w: w / W }); }
}
function pointing() { let h = null; if (ptr && S.step === 'corners') for (const k in SPOTS) { const [x, y] = spotAt(k); if (Math.hypot(ptr[0] - x, ptr[1] - y) < 58 * Z) h = 'c' + k; } if (h !== S.hov) { S.hov = h; layout(); } }
// what of the page takes the mouse; everywhere else it reaches the real windows
function solid() {
  const at = [], add = (x, y, w, h) => { if (w > 8 && h > 8) at.push([x - w / 2, y - h / 2, w, h]); }, I = sp.isl; if (!V.over && I.y.x + I.h.x / 2 > 4 && sp.s_isl.to) add(I.x.x, I.y.x, I.w.x, I.h.x);
  if (!V.over) { for (const n of DROPS) if (!dom[n].hidden && !sp[n].gone) add(sp[n].x.x, sp[n].y.x, sp[n].w.x, sp[n].h.x); if (spark.mode === 'free') add(spark.x, spark.y - 34, 54, 68); if (S.step === 'corners') for (const k in SPOTS) { const s = sp['c' + k]; add(s.x.x, s.y.x, s.w.x, s.h.x); } }
  const q = at.map(a => [a[0] / W, a[1] / H, a[2] / W, a[3] / H].map(v => Math.round(v * 2000) / 2000)), t = JSON.stringify(q); if (t !== V.solid) { V.solid = t; send('solid', { at: q }); }
}
const MX = MayBiGlass.MAX, buf = { box: new Float32Array(MX * 4), parm: new Float32Array(MX * 4), tint: new Float32Array(MX * 4), own: new Float32Array(MX), show: new Float32Array(MX), fill: new Float32Array(MX * 3), hole: new Float32Array(32), holeP: new Float32Array(32) };
function draw() {
  let n = 0, m = 0, pic = -1;
  for (const k of SHAPES) { const s = sp[k], show = GROUP[k] || k === 'isl' ? clamp(sp['s_' + k].x, 0, 1) : 1, w = s.w.x, h = s.h.x, x = s.x.x, y = s.y.x; if (w < 3 || h < 3 || show < .005 || y + h / 2 < -4) continue; if (n >= MX) break; if (k === 'dock') pic = n; buf.box.set([x, y, w / 2, h / 2], n * 4); buf.parm.set([Math.min(Math.max(0, s.r.x), w / 2, h / 2), Math.max(.5, s.k.x), calm || s.wob.x < .02 ? 0 : s.wob.x, clamp(s.sel.x, 0, 1)], n * 4); buf.tint.set(s.tint, n * 4); buf.own[n] = clamp(s.own.x, 0, 1); buf.show[n] = show; buf.fill.set(s.f ? [x + s.f.dx, y + s.f.dy, fr(s.f)] : [0, 0, -999], n * 3); n++; }
  for (const k in V.rings) { const g = V.rings[k], b = k === 'isl' ? live.real.isl && box(live.real.isl) : where(k), r = fr(g); if (!b || g.t > 1.2 || m > 7) continue; buf.hole.set([b.x, b.y, b.w / 2, b.h / 2], m * 4); buf.holeP.set([formed(k === 'isl' ? 'finL' : k, b, fin()).r, b.x, b.y - b.h / 2, Math.max(.01, r)], m * 4); m++; }
  if (live.wave && live.wave.shots) for (const q of live.wave.shots) { const f = panel(q.g).f, b = box(live.real[q.g]); if (!f || fr(f) < 1 || m > 7 || !b) continue; buf.hole.set([b.x, b.y, b.w / 2, b.h / 2], m * 4); buf.holeP.set([q.g === 'stage' ? 4 : formed(q.g, b, fin()).r, b.x + f.dx, b.y + f.dy, fr(f)], m * 4); m++; }
  const a = LOOKS[S.from], b = LOOKS[S.to]; if (!V.theme) S.to = S.from; const p = V.pic || barBox(), wide = clamp((sp.dock.w.x / W - .35) * 2.4, 0, 1);
  gl.draw({ W, H, Tg: calm ? 3 : T, flat: clamp(sp.flat.x, 0, 1), n, m, ...buf, thA: a.t, mA: a.m, thB: b.t, mB: b.m, acc: V.acc, light: [sp.px.x, sp.py.x], pic: [p.x - p.w / 2, p.y - p.h / 2, p.w, p.h], picA: V.pic ? clamp(sp.pic.x, 0, 1) * wide : 0, picN: pic, picB: clamp((1 - sp.pic.x) * 14, 0, 1) });
  paintDom(); solid();
}
function tf(e, x, y, s, o) { const a = clamp(o, 0, 1); if (a < .01) { if (e.style.visibility !== 'hidden') e.style.visibility = 'hidden'; return; } e.style.visibility = 'visible'; e.style.transform = `translate(${x.toFixed(2)}px,${y.toFixed(2)}px) scale(${s.toFixed(4)})`; e.style.opacity = a.toFixed(3); }
function ink(e, v) { v = v ? '1' : ''; if (e.dataset.light !== v) e.dataset.light = v; }
function paintDom() {
  const I = sp.isl, l = I.x.x - I.w.x / 2, ib = Math.max(0, I.y.x + I.h.x / 2), e = dom.isl, z = sp.zoom.x, io = clamp(sp.s_isl.x, 0, 1); e.style.transform = `translate(${l.toFixed(2)}px,0)`; e.style.width = Math.max(0, I.w.x).toFixed(1) + 'px'; e.style.height = ib.toFixed(1) + 'px'; e.style.opacity = io; ink(e, lit('isl', I.x.x, 60)); dom.isc.style.transform = `scale(${z.toFixed(4)})`; dom.isc.style.width = Math.max(0, I.w.x / z).toFixed(1) + 'px'; dom.isc.style.height = (ib / z).toFixed(1) + 'px';
  for (const k of DROPS) { const q = k[0], i = +k[1], s = sp[k], b = dom[k]; if (b.hidden) continue; const y = Math.min(s.w.x / b.w0, s.h.x / b.h0); tf(b, s.x.x - b.w0 / 2, s.y.x - b.h0 / 2, Math.max(0, y), (y / Z - .55) * 3.2 * (b.classList.contains('dis') ? .45 : 1)); const d = S.drops[i]; ink(b, q === 'd' ? d && d.look ? d.id === 'white' : lit(k) : b.classList.contains('main') ? 1 : lit(k)); }
  const c = sp.clk, bar = clamp(sp.date.x, 0, 1); tf(dom.clk, c.x.x, c.y.x - 10 * c.s.x, c.s.x, S.off ? 0 : io); ink(dom.clk, lit('isl', I.x.x, 20));
  const dk = clamp(sp.s_dock.x * 3, 0, 1), // the glass fades first, so that the icon under the picture never looks dimmer
     off = V.pic ? clamp((1 - sp.pic.x) * 14, 0, 1) : 1; for (let i = 0; i < ICONS; i++) { const s = sp['i' + i]; tf(dom['i' + i], s.x.x - 32, s.y.x - 32, s.s.x / 64, dk * off * s.s.x / 12); }
  for (const k of ['finL', 'finR', 'note']) { const q = live.faces[k], s = sp[k], o = clamp(sp['s_' + k].x * 3, 0, 1); if (!q || o < .01 || live.still || !q.old && !has(k)) { tf(dom[k], 0, 0, 1, 0); continue; } const age = T - q.t; if (q.old) { tf(dom[k], s.x.x + q.dx, s.y.x + q.dy, 1, o * clamp(1 - age / .14, 0, 1)); continue; }
    const b = where(k), ln = k !== 'note' && fin() === 'line', t = ln ? null : formed(k, b, fin()), near = ln ? 1 : clamp((Math.min(s.w.x / (t.w || 1), s.h.x / (t.h || 1)) - .75) * 5, 0, 1) * clamp(1.6 - Math.abs(s.x.x - t.x) / 25 - Math.abs(s.y.x - t.y) / 25, 0, 1); tf(dom[k], b.x + (ln ? 0 : s.x.x - t.x), b.y + (ln ? 0 : s.y.x - t.y), 1, o * near * clamp(age / .16, 0, 1)); }
  const g = sp.logo, own = drag && drag.k === 'start' ? 's_start' : isBar() || place() === 'dock' ? 's_dock' : place() === 'finder' ? 's_finL' : 's_start', lo = hasLogo() || isBar() ? clamp(Math.max(sp[own].x * 3, g.keep || 0), 0, 1) : 0; g.keep = sp[own].x > .99 ? 1 : Math.max(0, (g.keep || 0) * (sp.s_start.to || sp.s_dock.to ? 1 : .7)); tf(dom.logo, g.x.x - 24, g.y.x - 24, g.s.x / 48, lo * off * g.s.x / 8); dom.logo.firstChild.style.opacity = V.logo ? bar : 1; dom.logo.lastChild.style.opacity = V.logo ? 1 - bar : 0;
  for (const k in SPOTS) { const s = sp['c' + k], [x, y] = spotAt(k), sx = x ? -1 : 1, mid = midSpot(k), r = s.w.x / 2, i = mid ? .46 : .36, b = dom['c' + k], t = dom['l' + k]; tf(b, x + sx * r * i - 24, mid ? y - 24 : y + (y ? -1 : 1) * r * i - 24, clamp(r / 50, .5, 1.3), (r - 24) / 12 * (S.hc[k] === 'None' ? .6 : 1)); ink(b, lit('c' + k)); b.tabIndex = S.step === 'corners' ? 0 : -1;
    const show = S.step === 'corners' && r > 20, tz = Z; if (!show && t.style.visibility === 'hidden') continue; const tw = (t.w0 || (t.w0 = t.offsetWidth)) * tz; tf(t, sx > 0 ? r + 12 : W - r - 12 - tw, mid ? y - 16 * tz : y ? H - 46 * tz : 14, tz, show ? (r - 22) / 5 : 0); }
  const t = sp.tip, tw = dom.tip.w0 || 1; tf(dom.tip, t.x.x - tw / 2, t.y.x - 18, clamp(t.w.x / tw, 0, 1), (t.w.x / tw - .6) * 3); ink(dom.tip, lit('tip'));
  if (live.wave && live.wave.shots) for (const q of live.wave.shots) { const s = q.g === 'stage' ? V.stage : sp[q.g], r = s && s.f ? fr(s.f) : -999; if (r < 0) continue; const x = s.x.x + s.f.dx - q.b.x + q.b.w / 2, y = s.y.x + s.f.dy - q.b.y + q.b.h / 2, v = `radial-gradient(circle at ${x.toFixed(1)}px ${y.toFixed(1)}px,#0000 ${r.toFixed(1)}px,#000 ${(r + 4).toFixed(1)}px)`; q.i.style.maskImage = v; }
  if (sp.dim.to !== V.dim) { V.dim = sp.dim.to; send('dim', { to: V.dim }); } // MayBi lays the shade itself, over the windows but under its panels
  dom.ncard.style.transform = `translate(${(W / 2 - 210).toFixed(1)}px,${(S.low + 22).toFixed(1)}px)`; drawSpark();
}
/* ---------- the wallpaper on this PC: «По обоям» takes its colour from it ---------- */
function tintFrom(im) {
  const c = document.createElement('canvas'); c.width = 24; c.height = 14; const x = c.getContext('2d'); x.drawImage(im, 0, 0, 24, 14); const d = x.getImageData(0, 0, 24, 14).data, m = [0, 0, 0]; for (let i = 0; i < d.length; i += 4) for (let j = 0; j < 3; j++) m[j] += d[i + j] / 255 / (d.length / 4);
  { let t = 0; for (let i = 0; i < 96; i += 4) t += (d[i] * .21 + d[i + 1] * .72 + d[i + 2] * .07) / 255 / 24; V.top = t > .62; }
  const l = m[0] * .21 + m[1] * .72 + m[2] * .07, v = m.map(q => clamp(l + (q - l) * 1.5, 0, 1)), k = .15 / Math.max(.05, l); LOOKS.wall.t = [...v.map(q => clamp(q * k, .02, .4)), l > .55 ? .56 : .34]; const q = .42 / Math.max(.05, l); LOOKS.wall.d = [v.map(a => clamp(a * q, 0, 1)), .34]; dom.stage.style.setProperty('--wm', `rgb(${v.map(a => Math.round(clamp(a * .5 / Math.max(.05, l), 0, 1) * 255)).join()})`);
}

/* ---------- build the page ---------- */
function build() {
  const ids = { stage: 'stage', lay: 'lay', shots: 'shots', isl: 'isl', isc: 'isc', head: 'head', demos: 'demos', tip: 'tip', note: 'note', finL: 'finL', finR: 'finR', clk: 'clk', logo: 'logo', spark: 'spark', sparkClip: 'sparkclip', runw: 'runw', ctx: 'ctx', runm: 'runm', toast: 'toast', ncard: 'ncard', fbig: 'fbig' }; for (const k in ids) dom[k] = $('#' + ids[k]); dom.panes = {}; $$('[data-pane]').forEach(p => { dom.panes[p.dataset.pane] = p; p.inert = true; });
  $$('[data-i]').forEach(e => e.insertAdjacentHTML('afterbegin', ic(e.dataset.i, e.dataset.s || 20))); $('#clock').textContent = now(); setInterval(() => $('#clock').textContent = now(), 5000);
  let hold = null; const at = e => { const r = dom.stage.getBoundingClientRect(); return [(e.clientX - r.left) / U, (e.clientY - r.top) / U]; };
  const area = $('#drops'); DROPS.forEach(n => { const b = el(n[0] === 'd' ? 'drop' : 'pill', '', 'button'); b.type = 'button'; b.hidden = true; area.append(b); dom[n] = b; b.onclick = () => { if (S.noClick && T - S.noClick < .35) { S.noClick = 0; return; } act(b.dataset.id, n); };
    if (n[0] === 'd') { // dragging, only where the order matters
      b.onpointerdown = e => { if (S.step === 'life' && !e.button) { hold = { n: +n[1], p: at(e) }; try { b.setPointerCapture(e.pointerId); } catch (_) { } } };
      b.onpointermove = e => { if (!hold) return; const q = at(e); if (!S.ld) { if (Math.hypot(q[0] - hold.p[0], q[1] - hold.p[1]) < 8) return; for (let i = 0; i < 6; i++) sp['d' + i].hot = false; S.ld = { i: hold.n, x: q[0], y: q[1] }; S.show = S.drops[hold.n].id; paintChoices(); dom.stage.classList.add('grab'); } S.ld.x = q[0]; S.ld.y = q[1]; const j = slotAt(q[0], q[1]); if (j !== S.ld.i) { const i = S.ld.i; S.ld.i = j; moveDrop(i, j); } drops(); };
      b.onpointerup = b.onpointercancel = () => { if (S.ld) { const k = 'd' + S.ld.i; S.ld = null; S.noClick = T; sp[k].wob.x = 1.4; sp.isl.wob.x = 1; dom.stage.classList.remove('grab'); drops(); paintChoices(); } hold = null; };
      b.onkeydown = e => { const v = { ArrowLeft: -1, ArrowRight: 1 }[e.key]; if (!v || S.step !== 'life') return; e.preventDefault(); const i = +n[1], j = i + v; if (j < 0 || j >= S.drops.length) return; moveDrop(i, j); dom['d' + j].focus(); };
    } const hot = v => { if (S.ld || sp[n].hot === v) return; sp[n].hot = v; drops(); if (n[0] === 'd') hint(b.dataset.id, v); }; b.hot = hot; b.onpointerenter = e => { if (e.pointerType === 'mouse') hot(true); }; b.onpointerleave = e => { if (e.pointerType === 'mouse') hot(false); }; b.onfocus = () => { if (b.matches(':focus-visible')) hot(true); }; b.onblur = () => hot(false); });
  for (const k in SPOTS) { const b = el('spot', '', 'button'), t = el('slab'); b.type = 'button'; b.onclick = () => pickSpot(k); $('#spots').append(b, t); dom['c' + k] = b; dom['l' + k] = t; }
  $('#hcs').innerHTML = Object.keys(HC).map(k => `<button type="button" data-hc="${k}">${ic('hc_' + k, 18)}<span>${HC[k]}</span></button>`).join('');
  for (let i = 0; i < ICONS; i++) { const e = el('ico', null, 'img'); e.alt = ''; $('#icons').append(e); dom['i' + i] = e; }
  $('#speednote').textContent = PC.text ? `Этому ПК советуем «${SPEED[PC.best].name}»: ${PC.text}.` : ''; $(`[data-sp="${PC.best}"]`).insertAdjacentHTML('beforeend', '<em>совет</em>'); if (!HOST.we) { $('#wefound').textContent = 'Не найден на этом ПК'; $('[data-wall=we]').disabled = true; }
  $('#accs').innerHTML = ACC.map(a => `<button type="button" data-acc="${a[0]}" style="--c:${a[0]}" aria-label="Акцент: ${a[1]}"></button>`).join('');
  dom.spark.innerHTML = sparkSvg(); dom.spark.Q = {}; ['fl', 'fr', 'al', 'ar', 'ant', 'up', 'eyes'].forEach(k => dom.spark.Q[k] = dom.spark.querySelector('.' + k));
  dom.spark.onclick = () => { S.hat = (S.hat + 1) % HATS.length; hat(); spark.happy = 1.3; if (spark.mode === 'free') jump(300); else sp.isl.wob.x = 1; };
  dom.lay.addEventListener('click', e => { const b = e.target.closest('button'); if (!b) return; const d = b.dataset; if (d.acc) { S.acc = d.acc; accent(); paintChoices(); } else if (d.edge) setEdge(d.edge); else if (d.wall) setWall(d.wall); else if (d.ver) setVer(d.ver); else if (d.al) setAlign(d.al); else if (d.sp) setSpeed(+d.sp); else if (d.hc) setHot(d.hc); else if (d.nl) { S.nlook = d.nl; paintChoices(); } else if (d.rl) { S.rlook = d.rl; popups(); paintChoices(); } });
  dom.stage.addEventListener('pointermove', e => { if (e.pointerType !== 'mouse') return; ptr = at(e); mouse = [ptr[0] / W * 2 - 1, ptr[1] / H * 2 - 1]; });
  addEventListener('keydown', e => { if (e.key === 'Escape') { if (SUB[S.step]) go('win'); else if (S.step === 'corners') go('desk'); } });
  const w = window.chrome && window.chrome.webview; if (w) w.addEventListener('message', e => told(e.data.type, e.data));
  calm = calmUser = !!HOST.calm || matchMedia('(prefers-reduced-motion: reduce)').matches; dom.stage.classList.toggle('calm', calm);
  $('#sprange').oninput = e => setSpeed(+e.target.value);
}
/* the page fills the whole screen of the PC, one to one with it; a low screen shrinks the question a little */
function size() {
  const w = innerWidth, h = innerHeight; if (!w || !h) return; const oW = W, oH = H; U = Math.min(1, h / 800, w / 1240); H = h / U; W = w / U;
  dom.lay.style.transform = `scale(${U})`; dom.lay.style.width = W + 'px'; dom.lay.style.height = H + 'px'; const d = Math.min(devicePixelRatio || 1, cap); gl.resize(Math.round(w * d), Math.round(h * d)); if (S && (oW !== W || oH !== H)) { layout(true); fillDrops(); drops(true); paintChoices(); }
}

const load = s => new Promise((ok, no) => { const i = new Image(); i.onload = () => ok(i); i.onerror = no; i.src = s; });
const plain = () => { const c = document.createElement('canvas'); c.width = 1920; c.height = 1080; const x = c.getContext('2d'), g = x.createLinearGradient(0, 0, 1920, 1080); g.addColorStop(0, '#26485c'); g.addColorStop(1, '#14202c'); x.fillStyle = g; x.fillRect(0, 0, 1920, 1080); return c; };
// a small copy of the desk for the little pictures, so that the big one is not scaled down again and again
function small(im, w, blur) { const c = document.createElement('canvas'), x = c.getContext('2d'); c.width = w; c.height = Math.round(w * im.height / im.width); if (blur) x.filter = `blur(${blur}px) saturate(1.5)`; x.drawImage(im, 0, 0, c.width, c.height); return `url(${c.toDataURL('image/jpeg', .9)})`; }
async function boot() {
  build(); const im = { wall: await load(HOST.wall || 'wall').catch(() => plain()) }; await Promise.all(['400 12px Inter', '500 12px Inter', '600 12px Inter', '700 12px Inter', '700 12px Manrope', '600 12px Manrope', '500 12px Manrope'].map(f => document.fonts.load(f, 'Привет')));
  tintFrom(im.wall); dom.stage.style.setProperty('--wall', small(im.wall, 256)); dom.stage.style.setProperty('--frost', small(im.wall, 640, 5)); gl = MayBiGlass.create($('#cv'), im); if (!gl) throw new Error('webgl2'); reset(); size(); hat(); reset();
  window.QS = { watchScreen, go, act, undo, hint, step, draw, setVer, setAlign, setSpeed, setPlace, pickSpot, setHot, get S() { return S; }, get sp() { return sp; }, get W() { return W; }, get H() { return H; }, at(x, y) { ptr = x == null ? null : [x, y]; }, spark, free, moveDrop, setWall, setEdge, toggle, live, V, run(s) { for (let i = 0; i < s * 60; i++) step(1 / 60); draw(); }, get ev() { return ev; } };
  // everything is drawn once before the page is seen, so that nothing is prepared in the middle of a movement
  const all = [...$$('.pane'), ...$$('.pop')]; dom.stage.classList.add('ready', 'warm'); for (const e of all) e.classList.add('on'); S.drops = Object.keys(LOOKS).map(k => ({ id: k, name: LOOKS[k].name, look: 1 })); fillDrops(); await Promise.all([...document.images].filter(i => i.src).map(i => i.decode().catch(() => { }))); draw(); await frames(3); for (const e of all) e.classList.remove('on'); reset(); fillDrops(); await frames(2); dom.stage.classList.remove('warm');
  send('ready', { gpu: gl.gpu }); const first = (await ask('snap', {})).real; live.ready = true; learn(first); live.applied = live.key = JSON.stringify(wanted()); layout(true); if (window.QSTEST) return; go('hello');
  let last = 0, slow = 0;
  (function loop(t) { requestAnimationFrame(loop); if (last) { const ms = t - last; if (HOST.perf) for (const n of feed.video ? [S.step, 'windows in the glass'] : [S.step]) { const q = perf[n] || (perf[n] = { n: 0, sum: 0, max: 0, slow: 0 }); q.n++; q.sum += ms; q.max = Math.max(q.max, ms); if (ms > 25) q.slow++; q.cap = cap; } step(ms / 1000); bend(ms / 1000); slow = slow * .97 + (ms > 24 ? .03 : 0); if (slow > .55 && cap > .8) { cap = cap > 1.25 ? 1.2 : cap > 1 ? 1 : .75; slow = 0; size(); } } last = t || 0; draw(); })();
}
boot().catch(e => { console.error(e); send('fail', { error: String(e && e.message || e) }); $('#stage').classList.add('fail'); });
})();
