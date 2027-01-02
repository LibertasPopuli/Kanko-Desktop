'use strict';
const host = window.chrome?.webview;
const app = { skipped: [], notes: { items: [], max: 500 }, note: null, noteQuery: '', timers: { timers: [], reminders: [], waiting: [] }, timerName: '', remind: null, version: '', inventory: null, update: { state: 'checking' }, extras: { state: 'off' }, settings: { games: [] }, widgets: [], fps: { state: 'off' }, battery: [], reports: { items: [] }, clips: [], convert: { files: [], targets: [], results: [], mb: 5 }, send: { phones: [], pending: [], asking: false, jobs: [], results: [], code: [], nets: [] }, clipQuery: '', clipFound: null, tabs: { island: { at: 'small' }, mini: { at: '' } }, root: 'home', tile: null, help: new Set(), guide: 'home', settled: false, history: [], stats: new Map(), page: 'home', view: null, shape: '' };
const send = m => host?.postMessage(m);
const A = 'var(--a)', B = 'var(--b)';
const paths = {
  home: 'M4 11l8-7 8 7v8a1 1 0 0 1-1 1h-4v-6H9v6H5a1 1 0 0 1-1-1z',
  help: 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM9.5 9.5a2.5 2.5 0 1 1 3.6 2.2c-.8.4-1.1.9-1.1 1.8M12 16.8v.1',
  gear: 'M4 7h9M17 7h3M4 17h3M11 17h9M15 9.5a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5zM9 19.5a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5z',
  chip: 'M7 7h10v10H7zM10 10h4v4h-4zM9 3v4M15 3v4M9 17v4M15 17v4M3 9h4M3 15h4M17 9h4M17 15h4',
  gpu: 'M3 6v13M3 8h17a1 1 0 0 1 1 1v7a1 1 0 0 1-1 1H3M9 15a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5zM16 15a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5zM7 17v2M12 17v2',
  ram: 'M3 8h18v8H3zM7 8v5M11 8v5M15 8v5M6 16v2M10 16v2M14 16v2M18 16v2',
  disk: 'M5 4h14l2 10v5a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1v-5zM3 14h18M17 17h.1M13.5 17h.1',
  net: 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM3 12h18M12 3c3 3 3 15 0 18M12 3c-3 3-3 15 0 18',
  fan: 'M12 14a2 2 0 1 0 0-4 2 2 0 0 0 0 4zM12 10c-2-6 4-8 5-5 .7 2.3-2 4-3.2 5.7M14 12c6-2 8 4 5 5-2.3.7-4-2-5.7-3.2M12 14c2 6-4 8-5 5-.7-2.3 2-4 3.2-5.7M10 12c-6 2-8-4-5-5 2.3-.7 4 2 5.7 3.2',
  head: 'M4 15v-3a8 8 0 0 1 16 0v3M4 14h3v6H5a1 1 0 0 1-1-1zM20 14h-3v6h2a1 1 0 0 0 1-1z',
  mouse: 'M12 3a6 6 0 0 1 6 6v6a6 6 0 0 1-12 0V9a6 6 0 0 1 6-6zM12 7v4',
  swap: 'M4 8h14M14 4l4 4-4 4M20 16H6M10 12l-4 4 4 4',
  clip: 'M8 5H6a1 1 0 0 0-1 1v14a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1V6a1 1 0 0 0-1-1h-2M9 3h6v4H9zM9 12h6M9 16h4',
  game: 'M7 8h10a5 5 0 0 1 4.6 7l-.8 2a2.5 2.5 0 0 1-4.3.6L15 16H9l-1.5 1.6A2.5 2.5 0 0 1 3.2 17l-.8-2A5 5 0 0 1 7 8zM8 10.5v3M6.5 12h3M16 11h.1M18 13h.1',
  board: 'M4 4h16v16H4zM8 8h5v5H8zM16 8v5M8 16h3M14 16h3',
  grid: 'M5 4h4a1 1 0 0 1 1 1v4a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1zM15 4h4a1 1 0 0 1 1 1v4a1 1 0 0 1-1 1h-4a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1zM5 14h4a1 1 0 0 1 1 1v4a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1v-4a1 1 0 0 1 1-1zM15 14h4a1 1 0 0 1 1 1v4a1 1 0 0 1-1 1h-4a1 1 0 0 1-1-1v-4a1 1 0 0 1 1-1z',
  battery: 'M4 8h13.5a1 1 0 0 1 1 1v6a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V9a1 1 0 0 1 1-1zM21.5 10.8v2.4M6.2 11v2M9.4 11v2',
  note: 'M6 3h9l4 4v13a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1zM14.5 3v4.5H19M8.5 12h7M8.5 16h5',
  timer: 'M12 21a7.5 7.5 0 1 0 0-15 7.5 7.5 0 0 0 0 15zM12 9.5v4l2.5 1.5M10 3h4M12 3v3',
  back: 'M15 5l-7 7 7 7',
  music: 'M9 18V5.5L19.5 3.5V16M9 18a2.7 2.7 0 1 1-5.4 0A2.7 2.7 0 0 1 9 18zM19.5 16a2.7 2.7 0 1 1-5.4 0 2.7 2.7 0 0 1 5.4 0z',
  qr: 'M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM7 7h.1M17 7h.1M7 17h.1M14 14h2.5v2.5H14zM20 14v2.5M14 20h2.5M20 20h-.1',
  mini: 'M4 5h16a1 1 0 0 1 1 1v12a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1zM13.5 8.5h4.5v4h-4.5z',
  island: 'M3 5h18M3 5v13a1 1 0 0 0 1 1h16a1 1 0 0 0 1-1V5M8.5 5v1.5A1.5 1.5 0 0 0 10 8h4a1.5 1.5 0 0 0 1.5-1.5V5',
};
const icon = k => s('svg', { viewBox: '0 0 24 24', class: 'icon', 'aria-hidden': 'true' }, s('path', { d: paths[k] }));

// ---- Veri yardımcıları ----
function gpuOf(sample) {
  // Birden fazla kart varsa sıcaklık ve watt bilgisi en zengin olan (genelde harici kart) öne çıkar.
  return sample.gpus.reduce((a, b) => !a || b.sensors.length > a.sensors.length ? b : a, null);
}
function pick(gpu, type, ...names) {
  if (!gpu) return undefined;
  for (const n of names) {
    const x = gpu.sensors.find(q => q.type === type && q.name.toLowerCase().includes(n));
    if (x) return x.value;
  }
}
const gpu = {
  temp: g => pick(g, 'Temperature', 'gpu core', 'core', 'gpu'),
  hot: g => pick(g, 'Temperature', 'hot spot'),
  mem: g => pick(g, 'Temperature', 'memory junction', 'memory'),
  power: g => pick(g, 'Power', 'gpu package', 'package', 'gpu', 'core'),
  load: g => pick(g, 'Load', 'gpu core', 'd3d 3d'),
  clock: g => pick(g, 'Clock', 'gpu core'),
  memClock: g => pick(g, 'Clock', 'gpu memory'),
  volt: g => pick(g, 'Voltage', 'core'),
  used: g => pick(g, 'SmallData', 'gpu memory used', 'dedicated memory used'),
  total: g => pick(g, 'SmallData', 'gpu memory total'),
  fan: g => pick(g, 'Fan', 'fan'),
};
// İşlemci ve anakart sensörleri yalnızca kullanıcı açtıysa gelir.
const extraOf = (x, kind) => (x.extra || []).filter(q => q.kind === kind);
const cpuHw = x => extraOf(x, 'cpu')[0];
const real = v => v > 0 ? v : undefined; // sürücü okuyamadığında 0 döner
const cpuTemp = x => real(pick(cpuHw(x), 'Temperature', 'tctl/tdie', 'tdie', 'cpu package', 'core max', 'core average'));
const cpuPower = x => real(pick(cpuHw(x), 'Power', 'package'));
function boardTemp(x) {
  const parts = extraOf(x, 'board'), valid = v => v > 5 && v < 120;
  for (const p of parts) { const v = pick(p, 'Temperature', 'motherboard', 'system'); if (valid(v)) return v; }
  // Adları tanımlanmamış ASUS kartlarında Nuvoton NCT679x'in üçüncü girişi anakart sensörüdür.
  const v = pick(parts.find(p => /NCT679/.test(p.name)), 'Temperature', 'temperature #3');
  return valid(v) ? v : undefined;
}
function coreRows(x) {
  const rows = new Map();
  for (const q of cpuHw(x)?.sensors || []) {
    const m = /^(?:CPU )?Core #(\d+)( VID| \(SMU\))?$/.exec(q.name);
    if (!m) continue;
    const r = rows.get(+m[1]) || {}; rows.set(+m[1], r);
    if (q.type === 'Voltage') r.volt = q.value; else if (q.type === 'Power') r.power = q.value; else if (q.type === 'Clock') r.clock = q.value; else if (q.type === 'Temperature') r.temp = q.value;
  }
  return [...rows].sort((a, b) => a[0] - b[0]);
}
const devices = kind => (app.inventory || []).filter(d => d.kind === kind);
const diskName = d => [d.letters?.join(' '), devices('disk').find(q => q.index === d.index)?.name || `Disk ${d.index}`].filter(Boolean).join(' ');
const field = (d, label) => d?.fields.find(f => f.label === label)?.value;
const fanName = i => app.settings.fanNames?.[i] || `Fan ${i + 1}`;
const volt = v => v === undefined ? '–' : fmt(v, 3) + ' V';
const unit = (f, u, d) => v => v === undefined ? '–' : `${fmt(f ? f(v) : v, d)} ${u}`;
const deg = unit(null, '°C'), pct = v => v === undefined ? '–' : T`%${fmt(v)}`, ghz = unit(v => v / 1000, 'GHz', 2), watt = unit(null, 'W', 0);

function uptime(ms) {
  const m = Math.floor(ms / 60000), d = Math.floor(m / 1440), hr = Math.floor(m / 60) % 24;
  return [d && d + T(' gün'), hr && hr + T(' sa'), !d && (m % 60) + T(' dk')].filter(Boolean).join(' ');
}

// ---- Bütün sensörler tek listede; en düşük, en yüksek ve ortalama burada tutulur ----
const units = { Temperature: ['°C', 0], Load: ['%', 0], Clock: ['MHz', 0], Power: ['W', 1], Voltage: ['V', 3], Fan: ['RPM', 0], Control: ['%', 0], SmallData: ['MB', 0], Data: ['GB', 1], Throughput: [T('MB/sn'), 2] };
const kinds = { Temperature: T('Sıcaklık'), Load: T('Kullanım'), Clock: T('Saat hızı'), Power: T('Güç'), Voltage: T('Voltaj'), Fan: 'Fan', Control: T('Fan hızı'), SmallData: T('Bellek'), Data: T('Veri'), Throughput: T('Aktarım') };
function flatten(x) {
  const out = [], put = (group, id, name, value, u, d = 0) => { if (value !== undefined && value !== null) out.push({ group, id, name, value, u, d }); };
  const cpu = devices('cpu')[0]?.name || T('İşlemci');
  put(cpu, 'cpu', T('Toplam kullanım'), x.cpu.load, '%', 0);
  x.cpu.cores.forEach((c, i) => { put(cpu, 'cl' + c.id, T`İş parçacığı ${i + 1}, kullanım`, c.load, '%'); put(cpu, 'cc' + c.id, T`İş parçacığı ${i + 1}, saat hızı`, c.clock, 'MHz'); });
  put(T('Bellek'), 'mu', T('Kullanılan'), x.mem.used / 2 ** 30, 'GB', 1);
  put(T('Bellek'), 'mc', T('Ayrılan (sayfa dosyası dahil)'), x.mem.commitUsed / 2 ** 30, 'GB', 1);
  for (const g of [...(x.extra || []), ...x.gpus]) for (const q of g.sensors) {
    const [u, d] = units[q.type] || ['', 1];
    put(g.name, q.id, `${q.name}, ${(kinds[q.type] || q.type).toLocaleLowerCase(LOC)}`, q.type === 'Throughput' ? q.value / 2 ** 20 : q.value, u, d);
  }
  for (const k of x.disks) {
    const n = diskName(k);
    put(n, `dt${k.index}`, T('Sıcaklık'), k.temp, '°C'); put(n, `da${k.index}`, T('Etkin süre'), k.active, '%');
    put(n, `dr${k.index}`, T('Okuma'), k.read / 2 ** 20, T('MB/sn'), 1); put(n, `dw${k.index}`, T('Yazma'), k.write / 2 ** 20, T('MB/sn'), 1);
  }
  x.fans?.rpm.forEach((r, i) => { put(T('ARCTIC fan kontrolcüsü'), 'fr' + i, T`${fanName(i)}, devir`, r, 'RPM'); put(T('ARCTIC fan kontrolcüsü'), 'fp' + i, T`${fanName(i)}, hız ayarı`, x.fans.pct[i], '%'); });
  if (x.power) { put(T('Bilgisayarın pili'), 'pp', T('Doluluk'), x.power.percent, '%'); put(T('Bilgisayarın pili'), 'pw', T('Güç'), x.power.watts, 'W', 1); }
  for (const n of x.net) { put(n.device, 'nd' + n.id, T('İndirme'), n.down / 2 ** 20, T('MB/sn'), 2); put(n.device, 'nu' + n.id, T('Yükleme'), n.up / 2 ** 20, T('MB/sn'), 2); }
  return out;
}
function track(list) {
  for (const q of list) {
    const t = app.stats.get(q.id);
    if (!t) app.stats.set(q.id, { min: q.value, max: q.value, sum: q.value, n: 1 });
    else { t.min = Math.min(t.min, q.value); t.max = Math.max(t.max, q.value); t.sum += q.value; t.n++; }
  }
}

