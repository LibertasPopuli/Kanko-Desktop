'use strict';
// Zamanlayıcı sayfası: geri sayımlar, hatırlatıcılar ve vakti gelenler. Süreyi uygulama tutar, burası yalnızca gösterir.
const repeats = { none: T('Tekrarlanmaz'), day: T('Her gün'), weekday: T('Hafta içi her gün'), week: T('Her hafta'), month: T('Her ay') };
const pad2 = n => String(n).padStart(2, '0');
const localDay = d => `${d.getFullYear()}-${pad2(d.getMonth() + 1)}-${pad2(d.getDate())}`;
const localTime = d => `${pad2(d.getHours())}:${pad2(d.getMinutes())}`;
const timeLeft = t => Math.max(0, t.left ?? t.end - Date.now());
const clockText = ms => { const q = Math.ceil(ms / 1000), hr = Math.floor(q / 3600), m = Math.floor(q / 60) % 60; return hr ? `${hr}:${pad2(m)}:${pad2(q % 60)}` : `${m}:${pad2(q % 60)}`; };
const spanText = ms => { const q = Math.round(ms / 1000), hr = Math.floor(q / 3600), m = Math.floor(q / 60) % 60; return [hr && T`${hr} saat`, m && T`${m} dakika`, q % 60 && T`${q % 60} saniye`].filter(Boolean).join(' '); };
function whenText(at) {
  const d = new Date(at), day = new Date(d); day.setHours(0, 0, 0, 0); const now = new Date(); now.setHours(0, 0, 0, 0);
  const n = Math.round((day - now) / 864e5), clock = `${pad2(d.getHours())}${LANG === 'en' ? ':' : '.'}${pad2(d.getMinutes())}`;
  return `${n === 0 ? T('Bugün') : n === 1 ? T('Yarın') : n === -1 ? T('Dün') : d.toLocaleDateString(LOC, { day: 'numeric', month: 'long', weekday: n > 1 && n < 7 ? 'long' : undefined, year: d.getFullYear() === now.getFullYear() ? undefined : 'numeric' })} ${clock}`;
}
/** Bildirimin şu an gerçekten çıkabileceği bir yer var mı? */
const canNotify = v => !!(v.notifyCorner || v.notifyIsland && v.island || v.notifyMini && v.mini);
function timerLive() {
  const t = app.timers, soon = t.timers.filter(q => q.left === null).sort((a, b) => a.end - b.end)[0];
  return t.waiting.length ? t.waiting.at(-1).text : soon ? T`${clockText(timeLeft(soon))} kaldı` : t.reminders.length ? `${whenText(t.reminders[0].at)}, ${t.reminders[0].text}` : t.timers.length ? T('Duraklatıldı') : T('Geri sayım ve hatırlatıcı');
}
function freshForm() { const d = new Date(Date.now() + 36e5); d.setMinutes(0, 0, 0); return { id: null, text: '', day: localDay(d), time: localTime(d), repeat: 'none', error: null }; }
function saveReminder(e) {
  e.preventDefault(); const f = app.remind; f.error = null;
  send('remind:' + JSON.stringify({ id: f.id, text: f.text, at: `${f.day}T${f.time}`, repeat: f.repeat }));
}
function reminded(m) {
  if (m.error) app.remind.error = m.error; else app.remind = freshForm();
  if (app.page === 'timer') { redraw(); document.getElementById('rem-text')?.focus(); }
}
function startTimer(minutes) {
  if (!(minutes > 0 && minutes <= 6000)) return;
  send(`timer-start:${Math.round(minutes * 60)}:${app.timerName}`);
  app.timerName = ''; redraw();
}

