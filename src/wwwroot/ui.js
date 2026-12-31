'use strict';
// Küçük arayüz parçaları. Donanım adları her zaman metin olarak eklenir, HTML olarak yorumlanmaz.
const SVG = 'http://www.w3.org/2000/svg';

function add(el, attrs, kids) {
  for (const [k, v] of Object.entries(attrs || {})) {
    if (k.startsWith('on')) el.addEventListener(k.slice(2), v);
    else if (v !== undefined && v !== false) el.setAttribute(k, v === true ? '' : v);
  }
  el.append(...[].concat(...kids).filter(x => x !== null && x !== undefined));
  return el;
}
const h = (tag, attrs, ...kids) => add(document.createElement(tag), attrs, kids);
const s = (tag, attrs, ...kids) => add(document.createElementNS(SVG, tag), attrs, kids);
const refill = (el, ...kids) => { el.textContent = ''; el.append(...kids); };
const text = (el, v) => { if (el.textContent !== v) el.textContent = v; };

const fmt = (v, d = 0) => v === undefined || v === null || !isFinite(v) ? '–'
  : v.toLocaleString(LOC, { minimumFractionDigits: d, maximumFractionDigits: d });
function bytes(v) {
  const u = ['B', 'KB', 'MB', 'GB', 'TB'];
  let i = 0;
  while (v >= 1000 && i < 4) { v /= 1024; i++; }
  return `${fmt(v, i > 0 && v < 100 ? 1 : 0)} ${u[i]}`;
}
const rate = v => bytes(v) + T('/sn');