// Ana ekrandaki tek cümle buradan çıkar. Sıcaklık beş saniye boyunca yüksekse söylenir, anlık sıçramalar söylenmez.
const full = v => v.used / v.total > .97;
function concerns(x, hist) {
  const out = [], last = hist.slice(-5), held = (get, limit) => last.length === 5 && last.every(p => get(p) >= limit);
  const hot = (id, name, get, limit, hint) => { if (held(get, limit)) out.push({ id, page: id === 'board' ? 'hw' : id, icon: { cpu: 'chip', gpu: 'gpu', board: 'chip', disk: 'disk' }[id], text: T`${name} çok sıcak, ${fmt(get(x))}°.`, hint }); };
  hot('cpu', T('İşlemci'), cpuTemp, 92, T('Ağır bir iş sürüyorsa kısa süre normaldir. Uzun sürerse fanlara ve toza bak.'));
  hot('gpu', T('Ekran kartı'), p => gpu.temp(gpuOf(p)), 84, T('Oyunda kısa süre normaldir. Uzun sürerse kasanın hava akışına bak.'));
  hot('board', T('Anakart'), boardTemp, 70, T('Kasanın hava akışına bak.'));
  hot('disk', 'Disk', p => Math.max(...p.disks.map(d => d.temp ?? 0)), 72, T('Büyük kopyalamalarda ısınır, iş bitince düşmesi gerekir.'));
  if (held(p => p.mem.used / p.mem.total * 100, 92)) out.push({ id: 'mem', page: 'mem', icon: 'ram', text: T('Bellek neredeyse dolu.'), hint: T('Kullanmadığın programları ve tarayıcı sekmelerini kapatmak yardımcı olur.') });
  for (const v of x.volumes) if (full(v)) out.push({ id: 'vol' + v.letter[0], page: 'disk', icon: 'disk', text: T`${v.letter} diski dolmak üzere, ${bytes(v.total - v.used)} boş.`, hint: T('Kullanmadığın dosyaları silebilir ya da başka diske taşıyabilirsin.') });
  const pc = x.power;
  if (pc && !pc.plugged && pc.percent !== null && pc.percent <= 20) out.push({ id: 'pc', page: 'battery', icon: 'battery', text: T`Pil azaldı, %${pc.percent}.`, hint: T('Bilgisayarını prize takman gerekecek.') });
  app.battery.forEach((b, i) => { if (b.online && !b.charging && b.percent !== null && b.percent <= 20) out.push({ id: 'bat' + i, device: b, page: 'battery', icon: b.kind === 'mouse' ? 'mouse' : 'head', text: T`${b.name} pili azaldı, %${b.percent}.`, hint: T('Yakında şarj etmen gerekecek.') }); });
  return out;
}

// ---- Sayfalar: her biri {el, set(örnek, geçmiş)} döndürür ----
// Donanım'ın alt başlıkları. Uygulama içindeki her sayfa aynı cam kutuda açılır, başlığını draw() koyar.
const hardware = ['hw', 'cpu', 'gpu', 'mem', 'disk', 'fans', 'net', 'battery', 'sensors', 'parts'];
// Bilgisayarda olmayan donanımın bölümü ve satırı görünmez.
const present = k => { const x = app.history.at(-1); return !x || (k === 'gpu' ? !!gpuOf(x) : k === 'fans' ? !!x.fans : k === 'battery' ? !!x.power || app.battery.length > 0 : true); };
const tabRow = (label, list, now, go) => h('div', { class: 'views', role: 'group', 'aria-label': label }, list.map(([k, n]) => h('button', { id: 'v-' + k, 'aria-current': k === now && 'true', onclick: () => go(k) }, n)));
const title = sub => sub ? [h('p', { class: 'sub' }, sub)] : [];
const lower = t => t.charAt(0).toLocaleLowerCase(LOC) + t.slice(1);

// Uygulamalar sayfasındaki kutular. key: kutunun ve sayfanın sağ üstündeki açma düğmesinin ayarı. live: kutuda görünen anlık satır.
const apps = {
  hw: { name: T('Donanım'), icon: 'chip', live(x) {
    const c = cpuTemp(x), g = gpu.temp(gpuOf(x));
    return [c === undefined ? T`İşlemci ${pct(x.cpu.load)}` : T`İşlemci ${fmt(c)}°`, g === undefined ? T`bellek ${pct(x.mem.used / x.mem.total * 100)}` : T`ekran kartı ${fmt(g)}°`].join(', ');
  } },
  convert: { name: T('Dönüştür'), icon: 'swap', live: () => app.convert.busy ? T('Dönüştürülüyor…') : app.convert.files.length ? T`${app.convert.files.length} dosya bekliyor` : T('Dosyanı buraya bırak') },
  send: { name: 'QR Transfer', icon: 'qr', live: () => { const q = app.send, j = q.jobs[0]; return j ? `${j.incoming ? T('Telefondan geliyor') : T('Telefona gidiyor')}, ${pct(100 * j.done / Math.max(1, j.size))}` : q.on ? q.phones.length ? q.phones.length > 1 ? T`${q.phones.length} telefon bağlı` : T('Telefon bağlı') : T('QR kod açık') : T('Telefonla dosya alıp gönder'); } },
  clip: { name: T('Pano'), icon: 'clip', key: 'clip', label: T('Pano geçmişi'), live: () => !app.settings.clip ? T('Kopyaladıklarını saklar') : app.settings.clipPaused ? T('Duraklatıldı') : app.clips.length ? app.clips.reduce((a, b) => b.time > a.time ? b : a).text.replace(/\s+/g, ' ') : T('Henüz bir şey kopyalanmadı') },
  timer: { name: T('Zamanlayıcı'), icon: 'timer', live: () => timerLive() },
  notes: { name: T('Notlar'), icon: 'note', live: () => app.notes.items.length ? noteTitle(app.notes.items[0].text) : T('Aklındakileri yaz, adadan oku') },
  game: { name: T('Oyun'), icon: 'game', key: 'report', label: T('Oyun raporu'), live: () => { const r = app.reports.items[0]; return app.reports.active ? T`${app.reports.active} açık` : r ? `${r.game}, ${duration(r.seconds)}` : app.settings.report ? T('Oyun bekleniyor') : T('Oyundan sonra özet çıkarır'); } },
  mini: { name: T('Mini pencere'), icon: 'mini', key: 'mini', label: T('Mini pencere'), live: () => app.settings.mini ? app.settings.miniPages?.length > 1 ? T`Açık, ${app.settings.miniPages.length} sayfa` : T('Açık') : T('Hep üstte duran küçük gösterge') },
  island: { name: T('Ada'), icon: 'island', key: 'island', label: T('Ada'), live: () => app.settings.island ? app.settings.pages?.length > 1 ? T`Açık, ${app.settings.pages.length} sayfa` : T('Açık') : T('Ekranın üstünde, fareyle büyür') },
};
const appOf = k => hardware.includes(k) ? 'hw' : apps[k] ? k : null;
const flip = key => { const a = Object.values(apps).find(q => q.key === key); return h('button', { class: 'switch', role: 'switch', id: 'f-' + key, 'aria-label': a.label, 'aria-checked': String(!!app.settings[key]), onclick: () => send(`set:${key}:${app.settings[key] ? 0 : 1}`) }); };
/** Tıklanınca büyüyüp page sayfasını açan cam kutu. */
const tile = (id, page, name, cls, ...kids) => { const el = h('section', { class: 'g tile ' + cls, id: 'tile-' + id }, h('button', { class: 'cover', id: 'w-' + id, 'aria-label': name, onclick: () => grow(page, el) }), ...kids); return el; };
const cpuChart = () => chart(T('Kullanım'), [{ color: A, get: p => p.cpu.load }], { max: 100, format: pct });

/** Genel bakışta yalnızca gerekince çıkan kartlar. look değişince kart baştan çizilir, yazılar yerinde yenilenir. */
function homeCards(x, hist) {
  const t = app.timers, m = app.media, out = [], next = t.reminders.filter(q => q.at - Date.now() < 7 * 864e5).sort((a, b) => a.at - b.at)[0];
  for (const d of t.waiting.slice(-2)) out.push({ id: 'due' + d.id, page: 'timer', icon: 'timer', label: d.timer ? T('Süre doldu') : d.late ? T('Kaçırılan hatırlatıcı') : T('Hatırlatıcı'), text: d.text });
  for (const q of t.timers.filter(q => q.left === null).sort((a, b) => a.end - b.end).slice(0, 2)) out.push({ id: 'run' + q.id, page: 'timer', icon: 'timer', label: q.name || T('Geri sayım'), text: T`${clockText(timeLeft(q))} kaldı` });
  if (next) out.push({ id: 'rem' + next.id, page: 'timer', icon: 'timer', label: whenText(next.at), text: next.text });
  if (m?.title && (m.runs || Date.now() - app.mediaRan < 3e5)) out.push({ id: 'media', media: m, look: [m.runs, m.canToggle, m.canNext, m.art?.length, m.art?.slice(-24)].join(), label: m.artist || m.app, text: m.title });
  for (const q of concerns(x, hist).filter(q => q.device).slice(0, 2)) out.push({ id: q.id, page: 'battery', icon: q.icon, label: T`Pili azaldı, ${pct(q.device.percent)}`, text: q.device.name });
  return out;
}
function homeCard(c, texts, fresh) {
  const small = h('small'), b = h('b'), m = c.media, press = (id, name, d) => h('button', { class: 'round', id: 'm-' + id, 'aria-label': name, onclick: () => send('media-do:' + id) }, s('svg', { viewBox: '0 0 24 24', 'aria-hidden': 'true' }, s('path', { d })));
  texts.set(c.id, [small, b]);
  const el = h('section', { class: 'g soon' + (fresh ? ' fresh' : ''), id: 'tile-' + c.id }, m ? null : h('button', { class: 'cover', id: 'w-' + c.id, 'aria-label': `${c.label}, ${c.text}`, onclick: () => grow(c.page, el) }),
    m?.art ? h('img', { src: 'data:image/jpeg;base64,' + m.art, alt: '' }) : icon(m ? 'music' : c.icon), h('div', {}, small, b),
    m?.canToggle ? press('toggle', m.runs ? T('Duraklat') : T('Sürdür'), m.runs ? 'M8 6v12M16 6v12' : 'M8.5 5.5l10 6.5-10 6.5z') : null, m?.canNext ? press('next', T('Sonraki'), 'M6.5 6.5l8 5.5-8 5.5zM17.5 6.5v11') : null);
  return el;
}
// Çalan şey yalnızca Genel bakış açık ve görünürken sorulur; sorulmayınca uygulama medyaya hiç bakmaz.
let mediaAsked = 0;
function watchMedia() {
  const now = Date.now(), gap = now - mediaAsked;
  if (app.media?.runs) app.mediaRan = now;
  if (!host || gap < 900) return;
  if (gap > 2500) app.media = null; // eski bilgi görünmesin
  mediaAsked = now; send('media-watch');
}