const timerPage = { build() {
  const t = app.timers, v = app.settings, f = app.remind, clocks = [];
  const own = h('input', { id: 'timer-own', class: 'mb', inputmode: 'numeric', maxlength: 4, 'aria-label': T('Kaç dakika'), placeholder: '45' });
  const name = h('input', { id: 'timer-name', maxlength: 60, placeholder: T('Adı (istersen)'), 'aria-label': T('Geri sayımın adı'), spellcheck: 'false', value: app.timerName, oninput: e => { app.timerName = e.target.value; } });
  const field = (label, el) => h('label', { class: 'fld' }, h('span', {}, label), el);
  const row = (id, big, main, sub, ...buttons) => h('div', { class: 'clip trow', id }, big, h('div', { class: 'body' }, h('strong', {}, main), sub ? h('small', {}, sub) : null), h('div', { class: 'side' }, h('div', { class: 'mini' }, buttons)));
  const btn = (id, label, act, main) => h('button', { class: 'btn' + (main ? ' main' : ''), id, onclick: act }, label);
  return { el: [
    t.waiting.length ? h('div', { class: 'due', role: 'status' }, t.waiting.map(d => row('due-' + d.id, null, d.text, d.timer ? T('Süre doldu') : `${d.late ? T('Kaçırılan hatırlatıcı') : T('Hatırlatıcı')}, ${whenText(d.at)}`,
      btn('ok-' + d.id, T('Tamam'), () => send('due-ok:' + d.id), true), btn('later-' + d.id, T('5 dk ertele'), () => send('due-later:' + d.id))))) : null,
    canNotify(v) ? null : h('p', { class: 'nowhere' }, T('Şu an hiçbir yerden bildirim gelmez. '), h('button', { class: 'link', id: 'to-notify', onclick: () => open('settings') }, T('Nereden geleceğini seç'))),
    h('div', { class: 'timer2' },
      h('section', {}, h('h2', {}, T('Geri sayım')),
        h('div', { class: 'actions wrap' }, [5, 10, 15, 25, 60].map(m => btn('go-' + m, m === 60 ? T('1 saat') : T`${m} dk`, () => startTimer(m)))),
        h('form', { class: 'addrow', onsubmit: e => { e.preventDefault(); startTimer(parseFloat(own.value.replace(',', '.'))); } }, name, h('span', { class: 'limit' }, own, T('dk')), h('button', { class: 'btn main', id: 'timer-go' }, T('Başlat'))),
        t.timers.length ? h('div', { class: 'clips' }, t.timers.map(q => { const c = h('span', { class: 'left' + (q.left === null ? '' : ' off') }); clocks.push([q, c]);
          return row('timer-' + q.id, c, q.name || spanText(q.length), q.left !== null ? T('Duraklatıldı') : q.name ? spanText(q.length) : null, btn('tp-' + q.id, q.left === null ? T('Duraklat') : T('Sürdür'), () => send('timer-pause:' + q.id)), btn('tx-' + q.id, T('Sil'), () => send('timer-remove:' + q.id))); })) : null),
      h('section', {}, h('h2', {}, f.id ? T('Hatırlatıcıyı düzenle') : T('Hatırlatıcı')),
        h('form', { class: 'remind', onsubmit: saveReminder },
          h('input', { id: 'rem-text', class: 'wide', maxlength: 120, placeholder: T('Neyi hatırlatayım?'), 'aria-label': T('Neyi hatırlatayım?'), value: f.text, oninput: e => { f.text = e.target.value; } }),
          field(T('Gün'), h('input', { id: 'rem-day', type: 'date', required: true, value: f.day, oninput: e => { f.day = e.target.value; } })),
          field(T('Saat'), h('input', { id: 'rem-time', type: 'time', required: true, value: f.time, oninput: e => { f.time = e.target.value; } })),
          field(T('Tekrar'), h('select', { id: 'rem-repeat', onchange: e => { f.repeat = e.target.value; } }, Object.entries(repeats).map(([k, n]) => h('option', { value: k, selected: k === f.repeat }, n)))),
          h('div', { class: 'actions' }, h('button', { class: 'btn main', id: 'rem-save' }, f.id ? T('Kaydet') : T('Ekle')), f.id ? h('button', { class: 'btn', type: 'button', id: 'rem-cancel', onclick: () => { app.remind = freshForm(); redraw(); } }, T('Vazgeç')) : null),
          f.error ? h('p', { class: 'bad', role: 'alert' }, f.error) : null),
        t.reminders.length ? h('div', { class: 'clips' }, t.reminders.map(r => row('rem-' + r.id, null, r.text, whenText(r.at) + (r.repeat === 'none' ? '' : `, ${lower(repeats[r.repeat])}`),
          btn('re-' + r.id, T('Düzenle'), () => { const d = new Date(r.at); app.remind = { id: r.id, text: r.text, day: localDay(d), time: localTime(d), repeat: r.repeat, error: null }; redraw(); document.getElementById('rem-text').focus(); }),
          btn('rx-' + r.id, T('Sil'), () => { if (f.id === r.id) app.remind = freshForm(); send('remind-remove:' + r.id); })))) : null)),
    h('div', { class: 'quiet' }, h('p', {}, T('Kanko kapalıyken ya da bilgisayar uykudayken hatırlatıcı çalmaz, açılınca “Kaçırılan hatırlatıcı” olarak gösterilir.')),
      v.tray ? null : h('p', {}, T('Pencereyi kapatınca da çalışması için Ayarlar’dan “Tepside çalış”ı aç. '), h('button', { class: 'link', id: 'to-tray', onclick: () => open('settings') }, T('Ayarlar’a git'))))],
    set() { for (const [q, c] of clocks) text(c, clockText(timeLeft(q))); } };
} };

function notifyPart(v) {
  const off = (key, on, name) => v[key] && !on ? h('p', { class: 'info under' }, T`${name} şu an kapalı, buradan bildirim gelmez. Açınca gelmeye başlar.`) : null;
  return [h('p', { class: 'info' }, T('Zamanlayıcı, hatırlatıcı, oyun raporu ve QR Transfer bildirimleri nereden gelsin? Birden fazlasını seçebilirsin.')),
    toggle('notifyCorner', T('Sağ altta'), T('Windows’un kendi bildirimi. Windows’ta “Rahatsız etme” açıksa görünmez.')),
    toggle('notifyIsland', T('Adada'), T('Ada kendiliğinden büyür, “Tamam” deyince kapanır.')), off('notifyIsland', v.island, T('Ada')),
    toggle('notifyMini', T('Mini pencerede'), T('Bildirim mini pencerenin altına eklenir.')), off('notifyMini', v.mini, T('Mini pencere')),
    toggle('notifySound', T('Ada ve mini pencere ses çıkarsın'), T('Windows’un bildirim sesini çalar.')),
    h('p', { class: 'info under' }, T('Oyun ya da video bir ekranı kaplıyorsa o ekrandaki ada ve mini pencere bitmesini bekler. Öteki ekrandaki hemen gösterir.')),
    canNotify(v) ? h('div', { class: 'actions' }, h('button', { class: 'btn', id: 'notify-test', onclick: () => send('notify-test') }, T('Deneme bildirimi gönder'))) : h('p', { class: 'nowhere', id: 'no-notify', role: 'status' }, T('Şu an hiçbir yerden bildirim gelmez.'))];
}
setInterval(() => { if (!document.hidden && ['timer', 'home', 'apps'].includes(app.page) && app.timers.timers.length && app.history.length) draw(); }, 250);