let grads = 0;
/** Zaman grafiği. series: [{name, color, get(örnek)}]; en çok iki seri, tek eksen. fit: eldeki bütün süreyi, değerlerin aralığına göre gösterir. area: çizginin altı dolar. */
function chart(title, series, opt) {
  const W = 600, H = 150, TOP = 8, B = opt.area ? 0 : 20;
  const paths = series.map(x => s('path', { stroke: x.color, 'vector-effect': 'non-scaling-stroke' }));
  const fills = opt.area ? series.map(x => { const id = 'fill' + grads++; return [s('linearGradient', { id, x1: 0, y1: 0, x2: 0, y2: 1 }, s('stop', { offset: 0, 'stop-color': x.color, 'stop-opacity': .34 }), s('stop', { offset: 1, 'stop-color': x.color, 'stop-opacity': 0 })), s('path', { class: 'fill', fill: `url(#${id})` })]; }) : [];
  const cross = s('line', { class: 'cross', y1: TOP, y2: H - B, visibility: 'hidden', 'vector-effect': 'non-scaling-stroke' });
  const plot = s('svg', { viewBox: `0 0 ${W} ${H}`, preserveAspectRatio: 'none' },
    opt.area ? null : [0, .5, 1].map(f => s('line', { class: 'rule', x1: 0, x2: W, y1: TOP + f * (H - TOP - B), y2: TOP + f * (H - TOP - B), 'vector-effect': 'non-scaling-stroke' })), [].concat(...fills), paths, cross);
  // Yazılar esnemesin diye grafiğin üstüne ayrı bir katman olarak konur.
  const top = h('span'), box = h('div', { class: 'chart' }, plot);
  const label = 'position:absolute;font-size:11px;color:var(--dim);';
  top.style.cssText = label + `right:2px;top:${TOP + 2}px`;
  const from = h('span'), now = h('span', {}, T('şimdi'));
  from.style.cssText = label + 'left:0;bottom:0'; now.style.cssText = label + 'right:0;bottom:0';
  box.append(...opt.area ? [] : [top, from, now]);
  const vals = series.map(() => h('b'));
  const legend = h('div', { class: 'legend' }, series.map((x, i) => {
    const key = h('i'); key.style.background = x.color;
    return h('span', {}, series.length > 1 ? [key, x.name + ' '] : opt.area ? x.name + ' ' : null, vals[i]);
  }));
  let data = [], hover = null;
  let span = 120000;

  function tip() {
    const t = document.getElementById('tip');
    if (!hover || !data.length) { cross.setAttribute('visibility', 'hidden'); return; }
    const r = box.getBoundingClientRect(), last = data[data.length - 1].time;
    const at = last - span * (1 - (hover.x - r.left) / r.width);
    const p = data.reduce((a, b) => Math.abs(b.time - at) < Math.abs(a.time - at) ? b : a);
    const x = W * (1 - (last - p.time) / span);
    cross.setAttribute('x1', x); cross.setAttribute('x2', x); cross.setAttribute('visibility', 'visible');
    t.textContent = new Date(p.time).toLocaleTimeString(LOC) + series.map(q => `\n${series.length > 1 ? q.name + ': ' : ''}${opt.format(q.get(p))}`).join('');
    t.hidden = false;
    t.style.left = Math.min(hover.x + 14, innerWidth - t.offsetWidth - 8) + 'px';
    t.style.top = Math.max(8, hover.y - t.offsetHeight - 10) + 'px';
  }
  box.addEventListener('pointermove', e => { hover = { x: e.clientX, y: e.clientY }; tip(); });
  box.addEventListener('pointerleave', () => { hover = null; document.getElementById('tip').hidden = true; tip(); });

  return {
    el: h('div', { class: 'card' }, h('div', { class: 'chart-head' }, h('h2', {}, title), legend), box),
    set(history) {
      const last = history[history.length - 1];
      if (opt.fit) span = Math.max(1000, last.time - history[0].time);
      data = history.filter(p => last.time - p.time <= span);
      const all = [].concat(...data.map(p => series.map(q => q.get(p)).filter(v => v !== undefined && v !== null)));
      const peak = Math.max(0, ...all), least = Math.min(peak, ...all), room = Math.max(opt.fit, (peak - least) * 1.5);
      const max = opt.fit ? (peak + least + room) / 2 : opt.max !== undefined ? opt.max : Math.max(opt.min, peak * 1.15), low = opt.fit ? max - room * 1.25 : 0;
      series.forEach((q, i) => {
        let d = '', pen = 'M', prev = 0, first, x = 0;
        for (const p of data) {
          const v = q.get(p);
          if (v === undefined || v === null || !isFinite(v)) { pen = 'M'; continue; }
          if (p.time - prev > (opt.fit ? 60000 : 5000)) pen = 'M'; // uyku sonrası boşluğu çizgiyle doldurma
          prev = p.time;
          x = (W * (1 - (last.time - p.time) / span)).toFixed(1); if (pen === 'M' && first !== undefined && opt.area) pen = 'L'; if (first === undefined) first = x;
          d += `${pen}${x} ${(TOP + (1 - Math.min(1, (v - low) / (max - low))) * (H - TOP - B)).toFixed(1)}`;
          pen = 'L';
        }
        paths[i].setAttribute('d', d); if (fills[i]) fills[i][1].setAttribute('d', d && `${d}L${x} ${H}L${first} ${H}Z`);
        text(vals[i], opt.format(q.get(last)));
      });
      text(top, opt.format(max));
      text(from, T('2 dk önce')); if (opt.fit) box.setAttribute('aria-label', T`${title}, son ${Math.max(1, Math.round(span / 60000))} dakika`);
      tip();
    }
  };
}

function stats(names) {
  const map = {}, el = h('div', { class: 'stats' }, Object.entries(names).map(([k, n]) =>
    h('div', { class: 'stat' }, h('div', { class: 'k' }, n), map[k] = h('div', { class: 'v' }, '–'))));
  return { el, set: o => { for (const k in o) text(map[k], o[k]); } };
}

function meter(name) {
  const v = h('span'), fill = h('i'), bar = h('div', { class: 'bar' }, fill), n = h('span', {}, name);
  return {
    el: h('div', {}, h('div', { class: 'row' }, n, v), bar),
    set(pct, label, warn) { fill.style.width = Math.min(100, pct) + '%'; text(v, label); bar.classList.toggle('warn', !!warn); }
  };
}
