'use strict';
// Notlar sayfası ve Uygulamalar'daki kutuların sırası.
const noteTitle = t => t.split('\n').map(q => q.trim()).find(Boolean) || T('Yeni not');
const noteRest = t => { const all = t.split('\n').map(q => q.trim()).filter(Boolean); return all.slice(1).join(' '); };
const fold = t => t.toLocaleLowerCase(LOC).normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/ı/g, 'i');
const findNote = id => app.notes.items.find(n => n.id === id);
let noteTimer, noteSend;
/** Yazdıkça kaydedilir; başka nota geçerken bekleyen yazı hemen gider. */
function keepNote(id, value) { clearTimeout(noteTimer); noteSend = () => { noteSend = null; clearTimeout(noteTimer); send(`note-save:${id}:${value}`); }; noteTimer = setTimeout(() => noteSend?.(), 250); }
function openNote(id) {
  noteSend?.();
  const n = id && findNote(id);
  app.note = n ? { id: n.id, text: n.text } : { id: Math.random().toString(16).slice(2, 10), text: '' };
  if (app.page !== 'notes') open('notes'); else redraw();
  const box = document.getElementById('note-text'); box?.focus(); if (box) { box.setSelectionRange(n ? box.value.length : 0, box.value.length); box.scrollTop = 0; }
}
addEventListener('blur', () => noteSend?.());
addEventListener('pagehide', () => noteSend?.());

const notesPage = { build() {
  if (!app.note && app.notes.items.length) app.note = { id: app.notes.items[0].id, text: app.notes.items[0].text };
  const now = app.note, list = h('div', { class: 'notelist' }), side = h('div', { class: 'notebar' }), state = h('span', { class: 'info' });
  const search = h('input', { id: 'note-search', type: 'search', class: 'search', placeholder: T('Notlarda ara'), 'aria-label': T('Notlarda ara'), spellcheck: 'false', value: app.noteQuery, oninput: e => { app.noteQuery = e.target.value; draw(); } });
  const box = h('textarea', { id: 'note-text', 'aria-label': T('Not'), placeholder: T('Buraya yaz. İlk satır başlık olur.'), spellcheck: 'false', maxlength: 100000, oninput: e => { now.text = e.target.value; keepNote(now.id, now.text); } });
  if (now) box.value = now.text;
  let shown, barKey;
  return { el: [h('div', { class: 'notes' },
      h('div', { class: 'noteside' }, h('button', { class: 'btn main', id: 'note-new', onclick: () => openNote(null) }, T('Yeni not')), search, list),
      h('div', { class: 'notepad' }, now ? [side, box] : h('div', { class: 'note empty' }, h('p', {}, T('Henüz notun yok. Notların şifrelenir ve yalnızca bu bilgisayarda durur.'))))),
    ],
    set() {
      const q = fold(app.noteQuery.trim()), items = app.notes.items.filter(n => !q || fold(n.text).includes(q)), key = JSON.stringify([items.map(n => [n.id, n.text.slice(0, 300), n.time, n.pinned]), now?.id, new Date().getDate()]);
      search.hidden = app.notes.items.length < 2 && !app.noteQuery;
      if (key !== shown) {
        shown = key; const focus = list.contains(document.activeElement) && document.activeElement.id, at = list.scrollTop;
        list.replaceChildren(...items.map(n => h('button', { class: 'noteitem', id: 'n-' + n.id, 'aria-current': n.id === now?.id && 'true', onclick: () => openNote(n.id) },
          h('strong', {}, noteTitle(n.text)), h('small', {}, `${n.pinned ? T('Sabit, ') : ''}${clipTime(n.time)}${noteRest(n.text) ? ', ' + noteRest(n.text).slice(0, 80) : ''}`))), ...(items.length || !q ? [] : [h('p', { class: 'info' }, T('Aramana uyan not yok.'))]));
        list.scrollTop = at; if (focus) document.getElementById(focus)?.focus();
      }
      const own = now && findNote(now.id), next = JSON.stringify([!!own, own?.pinned]);
      if (now && next !== barKey) {
        barKey = next; const focus = side.contains(document.activeElement) && document.activeElement.id;
        side.replaceChildren(...(own ? [h('button', { class: 'btn', id: 'note-pin', onclick: () => send(`note-pin:${now.id}:${own.pinned ? 0 : 1}`) }, own.pinned ? T('Sabiti kaldır') : T('Sabitle')),
          h('button', { class: 'btn', id: 'note-remind', onclick: () => { noteSend?.(); app.remind = { ...freshForm(), text: noteTitle(now.text).slice(0, 120) }; open('timer'); document.getElementById('rem-text')?.focus(); } }, T('Hatırlatıcı kur')),
          h('button', { class: 'btn', id: 'note-del', onclick: e => confirmClick(e.target, T('Silmek için tekrar bas'), () => { clearTimeout(noteTimer); noteSend = null; app.note = null; app.notes.items = app.notes.items.filter(n => n.id !== now.id); send('note-remove:' + now.id); redraw(); }) }, T('Sil'))] : []), state);
        if (focus) document.getElementById(focus)?.focus();
      }
      text(state, !now ? '' : app.notes.items.length >= app.notes.max && !own ? T`En çok ${app.notes.max} not tutulabilir.` : own ? own.text === now.text ? T('Kaydedildi') : T('Kaydediliyor…') : T('Yazmaya başlayınca kaydedilir'));
    } };
} };