const pages = {
  home: { name: T('Genel bakış'), build() {
    const clock = h('time'), day = h('p', { class: 'day' }), state = h('div', { class: 'state', role: 'status' }), shelf = h('div', { class: 'shelf' });
    let shown = null, ids = null, texts = new Map();
    // Yenilenen satırdaki ya da karttaki odak kaybolmasın.
    const refill = (el, kids) => { const focus = el.contains(document.activeElement) && document.activeElement.id; el.replaceChildren(...kids); if (focus) document.getElementById(focus)?.focus(); };
    return { el: [h('div', { class: 'front' }, clock, day, state, shelf)],
      set(x, hist) {
        const now = app.clock?.() || new Date(), all = concerns(x, hist).filter(q => !q.device), key = JSON.stringify(all.map(q => [q.id, q.text]));
        text(clock, now.toLocaleTimeString(LOC, { hour: '2-digit', minute: '2-digit' })); text(day, now.toLocaleDateString(LOC, { day: 'numeric', month: 'long', weekday: 'long' }));
        if (key !== shown) {
          shown = key;
          refill(state, all.length ? all.slice(0, 3).map(q => { const b = h('button', { id: 'a-' + q.id, title: q.hint, onclick: () => grow(q.page, b) }, q.text); return b; }) : [h('p', {}, T('Her şey yolunda'))]);
        }
        watchMedia();
        const cards = homeCards(x, hist), next = cards.map(c => c.id + '|' + (c.look || '')).join();
        if (next !== ids) {
          const old = ids; ids = next; texts = new Map();
          refill(shelf, cards.map(c => homeCard(c, texts, old !== null && !old.includes(c.id + '|'))));
        }
        for (const c of cards) { const [small, b] = texts.get(c.id); text(small, c.label); text(b, c.text); }
      } };
  } },
  apps: { name: T('Uygulamalar'), build() {
    const rows = appOrder().map(k => [k, apps[k]]).map(([k, a]) => { const p = h('p'); return [a, p, tile(k, k, a.name, '', icon(a.icon), a.key ? flip(a.key) : null, h('div', { class: 'foot' }, h('h2', {}, a.name), p))]; });
    const own = (app.settings.tileOrder || []).length > 0;
    return { el: [sortable(h('div', { class: 'tiles apps' }, rows.map(q => q[2]))), h('p', { class: 'sorthint' }, T('Sıralamak için kutuyu sürükle.'), own ? h('button', { class: 'link', id: 'tiles-reset', onclick: () => { app.settings.tileOrder = []; send('tiles:'); redraw(); } }, T('Baştaki sıraya dön')) : null)], set(x) { for (const [a, p] of rows) text(p, a.live(x)); } };
  } },
  hw: { name: T('Özet'), build(x0) {
    const sub = h('p', { class: 'sub' }), list = h('div', { class: 'rows' }), rows = {};
    const row = (k, page, name) => {
      const small = h('small'), n = h('div', { class: 'n' }), bar = h('i'), p = h('em'), use = h('div', { class: 'u' }, h('span', { class: 'bar' }, bar), p);
      rows[k] = (info, temp, level, share, warn, words) => { text(small, info); text(n, temp === undefined ? '' : fmt(temp) + '°'); n.dataset.level = level || 0;
        use.classList.toggle('words', !!words); bar.parentElement.hidden = share === undefined; bar.parentElement.classList.toggle('warn', !!warn); if (share !== undefined) bar.style.width = Math.min(100, share) + '%'; text(p, words ?? (share === undefined ? '' : pct(share))); };
      list.append(h('button', { id: 'r-' + k, onclick: () => open(page) }, icon({ cpu: 'chip', mem: 'ram', board: 'board', fans: 'fan', battery: 'head', power: 'battery' }[k] || k), h('div', {}, h('b', {}, name), small), n, use));
    };
    row('cpu', 'cpu', T('İşlemci')); if (gpuOf(x0)) row('gpu', 'gpu', T('Ekran kartı')); row('mem', 'mem', T('Bellek')); row('disk', 'disk', T('Depolama'));
    if (x0.extra) row('board', 'parts', T('Anakart'));
    if (x0.fans) row('fans', 'fans', T('Fanlar'));
    row('net', 'net', T('Ağ'));
    if (x0.power) row('power', 'battery', T('Pil'));
    if (app.battery.length) row('battery', 'battery', T('Cihaz pilleri'));
    return { el: [sub, list, app.extras.state === 'on' || localStorage.getItem('hideExtras') ? null : extrasCard(true),
      app.skipped.includes('gpu') ? h('p', { class: 'note' }, T('Ekran kartının sürücüsü yanıt vermedi, bu yüzden değerleri okunmuyor. Sürücüsü güncellenince yeniden denenir.')) : null],
      set(x) {
        const g = gpuOf(x), heat = (v, a, b) => v >= b ? 2 : v >= a ? 1 : 0, m = x.mem.used / x.mem.total * 100;
        text(sub, T`Bilgisayar ${uptime(x.uptimeMs)} süredir açık.`);
        rows.cpu(devices('cpu')[0]?.name || '', cpuTemp(x), heat(cpuTemp(x), 80, 92), x.cpu.load);
        rows.gpu?.(g?.name || '', gpu.temp(g), heat(gpu.temp(g), 70, 84), gpu.load(g));
        rows.mem(T`${bytes(x.mem.total)} içinde ${bytes(x.mem.used)} kullanılıyor`, undefined, 0, m, m >= 92);
        const t = Math.max(...x.disks.map(d => d.temp ?? -1)), sum = k => x.volumes.reduce((a, v) => a + v[k], 0);
        rows.disk(x.volumes.map(v => T`${v.letter} ${bytes(v.total - v.used)} boş`).join(', '), t > 0 ? t : undefined, heat(t, 60, 72), sum('total') ? sum('used') / sum('total') * 100 : undefined, x.volumes.some(full));
        rows.board?.(devices('board')[0]?.name || '', boardTemp(x), heat(boardTemp(x), 55, 70));
        if (x.fans) rows.fans?.(T`${x.fans.rpm.filter(Boolean).length} fan dönüyor`);
        rows.net(x.net.map(n => n.device).join(', ') || T('Bağlı ağ yok'), undefined, 0, undefined, false, x.net.length ? `↓ ${rate(x.net.reduce((a, n) => a + n.down, 0))}  ↑ ${rate(x.net.reduce((a, n) => a + n.up, 0))}` : '');
        if (x.power) { const p = x.power; rows.power?.(powerLine(p), undefined, 0, p.percent ?? undefined, !p.plugged && p.percent !== null && p.percent <= 20); }
        rows.battery?.(app.battery.map(b => b.percent == null ? b.name : T`${b.name} %${b.percent}`).join(', '));
      } };
  } },
  cpu: { name: T('İşlemci'), build(x) {
    const on = !!x.extra, st = stats({ ...(on && { temp: T('Sıcaklık'), power: T('Güç') }), load: T('Kullanım'), clock: T('En hızlı çekirdek'), up: T('Açık kalma süresi') });
    const c = [cpuChart(), ...(on ? [chart(T('Sıcaklık'), [{ color: A, get: cpuTemp }], { max: 100, format: deg }), chart(T('Güç'), [{ color: A, get: cpuPower }], { min: 100, format: watt })] : [])];
    const cores = coreRows(x).map(([n]) => { const t = stats({ volt: T('İstenen voltaj'), power: T('Güç') }); return { n, el: h('div', {}, h('b', {}, T`Çekirdek ${n}`), t.el), set: t.set }; });
    const m = x.cpu.cores.map((_, i) => meter(T`İş parç. ${i + 1}`));
    return { el: [...title(devices('cpu')[0]?.name), h('div', { class: 'grid' }, h('div', { class: 'card' }, st.el), c.map(q => q.el),
      on ? cores.length ? h('div', { class: 'card' }, h('h2', {}, T('Çekirdek voltajı ve gücü')), h('div', { class: 'fans' }, cores.map(q => q.el))) : null : extrasCard(),
      h('div', { class: 'card' }, h('h2', {}, T('İş parçacıkları')), h('div', { class: 'cores' }, m.map(q => q.el))))],
      set(y, hist) {
        st.set({ ...(on && { temp: deg(cpuTemp(y)), power: watt(cpuPower(y)) }), load: pct(y.cpu.load), clock: ghz(y.cpu.clock), up: uptime(y.uptimeMs) });
        c.forEach(q => q.set(hist));
        const now = new Map(coreRows(y)); cores.forEach(q => { const r = now.get(q.n); if (r) q.set({ volt: volt(r.volt), power: unit(null, 'W', 1)(r.power) }); });
        y.cpu.cores.forEach((q, i) => m[i]?.set(q.load, `${pct(q.load)}  ${ghz(q.clock)}`));
      } };
  } },
  gpu: { name: T('Ekran kartı'), build(x) {
    const k0 = gpuOf(x);
    if (!k0) return { el: [...title(), h('div', { class: 'card' }, h('p', { class: 'note' }, T('Okunabilen bir ekran kartı bulunamadı.')))], set() {} };
    const st = stats({ temp: T('Sıcaklık'), hot: T('En sıcak nokta'), mem: T('Bellek sıcaklığı'), power: T('Güç'), volt: T('Voltaj'), load: T('Kullanım'), clock: T('Çekirdek hızı'), memClock: T('Bellek hızı'), fan: 'Fan', vram: T('Bellek') });
    const line = (n, f, o) => chart(n, [{ color: A, get: p => f(gpuOf(p)) }], o);
    const c = [line(T('Sıcaklık'), gpu.temp, { max: 100, format: deg }), line(T('Güç'), gpu.power, { min: 100, format: watt }),
      line(T('Kullanım'), gpu.load, { max: 100, format: pct }), line(T('Çekirdek hızı'), gpu.clock, { min: 1000, format: ghz })];
    return { el: [...title(k0.name), h('div', { class: 'grid' }, h('div', { class: 'card' }, st.el)), h('div', { class: 'grid g2' }, c.map(q => q.el))],
      set(y, hist) {
        const k = gpuOf(y), used = gpu.used(k), total = gpu.total(k), fan = gpu.fan(k);
        st.set({ temp: deg(gpu.temp(k)), hot: deg(gpu.hot(k)), mem: deg(gpu.mem(k)), power: watt(gpu.power(k)), volt: volt(gpu.volt(k)), load: pct(gpu.load(k)),
          clock: ghz(gpu.clock(k)), memClock: ghz(gpu.memClock(k)), fan: fan === undefined ? '–' : fan < 1 ? T('Duruyor') : `${fmt(fan)} RPM`,
          vram: used === undefined ? '–' : `${fmt(used / 1024, 1)}${total ? ' / ' + fmt(total / 1024) : ''} GB` });
        c.forEach(q => q.set(hist));
      } };
  } },
  mem: { name: T('Bellek'), build() {
    const st = stats({ used: T('Kullanılan'), free: T('Boş'), total: T('Toplam'), commit: T('Ayrılan') });
    const c = chart(T('Kullanım'), [{ color: A, get: p => p.mem.used / p.mem.total * 100 }], { max: 100, format: pct });
    return { el: [...title(devices('ram').length ? T`${devices('ram').length} modül` : ''), h('div', { class: 'grid' }, h('div', { class: 'card' }, st.el), c.el), h('div', { class: 'grid g2' }, devices('ram').map(card))],
      set(x, hist) { st.set({ used: bytes(x.mem.used), free: bytes(x.mem.total - x.mem.used), total: bytes(x.mem.total), commit: bytes(x.mem.commitUsed) }); c.set(hist); } };
  } },
  disk: { name: T('Depolama'), build(x) {
    const vols = x.volumes.map(v => meter(`${v.letter} ${v.label}`));
    const ds = x.disks.map(d => {
      const st = stats({ temp: T('Sıcaklık'), active: T('Etkin süre'), health: T('Windows sağlık durumu') }), get = (p, k) => p.disks.find(q => q.index === d.index)?.[k];
      const c = chart(diskName(d), [{ name: T('Okuma'), color: A, get: p => get(p, 'read') }, { name: T('Yazma'), color: B, get: p => get(p, 'write') }], { min: 2 ** 20, format: v => rate(v ?? 0) });
      st.el.style.marginTop = '14px'; c.el.append(st.el);
      return { el: c.el, set(y, hist) { const q = y.disks.find(z => z.index === d.index); c.set(hist); if (q) st.set({ temp: deg(q.temp ?? undefined), active: pct(q.active), health: T(field(devices('disk').find(z => z.index === d.index), 'Windows sağlık durumu') || '–') }); } };
    });
    return { el: [...title(), h('div', { class: 'grid' }, h('div', { class: 'card' }, h('h2', {}, T('Doluluk')), h('div', { class: 'stack' }, vols.map(q => q.el)))), h('div', { class: 'grid g2' }, ds.map(q => q.el))],
      set(y, hist) {
        y.volumes.forEach((v, i) => { const p = v.used / v.total * 100; vols[i]?.set(p, `${bytes(v.used)} / ${bytes(v.total)}`, p > 90); });
        ds.forEach(q => q.set(y, hist));
      } };
  } },
  fans: { name: T('Fanlar'), build(x) {
    if (!x.fans) return { el: [...title(), h('div', { class: 'card' }, h('p', { class: 'note' }, T('Bu sürüm, ARCTIC 10 kanallı USB fan kontrolcüsüne bağlı fanları gösterir. Kontrolcü bulunamadı. Takılıysa USB kablosunu ve SATA gücünü kontrol et, uygulama cihazı birkaç saniyede bir yeniden arar.')))], set() {} };
    const f = x.fans.rpm.map((_, i) => {
      const input = h('input', { value: fanName(i), maxlength: 24, 'aria-label': T`Kanal ${i + 1} adı`, spellcheck: 'false', id: 'fan-' + i, onchange: e => { const v = e.target.value.trim(); send(`fan-name:${i}:${v}`); e.target.value = v || `Fan ${i + 1}`; },
        onkeydown: e => { if (e.key === 'Enter') e.target.blur(); } });
      const rpm = h('div', { class: 'v' }), m = meter(T`Kanal ${i + 1}`);
      return { el: h('div', { class: 'card fan' }, input, h('div', { class: 'stat' }, rpm), m.el), set(r, p) { text(rpm, r ? `${fmt(r)} RPM` : T('Dönmüyor')); m.set(p, pct(p)); } };
    });
    return { el: [...title(T('Fan adına tıklayıp değiştirebilirsin, örneğin "Alt sol" ya da "Arka".')), h('div', { class: 'fans' }, f.map(q => q.el))],
      set(y) { y.fans?.rpm.forEach((r, i) => f[i].set(r, y.fans.pct[i])); } };
  } },
  net: { name: T('Ağ'), build(x) {
    const c = x.net.map(n => {
      const get = (p, k) => p.net.find(q => q.id === n.id)?.[k];
      return chart(n.name, [{ name: T('İndirme'), color: A, get: p => get(p, 'down') }, { name: T('Yükleme'), color: B, get: p => get(p, 'up') }], { min: 100 * 1024, format: v => rate(v ?? 0) });
    });
    return { el: [...title(x.net.map(n => n.device).join(', ') || T('Bağlı ağ yok')), h('div', { class: 'grid' }, c.map(q => q.el))], set(_, hist) { c.forEach(q => q.set(hist)); } };
  } },
  battery: { name: T('Piller'), build(x0) {
    const own = x0.power && meter(T('Doluluk')), st = x0.power && stats({ state: T('Durum'), left: T('Kalan süre'), watts: T('Güç') });
    if (st) st.el.style.marginTop = '14px';
    return { el: [own ? h('div', { class: 'card batteries', id: 'pc-battery' }, h('h2', {}, T('Bilgisayarın pili')), own.el, st.el) : null, app.battery.length ? batteryCard() : own ? null : h('p', { class: 'note empty' }, T('Şu anda pili okunan bir cihaz yok.'))],
      set(y) {
        const p = y.power; if (!p || !own) return;
        own.set(p.percent ?? 0, p.percent === null ? '–' : pct(p.percent), !p.plugged && p.percent !== null && p.percent <= 20);
        st.set({ state: powerState(p), left: p.minutes === null ? '–' : duration(p.minutes * 60), watts: p.watts === null ? '–' : unit(null, 'W', 1)(p.watts) });
      } };
  } },
  sensors: { name: T('Tümü'), build(x) {
    const rows = new Map(), body = h('tbody');
    let group;
    for (const q of flatten(x)) {
      if (q.group !== group) body.append(h('tr', { class: 'group' }, h('td', { colspan: 5 }, group = q.group)));
      const c = [0, 1, 2, 3].map(() => h('td')); rows.set(q.id, c); body.append(h('tr', {}, h('td', {}, q.name), c));
    }
    return { el: [h('div', { class: 'head' }, h('p', { class: 'sub' }, T('Uygulama açıldığından beri en düşük, en yüksek ve ortalama')), h('button', { class: 'btn', id: 'stats-clear', onclick: () => { app.stats.clear(); } }, T('Değerleri sıfırla'))),
      h('div', { class: 'card' }, h('table', {}, h('thead', {}, h('tr', {}, [T('Sensör'), T('Şu an'), T('En düşük'), T('En yüksek'), T('Ortalama')].map(t => h('th', {}, t)))), body))],
      set(y) { for (const q of flatten(y)) { const c = rows.get(q.id), t = app.stats.get(q.id); if (c && t) [q.value, t.min, t.max, t.sum / t.n].forEach((v, i) => text(c[i], `${fmt(v, q.d)} ${q.u}`)); } } };
  } },
  parts: { name: T('Parçalar'), build() {
    const names = { cpu: T('İşlemci'), board: T('Anakart'), gpu: T('Ekran kartı'), ram: T('Bellek'), disk: T('Diskler'), monitor: T('Monitörler'), net: T('Ağ'), audio: T('Ses'), os: T('İşletim sistemi') };
    if (!app.inventory) return { el: [...title(T('Donanım listesi hazırlanıyor…'))], set() {} };
    return { el: [...title(T('Bu bilgisayarda takılı parçalar')), ...Object.entries(names).filter(([k]) => devices(k).length).map(([k, n]) => [h('h2', {}, n), h('div', { class: 'grid g2' }, devices(k).map(card))]).flat()], set() {} };
  } },
  convert: { build() {
    const c = app.convert, one = c.files.length === 1;
    if (!c.files.length || !c.tools) tools.open = false;
    if (tools.open) return { el: toolsPanel(c), set() {} };
    const zone = h('button', { class: 'drop' + (c.files.length ? ' small' : ''), id: 'conv-pick', disabled: c.busy, onclick: () => send('conv-pick') }, c.files.length ? null : icon('swap'), h('strong', {}, c.files.length ? T('Dosya ekle') : T('Dosyanı buraya bırak')), h('span', {}, c.files.length ? T('Bırak ya da tıkla') : T('ya da tıklayıp seç: PDF, Word, UDF, metin, resim')));
    const run = t => h('button', { class: 'btn', id: 'conv-' + t.id, disabled: c.busy, onclick: () => send('conv-run:' + t.id) }, t.name);
    const merge = c.tools && c.files.length > 1;
    return { el: [title(T('Dosyaların bilgisayarından çıkmaz, asıl dosyan değişmez.')),
      zone, c.notice ? h('p', { class: 'note empty', role: 'status' }, c.notice) : null,
      c.files.length ? h('div', { class: 'card conv' },
        h('div', { class: 'head' }, h('h2', {}, one ? T('1 dosya') : T`${c.files.length} dosya`), h('button', { class: 'btn', id: 'conv-clear', disabled: c.busy, onclick: () => send('conv-clear') }, T('Listeyi boşalt'))),
        h('ol', { class: 'files' }, c.files.map((f, i) => h('li', {}, h('span', {}, f), h('div', { class: 'mini' },
          merge && i ? h('button', { class: 'btn', id: 'up-' + i, disabled: c.busy, 'aria-label': T`${f} yukarı`, onclick: () => send('conv-up:' + i) }, T('Yukarı')) : null, h('button', { class: 'btn', id: 'rm-' + i, disabled: c.busy, 'aria-label': T`${f} çıkar`, onclick: () => send('conv-remove:' + i) }, T('Çıkar')))))),
        c.busy ? h('div', { class: 'working', role: 'status' }, h('p', {}, c.total > 1 ? T`Dönüştürülüyor, ${Math.min(c.done + 1, c.total)} / ${c.total}` : T('Dönüştürülüyor…')), h('div', { class: 'progress' }, h('i', { style: `width:${Math.max(6, 100 * c.done / Math.max(1, c.total))}%` }))) : [
          c.targets.length ? [h('h3', {}, T('Şuna çevir')), h('div', { class: 'actions wrap' }, c.targets.map(run))] : null,
          c.tools ? h('div', { class: 'actions wrap own' }, h('button', { class: 'btn', id: 'conv-tools', onclick: () => openTools(true) }, c.tools.name), h('span', { class: 'info' }, toolHint(c))) : null].flat()) : null,
      c.results.length ? h('h2', {}, T('Son dönüştürülenler')) : null,
      c.results.length ? h('div', { class: 'clips' }, c.results.map(convRow)) : null,
      h('div', { class: 'quiet' }, h('p', {}, T('E-imza dönüştürülen kopyaya geçmez. Oluşan UDF dosyasını göndermeden önce UYAP Editör’de kontrol et.')),
        h('p', {}, T('Kayıt klasörü: '), h('span', { class: 'path' }, c.folder || ''), ' ', h('button', { class: 'link', id: 'conv-open-folder', onclick: () => send('conv-folder-open') }, T('Aç')), ' ', h('button', { class: 'link', id: 'conv-folder', onclick: () => send('conv-folder') }, T('Değiştir'))))].flat(), set() {} };
  } },
  send: { build() {
    const q = app.send, code = h('span', { class: 'code' }), life = h('i'), state = h('p', { class: 'state', role: 'status' }), many = q.phones.length > 1;
    const nets = q.nets.length > 1 ? h('label', { class: 'limit' }, T('Ağ'), h('select', { id: 'send-net', onchange: e => send('send-net:' + e.target.value) }, q.nets.map(n => h('option', { value: n.id, selected: n.id === q.net }, n.name)))) : null;
    // Her telefon kendi kutusunda: adı, dosyaları ve bağlantıyı bitirme düğmesi.
    const cards = q.phones.map(p => {
      const live = h('small', { role: 'status' }), jobs = h('div', { class: 'jobs' });
      return { id: p.id, live, jobs, el: h('section', { class: 'phone', 'data-phone': p.id },
        h('div', { class: 'head' }, h('div', {}, h('input', { id: 'sn-' + p.id, value: p.name, maxlength: 24, 'aria-label': T('Telefonun adı'), title: T('Adını değiştirmek için yaz'), onchange: e => send(`send-name:${p.id}:${e.target.value}`), onkeydown: e => { if (e.key === 'Enter') e.target.blur(); } }), live),
          h('button', { class: 'btn', id: 'se-' + p.id, 'aria-label': T`${p.name} bağlantısını bitir`, onclick: () => send('send-end:' + p.id) }, T('Bağlantıyı bitir'))),
        h('button', { class: 'drop small', id: 'send-pick-' + p.id, onclick: () => send('send-pick:' + p.id) }, h('strong', {}, many ? T`${p.name} için dosya ekle` : T('Dosya ekle')), h('span', {}, T('Bırak ya da tıkla'))),
        jobs,
        p.files.length ? h('ol', { class: 'files' }, p.files.map((f, i) => h('li', {}, h('span', {}, f.name, h('small', { class: f.sent ? 'ok' : null }, f.sent ? T('Telefona indi') : bytes(f.size))), h('div', { class: 'mini' }, h('button', { class: 'btn', id: `sx-${p.id}-${i}`, 'aria-label': T`${f.name} çıkar`, onclick: () => send(`send-remove:${p.id}:${i}`) }, T('Çıkar')))))) : null,
        p.files.length > 1 ? h('button', { class: 'link', id: 'sc-' + p.id, onclick: () => send('send-clear:' + p.id) }, T('Listeyi boşalt')) : null) };
    });
    const waiting = q.pending.length ? h('section', { class: 'phone ask', role: 'status' },
      h('h2', {}, !q.asking ? T('İlk bağlanan telefona gidecek') : q.pending.length === 1 ? T('Bu dosya kime gitsin?') : T`${q.pending.length} dosya kime gitsin?`), h('p', {}, q.pending.join(', ')),
      h('div', { class: 'who' }, q.asking ? q.phones.map(p => h('button', { class: 'btn main', id: 'st-' + p.id, onclick: () => send('send-to:' + p.id) }, p.name)) : null, h('button', { class: 'btn', id: 'send-cancel', onclick: () => send('send-cancel') }, T('Vazgeç')))) : null;
    let drawn;
    return { el: [title(T('Telefonun kamerasıyla QR’ı okut. Açılan sayfadan dosya indirir ya da bilgisayara dosya gönderirsin, telefona uygulama kurman gerekmez.')),
      h('div', { class: 'transfer' },
        h('div', { class: 'qrside' }, q.on ? [h('button', { class: 'qr', id: 'send-new', title: T('Yeni kod üret'), 'aria-label': T('QR kod. Yeni kod üretmek için bas'), onclick: () => send('send-new') }, code), h('span', { class: 'bar life' }, life), state,
            h('p', { class: 'info' }, q.phones.length ? T('Başka bir telefon bağlamak için bu kodu ona okut.') : T('Kod 30 saniyede bir yenilenir. Hemen yenilemek için üstüne bas.')), nets, h('button', { class: 'btn', id: 'send-off', onclick: () => send('send-off') }, many ? T('Hepsini bitir') : T('Bitir'))]
          : [h('div', { class: 'qr off' }, icon('qr')), h('button', { class: 'btn main big', id: 'send-on', disabled: q.waiting, onclick: () => send('send-on') }, q.waiting ? T('İzin bekleniyor…') : T('QR göster')), q.notice || q.allowed ? null : h('p', { class: 'info' }, T('İlk kullanımda Windows bir kez yönetici izni ister.'))],
          q.notice ? h('p', { class: 'note', role: 'status' }, q.notice) : null),
        h('div', { class: 'flow' }, waiting, cards.map(c => c.el),
          q.phones.length ? null : h('button', { class: 'drop' + (q.pending.length ? ' small' : ''), id: 'send-pick', onclick: () => send('send-pick') }, h('strong', {}, q.pending.length ? T('Dosya ekle') : T('Telefona gidecek dosyayı buraya bırak')), h('span', {}, q.pending.length ? T('Bırak ya da tıkla') : T('ya da tıklayıp seç'))),
          q.results.length ? [h('h2', {}, T('Telefondan gelenler')), h('div', { class: 'clips' }, q.results.map(r => h('div', { class: 'clip result' }, h('div', { class: 'body' }, h('strong', {}, r.name), h('small', {}, [r.from, bytes(r.size), clipTime(r.time)].filter(Boolean).join(', '))),
            h('div', { class: 'side' }, h('div', { class: 'mini' }, h('button', { class: 'btn', id: 'so-' + r.id, onclick: () => send('send-open:' + r.id) }, T('Aç')), h('button', { class: 'btn', id: 'ss-' + r.id, onclick: () => send('send-show:' + r.id) }, T('Klasörde göster')))))))] : null)),
      h('div', { class: 'quiet' }, h('p', {}, T('Telefon ve bilgisayar aynı ağda olmalı, dosyalar internete çıkmaz. Müvekkil belgelerini kafe ya da otel ağında aktarma.')),
        h('p', {}, T('Gelenlerin klasörü: '), h('span', { class: 'path' }, q.folder || ''), ' ', h('button', { class: 'link', id: 'send-folder', onclick: () => send('send-folder') }, T('Aç'))))],
      set() {
        const now = app.send, key = now.code.join('');
        if (now.on && key !== drawn) {
          drawn = key; const n = now.code.length;
          code.replaceChildren(s('svg', { viewBox: `0 0 ${n} ${n}`, 'shape-rendering': 'crispEdges', 'aria-hidden': 'true' }, s('path', { d: now.code.map((r, y) => [...r].map((c, x) => c === '1' ? `M${x} ${y}h1v1h-1z` : '').join('')).join('') })));
          const left = Math.max(0, now.left - (Date.now() - now.at));
          life.getAnimations().forEach(a => a.cancel()); life.animate([{ width: 100 * left / now.life + '%' }, { width: '0%' }], { duration: left, fill: 'forwards' });
        }
        text(state, now.phones.length ? now.phones.length > 1 ? T`${now.phones.length} telefon bağlı` : T('Telefon bağlı') : T('Telefon bekleniyor'));
        for (const { id, live, jobs } of cards) {
          const mine = now.jobs.filter(j => j.phone === id), names = mine.map(j => j.name + j.incoming).join('|');
          const me = now.phones.find(p => p.id === id); text(live, me?.online ? T('Bağlı') : me?.picking ? T('Telefonda dosya seçiliyor') : T('Telefonun ekranı kapalı ya da sayfa arkada'));
          if (jobs.dataset.live !== names) { jobs.dataset.live = names; jobs.replaceChildren(...mine.map(j => h('div', { class: 'job' }, h('p', {}, `${j.incoming ? T('Telefondan geliyor') : T('Telefona gidiyor')}: ${j.name}`), h('small'), h('div', { class: 'progress' }, h('i'))))); }
          mine.forEach((j, i) => { const el = jobs.children[i]; text(el.querySelector('small'), `${bytes(j.done)} / ${bytes(j.size)}`); el.querySelector('i').style.width = Math.min(100, 100 * j.done / Math.max(1, j.size)) + '%'; });
        }
      } };
  } },
  clip: { build() {
    const { clip, clipPaused, tray, clipDays } = app.settings;
    const days = h('select', { id: 'clip-days', onchange: e => send('clip-days:' + e.target.value) }, [[1, T('1 gün')], [3, T('3 gün')], [7, T('7 gün')], [30, T('30 gün')]].map(([d, n]) => h('option', { value: d, selected: d === clipDays }, n)));
    const list = h('div'), search = h('input', { id: 'clip-search', type: 'search', class: 'search', placeholder: T('Kopyaladıklarında ara'), 'aria-label': T('Kopyaladıklarında ara'), spellcheck: 'false', value: app.clipQuery, oninput: e => findClips(e.target.value) });
    let shown;
    return { el: [h('div', { class: 'head' }, h('div', {}, title(!clip ? T('Kopyaladıklarını saklar, sonra tek tıkla yeniden kopyalarsın.') : clipPaused ? T('Duraklatıldı, yeni kopyalar kaydedilmiyor.') : T('Bir kayda tıklayınca panoya kopyalanır, istediğin yere yapıştırırsın.'))),
        h('div', { class: 'actions top' }, clip ? h('label', { class: 'limit' }, T('Kayıtlar dursun'), days) : null, clip ? h('button', { class: 'btn', id: 'clip-pause', onclick: () => send(`set:clipPaused:${clipPaused ? 0 : 1}`) }, clipPaused ? T('Devam et') : T('Duraklat')) : null,
          h('button', { class: 'btn', id: 'clip-clear', onclick: e => confirmClick(e.target, T('Silmek için tekrar bas'), () => send('clip-clear')) }, T('Geçmişi sil')))),
      clip ? null : h('div', { class: 'card intro' }, h('p', { class: 'note' }, T('Kopyaladığın yazılar, linkler ve resimler şifrelenip yalnızca bu bilgisayarda saklanır, internete gönderilmez. Parola yöneticilerinin gizli işaretlediği kopyalar kaydedilmez, ama elle kopyaladığın bir parola kaydedilir.')),
        h('p', { class: 'note' }, T('Yazılar biçimsiz saklanır: kalın yazı ve renk gibi özellikler geri gelmez.')),
        h('div', { class: 'actions' }, h('button', { class: 'btn main', id: 'clip-on', onclick: () => send('set:clip:1') }, T('Pano geçmişini aç')))),
      clip && !tray ? h('p', { class: 'note tip' }, T("Pencereyi kapatınca kayıt durur. Sürmesi için Ayarlar'dan “Tepside çalış” seçeneğini aç. "), h('button', { class: 'link', id: 'to-tray', onclick: () => open('settings') }, T("Ayarlar'a git"))) : null,
      search, list],
      set() {
        const key = [app.clips, app.clipFound];
        if (shown && key.every((k, i) => k === shown[i])) return;
        shown = key;
        const focus = list.contains(document.activeElement) && document.activeElement.id;
        const items = app.clipFound ? app.clips.filter(c => app.clipFound.has(c.id)) : app.clips;
        const part = (name, all) => all.length ? [h('h2', {}, name), h('div', { class: 'clips' }, all.map(clipRow))] : [];
        search.hidden = !app.clips.length; document.getElementById('clip-clear')?.toggleAttribute('disabled', !app.clips.some(c => !c.pinned));
        list.replaceChildren(...part(T('Sabitlenenler'), items.filter(c => c.pinned)), ...part(T('Son kopyalananlar'), items.filter(c => !c.pinned)),
          ...(items.length ? [] : [h('p', { class: 'note empty' }, app.clipFound ? T('Aramana uyan kayıt yok.') : clip ? T('Henüz bir şey kopyalanmadı. Herhangi bir programda bir şey kopyala, burada görünür.') : '')]));
        if (focus) document.getElementById(focus)?.focus();
      } };
  } },
  timer: timerPage,
  notes: notesPage,
  game: { build() {
    const { active, items } = app.reports, on = app.settings.report;
    const intro = active ? T`${active} açık, değerler kaydediliyor.` : on ? T('Oyun bekleniyor. En az 2 dakika süren oyunların raporu çıkar.') : T('Oyun raporu kapalı.');
    return { el: [h('div', { class: 'head' }, h('p', { class: 'sub' }, intro), items.length ? h('button', { class: 'btn', onclick: e => confirmClick(e.target, T('Tümünü silmek için tekrar bas'), () => send('reports-clear')) }, T('Raporları sil')) : null),
      on || items.length ? null : h('div', { class: 'card' }, h('p', { class: 'note' }, T('Açarsan her oyundan sonra süre, sıcaklık, güç ve FPS özeti burada görünür. Oyunları yalnızca çalışan programların adından tanır, oyuna hiçbir şekilde dokunmaz.')), h('div', { class: 'actions' }, h('button', { class: 'btn main', onclick: () => send('set:report:1') }, T('Oyun raporunu aç')))),
      h('div', { class: 'grid' }, items.map(reportCard)), on ? h('div', { class: 'narrow' }, h('h2', {}, T('Tanınan oyunlar')), gamesBox()) : null], set() {} };
  } },
  mini: { build() {
    const v = app.settings, intro = title(T('Hep üstte duran küçük gösterge. Sürükleyip istediğin yere, istersen ikinci monitöre koy. Çift tıklayınca Kanko açılır.'));
    if (!v.mini) return { el: [intro, h('button', { class: 'btn main', id: 'mini-on', onclick: () => send('set:mini:1') }, T('Mini pencereyi aç'))], set() {} };
    return { el: [intro, sliders('mini', v), h('h2', {}, T('Görünenler')), pageTabs('mini', v)], set() {} };
  } },
  island: { build() {
    const v = app.settings, intro = title(T('Ekranın kenarında durur, fareyi götürünce büyür. Küçükken altındaki pencereye tıklamanı engellemez.'));
    return { el: [intro, v.island ? islandPanel(v) : h('button', { class: 'btn main', id: 'island-on', onclick: () => send('set:island:1') }, T('Adayı aç'))], set() {} };
  } },
  guide: { name: T('Yardım'), icon: 'help', build() { return { el: guidePage(), set() {} }; } },
  settings: { name: T('Genel'), build() {
    const v = app.settings, msg = h('p', { class: 'note' }), check = h('button', { class: 'btn', id: 'update-check', onclick: () => send('check') }, T('Güncelleme denetle')), go = h('button', { class: 'btn main', onclick: () => send('install') }, T('İndir ve yeniden başlat'));
    return { el: [h('div', { class: 'settings' },
      h('div', { class: 'column' },
        part(T('Çalışma şekli'),
          toggle('tray', T('Tepside çalış'), T('Pencereyi kapatınca saatin yanında çalışmaya devam eder.')),
          toggle('autostart', T('Windows ile birlikte aç'), v.tray ? T('Bilgisayar açılınca tepside sessizce başlar.') : T('Bilgisayar açılınca pencere de açılır.'), v.tray ? null : T('Pencere görünmeden sessizce başlaması için “Tepside çalış” seçeneğini de aç.'))),
        part(T('Dil / Language'), h('div', { class: 'looks', role: 'group', 'aria-label': T('Dil / Language') }, [['tr', 'Türkçe'], ['en', 'English']].map(([k, n]) => h('button', { class: 'tab', id: 'lang-' + k, lang: k, 'aria-pressed': String(LANG === k), onclick: () => { if (k !== LANG) setLanguage(k, 'settings'); } }, n)))),
        part(T('Güncelleme'), msg, h('div', { class: 'actions' }, go, check, h('button', { class: 'btn', id: 'show-news', onclick: () => welcome(true) }, T('Yenilikleri göster')))),
        part(T('Hakkında'), h('p', { class: 'note' }, T('Uygulama donanımı yalnızca okur, hiçbir ayarını değiştirmez. İnternete yalnızca güncellemeler ve sürücü kurulumu için bağlanır.')), h('div', { class: 'actions' }, h('button', { class: 'btn', id: 'repo', onclick: () => send('repo') }, T('GitHub sayfasını aç'))))),
      part(T('Bildirimler'), ...notifyPart(v)))],
      set() {
        const u = app.update;
        text(msg, T`Yüklü sürüm: ${app.version || T('örnek')}. ${updateText(u)}`); go.hidden = !['available', 'downloading'].includes(u.state); go.disabled = u.state === 'downloading';
        check.disabled = ['checking', 'downloading', 'dev'].includes(u.state);
      } };
  } },
  look: { name: T('Görünüm'), build() {
    const pick = (key, now, k, props, ...kids) => h('button', { id: `${key}-${k}`, 'aria-pressed': String(now === k), onclick: () => { app.settings[key] = k; setLook(app.settings); send(`${key}:${k}`); redraw(); }, ...props }, ...kids);
    const tone = (k, name) => pick('theme', sky.theme, k, { class: 'tab' }, name), scene = (k, name) => pick('scene', sky.scene, k, {}, sky.sample(k), h('span', {}, name));
    return { el: [h('div', { class: 'column' },
      part(T('Ton'), h('div', { class: 'looks', role: 'group', 'aria-label': T('Ton') }, tone('normal', T('Normal')), tone('dark', T('Koyu')), tone('night', T('Geceleri koyu'))),
        h('p', { class: 'info under' }, { dark: T('Uygulama, ada ve mini pencere hep koyu.'), night: T('Güneş batınca koyulaşır, doğunca normale döner.') }[sky.theme] || T('Renkler günün saatine göre değişir.'))),
      part(T('Manzara'), h('div', { class: 'scenes', role: 'group', 'aria-label': T('Manzara') }, scene('mountain', T('Dağ')), scene('city', T('Şehir')), scene('sea', T('Deniz')), scene('sky', T('Sade gökyüzü')))))], set() {} };
  } },
  devices: { name: T('Donanım'), build() {
    return { el: [h('div', { class: 'settings' }, extrasCard(),
      part(T('Kablosuz cihazlar'), toggle('battery', T('Pillerini göster'), T('Fare, klavye ve kulaklık gibi cihazların pilini okur, Donanım’da gösterir.'), T('Bluetooth cihazların ve Logitech, Razer, SteelSeries, Corsair, HyperX, JBL gibi markaların USB alıcılı birçok modelinin pili okunur.')),
        app.settings.battery && !app.battery.length ? h('p', { class: 'note' }, T('Şu anda bağlı kablosuz cihaz bulunamadı.')) : null))], set() {} };
  } },
};
const part = (name, ...kids) => h('section', {}, h('h2', {}, name), ...kids);
// Ayarlar'ın alt başlıkları; hepsi aynı cam kutuda açılır.
const prefs = ['settings', 'look', 'devices'];

