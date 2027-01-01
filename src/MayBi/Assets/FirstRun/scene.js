/* MayBi first run, the page of the approved prototype, version 7. MayBi opens it over the whole screen (FirstRunWindow)
   and gets the choices back as messages. The desk keeps its real size, the setup hangs under the island as drops,
   and a chosen drop becomes the real thing. Colour never floods the screen: beads carry it into every panel. */
(function () {
'use strict';
/* what MayBi tells the page: the apps of this PC, its wallpaper, its hardware. A plain browser gets samples from host.js */
const HOST = window.MB_HOST || {}, send = (type, data) => { const w = window.chrome && window.chrome.webview; if (w) w.postMessage(Object.assign({ type }, data)); };
const $ = s => document.querySelector(s), $$ = s => document.querySelectorAll(s), el = (c, h, t) => { const e = document.createElement(t || 'div'); if (c) e.className = c; if (h != null) e.innerHTML = h; return e; };
const ic = (n, s) => { const g = MB_ICONS[n]; return `<svg class="i" viewBox="0 0 ${g[0]} ${g[0]}" width="${s || 24}" height="${s || 24}" aria-hidden="true"><path d="${g[1]}"/></svg>`; };
const clamp = (v, a, b) => v < a ? a : v > b ? b : v, mix = (a, b, t) => a + (b - a) * t, ease = t => t < .5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2;
const esc = t => String(t).replace(/[&<>"]/g, c => '&#' + c.charCodeAt(0) + ';');
const hex = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16) / 255);
const now = () => { const d = new Date(); return d.getHours() + ':' + ('0' + d.getMinutes()).slice(-2); };
const today = () => { const d = new Date(); return ('0' + d.getDate()).slice(-2) + '.' + ('0' + (d.getMonth() + 1)).slice(-2) + '.' + d.getFullYear(); };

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
const APPS = (HOST.apps || []).map((a, i) => ({ ...a, id: 'a' + i })), DOCK = APPS.slice(0, 6).map(a => a.id), BAR = DOCK.slice(0, 5), app = id => APPS[+id.slice(1)];
const title = id => id === 'logo' ? 'Пуск' : id === 'find' ? 'Поиск' : app(id).name;
const HC = { Start: 'Пуск', TaskView: 'Все окна', Library: 'Библиотека', ShowDesktop: 'Рабочий стол', Note: 'Новая заметка', Assistant: 'May Ai', Media: 'Пауза и музыка', Screenshot: 'Снимок области', Notifications: 'Уведомления', QuickSettings: 'Быстрые настройки', Lock: 'Блокировка', None: 'Выключено' };
const SPOTS = { tl: [0, 0], tr: [1, 0], bl: [0, 1], br: [1, 1], l: [0, .5], r: [1, .5] };
const spotAt = k => { const q = SPOTS[k]; return [q[0] * W, nar ? H * (.56 + q[1] * .24) : q[1] * H]; }, midSpot = k => nar || k.length === 1, edgePad = l => !isBar() && S.edge === (l ? 'left' : 'right') ? 78 : 0;
const spotOk = k => !(k.length === 1 && !isBar() && S.edge === (k === 'l' ? 'left' : 'right'));
const hotSpot = () => S.on.corner && Object.keys(SPOTS).find(k => S.hc[k] === 'Start') || null;
const EX = [560, 400], TG = [520, 440];

let calmUser = false, gl, W = 1920, H = 1080, U = 1, Z = 1, T = 0, S, ev = [], calm = false, mouse = [0, 0], ptr = null, cap = 1.6, nar = false, drag = null;
const V = {}, sp = {}, dom = {}, coarse = () => matchMedia('(hover:none)').matches;
/* ---------- springs ---------- */
function spring(x, w, z) { return { x, v: 0, to: x, w: w || 12, z: z || .8 }; }
function shape(n, o) { o = o || {}; return sp[n] = { n, x: spring(W / 2, o.w, o.z), y: spring(-40, o.w, o.z), w: spring(0, o.w, o.z), h: spring(0, o.w, o.z), r: spring(18, 12, 1), k: spring(8, 9, 1), wob: spring(0, 3.2, 1), sel: spring(0, 14, 1), own: spring(0, 7, 1), tint: [0, 0, 0, 0], f: null, ox: 0, ow: 0, oy: 0, oh: 0 }; }
function aim(n, o) { const s = sp[n]; for (const k in o) { s[k].to = o[k]; if (calm) { s[k].x = o[k]; s[k].v = 0; } } }
function put(n, o) { const s = sp[n]; for (const k in o) { s[k].x = s[k].to = o[k]; s[k].v = 0; } }
const after = (d, f, tag) => calm ? (d > 1.4 ? ev.push({ t: T + d * .5, f, tag }) : f()) : ev.push({ t: T + d, f, tag });
const drop = tag => ev = ev.filter(e => e.tag !== tag);
const SHAPES = ['isl', 'finL', 'finR', 'dock', 'start', 'tab', 'note', 'ctl', 'ctr', 'cbl', 'cbr', 'cl', 'cr', 'tip', 'fall', 'd0', 'd1', 'd2', 'd3', 'd4', 'd5', 'p0', 'p1', 'p2', 'b0', 'b1', 'b2', 'b3', 'b4', 'b5'];

function reset() {
  ev = []; S = { step: 'none', open: false, look: 'wall', from: 'wall', to: 'wall', acc: ACC[0][0], fin: 'caps', finPrev: null, on: { dock: false, stage: false, note: false, corner: false }, ver: 'mb', walign: 'keep', speed: PC.best, ai: HOST.ai || 'off', aiPrev: null, solo: false, place: 'corner', corner: 'br', side: null, win: { winkey: 1, vol: 1, notif: 0, run: 0, menu: 0 }, nlook: 'glow', rlook: 'classic', subPrev: null, placePrev: null, order: LIFE.map(d => d[0]), ld: null, showW: 'winkey', popup: null, life: { music: 1, chat: 1, sun: 1, focus: 0, down: 1, clip: 0 }, show: 'music', edge: 'bottom', wall: HOST.we ? 'we' : 'mb', fx: null, fxPrev: null, kind: 0, glow: false, setup: false, free: false, startOpen: false, winOpen: false, tried: 0, hat: 0, off: true, bare: true, drops: [], pills: [], hov: null, demo: null, near: null, hide: false, spot: 'tl', hc: { tl: 'TaskView', tr: 'Library', bl: 'None', br: 'ShowDesktop', l: 'None', r: 'None' }, low: 0 };
  V.theme = null; still();
  SHAPES.forEach(n => shape(n, /^[dpb]\d/.test(n) ? { w: 13, z: .62 } : n === 'isl' ? { w: 13, z: .74 } : n === 'dock' ? { w: 9, z: .74 } : n.startsWith('fin') ? { w: 10, z: .80 } : { w: 11, z: .76 }));
  sp.dock.tint = [.10, .105, .12, .86]; put('dock', { x: W / 2, y: H - 22, w: W + 16, h: 52, r: 0, k: 20, own: 1 }); put('isl', { x: W / 2, y: -30, w: 30, h: 40, r: 16, k: 26 });
  for (const k in SPOTS) { const [x, y] = spotAt(k); put('c' + k, { x, y, w: 0, h: 0, r: 20, k: 20 }); }
  sp.fx = spring(0, 3.5, 1); sp.flat = spring(0, 7, 1); sp.glow = spring(0, 4, 1); sp.glowR = spring(0, 2.1, 1); sp.dim = spring(0, 4, 1); sp.px = spring(0, 4, 1); sp.py = spring(0, 4, 1); sp.date = spring(1, 9, 1); sp.tray = spring(0, 9, 1); sp.fl = spring(0, 9, 1); sp.fr = spring(0, 9, 1); sp.mag = spring(0, 13, 1); sp.sepA = spring(0, 9, 1); sp.ico = spring(12, 8, .9); sp.icoA = spring(1, 7, 1); sp.zoom = spring(Z, 9, 1);
  ['clk', 'try', 'logo', 'find'].forEach(n => { sp[n] = { x: spring(0, 9, .86), y: spring(0, 9, .86), s: spring(n === 'logo' ? .5 : n === 'find' ? 0 : 1, 10, .86) }; });
  DOCK.forEach(n => sp['i_' + n] = { x: spring(W / 2, 10, .76), y: spring(H - 24, 10, .76), s: spring(0, 11, .76) });
  [0, 1].forEach(i => { sp['w' + i] = { x: spring(0, 8, .84), y: spring(0, 8, .84), w: spring(0, 8, .88), h: spring(0, 8, .88), r: spring(8, 8, 1), a: spring(1, 8, 1) }; });
  Object.assign(spark, { x: W / 2, y: -60, vy: 0, vx: 0, mode: 'hidden', face: 1, scale: 1, walk: 0, happy: 0, wave: 0, land: 0, look: 0, top: null, hop: null, crouch: 0 });
  dom.pane = null; Object.values(dom.panes).forEach(p => p.classList.remove('on')); dom.start.classList.remove('on'); dom.start.inert = true; popups(); layout(true); paintChoices(); accent();
}

/* ---------- where everything stands ---------- */
const isBar = () => S.finPrev ? S.finPrev === 'win' || S.fin !== 'win' && !S.on.dock : !S.on.dock, fin = () => { const f = S.bare || S.off ? 'none' : S.finPrev || S.fin; return f === 'win' ? 'none' : f; }, strip = f => f === 'line' || f === 'wings' || f === 'plates';
const hasLogo = () => !hotSpot();
const place = () => { const p = S.placePrev || S.place; return p === 'finder' && !strip(fin()) ? 'corner' : p; };
const sideHome = () => !isBar() && S.edge === 'right' ? [0, S.on.stage ? .91 : .62] : S.on.stage || S.on.corner && S.hc.r !== 'None' ? [1, .29] : [1, .5];
const items = () => hasLogo() && place() === 'dock' ? ['logo', 'find', ...DOCK] : DOCK;
function dockSlots() {
  const it = items(), e = S.edge, n = it.length, sep = n > DOCK.length ? 16 : 0, pad = 10, s = nar ? n > 6 ? 36 : 42 : 46, g = nar ? 6 : 5, len = n * s + (n - 1) * g + sep, off = i => -len / 2 + s / 2 + i * (s + g) + (i > 1 ? sep : 0);
  if (e === 'bottom') return { s, pad, box: { x: W / 2, y: H - 12 - s / 2 - pad, w: len + pad * 2 + 4, h: s + pad * 2, r: 24 }, at: i => [W / 2 + off(i), H - 12 - pad - s / 2, s], sep: [W / 2 + off(1) + s / 2 + (g + sep) / 2, H - 12 - pad - s / 2] };
  const x = e === 'left' ? 12 + pad + s / 2 : W - 12 - pad - s / 2, cy = nar ? H * .62 : H * .56;
  return { s, pad, box: { x, y: cy, w: s + pad * 2, h: len + pad * 2 + 4, r: 24 }, at: i => [x, cy + off(i), s], sep: [x, cy + off(1) + s / 2 + (g + sep) / 2] };
}
const SIZE = { hello: [500, 148, 0, 152], look: [560, 146, 0, 146], fin: [560, 116, 0, 204], desk: [560, 146, 0, 156], corners: [640, 256, 0, 312], start: [560, 172, 0, 190], startw: [560, 226, 0, 250], win: [560, 256, 0, 276], notif: [560, 282, 0, 282], run: [560, 172, 0, 190], menu: [560, 116, 0, 130], life: [560, 256, 0, 276], air: [600, 186, 0, 216], speed: [600, 268, 0, 318], ai: [560, 262, 0, 276], done: [500, 140, 0, 160], back: [420, 112, 0, 128] };
const islSize = () => { const z = S.open && SIZE[S.step === 'start' && S.ver === 'win' ? 'startw' : S.step] || null; if (!z) return S.off ? [30, 0] : S.hoverOpen ? (nar ? [W - 20, 188] : [452, 188]) : nar ? [150, 41] : [232, 41]; return nar ? [W - 20, z[3] || z[1]] : [z[0] * Z, z[1] * Z]; };

/* the strip at the top: content is rebuilt only when it changes, then measured */
function finBuild(f) {
  const wide = f !== 'wings' || S.hov === 'finL', wr = f !== 'wings' || S.hov === 'finR', st = hasLogo() && !isBar() && place() === 'finder' && strip(f), key = [f, st, wide, wr, nar, isBar()].join();
  if (key !== finBuild.key) {
    finBuild.key = key; const c = (h, t) => `<span class="c" title="${t}">${h}</span>`, seam = '<i class="seam"></i>';
    if (f === 'caps') { dom.finL.innerHTML = '<div class="two2"><span><i>↓</i> 646 КБ/с</span><span><i>↑</i> 318 КБ/с</span></div>'; dom.finR.innerHTML = c('RU', 'Язык') + c(ic('chev', 16), 'Скрытые значки') + c(ic('bell', 17), 'Уведомления') + c(ic('control', 18), 'Быстрые настройки'); }
    else if (strip(f)) {
      dom.finL.innerHTML = (st ? '<span class="room"></span><span class="room"></span>' : '') + (APPS[0] ? c(`<img src="${APPS[0].icon}" alt="" width="17" height="17">` + (wide && !nar ? esc(APPS[0].name) : ''), 'Программа') : '') + c('<i>↓</i>646' + (wide && !nar ? ' <small>КБ/с</small>' : ''), 'Сеть') + (f === 'wings' ? seam : '');
      dom.finR.innerHTML = (f === 'wings' ? seam : '') + c('RU', 'Язык') + (!nar ? c(ic('chev', 16), 'Скрытые значки') : '') + c(ic('control', 18), 'Быстрые настройки') + c(ic('bell', 17) + '<b></b>', 'Уведомления');
    }
    for (const e of [dom.finL, dom.finR]) { e.dataset.f = f; }
    finBuild.w = [dom.finL.offsetWidth, dom.finR.offsetWidth];
  }
  return finBuild.w;
}
function layout(hard) {
  const f = hard ? put : aim, sf = (o, t) => { for (const k in t) { o[k].to = t[k]; if (hard || calm) { o[k].x = t[k]; o[k].v = 0; } } };
  const bar = isBar(), [iw, ih] = islSize(), L = W / 2 - iw / 2, R = W / 2 + iw / 2, hov = S.hov || S.demo;
  f('isl', { x: W / 2, y: S.off ? -34 : ih / 2 - 10, w: iw, h: S.off ? 40 : ih + 20, r: ih > 60 ? 30 : 17, k: 26 }); sp.zoom.to = S.open ? Z : 1;
  // the strip
  const F = fin(), room = !nar || !S.open && !S.hoverOpen, [wl, wr] = finBuild(F === 'none' ? finBuild.last || 'caps' : F); if (F !== 'none') finBuild.last = F;
  const sL = F !== 'none' && room, sR = sL && !bar, grow = k => hov === k ? 6 : 0; let lx, rx, cy = 20;
  if (F === 'line') { f('finL', { x: L + 40, y: 0, w: 0, h: 0 }); f('finR', { x: R - 40, y: 0, w: 0, h: 0 }); lx = 10; rx = W - 10 - wr; cy = 17; } // clear: words on the wallpaper, no glass
  else if (F === 'wings') { f('finL', { x: L - wl / 2 + 20, y: 15.5, w: wl + 40, h: 51, r: 17, k: 12 }); f('finR', { x: R + wr / 2 - 20, y: 15.5, w: wr + 40, h: 51, r: 17, k: 12 }); lx = L - wl; rx = R; }
  else if (F === 'plates') { const g = grow('finL') / 2, q = grow('finR') / 2; f('finL', { x: 12 + (wl + g) / 2, y: 21, w: wl + g, h: 30 + g, r: 16, k: 4 }); f('finR', { x: W - 12 - (wr + q) / 2, y: 21, w: wr + q, h: 30 + q, r: 16, k: 4 }); lx = 12; rx = W - 12 - wr; cy = 21; }
  else { const g = nar ? 20 : 27, a = grow('finL'), b = grow('finR'); f('finL', { x: L - g - wl / 2, y: 11 + a / 2, w: wl + a, h: 62 + a, r: 17, k: 20 }); f('finR', { x: R + g + wr / 2, y: 11 + b / 2, w: wr + b, h: 62 + b, r: 17, k: 20 }); lx = L - g - wl; rx = R + g; cy = 21; }
  if (!sL) f('finL', { x: L + 40, y: 0, w: 0, h: 0 }); if (!sR) f('finR', { x: R - 40, y: 0, w: 0, h: 0 });
  S.fl = [lx, cy, wl]; S.fr = [rx, cy, wr]; sf(sp, {}); sp.fl.to = sL ? 1 : 0; sp.fr.to = sR ? 1 : 0;
  // taskbar or dock
  const sl = dockSlots(), it = items();
  if (bar) f('dock', { x: W / 2, y: H - 22, w: W + 16, h: 52, r: 0, k: 20, own: 1 }); else f('dock', Object.assign({ k: 12, own: 0 }, sl.box));
  const s = nar ? 23 : 26, g = nar ? 11 : 18, x0 = barX(s, g);
  DOCK.forEach((n, i) => { const o = sp['i_' + n]; if (!bar) { const a = sl.at(it.indexOf(n)); stagger(o, { x: a[0], y: a[1], s: a[2] }, hard, i); } else { const j = BAR.indexOf(n); stagger(o, j < 0 ? { x: W / 2, y: H - 24, s: 0 } : { x: x0 + (j + 1) * (s + g), y: H - 24, s }, hard, i); } });
  // the Start icon: one thing, wherever it stands
  const pl = place(), own = !bar && hasLogo() && (pl === 'corner' || pl === 'side' || drag), at = logoAt(); S.at = at;
  sf(sp.logo, { x: at[0], y: at[1], s: at[2] }); const fd = !bar && hasLogo() && !drag && (pl === 'dock' ? [...sl.at(1).slice(0, 2), 1] : pl === 'finder' ? [lx + 47, cy, .62] : null); sf(sp.find, fd ? { x: fd[0], y: fd[1], s: fd[2] } : { x: at[0], y: at[1], s: 0 }); sp.sepA.to = !bar && it.length > DOCK.length ? 1 : 0;
  const tab = own && pl === 'side' && !drag && !edgePad(at[0] < W / 2), tg = hov === 'logo' ? 1.12 : 1; f('tab', tab ? { x: at[0] < W / 2 ? 0 : W, y: at[1], w: 92 * tg, h: 80 * tg, r: 24, k: 30 } : { x: at[0] < W / 2 ? 0 : W, y: at[1], w: 0, h: 0 });
  if (!S.startOpen) f('start', own && !tab ? { x: at[0], y: at[1], w: hov === 'logo' ? 60 : 54, h: hov === 'logo' ? 60 : 54, r: 18, k: drag ? 30 : 10 } : { x: at[0], y: at[1], w: 0, h: 0 });
  else { const q = startBox(); S.sb = q; f('start', { x: q.x, y: q.y, w: q.w, h: q.h, r: 28 * q.k, k: 8 }); if (!bar && pl === 'corner') sp.logo.s.to = 0; }
  { const c = LOOKS[S.look].t, o = S.startOpen; if (o) sp.start.tt = sp.tab.tt = S.look === 'wall' ? [c[0], c[1], c[2], .88] : [c[0], c[1], c[2], Math.max(.92, c[3])]; f('start', { own: o ? 1 : 0 }); f('tab', { own: o ? 1 : 0 }); }
  // clock and tray live in one place only
  const z = S.open ? Z : 1; sf(sp.clk, bar ? { x: W - (nar ? 74 : 92), y: H - 31, s: .88 } : { x: L + 20 * z, y: 20 * z, s: z }); sf({ a: sp.date }, { a: bar ? 1 : 0 });
  sf(sp.try, { x: W - (nar ? 118 : 146), y: H - 24, s: bar ? .9 : 0 });
  // note, corners
  const right = !isBar() && S.edge === 'right', nz = hov === 'note' ? 1.05 : 1, hideN = nar && S.startOpen;
  if (!S.noteFly || hard || !S.on.note) f('note', S.on.note && !hideN ? nar ? { x: 96, y: Math.max(H * .66, 566), w: 166 * nz, h: 112 * nz, r: 20, k: 10 } : { x: W - 132 - (right ? 70 : 0), y: 150, w: 216 * nz, h: 136 * nz, r: 22, k: 10 } : { w: 0, h: 0 });
  const cs = S.step === 'corners';
  for (const k in SPOTS) { const n = 'c' + k, [x, y] = spotAt(k), live = S.hc[k] !== 'None', on = S.on.corner && !hideN && spotOk(k); let rad = 0; if (on && !S.startOpen) rad = cs ? (S.spot === k || hov === n ? 58 : live ? 48 : 36) * (nar ? .8 : Z) : live && (hov === n || hov === 'corner' || S.near === k) ? 50 : 0; f(n, { x, y, w: rad * 2, h: rad * 2, r: rad, k: rad ? 22 : 6, sel: cs && S.spot === k ? 1 : 0 }); }
  sp.icoA.to = cs || nar && S.open ? 0 : 1; if (cs && (F === 'line' || F === 'plates')) sp.fl.to = sp.fr.to = 0;
  // app windows, or MayStage cards at the edge
  const side = right ? -1 : 1, st = S.on.stage, ex = side > 0 ? W - 14 : 14, ls = !isBar() && S.edge === 'left' ? 78 : 0; sp.ico.to = 12 + ls; if (hard || calm) sp.ico.x = sp.ico.to;
  const card = (o, y, w, h, k) => { const u = hov === k || hov === 'stage' ? 1.09 : 1; sf(o, { x: ex - side * (w * u / 2 + (u > 1 ? 6 : 0)), y, w: w * u, h: h * u, r: nar ? 11 : 14, a: 1 }); };
  if (nar) { if (st) { const y = Math.max(H * .62, 536); card(sp.w0, y, 104, 62, 'w0'); card(sp.w1, y + 80, 104, 88, 'w1'); } else { sf(sp.w0, { x: 150, y: H * .68, w: 250, h: 148, r: 8, a: 1 }); sf(sp.w1, { x: 290, y: H * .79, w: 180, h: 152, r: 8, a: 1 }); } }
  else if (st) { const y = H * (side > 0 ? .46 : .625); card(sp.w0, y, 200, 118, 'w0'); card(sp.w1, y + 162, 200, 169, 'w1'); }
  else { sf(sp.w0, { x: Math.max(W * .238, 410) + ls * .6, y: H * .658, w: EX[0], h: EX[1], r: 8, a: 1 }); sf(sp.w1, { x: W - 318 - (right ? 70 : 0), y: H * .635, w: TG[0], h: TG[1], r: 8, a: 1 }); }
  sp.flat.to = S.speed === 2 ? 1 : 0; if (hard) sp.flat.x = sp.flat.to;
  const e = S.fxPrev && S.fxPrev !== 'glow' ? S.fxPrev : S.fx || (S.step === 'speed' ? 'snow' : null), glow = S.glow || S.fxPrev === 'glow'; if (e) { const k = AIR.find(a => a[0] === e)[2]; if (k !== S.kind && sp.fx.x > .05) sp.fx.x = 0; S.kind = k; }
  sp.fx.to = e ? 1 : 0; sp.glow.to = glow ? 1 : 0; if (glow && sp.glow.x < .05) { sp.glowR.x = 80; sp.glowR.v = 0; } sp.glowR.to = glow ? W / 2 + 400 : sp.glowR.to; if (calm) { sp.fx.x = sp.fx.to; sp.glow.x = sp.glow.to; sp.glowR.x = sp.glowR.to; }
  drops(hard); sp.dim.to = S.open ? 1 : 0;
}
function stagger(o, t, hard, i) { const d = hard || calm ? 0 : i * .028; if (!d) { for (const k in t) { o[k].to = t[k]; if (hard || calm) { o[k].x = t[k]; o[k].v = 0; } } } else after(d, () => { for (const k in t) o[k].to = t[k]; }, 'ico' + i); }
const barX = (s, g) => nar ? 34 : winLeft() ? 14 + s / 2 : W / 2 - ((BAR.length + 1) * s + BAR.length * g) / 2 + s / 2;
function logoAt() {
  const s = nar ? 23 : 26, g = nar ? 11 : 18; if (isBar()) return [barX(s, g), H - 24, s / 48];
  if (!hasLogo()) return [W / 2, H - 45, 0]; if (drag) return [drag.x, drag.y, 1]; const p = place(), mv = S.step === 'corners' ? 110 * Z : 0;
  if (p === 'dock') { const a = dockSlots().at(0); return [a[0], a[1], a[2] / 46]; } if (p === 'finder') { const [x, y] = finPos(); return [x, y, .6]; }
  if (p === 'side') { const q = S.side || sideHome(), l = q[0] > 0, e = edgePad(!l); return [l ? W - (e ? 41 + e : 24) : e ? 41 + e : 24, clamp(q[1] * H, 100, H - 100), 1]; }
  const c = S.corner, low = H - (nar && S.edge === 'bottom' && !isBar() ? 118 : 41); return [c[1] === 'r' ? W - 41 - mv : 41 + mv, c[0] === 'b' ? low : 41, 1];
}
function finPos() { const F = fin(), [iw] = islSize(), w = finBuild.w || [0, 0]; return F === 'line' ? [27, 17] : F === 'plates' ? [29, 21] : [W / 2 - iw / 2 - w[0] + 17, 20]; }
/* Start keeps its real size; during the setup it shrinks only if it would touch the panel */
const wide = () => !isBar() && !hotSpot() && place() === 'dock' && S.edge === 'bottom' && !nar;
function startBox() {
  const bar = isBar(), p = place(), wd = wide(); let w = wd ? 790 : 560, h = wd ? 464 : 612; if (nar) { w = W - 20; h = 490; return { k: 1, x: W / 2, y: p === 'finder' ? 54 + h / 2 : H - (!bar && S.edge === 'bottom' ? 92 : bar ? 60 : 14) - h / 2, w, h }; }
  const hs = hotSpot(), at = hs ? [spotAt(hs)[0] < W / 2 ? 0 : W, spotAt(hs)[1], 0] : S.at || logoAt(), top = S.open ? S.low + 12 : 50, free = W / 2 - islSize()[0] / 2 - 26; let k = 1, x, y, avail;
  if (wd || bar && !hs) { avail = sp.dock.y.to - sp.dock.h.to / 2 - 12 - top; k = Math.min(1, avail / h); return { k, x: W / 2, y: sp.dock.y.to - sp.dock.h.to / 2 - 12 - h * k / 2, w: w * k, h: h * k }; }
  if (S.open) k = Math.min(1, Math.max(free / w, (H - 14 - top) / h)); w *= k; h *= k; const l = at[0] < W / 2;
  if (hs) return { k, x: l ? 14 + edgePad(1) + w / 2 : W - 14 - edgePad(0) - w / 2, y: clamp(at[1], 54 + h / 2, H - 14 - h / 2), w, h };
  if (p === 'finder') return { k, x: fin() === 'wings' ? Math.max(12 + w / 2, Math.min(at[0] + w / 2 - 20, S.open ? free - w / 2 + 12 : W)) : 12 + w / 2, y: 48 + h / 2, w, h };
  if (p === 'corner') return { k, x: l ? 14 + edgePad(1) + w / 2 : W - 14 - edgePad(0) - w / 2, y: S.corner[0] === 'b' ? H - 14 - h / 2 : 14 + h / 2, w, h };
  const gap = p === 'dock' ? 48 : edgePad(l) ? 40 : 30; return { k, x: l ? at[0] + gap + w / 2 : at[0] - gap - w / 2, y: clamp(at[1], 14 + h / 2 + 40, H - 14 - h / 2), w, h };
}

/* ---------- drops and buttons under the island ---------- */
function rows() { const k = S.drops.length, n = nar ? k === 4 ? 2 : 3 : 6, w = nar ? k === 4 ? 150 : 114 : 92, h = nar ? 80 : 88, g = nar ? 10 : 13; return { n, w: w * Z, h: h * Z, g: g * Z, bw: w, bh: h }; }
function drops(hard) {
  const f = hard ? put : aim, [iw, ih] = islSize(), q = rows(), k = S.drops.length, hold = S.hold || nar && S.startOpen; let y = ih + 24 * Z;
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
  for (let i = 0; i < 6; i++) { const b = dom['d' + i], d = S.drops[i]; b.hidden = !d; if (!d) continue; b.style.width = q.bw + 'px'; b.style.height = q.bh + 'px'; b.dataset.id = d.id; b.innerHTML = (d.look ? `<span class="mini" data-l="${d.id}"></span>` : d.fin ? FMINI(d.id) : d.sub ? WMINI(d.sub, d.id) : ic(d.i || d.id, d.st ? 25 : 28)) + `<span class="${d.name.length > 9 ? 'sm' : ''}">${d.name}</span>${d.st ? '<small></small>' : ''}<i class="tick">${ic('check', 12)}</i>`; }
  for (let i = 0; i < 3; i++) { const b = dom['p' + i], p = S.pills[i]; b.hidden = !p; if (!p) continue; const v = nar && S.pills.length > 2; b.style.width = (v ? 236 : p.w) + 'px'; b.style.height = '48px'; b.textContent = p.name; b.dataset.id = p.id; b.classList.toggle('main', !!p.main); sp['p' + i].tint = p.main ? [...hex(S.acc), .96] : [0, 0, 0, 0]; put('p' + i, { own: p.main ? 1 : 0 }); }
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
  $$('[data-hc]').forEach(b => b.setAttribute('aria-pressed', b.dataset.hc === S.hc[S.spot])); for (const k in SPOTS) { const e = dom['c' + k], a = S.hc[k]; if (e.dataset.a !== a) { e.dataset.a = a; e.innerHTML = ic('hc_' + a, 24); dom['l' + k].textContent = HC[a]; } e.setAttribute('aria-label', HC[a]); dom['l' + k].classList.toggle('sel', S.spot === k); }
  $('#finnote').textContent = FIN[S.finPrev || S.fin][1]; dom.fbig.dataset.f = S.finPrev || S.fin; if (!S.why) $('#startnote').textContent = (S.ver === 'win' ? ALIGN[S.walign] + ' ' : '') + (hotSpot() ? S.ver === 'win' ? 'Его вызывает угол, значка нет.' : 'Открывается из угла, значка нет. Выберите место, и он вернётся.' : isBar() ? S.ver === 'win' ? 'Значок остаётся на панели задач.' : 'Док выключен, поэтому Пуск стоит на панели задач.' : pnote(place()));
  dom.demos.dataset.n = pv('notif') || 'win'; $('#w_run').textContent = SUB.run[pv('run') || 'win'][1]; $('#w_menu').textContent = SUB.menu[pv('menu') || 'win'][1];
  $('#runnote').textContent = SUB.run[pv('run') || 'win'][1]; $('#menunote').textContent = SUB.menu[pv('menu') || 'win'][1];
  $$('[data-nl]').forEach(b => { b.setAttribute('aria-pressed', !!pv('notif') && b.dataset.nl === S.nlook); b.disabled = !pv('notif'); }); $$('[data-rl]').forEach(b => { b.setAttribute('aria-pressed', pv('run') === 'mod' && b.dataset.rl === S.rlook); b.disabled = pv('run') !== 'mod'; }); $$('.nt').forEach(e => e.dataset.k = S.nlook);
  if (S.step === 'win') S.drops.forEach((d, i) => { const e = dom['d' + i].querySelector('small'), v = S.win[d.id], t = !v ? 'Windows' : SUB[d.id] ? SUB[d.id][v][0] : 'MayBi'; if (e && e.textContent !== t) e.textContent = t; });
  if (S.step === 'life') { let q = 0; S.drops.forEach((d, i) => { const e = dom['d' + i].querySelector('.tick'); if (S.life[d.id]) q++; if (e) e.textContent = S.life[d.id] ? q : ''; }); }
  { const on = S.order.filter(k => S.life[k]); $('#pg').innerHTML = on.length > 1 ? on.map(k => `<i class="${k === S.show ? 'on' : ''}"></i>`).join('') : ''; }
  $('#ainote').textContent = AI[S.aiPrev || S.ai][2];
  { const q = SPEED[S.speed], e = $('#sprange'); e.value = S.speed; e.style.setProperty('--p', S.speed * 50 + '%'); e.setAttribute('aria-valuetext', q.name); $$('[data-sp]').forEach(b => b.setAttribute('aria-pressed', +b.dataset.sp === S.speed)); $$('#facts b').forEach((b, i) => { if (b.textContent !== q.f[i]) b.textContent = q.f[i]; }); $('#facts').dataset.k = S.speed; }
  $('#wallnote').textContent = S.wall === 'we' ? 'Ваши обои останутся как есть.' : 'Картинки, видео и сцены без других программ.';
  { const L = LOOKS[S.look], c = L.t.map(v => Math.round(v * 255)); dom.stage.style.setProperty('--pb', `rgba(${c[0]},${c[1]},${c[2]},.94)`); ink(dom.runw, L.light); ink(dom.ctx, L.light && pv('menu') === 'glass'); }
  $$('.dots i').forEach((d, i) => d.classList.toggle('on', i === STEPS.indexOf(S.step === 'corners' ? 'desk' : SUB[S.step] ? 'win' : S.step)));
}
function accent() { const c = hex(S.acc); V.acc = c; for (let i = 0; i < 3; i++) if (S.pills[i] && S.pills[i].main) sp['p' + i].tint = [...c, .96]; $('#stage').style.setProperty('--acc', S.acc); }

/* ---------- steps ---------- */
function open(step) { S.step = step; S.open = true; S.hoverOpen = false; S.startOpen = S.winOpen = false; S.finPrev = S.fxPrev = S.demo = S.popup = S.why = S.subPrev = S.placePrev = S.aiPrev = S.ld = null; coach(null); dom.stage.dataset.step = step; startPanel(); popups(); pane(step); layout(); }
function pane(n) { if (dom.pane && dom.pane !== dom.panes[n]) { dom.pane.classList.remove('on'); dom.pane.inert = true; } const p = dom.pane = dom.panes[n] || null; if (p) { p.inert = false; const d = p.querySelector('.slot'); if (d) d.append(dom.demos); requestAnimationFrame(() => { if (dom.pane === p) p.classList.add('on'); }); if (calm || window.QSTEST) p.classList.add('on'); } const st = STEPS.includes(n) || n === 'corners' || !!SUB[n]; dom.head.classList.toggle('on', st); dom.head.inert = !st; }
const nav = (b, n, t) => [{ id: 'go:' + b, name: 'Назад', w: 104 }, { id: 'go:' + n, name: t || 'Дальше', w: 148, main: 1 }];
const ROUTE = {
  hello() { S.fresh = true; S.off = false; S.setup = true; S.step = 'hello'; layout(); after(.5, () => { open('hello'); sparkIn(); }); after(.95, () => pour([], [{ id: 'begin', name: 'Начать', w: 128, main: 1 }, { id: 'ready', name: 'Сразу готовый стол', w: 188 }, { id: 'load', name: 'Мои настройки', w: 152 }])); },
  look() { gather(); open('look'); pour(Object.keys(LOOKS).map(k => ({ id: k, name: LOOKS[k].name, look: 1 })), [{ id: 'mix', name: 'Удивите меня', w: 150 }, { id: 'go:fin', name: 'Дальше', w: 148, main: 1 }]); },
  fin() { gather(); open('fin'); pour(Object.keys(FIN).map(k => ({ id: k, name: FIN[k][0], fin: 1 })), nav('look', 'desk')); },
  desk() { gather(); open('desk'); pour(DESK.map(d => ({ id: d[0], name: d[1] })), nav('fin', 'start')); },
  corners() { gather(); S.on.corner = true; open('corners'); pour([], [{ id: 'cornersoff', name: 'Без углов', w: 124 }, { id: 'go:desk', name: 'Готово', w: 148, main: 1 }]); },
  start() { gather(); open('start'); pour(Object.keys(PLACE).map(k => ({ id: k, name: PLACE[k][0], i: PLACE[k][1] })), nav('desk', 'win')); if (!S.seenStart) after(1.3, () => { if (!S.startOpen && !S.winOpen) hotSpot() ? coach(coarse() ? 'Нажмите на угол' : 'Подведите мышь сюда', 'spot') : coach('Нажмите на Пуск', 'logo'); }, 'coach'); },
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
  gather(); pane(null); popups(); S.solo = true; S.open = false; S.step = 'finale'; dom.stage.dataset.step = 'finale'; S.hold = false; S.drops = []; S.pills = []; S.startOpen = S.winOpen = false; S.finPrev = S.fxPrev = S.placePrev = S.demo = S.popup = null; layout(); drops(); paintChoices();
  const list = ['isl', 'finL', 'finR', 'dock', 'start', 'tab', 'note', 'w'].filter(k => sp[k] && sp[k].w.to > 8 && !(k === 'dock' && isBar()));
  after(.75, () => { spark.happy = 2.8; jump(360); V.sweep = { t: 0 }; }, 'fin'); if (!calm) list.forEach((k, i) => after(.55 + i * .13, () => { const s = sp[k]; s.wob.x = k === 'isl' ? 1.1 : 1.5; fill(k, s.x.x, s.y.x - s.h.x / 2); }, 'fin'));
  after(3.1, () => { if (S.step !== 'finale') return; for (const k of list) sp[k].f = null; $('#donetext').textContent = (S.win.winkey && S.ver === 'mb' ? 'Клавиша Win открывает Пуск. ' : '') + 'Остров оживает, когда к нему подводят мышь.'; S.fresh = true; open('done'); spark.happy = 2.2; pour([], [{ id: 'try', name: 'Попробовать', w: 150, main: 1 }, saved() ? SAVED : { id: 'save', name: 'Сохранить как мой стол', w: 224 }, { id: 'undo', name: 'Вернуть Windows', w: 172 }]); }, 'fin');
}
/* «Мой стол»: in MayBi this is a preset, a copy of every setting */
const KEEP = ['look', 'acc', 'fin', 'on', 'ver', 'walign', 'place', 'corner', 'side', 'win', 'nlook', 'rlook', 'order', 'life', 'edge', 'wall', 'fx', 'glow', 'hc', 'hat', 'speed', 'ai'], SAVED = { id: 'saved', name: 'Мой стол сохранён ✓', w: 204 };
const deskNow = () => Object.fromEntries(KEEP.map(k => [k, S[k]]));
// where the drawn panels stand now, in parts of the screen
const panels = () => ['isl', 'dock', 'finL', 'finR'].filter(k => sp[k].w.to > 8 && !(k === 'dock' && isBar())).map(k => ({ id: k, x: (sp[k].x.to - sp[k].w.to / 2) / W, y: (sp[k].y.to - sp[k].h.to / 2) / H, w: sp[k].w.to / W, h: sp[k].h.to / H }));
// the two tips that MayBi shows on the real desk: first the island, then Start
const realTips = () => [['Наведите на остров', 'isl'], hotSpot() ? ['Подведите мышь сюда', 'spot'] : [S.win.winkey || S.ver === 'win' ? 'Нажмите Win или сюда' : 'Нажмите сюда', 'logo']].map(([text, at]) => { const q = tipAt(text, at); return { text, x: q.a[0] / W, y: q.a[1] / H, fx: q.f[0] / W, fy: q.f[1] / H }; });
const copyDesk = () => JSON.stringify(KEEP.map(k => S[k])), saved = () => V.saved === copyDesk();
function saveDesk(n) { V.saved = copyDesk(); send('save', { desk: deskNow() }); S.pills[1] = SAVED; fillDrops(); drops(); sp[n].k.x = 36; sp[n].w.v = -420; spark.happy = 1.6; jump(300); $('#donetext').textContent = 'Он лежит в пресетах, вернуть можно одной кнопкой.'; }
function bringDesk() { const q = JSON.parse(V.saved); KEEP.forEach((k, i) => S[k] = q[i]); S.from = S.to = S.look; S.setup = S.gathered = true; S.off = S.bare = false; still(); accent(); hat(); free(); splash(); }

/* beauty or speed: the desk answers at once. Windows open again at the new speed, the glass turns solid on the last step */
function setSpeed(v) {
  v = clamp(v, 0, 2); if (v === S.speed) return; S.speed = v; still(); paintChoices(); layout(); if (calm) return;
  for (const k of ['w0', 'w1']) { const o = sp[k]; o.w.x = o.w.to * .84; o.h.x = o.h.to * .84; o.a.x = 0; o.w.v = o.h.v = o.a.v = 0; }
  V.sweep = { t: 0 }; sp.isl.wob.x = 1.2; sp.dock.wob.x = 1.6; jump(260);
}
function still() { calm = calmUser || S.speed === 2; if (dom.stage) { dom.stage.classList.toggle('calm', calm); dom.stage.classList.toggle('eco', S.speed === 2); } }

function sub(s) { gather(); open(s); S.popup = s; popups(); pour(Object.keys(SUB[s]).map(k => ({ id: k, name: SUB[s][k][0], sub: s })), [{ id: 'go:win', name: 'Готово', w: 148, main: 1 }]); }
function gather() { if (S.gathered) { S.off = false; return; } S.setup = S.gathered = true; S.off = S.bare = false; S.on.dock = true; layout(); if (spark.mode === 'hidden') sparkIn(); }
function go(n) { S.noteFly = 0; S.solo = false; drop('fin'); finishTheme(); ev = ev.filter(e => /^ico/.test(e.tag || '')); for (const k in sp) sp[k].gone = false; S.free = false; S.hoverOpen = false; coach(null); if (n === 'hello' || n === 'intro') { reset(); after(.45, ROUTE.hello); mark(n); return; } if (S.off) { S.off = false; S.fresh = true; } if (n === 'undo' && !S.on.dock && !S.gathered) gather(); if (spark.mode === 'head') sparkOut(); S.hold = false; ROUTE[n](); mark(n); }
const perf = {};
function mark(n) { send('step', { step: n, perf: HOST.perf ? perf : undefined }); }

/* ---------- colour: beads leave the chosen drop, and each one fills the panel it hits ---------- */
function finishTheme() { if (!V.theme) return; S.from = S.to; V.theme = null; drop('theme'); for (const n of SHAPES) sp[n].f = null; for (let i = 0; i < 6; i++) { sp['b' + i].fl = null; put('b' + i, { w: 0, h: 0 }); } }
function theme(id, n) {
  finishTheme(); S.look = id; paintChoices(); if (calm) { S.from = S.to = id; layout(); return; }
  const d = sp[n], L = LOOKS[id], x0 = d.x.x, y0 = d.y.x; S.to = id; V.theme = { t: 0 }; d.k.x = 38; d.w.v = d.h.v = -620; d.wob.x = 1.6;
  const list = ['isl', 'finL', 'finR', 'dock', 'start', 'tab', 'note'].filter(k => sp[k].w.x > 8 && !(k === 'dock' && isBar())); let last = 0;
  list.forEach((k, i) => {
    const s = sp[k], hw = s.w.to / 2, hh = s.h.to / 2, hx = clamp(x0, s.x.to - hw * .72, s.x.to + hw * .72), hy = k === 'isl' ? s.y.to + hh - 4 : clamp(y0, s.y.to - hh + 6, s.y.to + hh - 6), far = Math.hypot(hx - x0, hy - y0), b = sp['b' + i], t = .30 + far / 2300, t0 = .05 * i; last = Math.max(last, t0 + t);
    const go = () => { put('b' + i, { x: x0, y: y0, w: 30 * Z, h: 30 * Z, r: 15 * Z, k: 30, own: 1 }); b.k.to = 16; b.tint = [...L.d[0], Math.max(.7, L.d[1])]; b.fl = { k, x0, y0, hx, hy, t: 0, d: t, lift: k === 'isl' ? 0 : (hy < y0 ? -1 : 1) * Math.min(90, far * .16), side: (i % 2 ? 1 : -1) * 30 }; };
    i ? after(t0, go, 'theme') : go();
  });
  after(last + .9, () => { finishTheme(); layout(); }, 'theme');
}
function hit(b) { const q = b.fl, s = sp[q.k]; b.fl = null; b.w.to = b.h.to = 0; fill(q.k, q.hx, q.hy); s.wob.x = q.k === 'isl' ? 1.3 : 1.7; if (q.k === 'dock') { s.y.v += 70; if (spark.mode === 'free' && !spark.hop) { spark.vy = -230; spark.happy = Math.max(spark.happy, .8); } } if (q.k === 'isl') { s.h.v += 90; for (const n of SHAPES) if (/^[dp]\d|tip|^c/.test(n) && sp[n].w.x > 4) fill(n, sp[n].x.x, sp[n].y.x - sp[n].h.x / 2); } }
function fill(k, x, y) { const s = sp[k]; s.f = { dx: x - s.x.x, dy: y - s.y.x, t: 0, far: Math.hypot(Math.abs(x - s.x.x) + s.w.x / 2, Math.abs(y - s.y.x) + s.h.x / 2) + 30 }; }
const fr = f => f ? f.far * ease(Math.min(1, f.t / (.45 + f.far / 2600))) : -999;
function lit(n, x, y) { const s = sp[n], t = V.theme && s.f && Math.hypot((x == null ? 0 : x - s.x.x) - s.f.dx, (y == null ? 0 : y - s.y.x) - s.f.dy) < fr(s.f) ? S.to : S.from; return LOOKS[t].light; }

/* a drop that falls on the Windows taskbar and melts it into the dock */
function throwDrop(from, rgb, a, hitY, then) {
  const s = sp[from], f = sp.fall; put('fall', { x: s.x.x, y: s.y.x, w: Math.min(s.w.x, 64), h: Math.min(s.h.x, 52), r: 24, k: 34, own: 1, wob: 2 }); f.tint = [...rgb, a]; f.w.to = 40; f.h.to = 54; f.r.to = 20; f.fly = { vy: -150, hitY, then, x: s.x.x };
  put(from, { w: 0, h: 0 }); if (calm) { f.fly = null; put('fall', { w: 0, h: 0 }); then(s.x.x, hitY); }
}
function splash() { const d = sp.dock; d.wob.x = isBar() ? 5 : 2.4; d.y.v += isBar() ? 60 : 210; if (spark.mode === 'free' && spark.y > H - 120) { spark.vy = -300; spark.happy = Math.max(spark.happy, 1); } }

/* ---------- pointing at a drop shows the thing at once ---------- */
function hint(id, on) {
  const s = S.step; if (!id || id.includes(':')) return;
  if (s === 'fin' && FIN[id]) { S.finPrev = on ? id : null; paintChoices(); layout(); }
  else if (s === 'desk') { S.demo = on && S.on[id] ? id : null; if (S.demo === 'dock') V.sweep = { t: 0 }; else V.sweep = null; if (S.demo === 'note' || S.demo === 'corner') { sp[id === 'note' ? 'note' : 'ctl'].wob.x = .9; } layout(); }
  else if (s === 'start' && PLACE[id]) { const w = S.ver === 'win' && !S.on.dock ? 'Пока видна панель задач, значок Пуска остаётся на ней.' : id === 'dock' ? 'Сначала включите док на прошлом шаге.' : id === 'finder' ? 'Нужен финдер «Полоса», «Крылья» или «Сборная».' : 'Сначала включите док на прошлом шаге.'; S.why = on && !can(id) ? w : on ? pnote(id) : null; if (S.why) $('#startnote').textContent = S.why; else paintChoices(); S.demo = on && can(id) && isOn(id) ? 'logo' : null; S.placePrev = on && can(id) && hasLogo() && id !== S.place ? id : null; if (S.startOpen) startPanel(); layout(); }
  else if (SUB[s]) { S.subPrev = on ? id : null; popups(); paintChoices(); }
  else if (s === 'win') { if (on) S.showW = id; S.popup = on && SUB[id] ? id : null; popups(); paintChoices(); }
  else if (s === 'life' && on) { if (S.show !== id) { S.show = id; sp.isl.wob.x = Math.max(sp.isl.wob.x, .7); } paintChoices(); }
  else if (s === 'air') { S.fxPrev = on ? id : null; layout(); }
  else if (s === 'ai' && AI[id]) { S.aiPrev = on ? id : null; if (on && !calm) sp.isl.wob.x = .7; paintChoices(); }
}
function popups() {
  const p = S.popup, n = pv('notif'), r = pv('run'), m = pv('menu'), c = (e, k, v) => e.classList.toggle(k, !!v);
  c(dom.runw, 'on', p === 'run' && r !== 'mod'); c(dom.runw, 'old', !r); c(dom.runm, 'on', p === 'run' && r === 'mod'); dom.runm.dataset.k = S.rlook;
  c(dom.ctx, 'on', p === 'menu'); c(dom.ctx, 'old', !m); c(dom.ctx, 'glass', m === 'glass'); c(dom.toast, 'on', p === 'notif' && !n); c(dom.ncard, 'on', p === 'notif' && n === 'card'); c(dom.winst, 'left', S.walign === 'left'); dom.winst.style.bottom = isBar() || S.edge !== 'bottom' ? '60px' : '96px'; c(dom.winst, 'on', S.winOpen);
}

function act(id, n) {
  if (!id) return; if (id.startsWith('go:')) return go(id.slice(3));
  if (id === 'begin' || id === 'ready') { const next = id === 'begin' ? 'look' : 'done'; S.pills.forEach((p, i) => { sp['p' + i].gone = true; }); S.open = false; pane(null); S.step = 'melt'; layout(); S.pills.forEach((p, i) => { if ('p' + i !== n) aim('p' + i, { w: 0, h: 0, y: 10 }); }); throwDrop(n, hex(S.acc), .96, H - 46, () => { splash(); aim(n, { w: 0, h: 0 }); gather(); after(.95, () => { S.fresh = true; go(next); }); }); return; }
  if (id === 'load') { send('load'); return; } if (id === 'close') { send('close'); return; }
  if (id === 'mix') { const ks = Object.keys(LOOKS).filter(k => k !== S.look && k !== 'win'), k = ks[Math.random() * ks.length | 0], cs = ACC.filter(a => a[0] !== S.acc); S.acc = cs[Math.random() * cs.length | 0][0]; accent(); spark.happy = 1.2; jump(320); return act(k, 'd' + Object.keys(LOOKS).indexOf(k)); }
  if (id === 'cornersoff') { S.on.corner = false; return go('desk'); }
  if (id === 'save') return saveDesk(n); if (id === 'saved') return; if (id === 'mine') { S.pills.forEach((p, i) => { if ('p' + i !== n) aim('p' + i, { w: 0, h: 0, y: 10 }); }); S.open = false; pane(null); S.step = 'melt'; throwDrop(n, hex(S.acc), .96, H - 46, bringDesk); return; } if (id === 'try') { free(); if (window.chrome && window.chrome.webview) drop('tips'); send('finish', { desk: deskNow(), panels: panels(), tips: realTips() }); return; } if (id === 'undo') return undo(); if (id === 'again') return go('hello');
  const s = S.step, d = sp[n], tap = coarse();
  if (s === 'look') { if (S.look !== id) theme(id, n); }
  else if (s === 'fin') { if (id === 'win') { S.fin = id; S.on.dock = false; } else if (S.fin === 'win') S.on.dock = true; S.fin = id; if (S.place === 'finder' && !strip(id)) S.place = 'corner'; d.y.v = -420; d.k.x = 36; sp.isl.wob.x = 1; sp.finL.wob.x = sp.finR.wob.x = 1; paintChoices(); layout(); }
  else if (s === 'desk') { if (id === 'corner') { d.w.v = d.h.v = -560; d.k.x = 38; S.on.corner = true; for (const k in SPOTS) sp['c' + k].wob.x = 1.2; paintChoices(); layout(); after(.16, () => go('corners')); } else toggle(id, n); }
  else if (s === 'start') { if (!can(id)) { d.wob.x = 2; hint(id, 1); return; } d.w.v = d.h.v = -420; d.k.x = 34; S.why = null; setPlace(id); }
  else if (SUB[s]) { S.win[s] = id === 'win' ? 0 : id; S.subPrev = null; d.y.v = -420; d.k.x = 36; if (s === 'notif' && id === 'isl') { sp.isl.wob.x = 1.3; sp.isl.h.v = 130; } popups(); paintChoices(); }
  else if (s === 'win' && SUB[id]) { d.w.v = d.h.v = -560; d.k.x = 38; S.showW = id; after(.14, () => go(id)); }
  else if (s === 'win') { const on = S.win[id] = S.win[id] ? 0 : 1; d.y.v = on ? -520 : 160; d.k.x = 40; sp.isl.wob.x = .9; S.showW = id; paintChoices(); }
  else if (s === 'life') { const on = S.life[id] = S.life[id] ? 0 : 1; S.show = id; paintChoices(); d.y.v = on ? -520 : 160; d.k.x = 40; sp.isl.wob.x = on ? 1.3 : .5; sp.isl.h.v = on ? 130 : -60; }
  else if (s === 'ai') { S.ai = id; S.aiPrev = null; d.y.v = -420; d.k.x = 36; coach(null); if (id !== 'off') { spark.happy = 2; jump(340); } paintChoices(); }
  else if (s === 'air') { d.w.v = d.h.v = -420; d.k.x = 34; if (id === 'glow') S.glow = !S.glow; else S.fx = S.fx === id ? null : id; if (tap || !(id === 'glow' ? S.glow : S.fx)) S.fxPrev = null; paintChoices(); layout(); }
}
function toggle(id, n) {
  const on = S.on[id] = !S.on[id], d = sp[n]; S.demo = null; V.sweep = null; paintChoices(); d.k.x = 38; d.w.v = d.h.v = on ? -560 : 260;
  if (id === 'note') S.noteFly = 0;
  if (on) { if (id === 'note') { put('note', { x: d.x.x, y: d.y.x + 6, w: 62, h: 62, r: 26, k: 34 }); sp.note.wob.x = 2; } if (id === 'dock') { throwDrop(n, hex(S.acc), .9, H - 46, () => { splash(); S.on.dock = true; if (S.fin === 'win') S.fin = 'caps'; layout(); paintChoices(); after(.5, () => V.sweep = { t: 0 }, 'sweep'); }); if (!calm) { S.on.dock = false; layout(); } return; } }
  else { if (id === 'note') aim(id, { x: d.x.to, y: d.y.to, w: 0, h: 0, k: 34 }); if (id === 'dock') { sp.dock.wob.x = 5; spark.happy = 0; } }
  layout(); if (on && id === 'note' && !calm && !nar) { const tx = sp.note.x.to, low = S.low + 40; drop('note'); S.noteFly = 1; aim('note', { x: d.x.x, y: low, w: 62, h: 70, k: 14 }); after(.17, () => aim('note', { x: tx }), 'note'); after(.52, () => { S.noteFly = 0; layout(); }, 'note'); }
  if (!on && (id === 'note' || id === 'stage')) drop(id === 'note' ? 'note' : 'win'); if (!on && id === 'note') aim('note', { x: d.x.to, y: d.y.to }); paintChoices(); spark.look = on ? 1.4 : 0;
  if (on && id !== 'note') after(.9, () => { S.demo = id; layout(); after(.7, () => { if (S.demo === id && !sp[n].hot) { S.demo = null; layout(); } }, 'demo'); }, 'demo');
}
function setEdge(e) { if (!S.on.dock || S.edge === e) return; S.edge = e; sp.dock.wob.x = 3.4; layout(); paintChoices(); }
function setWall(w) { S.wall = w; paintChoices(); }
function setPlace(p, o) { const hs = hotSpot(); if (hs) { S.hc[hs] = 'None'; coach(null); } Object.assign(S, { place: p, placePrev: null }, o); sp.logo.wob = 1; if (p === 'dock') sp.dock.wob.x = 1.8; if (p === 'finder') sp.finL.wob.x = 1.4; paintChoices(); layout(); if (S.step === 'start' && !nar && !S.startOpen && !(o && o.corner)) after(.55, () => { if (S.step === 'start') startMenu(true); }, 'auto'); }
function setVer(v) { S.ver = v; S.why = null; S.startOpen = false; S.winOpen = v === 'win' && !nar; drop('auto'); coach(null); startPanel(); popups(); paintChoices(); layout(); }

function setAlign(a) { S.walign = a; S.winOpen = !nar; S.why = null; coach(null); popups(); paintChoices(); layout(); }

/* ---------- after the setup: the desk is real and can be touched ---------- */
function free() { S.solo = false; finishTheme(); S.pills = []; S.drops = []; S.open = false; S.step = 'free'; S.free = true; S.tried = 0; S.startOpen = S.winOpen = false; S.popup = S.demo = S.fxPrev = S.finPrev = null; startPanel(); popups(); pane(null); layout(); drops(); mark('free'); sparkHome(); after(1.5, () => coach(coarse() ? 'Нажмите на остров' : 'Наведите на остров', 'isl'), 'tips'); }
// where a tip stands (a), where it grows from (f) and how wide it is
function tipAt(t, at) { const w = t.length * 7.7 + 36, l = sp.logo, up = l.y.to > 120, hs = at === 'spot' && hotSpot() && spotAt(hotSpot()), a = at === 'spark' ? [clamp(spark.x, w / 2 + 14, W - w / 2 - 14), spark.y - 104] : hs ? [hs[0] < W / 2 ? w / 2 + 64 : W - w / 2 - 64, clamp(hs[1], 76, H - 40)] : at === 'isl' ? [W / 2, 78] : [clamp(l.x.to, w / 2 + 14, W - w / 2 - 14), up ? l.y.to - (isBar() ? 56 : place() === 'dock' ? 76 : 62) : l.y.to + 52]; return { w, a, f: at === 'spark' ? [spark.x, spark.y - 60] : hs || (at === 'isl' ? [W / 2, 20] : [l.x.to, l.y.to]) }; }
function coach(t, at) { const d = dom.tip; if (!t) { aim('tip', { w: 0, h: 0 }); S.tip = null; return; } d.textContent = t; S.tip = at; const { w, a, f } = tipAt(t, at); d.style.width = w + 'px'; put('tip', { x: f[0], y: f[1], w: 10, h: 10, r: 17, k: 30 }); aim('tip', { x: a[0], y: a[1], w, h: 36, k: 8 }); }
function hoverIsl(on) { if (!S.free || S.hoverOpen === on) return; S.hoverOpen = on; if (on) { S.show = S.order.find(k => S.life[k]) || 'none'; paintChoices(); if (S.tip === 'isl') { coach(null); S.tried = 1; } pane('play'); } else { pane(null); if (S.tried === 1) { S.tried = 2; after(.5, () => hotSpot() ? coach(coarse() ? 'Нажмите на угол' : 'Подведите мышь сюда', 'spot') : coach('Нажмите Win или сюда', 'logo')); } } layout(); }
function nextShow(d) { const on = S.order.filter(k => S.life[k]); if (on.length < 2) return; S.show = on[(on.indexOf(S.show) + d + on.length) % on.length]; sp.isl.wob.x = .8; paintChoices(); }
const canStart = () => S.step === 'free' || S.step === 'start';
function startMenu(on) { if (!canStart()) return; if (S.ver === 'win') { if (on) { if (S.tip) coach(null); S.seenStart = true; S.tried = 3; drop('auto'); sp.logo.wob = 1; } S.winOpen = on; popups(); return; } if (on && S.tip) coach(null); S.tried = 3; S.seenStart = true; drop('auto'); if (on) { const l = sp.logo, hs = hotSpot(), q = hs && spotAt(hs); put('start', { x: q ? q[0] : l.x.x, y: q ? q[1] : l.y.x, w: 40, h: 40, r: 14 }); } S.startOpen = on; sp.start.wob.x = 1.6; layout(); startPanel(); }
function startPanel() { dom.start.classList.toggle('on', S.startOpen); dom.start.inert = !S.startOpen; dom.start.classList.toggle('wide', wide()); dom.start.classList.toggle('ph', nar); }
function undo() {
  S.solo = false; finishTheme(); S.pills = []; S.drops = []; S.open = false; S.step = 'melt'; pane(null); S.startOpen = S.winOpen = false; S.popup = S.finPrev = S.fxPrev = S.demo = null; startPanel(); popups(); S.glow = false; S.fx = null; S.on.stage = S.on.note = S.on.corner = false; S.wall = HOST.we ? 'we' : 'mb'; if (spark.mode === 'head') sparkOut(); layout(); drops();
  after(.45, () => { S.on.dock = false; S.bare = true; S.gathered = false; sp.dock.wob.x = 5; layout(); });
  after(1.5, () => { S.fresh = true; open('back'); $('#backtext').textContent = V.saved ? 'Ваш стол ждёт в пресетах.' : 'Windows на месте, MayBi ничего не оставил.'; pour([], V.saved ? [{ id: 'mine', name: 'Вернуть мой стол', w: 180, main: 1 }, { id: 'again', name: 'Собрать снова', w: 150 }, { id: 'close', name: 'Закрыть', w: 110 }] : [{ id: 'again', name: 'Собрать снова', w: 164, main: 1 }, { id: 'close', name: 'Закрыть', w: 110 }]); });
}


/* hot corners: pick a place on the desk, then what it does. Start can live there too, and then its icon is gone everywhere else */
function pickSpot(k) { if (S.step !== 'corners') { if (S.hc[k] === 'Start') startMenu(!(S.startOpen || S.winOpen)); return; } S.spot = k; sp['c' + k].wob.x = 1.4; paintChoices(); layout(); }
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
const dockTop = () => sp.dock.y.x - (sp.dock.h.x + sp.dock.oh) / 2 + 1, sideDock = () => !isBar() && S.edge !== 'bottom' && Math.abs(sp.dock.x.x - sp.dock.x.to) < 5 && Math.abs(sp.dock.h.x - sp.dock.h.to) < 14;
const floorAt = x => { if (spark.top) return dockTop(); const d = sp.dock, b = d.w.x > W * .95; if (b) return H - 48; return Math.abs(x - d.x.x) < (d.w.x + d.ow) / 2 - 8 && d.y.x > H * .8 ? d.y.x - d.h.x / 2 + 1 - poke(x) : H - 3; };
function sparkIn() { if (calm) { Object.assign(spark, { mode: 'free', top: null, hop: null, x: sparkGoal(), y: floorAt(sparkGoal()), vy: 0, scale: 1 }); return; } Object.assign(spark, { mode: 'free', top: null, hop: null, x: W / 2 + (nar ? 90 : 190), y: 60, vy: 40, scale: .5, happy: 0 }); sp.isl.wob.x = 1.2; }
function sparkOut() { Object.assign(spark, { mode: 'free', top: null, hop: null, vy: -60, scale: .5 }); }
function sparkHome() { const s = spark; if (s.mode !== 'free') return; s.mode = 'leap'; s.top = s.hop = null; s.t = 0; s.x0 = s.x; s.y0 = s.y; s.happy = 2; }
function jump(v) { if (spark.mode === 'free' && !spark.hop && !calm) spark.vy = -v; }
function sparkGoal() { if (S.winOpen && !winLeft() && !isBar() && !nar) return W / 2 + 345; if (S.startOpen && wide()) return sp.dock.x.to + sp.dock.w.to / 2 + 56; if (S.solo && !isBar() && S.edge === 'bottom') return W / 2; if (isBar()) return nar ? W - 150 : W * .30; if (S.edge === 'bottom') return W / 2 + (nar ? 46 : sp.dock.w.to / 2 - 40); const d = sp.dock; return S.edge === 'left' ? d.x.to + d.w.to / 2 + (nar ? 44 : 74) : d.x.to - d.w.to / 2 - (nar ? 44 : 74); }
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
  const s = spark, e = dom.spark, b = .62; e.style.visibility = s.mode === 'hidden' || nar && (S.startOpen || S.winOpen) ? 'hidden' : 'visible'; if (s.mode === 'hidden') return;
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
  for (const k of SHAPES) { const s = sp[k]; if (s.f) s.f.t += dt; if (s.tt) for (let i = 0; i < 4; i++) s.tint[i] += (s.tt[i] - s.tint[i]) * Math.min(1, calm ? 1 : dt * 6); }
  if (V.sweep) { V.sweep.t += dt / 1.25 * SPEED[S.speed].rate; if (V.sweep.t >= 1) V.sweep = null; }
  sp.px.to = mouse[0]; sp.py.to = mouse[1]; pointing(dt); stepSpark(dt);
}
/* what the mouse is over: real things on the desk answer to it */
const inBox = (s, m) => ptr && Math.abs(ptr[0] - s.x.x) < s.w.x / 2 + (m || 0) && Math.abs(ptr[1] - s.y.x) < s.h.x / 2 + (m || 0) && s.w.x > 8;
function pointing(dt) {
  let h = null, near = null; const covered = S.startOpen && inBox(sp.start) || S.winOpen && ptr && Math.abs(ptr[0] - (S.walign === 'left' ? 312 : W / 2)) < 300 && ptr[1] > H - 596 && ptr[1] < H - 60 || S.open && ptr && ptr[1] < S.low && Math.abs(ptr[0] - W / 2) < islSize()[0] / 2 + 20;
  if (ptr && !covered && !drag) {
    if (S.step === 'corners') { for (const k in SPOTS) { const [x, y] = spotAt(k); if (Math.hypot(ptr[0] - x, ptr[1] - y) < 58 * Z) h = 'c' + k; } }
    else if (S.on.corner) for (const k in SPOTS) { const [x, y] = spotAt(k); if (S.hc[k] !== 'None' && spotOk(k) && Math.hypot(ptr[0] - x, ptr[1] - y) < (S.near === k ? 74 : 44)) near = k; }
    if (!h) { if (ptr[1] < 44 && ptr[0] > S.fl[0] - 4 && ptr[0] < S.fl[0] + S.fl[2] + 4 && sp.fl.to) h = 'finL'; else if (ptr[1] < 44 && ptr[0] > S.fr[0] - 4 && ptr[0] < S.fr[0] + S.fr[2] + 4 && sp.fr.to) h = 'finR'; else if (S.on.note && inBox(sp.note)) h = 'note'; else if (Math.hypot(ptr[0] - sp.logo.x.x, ptr[1] - sp.logo.y.x) < 30 && sp.logo.s.x > .9 && !S.startOpen) h = 'logo'; else if (S.on.stage && inBox(sp.w1)) h = 'w1'; else if (S.on.stage && inBox(sp.w0)) h = 'w0'; }
  }
  if (near !== S.near) { S.near = near; S.nearT = 0; if (!near && S.hide) S.hide = false; layout(); } else if (near) { S.nearT += dt; if (S.nearT > .4 && !S.nearDone) { S.nearDone = true; if (S.hc[near] === 'Start' && canStart() && !S.startOpen && !S.winOpen) startMenu(true); if (S.hc[near] === 'ShowDesktop') { S.hide = true; } } } if (!near) S.nearDone = false;
  sp.w0.a.to = sp.w1.a.to = S.hide || S.step === 'corners' || S.solo && !S.on.stage ? 0 : 1;
  if (h !== S.hov) { S.hov = h; layout(); }
  const d = sp.dock, on = !isBar() && (V.sweep || !drag && !covered && inBox(d, sp.mag.to ? 16 : 0)); sp.mag.to = on ? 1 : 0;
  if (V.sweep) { const e = V.sweep.t, v = S.edge !== 'bottom'; V.mp = v ? d.y.x + (e - .5) * d.h.x : d.x.x + (e - .5) * d.w.x; } else if (on) V.mp = ptr[S.edge === 'bottom' ? 0 : 1];
}
/* dock magnification: 65 %, 110 px to each side, as in MayBi */
function magnify() {
  const m = calm ? 0 : clamp(sp.mag.x, 0, 1.1), d = sp.dock, b = S.edge === 'bottom', ax = b ? 'x' : 'y', list = (isBar() ? [] : items()).map(n => ({ o: n === 'logo' || n === 'find' ? sp[n] : sp['i_' + n], n })); let tot = 0;
  for (const n of ['logo', 'find', ...DOCK]) { const o = n === 'logo' || n === 'find' ? sp[n] : sp['i_' + n]; o.mx = o.my = 0; o.mk = 1; }
  d.ox = d.ow = d.oy = d.oh = 0; V.name = null; if (m < .01 || !list.length) return; const s = dockSlots().s, gs = list.map(q => { const r = Math.min(1, Math.abs(q.o[ax].x - V.mp) / 110); return s * .65 * m * Math.pow(Math.cos(r * Math.PI / 2), 2); });
  gs.forEach((g, i) => { let sh = 0; gs.forEach((v, j) => { if (j < i) sh += v / 2; if (j > i) sh -= v / 2; }); const o = list[i].o; o.mk = 1 + g / s; if (b) { o.mx = sh; o.my = -g / 2; } else { o.my = sh; o.mx = (S.edge === 'left' ? 1 : -1) * g / 2; } tot += g; if (!V.sweep && m > .5 && Math.abs(o[ax].x + (b ? o.mx : o.my) - V.mp) < (s + g) / 2 + 2) V.name = list[i]; });
  if (b) d.ow = tot; else d.oh = tot; S.gs = gs;
}
function poke(x) { if (isBar() || S.edge !== 'bottom' || sp.mag.x < .02) return 0; let p = 0; for (const n of items()) { const o = n === 'logo' || n === 'find' ? sp[n] : sp['i_' + n]; if (Math.abs(o.x.x + (o.mx || 0) - x) < 34) p = Math.max(p, ((o.mk || 1) - 1) * 46 - 9); } return p; }

const MX = MayBiGlass.MAX, buf = { box: new Float32Array(MX * 4), parm: new Float32Array(MX * 4), tint: new Float32Array(MX * 4), own: new Float32Array(MX), fill: new Float32Array(MX * 3), win: new Float32Array(8), winS: new Float32Array(6) };
function draw() {
  magnify(); let n = 0;
  for (const k of SHAPES) { const s = sp[k], top = n < 3; let w = s.w.x + s.ow, h = s.h.x + s.oh, x = s.x.x + s.ox, y = s.y.x + s.oy; if (w < 3 || h < 3) { if (!top) continue; x = W / 2; y = -400; w = h = 2; } if (n >= MX) break; buf.box.set([x, y, w / 2, h / 2], n * 4); buf.parm.set([Math.min(Math.max(0, s.r.x), w / 2, h / 2), Math.max(.5, s.k.x), calm ? 0 : Math.max(0, s.wob.x), clamp(s.sel.x, 0, 1)], n * 4); buf.tint.set(s.tint, n * 4); buf.own[n] = clamp(s.own.x, 0, 1); buf.fill.set(s.f ? [s.x.x + s.f.dx, s.y.x + s.f.dy, fr(s.f)] : [0, 0, -999], n * 3); n++; }
  for (let i = 0; i < 2; i++) { const w = sp['w' + i]; buf.win.set([w.x.x, w.y.x, w.w.x / 2, w.h.x / 2], i * 4); buf.winS.set([w.r.x, clamp(w.a.x, 0, 1), 0], i * 3); }
  const a = LOOKS[S.from], b = LOOKS[S.to]; if (!V.theme) S.to = S.from;
  gl.draw({ W, H, T: calmUser ? 3 : Math.floor(T * SPEED[S.speed].fps) / SPEED[S.speed].fps, Tg: calm ? 3 : T, flat: clamp(sp.flat.x, 0, 1), n, ...buf, thA: a.t, mA: a.m, thB: b.t, mB: b.m, ico: [sp.ico.x, nar ? 64 : 52, nar ? 76 : 96, (nar ? 76 : 96) * 5.1], icoA: clamp(sp.icoA.x, 0, 1), fx: clamp(sp.fx.x, 0, 1), fxKind: S.kind, glow: clamp(sp.glow.x, 0, 1), glowR: Math.max(0, sp.glowR.x), dim: clamp(sp.dim.x, 0, 1), acc: V.acc, light: [sp.px.x, sp.py.x] });
  paintDom();
}
function tf(e, x, y, s, o) { const a = clamp(o, 0, 1); if (a < .01) { if (e.style.visibility !== 'hidden') e.style.visibility = 'hidden'; return; } e.style.visibility = 'visible'; e.style.transform = `translate(${x.toFixed(2)}px,${y.toFixed(2)}px) scale(${s.toFixed(4)})`; e.style.opacity = a.toFixed(3); }
function ink(e, v) { v = v ? '1' : ''; if (e.dataset.light !== v) e.dataset.light = v; }
function paintDom() {
  const I = sp.isl, l = I.x.x - I.w.x / 2, ib = Math.max(0, I.y.x + I.h.x / 2), e = dom.isl, z = sp.zoom.x; e.style.transform = `translate(${l.toFixed(2)}px,0)`; e.style.width = Math.max(0, I.w.x).toFixed(1) + 'px'; e.style.height = ib.toFixed(1) + 'px'; ink(e, lit('isl', I.x.x, 60)); dom.isc.style.transform = `scale(${z.toFixed(4)})`; dom.isc.style.width = Math.max(0, I.w.x / z).toFixed(1) + 'px'; dom.isc.style.height = (ib / z).toFixed(1) + 'px';
  for (const [q, n] of [['d', 6], ['p', 3]]) for (let i = 0; i < n; i++) { const k = q + i, s = sp[k], b = dom[k]; if (b.hidden) continue; const w0 = parseFloat(b.style.width), h0 = parseFloat(b.style.height), y = Math.min(s.w.x / w0, s.h.x / h0); tf(b, s.x.x - w0 / 2, s.y.x - h0 / 2, Math.max(0, y), (y / Z - .55) * 3.2 * (b.classList.contains('dis') ? .45 : 1)); const d = S.drops[i]; ink(b, q === 'd' ? d && d.look ? d.id === 'white' : lit(k) : b.classList.contains('main') ? 1 : lit(k)); }
  for (const n of DOCK) { const s = sp['i_' + n]; tf(dom['i_' + n], s.x.x + s.mx - 32, s.y.x + s.my - 32, s.s.x * s.mk / 64, s.s.x / 14); }
  const c = sp.clk, bar = clamp(sp.date.x, 0, 1); tf(dom.clk, c.x.x, c.y.x - 10 * c.s.x, c.s.x, S.off && !isBar() ? 0 : 1); dom.date.style.opacity = bar; ink(dom.clk, bar < .5 && lit('isl', I.x.x, 20));
  tf(dom.tray, sp.try.x.x - 50, sp.try.y.x - 12, sp.try.s.x, sp.try.s.x * 1.6 - .5);
  const F = S.fl || [0, 20, 0], G = S.fr || [W, 20, 0], FL = sp.finL, FR = sp.finR, cap = fin() === 'caps' || fin() === 'none', dl = cap ? FL.x.x - FL.x.to : sp.isl.x.x - sp.isl.w.x / 2 - (W / 2 - sp.isl.w.to / 2);
  tf(dom.finL, (S.finX == null ? F[0] : F[0]) + (fin() === 'wings' ? dl : cap ? dl : 0), F[1] - 21, 1, sp.fl.x * (cap ? clamp((FL.w.x / (F[2] || 1) - .6) * 3, 0, 1) : 1)); tf(dom.finR, G[0] + (fin() === 'wings' ? -dl : cap ? FR.x.x - FR.x.to : 0), G[1] - 21, 1, sp.fr.x * (cap ? clamp((FR.w.x / (G[2] || 1) - .6) * 3, 0, 1) : 1)); { const ln = fin() === 'line'; ink(dom.finL, ln ? V.top : lit('finL', F[0] + 40, 20)); ink(dom.finR, ln ? V.top : lit('finR', G[0] + G[2] - 40, 20)); }
  dom.temp.style.opacity = clamp(bar * 2 - 1, 0, 1) * clamp((60 - ib) / 15, 0, 1);
  const pl = place(), lk = hasLogo() && !isBar() ? pl === 'dock' ? 'dock' : pl === 'finder' ? 'finL' : 'start' : 'dock', lc = lk === 'finL' && fin() === 'line', g = sp.logo, m = 1 - bar, wg = S.hov === 'logo' || S.demo === 'logo' ? 1.12 : 1; g.g = (g.g || 1) + (wg - (g.g || 1)) * .2; tf(dom.logo, g.x.x + (g.mx || 0) - 24, g.y.x + (g.my || 0) - 24, g.s.x * (g.mk || 1) * g.g, g.s.x * 3); g.vw = (g.vw || 0) + ((S.ver === 'win' ? 1 : 0) - (g.vw || 0)) * .18; { const o = clamp(m * 2 - .6, 0, 1) * (1 - g.vw); dom.logo.firstChild.style.opacity = 1 - o; dom.logo.lastChild.style.opacity = o; dom.logo.firstChild.style.transform = `scale(${1 - .42 * m})`; } ink(dom.logo, m > .5 && (lc ? V.top : lit(lk, g.x.x, g.y.x))); dom.logo.classList.toggle('air', lc); dom.find.classList.toggle('air', lc);
  const q = sp.find; tf(dom.find, q.x.x + (q.mx || 0) - 24, q.y.x + (q.my || 0) - 24, q.s.x * (q.mk || 1), q.s.x * 3); ink(dom.find, lc ? V.top : lit(lk, q.x.x, q.y.x));
  if (!isBar()) { const a = dockSlots(), v = S.edge !== 'bottom'; let sh = 0; if (sp.mag.x > .01 && S.gs && S.gs.length > 6) S.gs.forEach((t, i) => sh += i < 2 ? t / 2 : -t / 2); dom.dsep.style.width = (v ? 26 : 1) + 'px'; dom.dsep.style.height = (v ? 1 : 26) + 'px'; tf(dom.dsep, a.sep[0] + (v ? -13 : sh), a.sep[1] + (v ? sh : -13), 1, sp.sepA.x * clamp(1 - Math.abs(sp.dock.x.x - sp.dock.x.to) / 40, 0, 1)); } else tf(dom.dsep, 0, 0, 1, 0);
  const N = sp.note, nw = nar ? 166 : 216, nh = nar ? 112 : 136, nz = Math.min(N.w.x / nw, N.h.x / nh); dom.note.style.width = nw + 'px'; dom.note.style.height = nh + 'px'; tf(dom.note, N.x.x - nw / 2, N.y.x - nh / 2, Math.max(0, nz), (nz - .62) * 3 * clamp(1.5 - Math.abs(N.x.x - N.x.to) / 50 - Math.abs(N.y.x - N.y.to) / 50, 0, 1)); ink(dom.note, lit('note'));
  for (const k in SPOTS) { const s = sp['c' + k], [x, y] = spotAt(k), sx = x ? -1 : 1, mid = midSpot(k), r = s.w.x / 2, i = mid ? .46 : .36, b = dom['c' + k], t = dom['l' + k]; tf(b, x + sx * r * i - 24, mid ? y - 24 : y + (y ? -1 : 1) * r * i - 24, clamp(r / 50, .5, 1.3), (r - 24) / 12 * (S.hc[k] === 'None' ? .6 : 1)); ink(b, lit('c' + k)); b.tabIndex = S.step === 'corners' ? 0 : -1;
    const show = S.step === 'corners' ? sp.zoom.x > 0 && r > 20 : S.near === k, tz = S.step === 'corners' ? Z : 1, tw = t.offsetWidth * tz; tf(t, sx > 0 ? r + 12 : W - r - 12 - tw, mid ? y - 16 * tz : y ? H - 46 * tz : 14, tz, show && !S.startOpen ? (r - 22) / 5 : 0); }
  const p = sp.start, wd = dom.start.classList.contains('wide'), pw = nar ? W - 20 : wd ? 790 : 560, ph = nar ? 490 : wd ? 464 : 612, pz = Math.min(p.w.x / pw, p.h.x / ph), tz = S.sb ? S.sb.k : 1; dom.start.style.width = pw + 'px'; dom.start.style.height = ph + 'px'; tf(dom.start, p.x.x - pw / 2, p.y.x - ph / 2, Math.max(0, pz), S.startOpen ? (pz / tz - .6) * 3 : (pz / tz - .8) * 5); ink(dom.start, lit('start'));
  const t = sp.tip, tw = parseFloat(dom.tip.style.width) || 1; tf(dom.tip, t.x.x - tw / 2, t.y.x - 18, clamp(t.w.x / tw, 0, 1), (t.w.x / tw - .6) * 3); ink(dom.tip, lit('tip'));
  const nm = V.name; if (nm) { const o = nm.o, tx = title(nm.n); if (dom.nm.textContent !== tx) dom.nm.textContent = tx; const v = S.edge, w = dom.nm.offsetWidth, r = dockSlots().s * o.mk / 2 + 12; tf(dom.nm, v === 'bottom' ? o.x.x + o.mx - w / 2 : v === 'left' ? o.x.x + o.mx + r : o.x.x + o.mx - r - w, v === 'bottom' ? o.y.x + o.my - r - 28 : o.y.x + o.my - 14, 1, (sp.mag.x - .5) * 3); } else tf(dom.nm, 0, 0, 1, 0);
  dom.ncard.style.transform = `translate(${(W / 2 - 210).toFixed(1)}px,${(S.low + 22).toFixed(1)}px)`; drawSpark();
}

/* ---------- windows and desktop icons are drawn once, then live as textures ---------- */
function windows(im) {
  const mk = (w, h, f, k) => { const c = document.createElement('canvas'); k = k || 2; c.width = w * k; c.height = h * k; const x = c.getContext('2d'); x.scale(k, k); f(x, w, h); return c; };
  const rr = (x, a, b, w, h, r, c) => { if (c) x.fillStyle = c; x.beginPath(); x.roundRect(a, b, w, h, r); x.fill(); };
  const gi = (x, n, a, b, s, c) => { const g = MB_ICONS[n], k = s / g[0]; x.save(); x.translate(a, b); x.scale(k, k); x.fillStyle = c || '#e8e8e8'; x.fill(new Path2D(g[1])); x.restore(); };
  const tx = (x, t, a, b, f, c, al) => { x.font = f || '400 12px Inter'; x.fillStyle = c || '#f0f0f0'; x.textAlign = al || 'left'; x.fillText(t, a, b); x.textAlign = 'left'; };
  const folder = (x, a, b, s, pic) => { const u = s / 48; x.save(); x.translate(a, b); x.scale(u, u); rr(x, 3, 8, 20, 12, 3, '#d99a1c'); rr(x, 3, 11, 42, 30, 3.5, '#e2a526'); if (pic) { x.fillStyle = '#f4f6f8'; x.fillRect(9, 9, 30, 18); x.fillStyle = pic; x.fillRect(11, 11, 26, 14); } const g = x.createLinearGradient(0, 16, 0, 42); g.addColorStop(0, '#ffdd7c'); g.addColorStop(1, '#f6bd3c'); rr(x, 3, 16, 42, 26, 3.5, g); x.restore(); };
  const file = (x, a, b, s, label, col) => { const u = s / 48; x.save(); x.translate(a, b); x.scale(u, u); x.fillStyle = '#f5f6f8'; x.beginPath(); x.moveTo(11, 5); x.lineTo(29, 5); x.lineTo(38, 14); x.lineTo(38, 43); x.lineTo(11, 43); x.closePath(); x.fill(); x.fillStyle = '#cdd2d9'; x.beginPath(); x.moveTo(29, 5); x.lineTo(38, 14); x.lineTo(29, 14); x.closePath(); x.fill(); rr(x, 7, 24, 27, 12, 2.5, col); x.font = '700 8.5px Inter'; x.fillStyle = '#fff'; x.textAlign = 'center'; x.fillText(label, 20.5, 33); x.restore(); };
  const photo = (x, a, b, w, h) => { const i = im.wall, r = Math.max(w / i.width, h / i.height); x.save(); x.beginPath(); x.roundRect(a, b, w, h, 3); x.clip(); x.drawImage(i, a + w / 2 - i.width * r / 2, b + h / 2 - i.height * r / 2, i.width * r, i.height * r); x.restore(); };
  const ctl = (x, w, y) => { gi(x, 'min', w - 128, y, 14); gi(x, 'max', w - 81, y, 13); gi(x, 'close', w - 34, y - 1, 15); };
  const explorer = mk(EX[0], EX[1], (x, w, h) => {
    x.fillStyle = '#1b1f22'; x.fillRect(0, 0, w, h); rr(x, 8, 7, 222, 40, [8, 8, 0, 0], '#2a2f33'); folder(x, 18, 15, 18); tx(x, 'Проекты', 44, 29, '500 12px Inter'); gi(x, 'close', 206, 18, 12, '#b9bec2'); gi(x, 'add', 242, 17, 14, '#c9cdd0'); ctl(x, w, 18);
    x.fillStyle = '#2a2f33'; x.fillRect(0, 40, w, 44); ['left', 'right', 'up', 'sync'].forEach((n, i) => gi(x, n, 14 + i * 28, 54, 15, i === 1 ? '#70777c' : '#e2e5e7')); rr(x, 130, 47, w - 300, 30, 5, '#1f2326'); gi(x, 'pc', 139, 54, 15, '#c6cbcf'); ['Документы', 'Проекты'].reduce((a, t) => { gi(x, 'cright', a, 56, 12, '#8f969b'); tx(x, t, a + 15, 66); return a + 24 + x.measureText(t).width; }, 160); rr(x, w - 160, 47, 150, 30, 5, '#1f2326'); tx(x, 'Поиск', w - 148, 66, null, '#9aa1a6'); gi(x, 'search', w - 34, 54, 15, '#9aa1a6');
    x.fillStyle = '#23282b'; x.fillRect(0, 84, w, 38); gi(x, 'add', 14, 95, 16, '#8ecbff'); tx(x, 'Создать', 35, 107, '500 12px Inter'); ['cut', 'copy', 'rename', 'share', 'trash'].forEach((n, i) => gi(x, n, 106 + i * 32, 95, 16, '#c3c9cd')); gi(x, 'sort', 280, 95, 16); tx(x, 'Сортировать', 301, 107); gi(x, 'grid', 398, 95, 16); tx(x, 'Просмотр', 419, 107);
    x.fillStyle = '#1b1f22'; x.fillRect(0, 122, 150, h); [['home', 'Главная'], ['pictures', 'Галерея'], 0, ['desktop', 'Рабочий стол'], ['down', 'Загрузки'], ['doc', 'Документы', 1], ['image', 'Картинки'], ['music', 'Музыка'], 0, ['pc', 'Компьютер']].reduce((y, q) => { if (!q) { x.fillStyle = '#31373b'; x.fillRect(12, y + 4, 126, 1); return y + 9; } if (q[2]) { rr(x, 5, y, 140, 26, 5, '#2f363b'); rr(x, 5, y + 6, 3, 14, 1.5, '#8ecbff'); } gi(x, q[0], 15, y + 5, 15, ['#8ecbff', '#7fd1b9', '#e7b96a', '#9db4ff'][q[1].length % 4]); tx(x, q[1], 37, y + 17); return y + 27; }, 129);
    x.fillStyle = '#20252a'; x.fillRect(150, 122, w, h); const it = [['f', 'Дизайн', '#7aa7c9'], ['f', 'Съёмка', '#8d8f78'], ['f', 'Музыка'], ['f', 'Идеи', '#b08968'], ['p', 'Горы.jpg'], ['d', 'План.pdf', 'PDF', '#d4483b'], ['d', 'Смета.xlsx', 'XLS', '#1f8f55'], ['d', 'Заметки.txt', 'TXT', '#6c757d']];
    it.forEach((q, i) => { const a = 158 + (i % 4) * 99, b = 134 + (i / 4 | 0) * 118; if (i === 4) { rr(x, a + 2, b - 3, 94, 110, 6, '#2f3a42'); } if (q[0] === 'f') folder(x, a + 15, b, 68, q[2]); else if (q[0] === 'p') photo(x, a + 9, b + 12, 80, 48); else file(x, a + 16, b + 2, 64, q[2], q[3]); tx(x, q[1], a + 49, b + 86, null, null, 'center'); });
    x.fillStyle = '#1b1f22'; x.fillRect(0, h - 24, w, 24); tx(x, 'Элементов: 8      Выбран 1 элемент: 2,4 МБ', 14, h - 8, '400 11px Inter', '#b4babe');
  });
  const tele = mk(TG[0], TG[1], (x, w, h) => {
    x.fillStyle = '#17212b'; x.fillRect(0, 0, w, h); tx(x, 'Telegram', 12, 19, '500 11.5px Inter', '#8a98a5'); ctl(x, w, 7); rr(x, 48, 36, 142, 30, 15, '#242f3d'); tx(x, 'Поиск', 62, 55, null, '#7f8d99'); ['#aab6c0', '#aab6c0', '#aab6c0'].forEach((c, i) => rr(x, 16, 45 + i * 5, 16, 2, 1, c));
    [['А', 'Анна', 'Жду скриншот', '18:02', '#e58a63', 1], ['К', 'Команда', 'Макет готов', '17:40', '#5b9bd5'], ['С', 'Сохранённое', 'Ссылка на обои', '16:11', '#5fb0e5'], ['М', 'Миша', 'Созвон завтра?', '15:08', '#8a7bd8'], ['Н', 'Новости', 'Вышло обновление', '14:30', '#58b58a']].forEach((q, i) => { const y = 78 + i * 62; if (q[5]) { x.fillStyle = '#2b5278'; x.fillRect(0, y, 200, 62); } x.fillStyle = q[4]; x.beginPath(); x.arc(32, y + 31, 20, 0, 7); x.fill(); tx(x, q[0], 32, y + 36, '600 15px Inter', '#fff', 'center'); tx(x, q[1], 62, y + 26, '600 12.5px Inter'); tx(x, q[2], 62, y + 45, '400 11.5px Inter', q[5] ? '#d5e2ee' : '#8a98a5'); tx(x, q[3], 190, y + 26, '400 10.5px Inter', '#8a98a5', 'right'); });
    x.fillStyle = '#0e1621'; x.fillRect(200, 28, w, h); x.fillStyle = '#17212b'; x.fillRect(200, 28, w, 48); tx(x, 'Анна', 216, 50, '600 13px Inter'); tx(x, 'в сети', 216, 66, '400 11.5px Inter', '#6ab3f3'); gi(x, 'search', w - 68, 44, 17, '#8a98a5'); gi(x, 'more', w - 34, 44, 17, '#8a98a5');
    let y = 92; [[1, 'Что у тебя с рабочим столом?', '17:58'], [0, 'Собираю новый в MayBi', '17:59'], [1, 'Док и остров?', '18:00'], [0, 'И всё остальное тоже', '18:01'], [1, 'Жду скриншот', '18:02']].forEach(m => { x.font = '400 12.5px Inter'; const tw = x.measureText(m[1]).width + 62, px = m[0] ? 214 : w - 14 - tw; rr(x, px, y, tw, 34, 12, m[0] ? '#182533' : '#2b5278'); tx(x, m[1], px + 12, y + 21, '400 12.5px Inter'); tx(x, m[2], px + tw - 10, y + 24, '400 10px Inter', m[0] ? '#6d7f8f' : '#a9c6e0', 'right'); y += 42; });
    x.fillStyle = '#17212b'; x.fillRect(200, h - 46, w, 46); gi(x, 'attach', 212, h - 32, 18, '#8a98a5'); tx(x, 'Сообщение', 242, h - 18, '400 12.5px Inter', '#7f8d99'); gi(x, 'emoji', w - 66, h - 32, 18, '#8a98a5'); gi(x, 'mic', w - 34, h - 32, 18, '#8a98a5');
  });
  return [explorer, tele, mk(1, 1, () => {})]; // the icons of this PC are already on its picture of the desk
}

/* ---------- the wallpaper on this PC: «По обоям» takes its colour from it ---------- */
function tintFrom(im) {
  const c = document.createElement('canvas'); c.width = 24; c.height = 14; const x = c.getContext('2d'); x.drawImage(im, 0, 0, 24, 14); const d = x.getImageData(0, 0, 24, 14).data, m = [0, 0, 0]; for (let i = 0; i < d.length; i += 4) for (let j = 0; j < 3; j++) m[j] += d[i + j] / 255 / (d.length / 4);
  { let t = 0; for (let i = 0; i < 96; i += 4) t += (d[i] * .21 + d[i + 1] * .72 + d[i + 2] * .07) / 255 / 24; V.top = t > .62; }
  const l = m[0] * .21 + m[1] * .72 + m[2] * .07, v = m.map(q => clamp(l + (q - l) * 1.5, 0, 1)), k = .15 / Math.max(.05, l); LOOKS.wall.t = [...v.map(q => clamp(q * k, .02, .4)), l > .55 ? .56 : .34]; const q = .42 / Math.max(.05, l); LOOKS.wall.d = [v.map(a => clamp(a * q, 0, 1)), .34]; dom.stage.style.setProperty('--wm', `rgb(${v.map(a => Math.round(clamp(a * .5 / Math.max(.05, l), 0, 1) * 255)).join()})`);
}

/* ---------- build the page ---------- */
function build() {
  const ids = { stage: 'stage', lay: 'lay', isl: 'isl', isc: 'isc', head: 'head', demos: 'demos', start: 'startp', tip: 'tip', temp: 'temp', note: 'note', finL: 'finL', finR: 'finR', clk: 'clk', date: 'date', tray: 'tray', logo: 'logo', find: 'find', dsep: 'dsep', nm: 'nm', spark: 'spark', sparkClip: 'sparkclip', runw: 'runw', ctx: 'ctx', winst: 'winst', runm: 'runm', toast: 'toast', ncard: 'ncard', fbig: 'fbig' }; for (const k in ids) dom[k] = $('#' + ids[k]); dom.panes = {}; $$('[data-pane]').forEach(p => { dom.panes[p.dataset.pane] = p; p.inert = true; });
  $$('[data-i]').forEach(e => e.insertAdjacentHTML('afterbegin', ic(e.dataset.i, e.dataset.s || 20))); $('#clock').textContent = now(); dom.date.textContent = today(); setInterval(() => $('#clock').textContent = now(), 5000);
  let hold = null; const at = e => { const r = dom.stage.getBoundingClientRect(); return [(e.clientX - r.left) / U, (e.clientY - r.top) / U]; };
  const box = $('#drops'); ['d0', 'd1', 'd2', 'd3', 'd4', 'd5', 'p0', 'p1', 'p2'].forEach(n => { const b = el(n[0] === 'd' ? 'drop' : 'pill', '', 'button'); b.type = 'button'; b.hidden = true; box.append(b); dom[n] = b; b.onclick = () => { if (S.noClick && T - S.noClick < .35) { S.noClick = 0; return; } act(b.dataset.id, n); };
    if (n[0] === 'd') { // dragging, only where the order matters
      b.onpointerdown = e => { if (S.step === 'life' && !e.button) { hold = { n: +n[1], p: at(e) }; try { b.setPointerCapture(e.pointerId); } catch (_) { } } };
      b.onpointermove = e => { if (!hold) return; const q = at(e); if (!S.ld) { if (Math.hypot(q[0] - hold.p[0], q[1] - hold.p[1]) < 8) return; for (let i = 0; i < 6; i++) sp['d' + i].hot = false; S.ld = { i: hold.n, x: q[0], y: q[1] }; S.show = S.drops[hold.n].id; paintChoices(); dom.stage.classList.add('grab'); } S.ld.x = q[0]; S.ld.y = q[1]; const j = slotAt(q[0], q[1]); if (j !== S.ld.i) { const i = S.ld.i; S.ld.i = j; moveDrop(i, j); } drops(); };
      b.onpointerup = b.onpointercancel = () => { if (S.ld) { const k = 'd' + S.ld.i; S.ld = null; S.noClick = T; sp[k].wob.x = 1.4; sp.isl.wob.x = 1; dom.stage.classList.remove('grab'); drops(); paintChoices(); } hold = null; };
      b.onkeydown = e => { const v = { ArrowLeft: -1, ArrowRight: 1 }[e.key]; if (!v || S.step !== 'life') return; e.preventDefault(); const i = +n[1], j = i + v; if (j < 0 || j >= S.drops.length) return; moveDrop(i, j); dom['d' + j].focus(); };
    } const hot = v => { if (S.ld || sp[n].hot === v) return; sp[n].hot = v; drops(); if (n[0] === 'd') hint(b.dataset.id, v); }; b.onpointerenter = e => { if (e.pointerType === 'mouse') hot(true); }; b.onpointerleave = e => { if (e.pointerType === 'mouse') hot(false); }; b.onfocus = () => { if (b.matches(':focus-visible')) hot(true); }; b.onblur = () => hot(false); });
  for (const k in SPOTS) { const b = el('spot', '', 'button'), t = el('slab'); b.type = 'button'; b.onclick = () => pickSpot(k); $('#spots').append(b, t); dom['c' + k] = b; dom['l' + k] = t; }
  $('#hcs').innerHTML = Object.keys(HC).map(k => `<button type="button" data-hc="${k}">${ic('hc_' + k, 18)}<span>${HC[k]}</span></button>`).join('');
  DOCK.forEach(n => { const i = el('ico', `<img src="${app(n).icon}" alt="" width="64" height="64" draggable="false">${app(n).run ? '<i></i>' : ''}`); $('#icons').append(i); dom['i_' + n] = i; });
  $('#stapps').innerHTML = APPS.slice(0, 6).map(a => `<div><img src="${a.icon}" alt="">${esc(a.name)}</div>`).join(''); $('#wsapps').innerHTML = APPS.slice(0, 12).map(a => `<div><img src="${a.icon}" alt="">${esc(a.name)}</div>`).join('');
  $('#speednote').textContent = PC.text ? `Этому ПК советуем «${SPEED[PC.best].name}»: ${PC.text}.` : ''; $(`[data-sp="${PC.best}"]`).insertAdjacentHTML('beforeend', '<em>совет</em>'); if (!HOST.we) { $('#wefound').textContent = 'Не найден на этом ПК'; $('[data-wall=we]').disabled = true; }
  $('#accs').innerHTML = ACC.map(a => `<button type="button" data-acc="${a[0]}" style="--c:${a[0]}" aria-label="Акцент: ${a[1]}"></button>`).join('');
  dom.spark.innerHTML = sparkSvg(); dom.spark.Q = {}; ['fl', 'fr', 'al', 'ar', 'ant', 'up', 'eyes'].forEach(k => dom.spark.Q[k] = dom.spark.querySelector('.' + k));
  dom.spark.onclick = () => { S.hat = (S.hat + 1) % HATS.length; hat(); spark.happy = 1.3; if (spark.mode === 'free') jump(300); else sp.isl.wob.x = 1; };
  dom.lay.addEventListener('click', e => { const b = e.target.closest('button'); if (!b) return; const d = b.dataset; if (d.acc) { S.acc = d.acc; accent(); paintChoices(); } else if (d.edge) setEdge(d.edge); else if (d.wall) setWall(d.wall); else if (d.ver) setVer(d.ver); else if (d.al) setAlign(d.al); else if (d.sp) setSpeed(+d.sp); else if (d.hc) setHot(d.hc); else if (d.nl) { S.nlook = d.nl; paintChoices(); } else if (d.rl) { S.rlook = d.rl; popups(); paintChoices(); } });
  // Start: a click opens it, a drag carries it to another place
  let press = null;
  dom.logo.onpointerdown = e => { press = { p: at(e), id: e.pointerId }; try { dom.logo.setPointerCapture(e.pointerId); } catch (_) { } }; dom.logo.onpointermove = e => { if (!press) return; const q = at(e); if (!drag && Math.hypot(q[0] - press.p[0], q[1] - press.p[1]) > 7 && canStart() && !isBar() && hasLogo()) { drag = { x: q[0], y: q[1] }; S.startOpen = S.winOpen = false; popups(); startPanel(); coach(null); drop('auto'); } if (drag) { drag.x = q[0]; drag.y = q[1]; layout(); for (const n of ['logo']) { sp[n].x.x = q[0]; sp[n].y.x = q[1]; } } };
  const up = e => { if (drag) { dropLogo(); press = null; S.skip = T; } else press = null; }; dom.logo.onpointerup = up; dom.logo.onpointercancel = up; dom.logo.onclick = () => { if (S.skip && T - S.skip < .3) { S.skip = 0; return; } startMenu(!(S.startOpen || S.winOpen)); }; dom.find.onclick = () => startMenu(!(S.startOpen || S.winOpen));
  function dropLogo() { const [x, y] = [drag.x, drag.y], d = sp.dock; drag = null; if (Math.abs(x - d.x.x) < d.w.x / 2 + 26 && Math.abs(y - d.y.x) < d.h.x / 2 + 26) return setPlace('dock'); if (y < 62 && strip(fin())) return setPlace('finder'); const top = y < H / 2, c = (top ? 't' : 'b') + (x < W / 2 ? 'l' : 'r'); if (Math.hypot(Math.min(x, W - x), Math.min(y, H - y)) < 130 && !(top && (strip(fin()) || S.on.corner))) return setPlace('corner', { corner: c }); setPlace('side', { side: [x < W / 2 ? 0 : 1, y / H] }); }
  dom.isl.addEventListener('click', () => S.hoverOpen && S.free ? nextShow(1) : hoverIsl(true)); let wh = 0; dom.isl.addEventListener('wheel', e => { if (!S.free || !S.hoverOpen) return; e.preventDefault(); if (T - wh > .35) { wh = T; nextShow(e.deltaY > 0 ? 1 : -1); } }, { passive: false }); dom.isl.addEventListener('pointerenter', e => { if (e.pointerType === 'mouse') hoverIsl(true); }); dom.isl.addEventListener('pointerleave', e => { if (e.pointerType === 'mouse') hoverIsl(false); });
  dom.stage.addEventListener('pointerdown', e => { if (S.startOpen && !e.target.closest('#startp,#logo,#find,#drops,#isl,.spot')) startMenu(false); if (S.winOpen && !e.target.closest('#winst,#isl,#logo,#find,#drops,.pane,.spot')) { S.winOpen = false; popups(); } if (S.hoverOpen && e.pointerType !== 'mouse' && !e.target.closest('#isl')) hoverIsl(false); });
  dom.stage.addEventListener('pointermove', e => { if (e.pointerType !== 'mouse') return; ptr = at(e); mouse = [ptr[0] / W * 2 - 1, ptr[1] / H * 2 - 1]; }); dom.stage.addEventListener('pointerleave', () => { ptr = null; mouse = [0, 0]; });
  // the dock can be dragged to another edge
  let pull = false; const handle = $('#dockhit'), to = e => { const [x, y] = at(e), l = x / W, b = (H - y) / H; const q = b < .2 ? 'bottom' : l < .22 ? 'left' : l > .78 ? 'right' : null; if (q) setEdge(q); }; handle.onpointerdown = e => { if (!S.on.dock || S.step !== 'desk' && !S.free) return; handle.setPointerCapture(e.pointerId); pull = true; }; handle.onpointermove = e => { if (pull) to(e); }; handle.onpointerup = handle.onpointercancel = () => pull = false;
  addEventListener('keydown', e => { if (e.key === 'Escape') { if (S.startOpen) startMenu(false); else if (S.winOpen) { S.winOpen = false; popups(); } else if (!document.fullscreenElement && SUB[S.step]) go('win'); else if (!document.fullscreenElement && S.step === 'corners') go('desk'); } if (e.key === 'Meta' && canStart()) startMenu(!(S.startOpen || S.winOpen)); });
  calm = calmUser = !!HOST.calm || matchMedia('(prefers-reduced-motion: reduce)').matches; dom.stage.classList.toggle('calm', calm);
  $('#sprange').oninput = e => setSpeed(+e.target.value);
}
/* the page fills the whole screen of the PC */
function size() {
  const r = dom.stage.getBoundingClientRect(), w = r.width, h = r.height; if (!w || !h) return; const oW = W, oH = H;
  // one to one with the real screen, so that the real panels later stand exactly where the drawn ones stood; a low screen shrinks the desk a little
  nar = w < 700; if (nar) { W = 400; U = w / 400; H = h / U; } else { U = Math.min(1, h / 800, w / 1240); H = h / U; W = w / U; }
  dom.lay.style.transform = `scale(${U})`; dom.lay.style.width = W + 'px'; dom.lay.style.height = H + 'px'; dom.stage.classList.toggle('nar', nar); const d = Math.min(devicePixelRatio || 1, cap); gl.resize(Math.round(w * d), Math.round(h * d)); if (S && (oW !== W || oH !== H)) { finBuild.key = ''; layout(true); fillDrops(); drops(true); paintChoices(); startPanel(); }
}
function dockHit() { const d = sp.dock, h = $('#dockhit'); h.style.display = S.on.dock && (S.step === 'desk' || S.free) ? 'block' : 'none'; h.style.transform = `translate(${d.x.x - d.w.x / 2}px,${d.y.x - d.h.x / 2}px)`; h.style.width = d.w.x + 'px'; h.style.height = d.h.x + 'px'; }

const load = s => new Promise((ok, no) => { const i = new Image(); i.onload = () => ok(i); i.onerror = no; i.src = s; });
const plain = () => { const c = document.createElement('canvas'); c.width = 1920; c.height = 1080; const x = c.getContext('2d'), g = x.createLinearGradient(0, 0, 1920, 1080); g.addColorStop(0, '#26485c'); g.addColorStop(1, '#14202c'); x.fillStyle = g; x.fillRect(0, 0, 1920, 1080); return c; };
async function boot() {
  build(); const im = { wall: await load(HOST.wall || 'wall').catch(() => plain()) }; await Promise.all([...['400 12px Inter', '500 12px Inter', '600 12px Inter', '700 12px Inter', '700 12px Manrope', '600 12px Manrope', '500 12px Manrope'].map(f => document.fonts.load(f, 'Привет'))]);
  tintFrom(im.wall); if (im.wall.src) dom.stage.style.setProperty('--wall', `url(${im.wall.src})`); gl = MayBiGlass.create($('#cv'), im, windows(im)); if (!gl) throw new Error('webgl2'); reset(); size(); hat(); reset(); dom.stage.classList.add('ready');
  addEventListener('resize', size); new ResizeObserver(size).observe(dom.stage);
  window.QS = { go, act, hint, step, draw, setVer, setAlign, setSpeed, setPlace, pickSpot, setHot, get S() { return S; }, get sp() { return sp; }, get W() { return W; }, get H() { return H; }, at(x, y) { ptr = x == null ? null : [x, y]; }, spark, free, hoverIsl, startMenu, moveDrop, nextShow, setWall, setEdge, toggle, run(s) { for (let i = 0; i < s * 60; i++) step(1 / 60); draw(); dockHit(); }, get ev() { return ev; } };
  send('ready', { gpu: gl.gpu }); if (window.QSTEST) return; go('hello');
  let seen = true, last = 0, slow = 0; new IntersectionObserver(e => { seen = e[e.length - 1].isIntersecting; last = 0; }).observe(dom.stage);
  (function loop(t) { requestAnimationFrame(loop); if (!seen || document.hidden) { last = 0; return; } if (last) { const ms = t - last; if (HOST.perf) { const q = perf[S.step] || (perf[S.step] = { n: 0, sum: 0, max: 0, slow: 0 }); q.n++; q.sum += ms; q.max = Math.max(q.max, ms); if (ms > 25) q.slow++; q.cap = cap; } step(ms / 1000); slow = slow * .97 + (ms > 24 ? .03 : 0); if (slow > .55 && cap > .8) { cap = cap > 1.25 ? 1.2 : cap > 1 ? 1 : .75; slow = 0; size(); } } last = t || 0; draw(); dockHit(); })();
}
boot().catch(e => { console.error(e); send('fail', { error: String(e && e.message || e) }); $('#stage').classList.add('fail'); });
})();