// ---- Kutuları sıralama ----
const appOrder = () => { const own = (app.settings.tileOrder || []).filter(k => apps[k]); return [...own, ...Object.keys(apps).filter(k => !own.includes(k))]; }; // sonradan eklenen uygulama sona gelir
/** Kutuyu sürükleyince ötekiler yer açar; klavyede Alt ve ok tuşlarıyla taşınır. */
function sortable(box) {
  let held = null, before = null, start = '', quiet = 0;
  const ids = () => [...box.children].map(t => t.id.slice(5));
  const place = (el, to) => { // to: yeni sıra numarası
    const all = [...box.children], from = new Map(all.map(t => [t, t.getBoundingClientRect()])), rest = all.filter(t => t !== el);
    rest.splice(to, 0, el); const focus = document.activeElement; box.append(...rest); if (box.contains(focus)) focus.focus({ preventScroll: true });
    if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    for (const t of all) { const a = from.get(t), b = t.getBoundingClientRect(); if (a.left !== b.left || a.top !== b.top) t.animate([{ transform: `translate(${a.left - b.left}px, ${a.top - b.top}px)` }, { transform: 'none' }], { duration: 220, easing: 'cubic-bezier(.32, .72, 0, 1)' }); }
  };
  const save = () => { app.settings.tileOrder = ids(); send('tiles:' + ids().join(',')); };
  for (const t of box.children) t.querySelector('.cover').draggable = true;
  box.addEventListener('dragstart', e => {
    held = e.target.closest?.('.tile'); if (!held) return;
    before = ids(); start = before.join(); const r = held.getBoundingClientRect();
    e.dataTransfer.effectAllowed = 'move'; e.dataTransfer.setData('text/plain', ''); e.dataTransfer.setDragImage(held, e.clientX - r.left, e.clientY - r.top);
    setTimeout(() => held?.classList.add('held'), 0); app.sorting = true;
  });
  box.addEventListener('dragover', e => {
    if (!held) return;
    e.preventDefault(); e.stopPropagation(); e.dataTransfer.dropEffect = 'move';
    const over = e.target.closest?.('.tile'); if (!over || over === held || performance.now() < quiet) return;
    quiet = performance.now() + 260; place(held, [...box.children].indexOf(over));
  });
  box.addEventListener('drop', e => { if (!held) return; e.preventDefault(); e.stopPropagation(); before = null; });
  box.addEventListener('dragend', () => {
    if (!held) return;
    held.classList.remove('held'); held = null; app.sorting = false;
    if (before) { box.append(...before.map(k => document.getElementById('tile-' + k))); before = null; } else if (ids().join() !== start) save(); // Esc ya da dışarı bırakma eski sıraya döndürür
    draw();
  });
  box.addEventListener('keydown', e => {
    const by = { ArrowLeft: -1, ArrowUp: -1, ArrowRight: 1, ArrowDown: 1 }[e.key], t = e.target.closest?.('.tile');
    if (!by || !e.altKey || !t) return;
    e.preventDefault(); const to = [...box.children].indexOf(t) + by; if (to >= 0 && to < box.children.length) { place(t, to); save(); }
  });
  return box;
}
