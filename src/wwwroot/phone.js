'use strict';
// QR okutan telefonda açılan sayfa: sıradaki dosyaları bilgisayara yollar, bilgisayarın paylaştıklarını listeler.
const send = () => {}; // sky.js uygulamada başlık çubuğunun rengini bununla bildirir
const $ = id => document.getElementById(id);
const queue = [];
let busy = false, free = Infinity, shown = '', misses = 0;

function ended(on) {
  $('ended').hidden = !on; $('up').hidden = $('down').hidden = on;
}
async function refresh() {
  try {
    const r = await fetch('list', { cache: 'no-store' });
    if (r.status === 403) return ended(true);
    const m = await r.json();
    misses = 0; ended(false); free = m.free;
    text($('pc'), `${m.pc} bilgisayarına bağlısın`);
    const key = JSON.stringify(m.files);
    if (key === shown) return;
    shown = key; $('none').hidden = m.files.length > 0;
    $('files').replaceChildren(...m.files.map(f => h('li', {}, h('div', { class: 'row' }, h('div', {}, h('span', { class: 'name' }, f.name), h('small', {}, bytes(f.size))),
      f.picture ? h('a', { class: 'btn', href: `f/${f.id}?ac=1`, target: '_blank', rel: 'noopener', 'aria-label': `${f.name} aç` }, 'Aç') : null,
      h('a', { class: 'btn', href: 'f/' + f.id, download: f.name, 'aria-label': `${f.name} indir` }, 'İndir')))));
  } catch { if (++misses >= 3 && !busy) ended(true); } // bilgisayar uykuya geçti ya da aktarım kapandı
}
function enqueue(files) {
  for (const f of files) {
    const info = h('small', {}, 'Sırada'), bar = h('i'), track = h('span', { class: 'bar', hidden: true }, bar), again = h('button', { class: 'btn', hidden: true, onclick: () => { again.hidden = true; queue.push(job); next(); } }, 'Tekrar dene');
    const job = { f, info, bar, track, again };
    $('sending').prepend(h('li', {}, h('div', { class: 'row' }, h('div', {}, h('span', { class: 'name' }, f.name), info, track), again)));
    queue.push(job);
  }
  next();
}
function next() {
  if (busy) return;
  const job = queue.shift();
  $('stay').hidden = !job;
  if (!job) return;
  const { f, info, bar, track, again } = job, fail = why => { track.hidden = true; again.hidden = false; text(info, why); busy = false; next(); };
  if (f.size > free - 2 ** 26) return fail('Bilgisayarda bu dosyaya yer yok');
  busy = true; track.hidden = false; info.className = ''; text(info, `0 / ${bytes(f.size)}`);
  const x = new XMLHttpRequest();
  x.open('POST', 'up?name=' + encodeURIComponent(f.name));
  x.upload.onprogress = e => { bar.style.width = 100 * e.loaded / Math.max(1, f.size) + '%'; text(info, `${bytes(Math.min(e.loaded, f.size))} / ${bytes(f.size)}`); };
  x.onload = () => {
    if (x.status !== 200) return fail(x.status === 507 ? 'Bilgisayarda bu dosyaya yer yok' : 'Gönderilemedi');
    track.hidden = true; info.className = 'ok'; text(info, `Bilgisayara kaydedildi, ${bytes(f.size)}`); busy = false; next();
  };
  x.onerror = x.onabort = () => fail('Gönderilemedi, bağlantı koptu');
  x.send(f);
}
$('pick').addEventListener('change', e => { enqueue([...e.target.files]); e.target.value = ''; });
sky.update(); refresh();
setInterval(() => { if (!document.hidden) refresh(); }, 2500);
setInterval(() => { if (!document.hidden) sky.update(); }, 60000);
document.addEventListener('visibilitychange', () => { if (!document.hidden) { misses = 0; refresh(); sky.update(); } });
