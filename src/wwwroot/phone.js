'use strict';
// QR okutan telefonda açılan sayfa: sıradaki dosyaları bilgisayara yollar, bilgisayarın paylaştıklarını listeler.
const send = () => {}; // sky.js uygulamada başlık çubuğunun rengini bununla bildirir
const $ = id => document.getElementById(id);
const queue = [];
let failed = [], cut = false, total = 0, done = 0, count = 0, request = null, moved = 0;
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
    if (cut) { cut = false; next(); }
    text($('pc'), T`${m.pc} bilgisayarına bağlısın`);
    const key = JSON.stringify(m.files);
    if (key === shown) return;
    shown = key; $('none').hidden = m.files.length > 0;
    $('files').replaceChildren(...m.files.map(f => h('li', {}, h('div', { class: 'row' }, h('div', {}, h('span', { class: 'name' }, f.name), h('small', {}, bytes(f.size))),
      f.picture ? h('a', { class: 'btn', href: `f/${f.id}?ac=1`, target: '_blank', rel: 'noopener', 'aria-label': T`${f.name} aç` }, T('Aç')) : null,
      h('a', { class: 'btn', href: 'f/' + f.id, download: f.name, 'aria-label': T`${f.name} indir` }, T('İndir'))))));
  } catch { if (++misses >= 3 && !busy && !cut) ended(true); } // bilgisayar uykuya geçti ya da aktarım kapandı
}
function enqueue(files) {
  if (total === done) total = done = 0;
  for (const f of files) {
    const info = h('small', {}, T('Sırada')), bar = h('i'), track = h('span', { class: 'bar', hidden: true }, bar), again = h('button', { class: 'btn', hidden: true, onclick: () => { failed = failed.filter(j => j !== job); again.hidden = true; job.tries = 0; queue.push(job); cut = false; next(); } }, T('Tekrar dene'));
    const job = { f, id: `${Date.now().toString(36)}-${++count}`, tries: 0, retry: false, info, bar, track, again };
    job.row = h('li', {}, h('div', { class: 'row' }, h('div', {}, h('span', { class: 'name' }, f.name), info, track), again));
    $('sending').append(job.row);
    queue.push(job); total++;
  }
  next();
}
/** Sıranın genel durumu: kaçı gitti, bağlantı koptu mu, elle denenecek kalan var mı? */
function summary() {
  const left = queue.length + failed.length;
  $('stay').hidden = !busy && !cut;
  text($('stay'), cut ? T('Bağlantı koptu. Telefon aynı Wi‑Fi’ye dönünce kalanlar kendiliğinden gönderilir.') : T('Aktarım bitene kadar bu sayfa açık, ekran da açık kalsın.'));
  $('sum').hidden = total < 2; text($('sum'), T`${done} / ${total} dosya gönderildi`);
  $('rest').hidden = !(cut || !busy && failed.length > 1); text($('rest'), T`Kalanları gönder (${left})`);
  $('lost').hidden = !left; text($('lost'), T`${left} dosya gönderilemedi. QR kodu okuttuktan sonra onları yeniden seç.`);
}
function resume() {
  cut = false;
  if (!busy) { for (const j of failed) { j.again.hidden = true; j.tries = 0; text(j.info, T('Sırada')); } queue.push(...failed); failed = []; }
  next();
}
async function next() {
  if (busy || cut) return summary();
  const job = queue.shift();
  if (!job) { for (const j of failed) $('sending').prepend(j.row); return summary(); }
  const { f, info, bar, track, again } = job;
  const over = () => { busy = false; request = null; next(); };
  const fail = why => { track.hidden = true; again.hidden = false; text(info, why); failed.push(job); over(); };
  const saved = () => { track.hidden = true; info.className = 'ok'; text(info, T`Bilgisayara kaydedildi, ${bytes(f.size)}`); done++; over(); };
  // Kopan dosya sıranın başına döner; bağlantı varken de gitmiyorsa ötekileri bekletmez.
  const lost = () => {
    if (++job.tries >= 4) return fail(T('Gönderilemedi'));
    job.retry = cut = true; track.hidden = true; text(info, T('Bağlantı bekleniyor')); queue.unshift(job); over();
  };
  busy = true; $('sending').prepend(job.row); summary();
  if (f.size > free - 2 ** 26) return fail(T('Bilgisayarda bu dosyaya yer yok'));
  track.hidden = false; bar.style.width = 0; info.className = ''; text(info, `0 / ${bytes(f.size)}`);
  if (job.retry) { // Kopmadan hemen önce kaydedilmiş olabilir, ikinci kez gönderilmesin.
    try { const r = await fetch('have?id=' + job.id, { cache: 'no-store', signal: AbortSignal.timeout?.(8000) }); if (r.status === 200 && await r.json()) return saved(); } catch { return lost(); }
  }
  const x = request = new XMLHttpRequest();
  moved = Date.now();
  x.open('POST', `up?id=${job.id}&name=` + encodeURIComponent(f.name));
  x.upload.onprogress = e => { moved = Date.now(); bar.style.width = 100 * e.loaded / Math.max(1, f.size) + '%'; text(info, `${bytes(Math.min(e.loaded, f.size))} / ${bytes(f.size)}`); };
  x.onload = () => {
    if (x.status === 200) return saved();
    if (x.status === 403) { queue.unshift(job); busy = false; cut = true; summary(); return ended(true); }
    fail(x.status === 507 ? T('Bilgisayarda bu dosyaya yer yok') : T('Gönderilemedi'));
  };
  x.onerror = x.onabort = lost;
  x.send(f);
}
$('rest').addEventListener('click', resume);
setInterval(() => { if (request && Date.now() - moved > 30000) request.abort(); }, 5000); // telefon uyuyunca bağlantı sessizce ölebilir
$('pick').addEventListener('change', e => { enqueue([...e.target.files]); e.target.value = ''; });
sky.update(); refresh();
setInterval(() => { if (!document.hidden) refresh(); }, 2500);
setInterval(() => { if (!document.hidden) sky.update(); }, 60000);
document.addEventListener('visibilitychange', () => { if (!document.hidden) { misses = 0; refresh(); sky.update(); } });