function clipTime(t) {
  const d = new Date(t), clock = d.toLocaleTimeString(LOC, { hour: '2-digit', minute: '2-digit' });
  return d.toDateString() === new Date().toDateString() ? clock : `${d.toLocaleDateString(LOC, { day: 'numeric', month: 'short' })} ${clock}`;
}
function convRow(r) {
  return h('div', { class: 'clip result' }, h('div', { class: 'body' }, h('strong', { class: r.error ? 'bad' : null }, r.error ? r.source : r.name), h('small', {}, r.error || [r.source, r.note].filter(Boolean).join('. '))),
    r.error ? null : h('div', { class: 'side' }, h('div', { class: 'mini' }, h('button', { class: 'btn', id: 'o-' + r.id, onclick: () => send('conv-open:' + r.id) }, T('Aç')), h('button', { class: 'btn', id: 's-' + r.id, onclick: () => send('conv-show:' + r.id) }, T('Klasörde göster')))));
}
// Dosya QR Transfer sayfasına ya da onun kutusuna bırakılırsa telefona gider, başka her yerde Dönüştür'e eklenir.
let dragging = 0;
const toPhone = e => app.page === 'send' || !!e.target.closest?.('#tile-send');
const phoneAt = e => e.target.closest?.('[data-phone]');
const hasFiles = e => e.dataTransfer?.types.includes('Files');
addEventListener('dragenter', e => { if (hasFiles(e)) { dragging++; if (!['convert', 'send', 'apps'].includes(app.page)) { const el = document.getElementById('tile-convert'); if (el) grow('convert', el); else open('convert'); }; document.body.classList.add('dropping'); } });
addEventListener('dragleave', e => { if (hasFiles(e) && --dragging <= 0) { dragging = 0; document.body.classList.remove('dropping'); } });
addEventListener('dragover', e => { e.preventDefault(); e.dataTransfer.dropEffect = hasFiles(e) ? 'copy' : 'none'; const at = hasFiles(e) && phoneAt(e); for (const p of document.querySelectorAll('[data-phone]')) p.classList.toggle('over', p === at); });
addEventListener('drop', e => { e.preventDefault(); dragging = 0; document.body.classList.remove('dropping'); for (const p of document.querySelectorAll('.phone.over')) p.classList.remove('over'); if (!e.dataTransfer.files.length) return; const k = toPhone(e) ? 'send' : 'convert'; host?.postMessageWithAdditionalObjects(k === 'send' ? 'send-drop' + (phoneAt(e) ? ':' + phoneAt(e).dataset.phone : '') : 'conv-drop', e.dataTransfer.files); if (app.page === 'apps') grow(k, document.getElementById('tile-' + k)); });
function clipRow(c) {
  return h('div', { class: 'clip' },
    h('button', { class: 'body', id: 'c-' + c.id, title: T('Kopyala'), onclick: () => send('clip-copy:' + c.id) },
      c.thumb ? h('img', { src: 'data:image/jpeg;base64,' + c.thumb, alt: c.text }) : h('span', { class: 'ctext ' + c.kind }, c.text)),
    h('div', { class: 'side' }, h('span', { class: 'when' }, clipTime(c.time)),
      h('div', { class: 'mini' }, h('button', { class: 'btn', id: 'p-' + c.id, onclick: () => send(`clip-pin:${c.id}:${c.pinned ? 0 : 1}`) }, c.pinned ? T('Sabiti kaldır') : T('Sabitle')), h('button', { class: 'btn', id: 'd-' + c.id, onclick: () => send('clip-delete:' + c.id) }, T('Sil')))));
}
let findTimer;
function findClips(q) {
  app.clipQuery = q; clearTimeout(findTimer);
  if (!q.trim()) { app.clipFound = null; draw(); return; }
  findTimer = setTimeout(() => send('clip-find:' + q), 120);
}
function clipCopied(m) {
  const when = document.getElementById('c-' + m.id)?.parentElement.querySelector('.when');
  if (!when) return;
  const old = clipTime(app.clips.find(c => c.id === m.id)?.time);
  when.classList.toggle('ok', m.ok); text(when, m.ok ? T('Kopyalandı') : T('Kopyalanamadı, tekrar dene'));
  setTimeout(() => { when.classList.remove('ok'); text(when, old); }, 1500);
}
function card(d) { return h('div', { class: 'card device' }, h('h2', {}, T(d.name)), h('dl', {}, d.fields.map(f => [h('dt', {}, T(f.label)), h('dd', {}, T(f.value))]).flat())); }
function toggle(key, name, info, more) {
  const on = !!app.settings[key], shown = app.help.has(key);
  return h('div', { class: 'toggle' }, h('div', {}, h('div', { class: 'name' }, h('span', { id: 't-' + key }, name),
      more ? h('button', { class: 'help', id: 'h-' + key, 'aria-label': T`${name}: ayrıntı`, 'aria-expanded': String(shown), onclick: () => { if (!app.help.delete(key)) app.help.add(key); redraw(); } }, '?') : null),
      h('div', { class: 'info' }, info), more && shown ? h('div', { class: 'info more' }, more) : null),
    h('button', { class: 'switch', role: 'switch', id: 's-' + key, 'aria-checked': String(on), 'aria-labelledby': 't-' + key, onclick: () => send(`set:${key}:${on ? 0 : 1}`) }));
}
const redraw = () => { app.view = null; draw(); };
const mute = () => app.battery.filter(b => b.online && (b.percent === null || b.percent === undefined)).map(b => b.name);
// Her parça bir satır: solda adı, sağında seçenekleri. Başlıkta yazan, seçenekte tekrar edilmez.
function itemPicker(list, chosen, max) {
  const names = { tool: T('Araçlar'), time: T('Saat ve tarih'), fps: T('Oyun'), cpu: T('İşlemci'), gpu: T('Ekran kartı'), mem: T('Bellek'), board: T('Anakart'), net: T('İnternet'), disk: T('Disk sıcaklığı'), fan: T('Fanlar'), power: T('Pil'), bat: T('Cihaz pilleri') };
  const spun = w => !w.key.startsWith('fan:') || chosen.includes(w.key) || app.stats.get('fr' + w.key.slice(4))?.max > 0; // boş kanallar görünmesin
  const all = app.widgets.filter(w => (w.group !== 'tool' || list !== 'small') && spun(w)), groups = new Map(), m = app.history.at(-1)?.mem;
  for (const w of all) groups.set(w.group, [...(groups.get(w.group) || []), w]);
  if (!groups.size) return h('p', { class: 'info' }, T('Değerler hazırlanıyor…'));
  const locked = all.some(w => w.sensors) && app.extras.state !== 'on', noClip = all.some(w => w.key === 'clip') && !app.settings.clip;
  const example = w => !m ? '' : w.key === 'mem' ? ` (${pct(m.used / m.total * 100)})` : w.key === 'memGb' ? ` (${bytes(m.used)})` : '';
  return h('div', {}, h('div', { class: 'picker' }, [...groups].map(([g, items]) => {
    const head = names[g] || T`${g.slice(4)} diski`;
    return h('div', { class: 'pick', role: 'group', 'aria-label': head }, h('div', { class: 'pickhead' }, head), h('div', { class: 'opts' }, items.map(w => {
      const on = chosen.includes(w.key);
      return h('label', { class: w.sensors && locked || w.key === 'clip' && noClip ? 'off' : null }, h('input', { type: 'checkbox', id: `i-${list}-${w.key}`, checked: on, disabled: !on && max && chosen.length >= max, onchange: e => send(`item:${list}:${e.target.checked ? 1 : 0}:${w.key}`) }), w.name + example(w));
    })));
  })),
    locked ? h('p', { class: 'info picknote' }, T('Soluk değerler için işlemci ve anakart sensörleri açık olmalı. '), h('button', { class: 'link', id: 'to-sensors-' + list, onclick: () => open('devices') }, T('Sensör ayarına git'))) : null,
    noClip ? h('p', { class: 'info picknote' }, T('Pano’nun görünmesi için geçmişi açık olmalı. '), h('button', { class: 'link', id: 'to-clip-' + list, onclick: () => open('clip') }, T('Pano’yu aç'))) : null,
    mute().length ? h('p', { class: 'info picknote' }, T`${mute().join(', ')}: bağlı ama pili okunamıyor, bu yüzden listede yok.`) : null,
    all.some(w => w.key === 'fps') && !chosen.includes('fps') ? h('p', { class: 'info picknote' }, T('FPS yönetici izni ister.')) : null);
}
function fpsStatus(...lists) {
  if (!lists.some(l => l.includes('fps'))) return null;
  const { state, message } = app.fps;
  const line = state === 'on' ? T('FPS okunuyor. Oyun öndeyken görünür; Vulkan ve OpenGL oyunlarında çıkmayabilir.') : state === 'starting' ? T('FPS için yönetici izni bekleniyor…') : message || T('FPS başlatılıyor…');
  return h('div', { class: 'fpsline' }, h('p', { class: 'info', role: 'status' }, line), message ? h('button', { class: 'btn', onclick: () => send('fps-retry') }, T('Tekrar dene')) : null);
}
/** Adanın ve mini pencerenin kendi boyutu ve saydamlığı: kaydırırken hemen görünür, bırakınca kaydedilir. */
function sliders(kind, v) {
  const one = (what, key, name, hint, min, max) => {
    const value = h('b', {}, pct(v[key])), at = () => `${(v[key] - min) / (max - min) * 100}%`;
    return h('label', { class: 'field clear' }, h('span', {}, name, h('small', {}, hint)),
      h('span', { class: 'slide' }, h('input', { type: 'range', id: `${kind}-${what}`, min, max, step: 5, value: v[key], style: `--at:${at()}`,
        oninput: e => { v[key] = +e.target.value; e.target.style.setProperty('--at', at()); text(value, pct(v[key])); send(`${what}:${kind}:${v[key]}`); }, onchange: () => send('slide-save') }), value));
  };
  return [one('size', kind + 'Size', T('Boyut'), T('Yazılar ve düğmeler birlikte büyür.'), 70, 160), one('clear', kind + 'Clear', T('Saydamlık'), T('Yazılar zor okunursa azalt.'), 0, 100)];
}
/** Küçük bir ekran çizimi: ada hangi noktaya basılırsa oraya geçer. */
function placePicker(v) {
  const places = [['top-left', T('Sol üst')], ['top', T('Üst orta')], ['top-right', T('Sağ üst')], ['bottom-left', T('Sol alt')], ['bottom', T('Alt orta')], ['bottom-right', T('Sağ alt')]];
  return h('div', { class: 'field' }, h('span', {}, T('Nerede dursun'), h('small', {}, places.find(p => p[0] === v.islandPlace)?.[1])),
    h('div', { class: 'spots', role: 'group', 'aria-label': T('Nerede dursun') }, places.map(([k, n]) => h('button', { id: 'place-' + k, 'aria-label': n, title: n, 'aria-pressed': String(v.islandPlace === k), onclick: () => send('island-place:' + k) }, h('i')))));
}
function islandPanel(v) {
  const pick = h('select', { id: 'screen', onchange: e => send('island-screen:' + e.target.value) }, v.screens.map(q => h('option', { value: q.id, selected: q.id === v.islandScreen }, q.name)));
  return h('div', { class: 'panel' },
    v.screens.length > 1 ? h('label', { class: 'field' }, T('Hangi ekranda dursun'), pick) : null,
    placePicker(v),
    toggle('islandHide', T('Boştayken gizle'), T('Fareyi adanın durduğu yere götürünce açılır.')),
    toggle('islandHideFullscreen', T('Tam ekranda gizle'), T('Oyun ya da video ekranı kaplarken görünmez. Oyunda FPS görmek istiyorsan kapat.')),
    sliders('island', v),
    h('h3', {}, T('Adada görünenler')), pageTabs('island', v));
}
// Adanın ve mini pencerenin sayfaları: her sayfa ayrı sekmedir, seçili sekmenin içeriği altında düzenlenir. Adanın küçük hâli de bir sekmedir.
function pageTabs(kind, v) {
  const t = app.tabs[kind], mini = kind === 'mini', list = mini ? v.miniPages : v.pages;
  if (t.count && list.length > t.count && t.wanted) t.at = list[list.length - 1].id;
  if (list.length !== t.count) t.wanted = false;
  t.count = list.length;
  if (!list.some(p => p.id === t.at)) t.at = mini ? list[0].id : 'small';
  const i = list.findIndex(p => p.id === t.at), page = list[i], small = v.islandSmall;
  const tab = (id, name) => h('button', { class: 'tab', id: 'tab-' + id, 'aria-pressed': String(id === t.at), onclick: () => { t.at = id; redraw(); } }, name);
  return h('div', {}, h('div', { class: 'tabs' }, mini ? null : [tab('small', T('Küçükken')), h('span', { class: 'sep' })], list.map(p => tab(p.id, p.name)),
      h('button', { class: 'tab plus', id: 'page-add', disabled: list.length >= v.maxPages, onclick: () => { t.wanted = true; send('page-add:' + kind); } }, T('+ Sayfa ekle'))),
    page ? [h('div', { class: 'pagebar' }, h('label', {}, T('Sayfa adı'), h('input', { id: 'page-name', value: page.name, maxlength: 16, spellcheck: 'false', onchange: e => send(`page-name:${page.id}:${e.target.value}`) })),
        list.length > 1 ? [h('button', { class: 'btn', id: 'page-left', disabled: i === 0, onclick: () => send(`page-move:${page.id}:-1`) }, T('Sola al')), h('button', { class: 'btn', id: 'page-right', disabled: i === list.length - 1, onclick: () => send(`page-move:${page.id}:1`) }, T('Sağa al')),
          h('button', { class: 'btn', id: 'page-del', onclick: e => confirmClick(e.target, T('Silmek için tekrar bas'), () => send('page-remove:' + page.id)) }, T('Sayfayı sil'))] : null),
      h('p', { class: 'info gap' }, list.length > 1 ? T`${mini ? T('Mini pencerenin') : T('Açık adanın')} üstünde fare tekerleğini çevirerek ya da üstteki yuvarlaklara tıklayarak geçersin. Son baktığın sayfa hatırlanır.` : T('Birden fazla sayfan olunca fare tekerleğiyle aralarında geçersin.'))]
      : h('p', { class: 'info gap' }, T`Küçükken en çok 3 değer görünür (${small.length}/3 seçili).`),
    page ? itemPicker('page-' + page.id, page.items) : itemPicker('small', small, 3), fpsStatus(page ? page.items : small),
    mini && page.items.includes('clip') ? h('p', { class: 'info' }, T('Bu sayfa açıkken son kopyaladıkların ekranda görünür. Ekranını paylaşırken aklında olsun.')) : null);
}
function gamesBox() {
  const input = h('input', { id: 'game', placeholder: T('örnek: oyun.exe'), maxlength: 80, 'aria-label': T('Oyunun program adı'), spellcheck: 'false' });
  return h('form', { class: 'games', onsubmit: e => { e.preventDefault(); if (input.value.trim()) send('game-add:' + input.value.trim()); } },
    h('div', { class: 'info' }, T('CS2, LoL, World of Tanks, PUBG ve yaygın 20 kadar oyun hazır tanınır. Listede olmayan bir oyunun program adını ekleyebilirsin.')),
    h('div', { class: 'addrow' }, input, h('button', { class: 'btn' }, T('Oyun ekle'))),
    app.settings.games.map(g => h('div', { class: 'addrow' }, h('span', { class: 'gname' }, g), h('button', { class: 'btn', type: 'button', onclick: () => send('game-remove:' + g) }, T('Çıkar')))));
}
function confirmClick(button, question, act) {
  if (button.dataset.sure) return act();
  const old = button.textContent; button.dataset.sure = '1'; button.textContent = question;
  setTimeout(() => { delete button.dataset.sure; button.textContent = old; }, 4000);
}
function duration(sec) { const m = Math.floor(sec / 60); return m >= 60 ? T`${Math.floor(m / 60)} sa ${m % 60} dk` : T`${m} dk`; }
function reportCard(r) {
  const cell = (k, v, extra) => h('div', { class: 'stat' }, h('div', { class: 'k' }, k), h('div', { class: 'v' }, v, extra ? h('small', {}, ' ' + extra) : null));
  const both = (name, st, f) => st ? cell(name, f(st.average), T`en fazla ${f(st.max)}`) : null;
  return h('div', { class: 'card' }, h('div', { class: 'chart-head' }, h('h2', {}, r.game), h('span', { class: 'when' }, new Date(r.start).toLocaleString(LOC, { day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' }))),
    [[LANG === 'en' ? 'Game' : 'Oyun', cell(T('Süre'), duration(r.seconds)), both('FPS', r.fps, unit(null, '', 0))],
      [T('Ekran kartı'), both(T('Sıcaklık'), r.gpuTemp, deg), both(T('Güç'), r.gpuPower, watt), both(T('Kullanım'), r.gpuLoad, pct), r.gpuWh ? cell(T('Harcadığı'), r.gpuWh >= 1000 ? `${fmt(r.gpuWh / 1000, 2)} kWh` : `${fmt(r.gpuWh)} Wh`) : null],
      [T('İşlemci'), both(T('Sıcaklık'), r.cpuTemp, deg), both(T('Kullanım'), r.cpuLoad, pct)],
      [T('Bellek'), both(T('Kullanılan'), r.memUsedGb, unit(null, 'GB', 1))]].filter(q => q.slice(1).some(Boolean)).map(([name, ...cells]) => h('div', { class: 'rep' }, h('b', {}, name), h('div', { class: 'stats' }, cells))));
}
const powerState = p => p.charging ? T('Şarj oluyor') : p.plugged ? p.percent >= 99 ? T('Dolu, prize takılı') : T('Prize takılı') : T('Pilden çalışıyor');
const powerLine = p => powerState(p) + (p.minutes === null ? '' : T`, yaklaşık ${duration(p.minutes * 60)} kaldı`);
function batteryCard() {
  return h('div', { class: 'card batteries' }, h('h2', {}, T('Kablosuz cihazlar')), h('div', { class: 'grid g2' }, app.battery.map(b => {
    const m = meter(b.name), known = b.percent !== null && b.percent !== undefined;
    m.set(known ? b.percent : 0, b.online && !known ? T('Bağlı, pilini bildirmiyor') : !b.online ? known ? T`Uykuda, son %${b.percent}` : T('Uykuda ya da kapalı') : T`${b.approximate ? T('Yaklaşık ') : ''}%${b.percent}${b.charging ? T(', şarj oluyor') : ''}`, known && b.online && !b.charging && b.percent <= 20);
    return m.el;
  })));
}
function extrasCard(home) {
  const later = () => { localStorage.setItem('hideExtras', '1'); send('extras-off'); redraw(); };
  const { state } = app.extras, message = said(app.extras.message), busy = state === 'starting' || state === 'installing', on = state === 'on', left = app.extras.driver && !on && !busy;
  const status = { starting: T('Yönetici izni bekleniyor…'), installing: T('PawnIO sürücüsü indirilip kuruluyor…'), on: T('Açık. Sensörler okunuyor.') }[state] || message;
  return h('div', { class: 'card extras' }, h('h2', {}, T('İşlemci ve anakart sensörleri')),
    status ? h('p', { class: 'status', role: 'status' }, status) : null,
    h('p', { class: 'note' }, T('İşlemci sıcaklığı, voltajı ve gücü ile anakart sıcaklığını gösterir. İlk açılışta PawnIO sürücüsünü kurar ve uygulama her açıldığında yönetici izni ister.')),
    h('p', { class: left ? 'status' : 'note', id: 'driver-note' }, left ? T('Sensörler kapalı ama PawnIO sürücüsü hâlâ kurulu. FACEIT hile koruması bu sürücüyü engelliyor. FACEIT oynayacaksan Windows Ayarları, Uygulamalar bölümünden PawnIO’yu kaldır.') : T('FACEIT hile koruması bu sürücüyü engelliyor. FACEIT oynuyorsan açma. Sürücüyü sonradan Windows Ayarları, Uygulamalar bölümünden kaldırabilirsin.')),
    h('div', { class: 'actions' }, on ? h('button', { class: 'btn', onclick: () => send('extras-off') }, T('Kapat'))
      : h('button', { class: 'btn main', disabled: busy, onclick: () => send('extras-on') }, message ? T('Tekrar dene') : T('Sensörleri aç')),
      home && !busy ? h('button', { class: 'btn', onclick: later }, T('Burada gösterme')) : message && !on ? h('button', { class: 'btn', onclick: () => send('extras-off') }, T('Kapalı kalsın')) : null));
}
function updateText(u) {
  return said(u.message) || { checking: T('Güncelleme denetleniyor…'), current: T('En güncel sürümü kullanıyorsun.'), available: T`Sürüm ${u.version} hazır.`, downloading: T`Sürüm ${u.version} indiriliyor, %${u.progress}` }[u.state] || '';
}

// ---- Çatı ----
function banner() {
  const el = document.getElementById('banner'), u = app.update, show = ['available', 'downloading'].includes(u.state);
  el.hidden = !show;
  if (show) el.replaceChildren(h('span', {}, u.state === 'available' && !u.message ? T`Yeni güncelleme var: sürüm ${u.version}` : updateText(u)),
    h('button', { class: 'btn main', disabled: u.state === 'downloading', onclick: () => send('install') }, T('İndir ve yeniden başlat')));
}
function nav() {
  const link = (k, name, on, pic) => h('button', { id: 'n-' + k, 'aria-label': name, 'aria-current': on && 'page', onclick: () => open(k) }, icon(pic), h('span', {}, name));
  document.getElementById('links').replaceChildren(link('home', T('Genel bakış'), app.page === 'home', 'home'), link('apps', T('Uygulamalar'), app.page === 'apps' || !!appOf(app.page), 'grid'));
  document.getElementById('ends').replaceChildren(link('guide', T('Yardım'), app.page === 'guide', 'help'), link('settings', T('Ayarlar'), prefs.includes(app.page), 'gear'));
}
const isRoot = k => k === 'home' || k === 'apps';
function open(k) {
  const page = document.getElementById('page'), held = document.activeElement?.id, same = appOf(k) && appOf(k) === appOf(app.page) || prefs.includes(k) && prefs.includes(app.page);
  if (isRoot(k)) app.root = k; else if (!same) app.tile = null;
  app.page = k; app.view = null; nav(); draw();
  document.querySelector('main').scrollTop = 0; const body = document.getElementById('body'); if (body) body.scrollTop = 0;
  if (document.activeElement === document.body) (document.getElementById(held) || document.getElementById('back') || document.querySelector('#top [aria-current]'))?.focus();
  page.classList.remove('enter'); void page.offsetWidth; if (!same) page.classList.add('enter');
}

// ---- Kutunun büyümesi ve yerine küçülmesi ----
let ghost;
/** Boş bir cam kutuyu from yerinden to yerine taşır; içerik yazıları bu sırada esnemez. */
function glide(from, to, radius, done) {
  ghost?.finish();
  if (matchMedia('(prefers-reduced-motion: reduce)').matches) return done();
  const el = h('div', { class: 'g ghost' }), at = (r, c) => ({ left: r.left + 'px', top: r.top + 'px', width: r.width + 'px', height: r.height + 'px', borderRadius: c + 'px' });
  document.body.append(el);
  const run = el.animate([at(from, radius[0]), at(to, radius[1])], { duration: 420, easing: 'cubic-bezier(.32, .72, 0, 1)', fill: 'forwards' });
  ghost = run; run.onfinish = () => { el.remove(); if (ghost === run) ghost = null; done(); };
}
function grow(k, el) {
  const from = el.getBoundingClientRect(), page = document.getElementById('page'), radius = parseFloat(getComputedStyle(el).borderRadius);
  open(k); app.tile = el.id;
  page.classList.remove('enter'); page.classList.add('growing');
  glide(from, document.getElementById('sheet').getBoundingClientRect(), [radius, 28], () => { page.classList.remove('growing'); page.classList.add('enter'); document.getElementById('back')?.focus(); });
}
function shrink() {
  const sheet = document.getElementById('sheet');
  if (!sheet || !document.getElementById('welcome').hidden) return;
  const from = sheet.getBoundingClientRect(), id = app.tile || 'tile-' + appOf(app.page);
  open(app.root);
  const el = document.getElementById(id);
  if (!el) return;
  el.classList.add('landing');
  glide(from, el.getBoundingClientRect(), [28, parseFloat(getComputedStyle(el).borderRadius)], () => { el.classList.remove('landing'); (el.querySelector('.cover') || el).focus({ preventScroll: true }); });
}
addEventListener('keydown', e => { if (e.key === 'Escape' && !e.defaultPrevented && !(e.target.matches?.('input') && e.target.value && e.target.type === 'search')) shrink(); });
// Kutunun dışındaki boşluğa basmak da kutuyu kapatır.
addEventListener('pointerdown', e => { if (e.button === 0 && e.target.matches?.('main, #page, #top, body')) shrink(); });

/** Uygulama, yardım ve ayar sayfalarının ortak cam kutusu. */
function sheet(kids) {
  const own = appOf(app.page), set = prefs.includes(app.page), top = own ? apps[own] : set ? { name: T('Ayarlar'), icon: 'gear' } : pages[app.page];
  return h('section', { class: 'g sheet', id: 'sheet', 'aria-labelledby': 'sheet-title' },
    h('header', {}, h('button', { class: 'round', id: 'back', 'aria-label': T('Geri'), onclick: shrink }, icon('back')), icon(top.icon), h('h1', { id: 'sheet-title' }, top.name), top.key ? flip(top.key) : null),
    own === 'hw' ? tabRow(T('Donanım bölümleri'), hardware.filter(k => k === app.page || present(k)).map(k => [k, pages[k].name]), app.page, open) : set ? tabRow(T('Ayarlar'), prefs.map(k => [k, pages[k].name]), app.page, open) : null,
    h('div', { class: 'body', id: 'body' }, kids));
}
// Sayfa yalnızca donanım yapısı değişince baştan kurulur; aksi halde değerler yerinde güncellenir.
function shapeOf(x) {
  const base = [app.page, !!app.inventory, x.cpu.cores.length, x.gpus.map(g => g.id), x.disks.map(d => d.index), x.volumes.map(v => v.letter), x.net.map(n => n.id), !!x.fans, !!x.extra, !!x.power, app.extras, app.skipped];
  if (appOf(app.page) === 'hw') base.push(app.battery, present('gpu'));
  if (app.page === 'apps') base.push(app.settings.clip, app.settings.report, app.settings.mini, app.settings.island, app.settings.tileOrder);
  if (app.page === 'notes') base.push(app.note?.id, !app.note && app.notes.items.length > 0);
  if (app.page === 'guide') base.push(app.settings.island, app.settings.mini, app.settings.clip, app.settings.report);
  if (prefs.includes(app.page)) base.push(app.settings.scene, app.settings.battery, app.battery.length, app.settings.tray, app.settings.autostart, app.settings.theme, app.settings.island, app.settings.mini, ['Corner', 'Island', 'Mini', 'Sound'].map(k => app.settings['notify' + k]));
  if (app.page === 'timer') base.push(app.timers, canNotify(app.settings), app.settings.tray, new Date().getDate());
  if (['mini', 'island'].includes(app.page)) base.push(app.settings, app.widgets, mute(), app.fps, x.fans?.rpm.filter(Boolean).length);
  if (app.page === 'clip') base.push(app.settings.clip, app.settings.clipPaused, app.settings.tray, app.settings.clipDays);
  if (app.page === 'convert') base.push({ ...app.convert, mb: 0 }, tools.open); // sınır değişince sayfa kurulmaz, yoksa o sırada basılan düğme boşa gider
  if (app.page === 'send') { const q = app.send; base.push(q.on, q.waiting, q.notice, q.phones.map(p => [p.id, p.name, p.files]), q.pending, q.asking, q.results, q.nets, q.net); }
  if (app.page === 'game') base.push(app.reports, app.settings.report, app.settings.games);
  if (app.page === 'sensors') base.push(flatten(x).map(q => q.id));
  return JSON.stringify(base);
}
function draw() {
  const x = app.history[app.history.length - 1], page = document.getElementById('page');
  if (!x) { page.replaceChildren(h('div', { class: 'front' }, h('p', { class: 'day' }, T('Sensörler okunuyor…')))); return; }
  const shape = shapeOf(x);
  if (!app.view || shape !== app.shape && !app.sorting) {
    document.getElementById('tip').hidden = true;
    app.view = pages[app.page].build(x); app.shape = shape;
    // Bir anahtara basınca sayfa yeniden kurulur; odak aynı yerde kalsın.
    const focus = page.contains(document.activeElement) && document.activeElement.id;
    const at = document.getElementById('body')?.scrollTop, kids = app.view.el.flat().filter(Boolean);
    page.replaceChildren(...(isRoot(app.page) ? kids : [sheet(kids)]));
    if (at && !isRoot(app.page)) document.getElementById('body').scrollTop = at;
    if (focus) document.getElementById(focus)?.focus();
  }
  app.view.set(x, app.history);
}
function receive(m) {
  if (m.type === 'sample') {
    app.history.push(m.data); if (app.history.length > 180) app.history.shift();
    track(flatten(m.data));
    if (!document.hidden) draw();
  } else if (m.type === 'reader') { app.skipped = m.skipped; draw(); }
  else if (m.type === 'inventory') { app.inventory = m.devices; draw(); }
  else if (m.type === 'app') { app.version = m.version; app.seen = m.seen; app.first = m.first; app.language = m.language; if (!app.settled) { app.settled = true; const back = sessionStorage.getItem('back'); sessionStorage.removeItem('back'); if (back) open(back); welcome(); } }
  else if (m.type === 'settings') { app.settings = m; setLook(m); moveFanNames(); draw(); }
  else if (m.type === 'widgets') { app.widgets = m.items; draw(); }
  else if (m.type === 'fps') { app.fps = m; draw(); }
  else if (m.type === 'battery') { app.battery = m.devices.map(b => ({ ...b, name: T(b.name) })); draw(); }
  else if (m.type === 'reports') { app.reports = m; draw(); }
  else if (m.type === 'clips') { app.clips = m.items; if (app.clipFound) findClips(app.clipQuery); if (['clip', 'apps'].includes(app.page)) draw(); }
  else if (m.type === 'clipFound') { if (m.query === app.clipQuery) { app.clipFound = new Set(m.ids); if (app.page === 'clip') draw(); } }
  else if (m.type === 'clipCopied') clipCopied(m);
  else if (m.type === 'convPages' || m.type === 'convThumb' || m.type === 'convUnlock') toolMessage(m);
  else if (m.type === 'tools') { app.guide = null; open('convert'); openTools(true); }
  else if (m.type === 'convert') { if (tools.open && app.convert.busy && !m.busy) setTimeout(() => document.querySelector('.clips.done')?.scrollIntoView({ block: 'end', behavior: 'smooth' }), 60); app.convert = m; if (tools.open) toolSync(); if (['convert', 'apps'].includes(app.page)) draw(); }
  else if (m.type === 'send') { app.send = m; m.at = Date.now(); if (['send', 'apps'].includes(app.page)) draw(); }
  else if (m.type === 'timers') { app.timers = m; if (['timer', 'home', 'apps'].includes(app.page)) draw(); }
  else if (m.type === 'media') { app.media = m; if (app.page === 'home') draw(); }
  else if (m.type === 'notes') { app.notes = m; if (['notes', 'apps'].includes(app.page)) draw(); }
  else if (m.type === 'note') { if (m.id === '') open('notes'); else openNote(m.id); }
  else if (m.type === 'reminded') reminded(m);
  else if (m.type === 'open') { if (pages[m.page]) open(m.page); }
  else if (m.type === 'extras') { app.extras = m; draw(); }
  else if (m.type === 'update') { app.update = m; banner(); if (app.page === 'settings') draw(); }
}
/** Sayfa yeni dille baştan yüklenir, back sayfasına dönülür. */
function setLanguage(k, back) { if (back) sessionStorage.setItem('back', back); if (host) send('language:' + k); else location.search = '?dil=' + k; }
// Son görünüm burada da durur ki açılışta ayarlar gelene dek ekran parlamasın.
function setLook(v) {
  const was = sky.theme + sky.scene; sky.theme = v.theme; sky.scene = v.scene;
  if (was === sky.theme + sky.scene) return;
  localStorage.setItem('theme', sky.theme); localStorage.setItem('scene', sky.scene); sky.update();
}
// 1.2 ve öncesinde fan adları tarayıcı deposundaydı; bir kez ayarlara taşınır.
function moveFanNames() {
  for (let i = 0; i < 10; i++) {
    const old = localStorage.getItem('fan' + i);
    if (old) { localStorage.removeItem('fan' + i); if (!app.settings.fanNames?.[i]) send(`fan-name:${i}:${old}`); }
  }
}
sky.theme = localStorage.getItem('theme'); sky.scene = localStorage.getItem('scene'); app.remind = freshForm(); sky.update(); nav(); draw();
setInterval(() => { if (!document.hidden) sky.update(); }, 60000);
document.addEventListener('visibilitychange', () => { if (!document.hidden) { sky.update(); draw(); } });
if (host) { host.addEventListener('message', e => receive(e.data)); send('ready'); }
else { const d = document.createElement('script'); d.src = 'demo.js'; document.body.append(d); } // tarayıcıda örnek veriyle açılır
// Sürücü bu arada Windows'tan kaldırılmış olabilir.
addEventListener('focus', () => { if (app.extras.driver && app.extras.state === 'off') send('extras-check'); });
