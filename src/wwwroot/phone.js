'use strict';
// Eski telefonlarda da çalışmalı, yeni yazım biçimi kullanma (bkz. lang.js).
// QR okutan telefonda açılan sayfa: sıradaki dosyaları bilgisayara yollar, bilgisayarın paylaştıklarını listeler.
const send = () => {}; // sky.js uygulamada başlık çubuğunun rengini bununla bildirir
const $ = id => document.getElementById(id);
const queue = [];
let failed = [], cut = false, total = 0, done = 0, count = 0, request = null, moved = 0;
let busy = false, free = Infinity, shown = '', misses = 0, over_ = false;
const AGENT = navigator.userAgent, KEEP = 300 * 2 ** 20;

function ended(on) {
  $('ended').hidden = !on; $('up').hidden = $('down').hidden = $('bye').hidden = $('pc').hidden = on;
  text($('why'), over_ ? T('Bağlantıyı bitirdin') : T('Bağlantı kapandı')); if (on) $('inside').hidden = true;
}
async function refresh() {
  if (over_) return;
  try {
    const r = await fetch('list', { cache: 'no-store' });
    if (r.status === 403) return ended(true);
    const m = await r.json();
    if (over_) return;
    misses = 0; ended(false); free = m.free;
    if (cut) { cut = false; next(); }
    text($('pc'), T`${m.pc} bilgisayarına bağlısın`);
    const key = JSON.stringify(m.files);
    if (key === shown) return;
    shown = key; $('none').hidden = m.files.length > 0;
    refill($('files'), ...m.files.map(f => h('li', {}, h('div', { class: 'row' }, h('div', {}, h('span', { class: 'name' }, f.name), h('small', {}, bytes(f.size))),
      f.picture ? h('a', { class: 'btn', href: `f/${f.id}?ac=1`, target: '_blank', rel: 'noopener', 'aria-label': T`${f.name} aç` }, T('Aç')) : null,
      h('a', { class: 'btn', href: 'f/' + f.id, download: f.name, 'aria-label': T`${f.name} indir` }, T('İndir'))))));
  } catch (e) { if (over_) return; if (++misses >= 3 && !busy && !cut) ended(true); } // bilgisayar uykuya geçti ya da aktarım kapandı
}
function enqueue(files) {
  if (total === done) total = done = 0;
  for (const f of files) {
    const info = h('small', {}, T('Sırada')), bar = h('i'), track = h('span', { class: 'bar', hidden: true }, bar), again = h('button', { class: 'btn', hidden: true, onclick: () => { failed = failed.filter(j => j !== job); again.hidden = true; job.tries = 0; queue.push(job); cut = false; next(); } }, T('Tekrar dene'));
    const job = { f, id: `${Date.now().toString(36)}-${++count}`, tries: 0, retry: false, body: null, info, bar, track, again };
    job.row = h('li', {}, h('div', { class: 'row' }, h('div', {}, h('span', { class: 'name' }, f.name), info, track), again));
    $('sending').append(job.row);
    queue.push(job); total++;
  }
  next();
}
/** Dosyayı telefonun belleğine alır. Bulutta duran fotoğraflar böyle okununca gönderilebilir hâle gelir. */
function read(f) {
  return new Promise((ok, no) => {
    const r = new FileReader(), limit = setTimeout(() => { r.abort(); no(new Error('timeout')); }, 120000);
    r.onload = () => { clearTimeout(limit); ok(r.result); };
    r.onerror = () => { clearTimeout(limit); no(r.error); };
    r.readAsArrayBuffer(f);
  });
}
/** Aktarım sürerken yanlışlıkla basılmasın diye ikinci kez basılması istenir. */
let sure = false;
function bye() {
  if ((busy || cut) && !sure) { sure = true; return text($('bye'), T('Aktarım bitmedi, yine de bitir')); }
  over_ = true; queue.length = 0; failed = []; cut = true;
  if (request) request.abort();
  fetch('bye', { method: 'POST' }).catch(() => {});
  $('lost').hidden = true; ended(true);
}
/** Bazı QR okuyucular sayfayı kendi içlerinde açar ve dosya seçtirmez; oradan çıkmanın yolu gösterilir. */
function inside() { if (!over_) { $('url').value = location.href; $('inside').hidden = false; } }
function copy() {
  const u = $('url'); u.focus(); u.select(); u.setSelectionRange(0, u.value.length);
  let ok = false; try { ok = document.execCommand('copy'); } catch (e) { /* adres seçili kalır, elle kopyalanır */ }
  if (ok) text($('copy'), T('Kopyalandı'));
}
/** Sıranın genel durumu: kaçı gitti, bağlantı koptu mu, elle denenecek kalan var mı? */
function summary() {
  const left = queue.length + failed.length;
  $('stay').hidden = !busy && !cut; text($('bye'), T('Bağlantıyı bitir')); sure = false;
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
  const fail = why => { job.body = null; track.hidden = true; again.hidden = false; text(info, why); failed.push(job); over(); };
  const saved = () => { job.body = null; track.hidden = true; info.className = 'ok'; text(info, T`Bilgisayara kaydedildi, ${bytes((job.body || f).size)}`); done++; over(); };
  const gone = () => fail(T('Telefon bu dosyayı veremedi. Bulutta duruyorsa önce telefona indir.'));
  // Kopan dosya sıranın başına döner; bağlantı varken de gitmiyorsa ötekileri bekletmez.
  const lost = () => {
    if (over_) return;
    if (++job.tries >= 4) return fail(T('Gönderilemedi'));
    job.retry = cut = true; track.hidden = true; text(info, T('Bağlantı bekleniyor')); queue.unshift(job); over();
  };
  busy = true; $('sending').prepend(job.row); summary();
  if (f.size > free - 2 ** 26) return fail(T('Bilgisayarda bu dosyaya yer yok'));
  track.hidden = false; bar.style.width = 0; info.className = ''; text(info, `0 / ${bytes(f.size)}`);
  if (job.retry) { // Kopmadan hemen önce kaydedilmiş olabilir, ikinci kez gönderilmesin.
    try {
      const r = await Promise.race([fetch('have?id=' + job.id, { cache: 'no-store' }), new Promise((_, no) => setTimeout(no, 8000))]);
      if (r.status === 200 && await r.json()) return saved();
    } catch (e) { return lost(); }
  }
  // İlk denemede gitmeyen ya da boyu bilinmeyen dosya önce okunur: okunamıyorsa sorun ağda değil, dosyadadır.
  if ((job.retry || !f.size) && !job.body) {
    try {
      if (f.size > KEEP) await read(f.slice(0, 1));
      else { text(info, T('Hazırlanıyor')); job.body = new Blob([await read(f)]); }
    } catch (e) { return gone(); }
    if (over_) return;
  }
  const body = job.body || f;
  const x = request = new XMLHttpRequest();
  moved = Date.now();
  x.open('POST', `up?id=${job.id}&name=` + encodeURIComponent(f.name));
  x.upload.onprogress = e => { moved = Date.now(); bar.style.width = 100 * e.loaded / Math.max(1, body.size) + '%'; text(info, `${bytes(Math.min(e.loaded, body.size))} / ${bytes(body.size)}`); };
  x.onload = () => {
    if (x.status === 200) return saved();
    if (x.status === 403) { queue.unshift(job); busy = false; cut = true; summary(); return ended(true); }
    fail(x.status === 507 ? T('Bilgisayarda bu dosyaya yer yok') : T('Gönderilemedi'));
  };
  x.onerror = x.onabort = lost;
  x.send(body);
}
$('rest').addEventListener('click', resume);
setInterval(() => { if (request && Date.now() - moved > 30000) request.abort(); }, 5000); // telefon uyuyunca bağlantı sessizce ölebilir
$('pick').addEventListener('change', () => take());
$('pick').addEventListener('input', () => take());
$('bye').addEventListener('click', bye);
$('copy').addEventListener('click', copy);
// Android'de bazı tarayıcılar (Xiaomi'nin kendi tarayıcısı, uygulama içi pencereler) seçilen dosyayı sayfaya hiç vermiyor.
// Böyle bir tarayıcıda sayfa kendiliğinden telefonda hazır gelen Chrome'a geçer; adres aynı olduğundan bağlantı da aynı kalır.
const ANDROID = /Android/.test(AGENT), VIEW = /; wv\)/.test(AGENT), WEAK = ANDROID && (VIEW || /MiuiBrowser|XiaoMi\/|Version\/\d/.test(AGENT));
const memo = (k, v) => { try { if (v === undefined) return sessionStorage.getItem(k); if (v === null) sessionStorage.removeItem(k); else sessionStorage.setItem(k, v); } catch (e) { /* gizli pencerede saklama kapalı olabilir */ } return null; };
const here = location.origin + location.pathname;
const chrome_ = `intent://${location.host}${location.pathname}#Intent;scheme=http;package=com.android.chrome;S.browser_fallback_url=${encodeURIComponent(here + '?kal')};end`;
const STAY = /[?]kal/.test(location.search);
let away = false, tapped = false, jumped = !WEAK || STAY || Date.now() - Number(memo('gecti')) < 10000;
/** Chrome'a geçmeyi bir kez dener. Olmazsa sayfa burada çalışmayı sürdürür. */
function jump() {
  jumped = true; memo('gecti', String(Date.now()));
  if (!VIEW) { location.href = chrome_; return; }
  // Uygulama içi pencere bu adresi tanımazsa hata sayfası açar; görünmez çerçevede denenince sayfa yerinde kalır.
  const f = document.createElement('iframe'); f.hidden = true; f.src = chrome_; document.body.appendChild(f);
  setTimeout(() => f.remove(), 3000);
}
document.addEventListener('visibilitychange', () => { if (document.hidden) away = true; });
if (ANDROID) {
  text($('ask'), T('Fotoğraf gelmedi mi?')); text($('how'), T('Bu tarayıcı seçtiğin dosyayı vermemiş olabilir. Tek dokunuşla Chrome’da aç, bağlantı aynı kalır.'));
  $('chrome').href = chrome_; $('chrome').hidden = false; $('url').hidden = $('copy').hidden = !VIEW;
  $('chrome').addEventListener('click', e => { if (VIEW) { e.preventDefault(); jump(); } });
  text($('which'), (AGENT.match(/(MiuiBrowser|SamsungBrowser|Firefox|OPR|EdgA|YaBrowser|HuaweiBrowser)\/[\d.]+/) || AGENT.match(/Chrome\/[\d.]+/) || [''])[0] + (/; wv\)/.test(AGENT) ? ' (wv)' : ''));
} else if (/iPhone|iPad/.test(AGENT) && !/Safari\//.test(AGENT)) inside();
/** Seçici kapandı ama "seçildi" haberi gelmedi: dosya alanda duruyorsa alınır, yoksa daha uyumlu bir seçiciye geçilir. */
function returned() {
  const p = $('pick');
  if (memo('seciyor') === null) return;
  if (p.files && p.files.length) return take();
  memo('seciyor', null); inside();
  if (p.multiple) p.multiple = false; else p.accept = 'image/*,video/*';
}
function take() { const p = $('pick'), files = Array.from(p.files || []); memo('seciyor', null); $('inside').hidden = true; if (files.length) enqueue(files); p.value = ''; }
if (ANDROID) {
  $('pick').addEventListener('click', e => {
    if (WEAK && !away && !tapped && !STAY) { // kendiliğinden geçemediyse dokunuşla geçer
      e.preventDefault(); tapped = true; jump();
      setTimeout(() => { if (!document.hidden) inside(); }, 1500);
      return;
    }
    let left = false; const seen = () => { left = true; };
    memo('seciyor', '1'); window.addEventListener('blur', seen); document.addEventListener('visibilitychange', seen);
    setTimeout(() => {
      window.removeEventListener('blur', seen); document.removeEventListener('visibilitychange', seen);
      if (!left && document.hasFocus() && memo('seciyor') !== null) { memo('seciyor', null); inside(); } // seçici hiç açılmadı
    }, 2500);
  });
  $('pick').addEventListener('cancel', () => memo('seciyor', null));
  document.addEventListener('visibilitychange', () => { if (!document.hidden) setTimeout(returned, 3000); });
  if (memo('seciyor') !== null) { memo('seciyor', null); inside(); } // telefon seçici açıkken sayfayı kapatıp yeniden açtı, seçim kayboldu
}
$('pick').addEventListener('click', () => { if (!over_) fetch('pick', { method: 'POST' }).catch(() => {}); });
const paint = () => { try { sky.update(); } catch (e) { /* manzara çizilemese de aktarım çalışmalı */ } };
paint(); refresh();
if (!jumped) window.addEventListener('load', () => setTimeout(() => { if (!document.hidden && !jumped) jump(); }, 100));
window.kanko = true;
setInterval(() => { if (!document.hidden) refresh(); }, 2500);
setInterval(() => { if (!document.hidden) paint(); }, 60000);
document.addEventListener('visibilitychange', () => { if (!document.hidden) { misses = 0; refresh(); paint(); } });
