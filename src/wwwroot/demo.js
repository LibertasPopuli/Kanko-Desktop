'use strict';
// Uygulama dışında, tarayıcıda arayüzü denemek için uydurma veriler.
{ const seen = new URLSearchParams(location.search).get('seen'); receive({ type: 'app', version: '1.21.2', language: seen === 'ilk' ? new URLSearchParams(location.search).get('dil') : LANG, first: seen === 'ilk', seen: seen === 'ilk' ? null : seen || '1.19.0' }); }
{ const at = new URLSearchParams(location.search).get('saat'); if (at) { const [d, m] = at.split(','); const t = new Date(d); if (m) t.setMinutes(+m); const real = sky.update; sky.update = () => real(t); app.clock = () => t; sky.update(); } } // ?saat=2026-06-21T12:00+03:00 manzarayı o ana kurar
const demoExtras = !location.search.includes('kapali');
const G = 2 ** 30, wave = (t, p, a, b) => a + (b - a) * (.5 + .35 * Math.sin(t / p) + .15 * Math.sin(t / p * 3.7));
const q = (type, name, value) => ({ id: `/gpu/${type}/${name}`, type, name, value });
// ?pil=prizde | sarj | az, masaüstü için ?pil=yok
const pil = new URLSearchParams(location.search).get('pil') || 'pilde';
const demoPower = pil === 'yok' ? null : { percent: { sarj: 58, prizde: 80, az: 14 }[pil] ?? 72, plugged: pil === 'sarj' || pil === 'prizde', charging: pil === 'sarj', minutes: { pilde: 200, az: 26 }[pil] ?? null, watts: { sarj: 45.2, prizde: null }[pil] === undefined ? 14.6 : pil === 'sarj' ? 45.2 : null };
function fake(i, time) {
  const cores = Array.from({ length: 16 }, (_, c) => ({ id: `0,${c}`, load: wave(i + c * 7, 6 + c % 5, 2, 70), clock: wave(i + c * 3, 9, 3600, 5300) }));
  return { time, uptimeMs: 19e6 + i * 1000, cpu: { load: wave(i, 11, 8, 62), clock: Math.max(...cores.map(c => c.clock)), cores }, power: demoPower,
    mem: { used: wave(i, 40, 13, 16) * G, total: 31.2 * G, commitUsed: 21 * G, commitTotal: 36 * G },
    gpus: [{ id: '/gpu', name: 'Örnek GeForce RTX', sensors: [q('Temperature', 'GPU Core', wave(i, 30, 48, 74)), q('Temperature', 'GPU Hot Spot', wave(i, 30, 59, 87)), q('Clock', 'GPU Core', wave(i, 14, 900, 1950)), q('Clock', 'GPU Memory', 2375),
      q('Load', 'GPU Core', wave(i, 12, 10, 97)), q('Power', 'GPU Package', wave(i, 13, 40, 205)), q('Voltage', 'GPU Core', wave(i, 14, .75, 1.05)), q('Fan', 'GPU Fan 1', 1420), q('SmallData', 'GPU Memory Used', 4300), q('SmallData', 'GPU Memory Total', 8192)] }],
    disks: [{ index: 0, read: wave(i, 5, 0, 9e7), write: wave(i, 8, 0, 4e7), active: 12, temp: 46, letters: ['C:'] }, { index: 1, read: 2e5, write: 0, active: 0, temp: null, letters: ['D:'] }],
    volumes: [{ letter: 'C:', label: 'Windows', used: 610 * G, total: 931 * G }, { letter: 'D:', label: 'Oyunlar', used: 850 * G, total: 894 * G }],
    net: [{ id: 'e', name: 'Ethernet', device: 'Örnek 2.5G Ethernet', down: wave(i, 6, 0, 8e6), up: wave(i, 9, 0, 9e5), linkSpeed: 1e9 }],
    fans: { rpm: [980, 1010, 995, 1240, 1235, 1250, 870, 0, 0, 0], pct: [40, 40, 40, 50, 50, 50, 35, 40, 40, 40] },
    extra: demoExtras ? [
      { id: '/cpu', kind: 'cpu', name: 'Örnek Ryzen', sensors: [q('Temperature', 'Core (Tctl/Tdie)', wave(i, 20, 52, 84)), q('Power', 'Package', wave(i, 12, 35, 120)),
        ...cores.slice(0, 8).flatMap((c, n) => [q('Voltage', `Core #${n + 1} VID`, wave(i + n, 9, 1.05, 1.32)), q('Power', `Core #${n + 1} (SMU)`, wave(i + n, 9, 1, 12))])] },
      { id: '/lpc', kind: 'board', name: 'Nuvoton NCT6799D', sensors: [q('Temperature', 'Temperature #3', 37)] }] : null };
}
receive({ type: 'inventory', devices: [
  { kind: 'cpu', name: 'Örnek Ryzen 8 çekirdek', fields: [{ label: 'Çekirdek', value: '8' }, { label: 'Temel hız', value: '4,5 GHz' }] },
  { kind: 'ram', name: 'Örnek DDR5-6000', fields: [{ label: 'Boyut', value: '16 GB' }, { label: 'Yuva', value: 'DIMM_A2' }] }, { kind: 'ram', name: 'Örnek DDR5-6000', fields: [{ label: 'Boyut', value: '16 GB' }, { label: 'Yuva', value: 'DIMM_B2' }] },
  { kind: 'disk', index: 0, name: 'Örnek NVMe 1TB', fields: [{ label: 'Windows sağlık durumu', value: 'Sağlıklı' }] }, { kind: 'disk', index: 1, name: 'Örnek SATA SSD', fields: [{ label: 'Windows sağlık durumu', value: 'Sağlıklı' }] }] });
if (demoExtras) receive({ type: 'extras', state: 'on' });
if (!demoExtras) receive({ type: 'settings', battery: true, games: [] });
else {
  receive({ type: 'settings', notifyCorner: true, notifyIsland: true, notifyMini: false, notifySound: false, tray: true, autostart: false, mini: true, report: true, battery: true, games: ['ornekoyun'], fanNames: { 0: 'Alt sol', 6: 'Arka' },
    miniPages: [{ id: 'mini', name: 'Genel', items: ['cpuTemp', 'cpuLoad', 'gpuTemp', 'gpuLoad', 'fps'] }, { id: 'medyam', name: 'Medya', items: ['media'] }], island: true, islandSmall: ['cpuLoad', 'gpuTemp', 'fps'], maxPages: 8, clip: true, clipPaused: false, clipDays: 7, pages: [{ id: 'genel', name: 'Genel', items: ['cpuLoad', 'gpuTemp', 'mem', 'vol:C:'] }, { id: 'pano', name: 'Pano', items: ['clip'] }, { id: 'oyun', name: 'Oyun', items: ['fps', 'gpuTemp'] }, { id: 'medya', name: 'Medya', items: ['media'] }],
    islandClear: 30, miniClear: 30, islandSize: 100, miniSize: 100, islandPlace: 'top', islandHide: false, islandHideFullscreen: true, islandScreen: 'a', screens: [{ id: 'a', name: 'Monitör 1, 1920×1080, ana' }, { id: 'b', name: 'Monitör 2, 1920×1080' }] });
  const w = (group, ...list) => list.map(([key, name, sensors]) => ({ key, name, group, sensors: !!sensors }));
  receive({ type: 'widgets', items: [...w('tool', ['clip', 'Pano'], ['convert', 'Dönüştür'], ['send', 'QR Transfer'], ['media', 'Medya'], ['timer', 'Zamanlayıcı'], ['notes', 'Notlar']), ...w('time', ['time', 'Saat'], ['date', 'Tarih'], ['countdown', 'Geri sayım']), ...w('fps', ['fps', 'FPS']), ...w('cpu', ['cpuTemp', 'Sıcaklık', 1], ['cpuLoad', 'Kullanım'], ['cpuPower', 'Güç', 1], ['cpuClock', 'Hız']),
    ...w('gpu', ['gpuTemp', 'Sıcaklık'], ['gpuLoad', 'Kullanım'], ['gpuPower', 'Güç'], ['vram', 'Bellek'], ['gpuFan', 'Fan']), ...w('mem', ['mem', 'Yüzde'], ['memGb', 'Miktar']),
    ...w('board', ['boardTemp', 'Sıcaklık', 1]), ...w('net', ['netDown', 'İndirme'], ['netUp', 'Yükleme']), ...w('vol:C:', ['vol:C:', 'Doluluk'], ['free:C:', 'Boş alan']), ...w('vol:D:', ['vol:D:', 'Doluluk'], ['free:D:', 'Boş alan']),
    ...w('disk', ['diskTemp:0', 'C:'], ['diskTemp:1', 'D:']), ...w('fan', ...Array.from({ length: 10 }, (_, i) => ['fan:' + i, { 0: 'Alt sol', 6: 'Arka' }[i] || `Fan ${i + 1}`])), ...w('power', ['pcBat', 'Yüzde'], ['pcBatTime', 'Kalan süre']), ...w('bat', ['bat:a', 'DeathAdder V3 Pro'], ['bat:b', 'Cloud III Wireless'])] });
  const ago = m => Date.now() - m * 6e4;
  receive({ type: 'clips', items: [{ id: '1', kind: 'text', time: ago(2), text: 'Sayın müvekkil,\nduruşma günü 14 Ocak saat 10.30 olarak belirlenmiştir. Belgelerinizi en geç bir hafta önce iletmenizi rica ederim.' }, { id: '2', kind: 'link', time: ago(9), text: 'https://github.com/LibertasPopuli/Kanko-Desktop' },
    { id: '3', kind: 'image', time: ago(30), text: 'Resim 1×1', thumb: 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==' }, { id: '4', kind: 'text', time: ago(2000), text: 'Saygılarımla,\nAv. Örnek Örnekoğlu', pinned: true }, { id: '5', kind: 'text', time: ago(1600), text: 'uzun'.repeat(120) }] });
  const t = (...list) => list.map(([id, name]) => ({ id, name }));
  receive({ type: 'convert', mb: 5, folder: 'C:\\Users\\Örnek\\Documents\\Kanko Desktop\\Dönüştürülenler', busy: location.search.includes('mesgul'), done: 1, total: 3, notice: null,
    files: location.search.includes('bos') ? [] : ['Dava dilekçesi.pdf', 'Ek 1 sözleşme.pdf', 'Ek 2 çok uzun isimli bir banka dekontu taraması 14 Ocak 2026 tarihli.pdf'],
    targets: t(['docx', 'Word'], ['udf', 'UDF'], ['txt', 'Metin'], ['jpg', 'JPG'], ['png', 'PNG']), last: null, tools: { name: 'PDF işlemleri', kind: 'pdf', quick: [] },
    results: [{ id: '1', source: 'Vekaletname.docx', name: 'Vekaletname.udf', note: "Göndermeden önce UYAP Editör'de kontrol et." }, { id: '2', source: 'tarama.pdf', error: 'Bu PDF taranmış görünüyor, içinde seçilebilir yazı yok.' }] });
  // ?qr=kapali | bos | bekleyen | iki | kime | dolu (varsayılan)
  const qr = new URLSearchParams(location.search).get('qr') || 'dolu', rnd = n => Array.from({ length: n }, (_, y) => Array.from({ length: n }, (_, x) => {
    const eye = (a, b) => { const i = x - a, j = y - b; return i < 0 || j < 0 || i > 6 || j > 6 ? null : i % 6 === 0 || j % 6 === 0 || i > 1 && i < 5 && j > 1 && j < 5 ? 1 : 0; };
    return x < 4 || y < 4 || x > n - 5 || y > n - 5 ? 0 : eye(4, 4) ?? eye(n - 11, 4) ?? eye(4, n - 11) ?? ((x * 7 + y * 13 + x * y) % 3 === 0 ? 1 : 0); }).join(''));
  receive({ type: 'send', on: qr !== 'kapali', waiting: false, notice: null, folder: 'C:\\Users\\Örnek\\Documents\\Kanko Desktop\\QR Transfer', code: rnd(37), left: 21000, life: 30000, nets: qr === 'dolu' ? [{ id: 'a', name: 'Ethernet, 192.168.1.20' }, { id: 'b', name: 'Wi-Fi, 192.168.1.34' }] : [], net: 'a',
    phones: ['dolu', 'iki', 'kime'].includes(qr) ? [{ id: 1, name: qr === 'dolu' ? 'iPhone' : 'Annem', online: true, files: [{ name: 'Dava dilekçesi.pdf', size: 412e3, sent: true }, { name: 'Duruşma tutanağı çok uzun isimli örnek dosya 14 Ocak 2026.pdf', size: 28e5 }] }, ...qr === 'dolu' ? [] : [{ id: 2, name: 'Babam', online: qr === 'kime', files: qr === 'iki' ? [{ name: 'Tatil.jpg', size: 31e5 }] : [] }]] : [],
    pending: qr === 'kime' ? ['Vekaletname.pdf', 'Kimlik.jpg'] : qr === 'bekleyen' ? ['Vekaletname.pdf'] : [], asking: qr === 'kime',
    jobs: ['dolu', 'iki'].includes(qr) ? [{ phone: 1, name: 'IMG_4821.mov', incoming: true, size: 84e6, done: 31e6 }] : [], results: ['dolu', 'iki'].includes(qr) ? [{ id: '1', from: qr === 'iki' ? 'Annem' : 'iPhone', name: 'IMG_4820.jpg', size: 31e5, time: Date.now() - 6e4 }] : [] });
  const at = (d, hr, m) => { const x = new Date(); x.setDate(x.getDate() + d); x.setHours(hr, m, 0, 0); return +x; };
  if (!location.search.includes('bos')) receive({ type: 'timers', waiting: location.search.includes('cal') ? [{ id: 'd1', text: 'Örnek dosyanın süresi yarın doluyor, dilekçeyi UYAP’tan gönder', timer: false, at: Date.now() - 6e4, late: false }] : [],
    timers: [{ id: 't1', name: 'Çay', length: 6e5, end: Date.now() + 272e3, left: null }, { id: 't2', name: '', length: 15e5, end: 0, left: 912e3 }],
    reminders: [{ id: 'r1', text: 'Duruşma, 3. Asliye Hukuk', at: at(1, 10, 30), repeat: 'none', day: 1 }, { id: 'r2', text: 'Haftalık dosya kontrolü', at: at(3, 9, 0), repeat: 'week', day: 1 }] });
  if (!location.search.includes('bos')) receive({ type: 'notes', max: 500, items: [
    { id: 'n1', text: 'Duruşma hazırlığı\nTanık listesini güncelle\nBilirkişi raporuna itirazı yazdır\nVekaletname aslını yanına al', time: Date.now() - 6e5, pinned: true },
    { id: 'n2', text: 'Alınacaklar\nToner, zarf, klasör', time: Date.now() - 72e5, pinned: false },
    { id: 'n3', text: 'Ofis Wi‑Fi şifresi değişecek', time: Date.now() - 2e8, pinned: false }] });
  receive({ type: 'fps', state: 'on' });
  receive({ type: 'battery', devices: [{ name: 'Galaxy Buds3 Pro', kind: 'headset', percent: 70, charging: false, online: true }, { name: 'DualSense', kind: 'gamepad', percent: 60, charging: true, online: true, approximate: true }, { name: 'Salon hoparlörü', kind: 'speaker', percent: null, charging: false, online: true }, { name: 'Razer DeathAdder V3 Pro', kind: 'mouse', percent: 64, charging: false, online: true }, { name: 'HyperX Cloud III Wireless', kind: 'headset', percent: 18, charging: false, online: true }] });
  receive({ type: 'reports', active: null, items: [
    { game: 'Counter-Strike 2', start: Date.now() - 9e6, seconds: 6480, gpuTemp: { average: 66, max: 74 }, gpuPower: { average: 162, max: 208 }, gpuLoad: { average: 81, max: 99 }, cpuTemp: { average: 68, max: 83 }, cpuLoad: { average: 44, max: 78 }, memUsedGb: { average: 14.2, max: 15.1 }, gpuWh: 291, fps: { average: 231, max: 298 } },
    { game: 'PUBG', start: Date.now() - 9e7, seconds: 2520, gpuTemp: { average: 70, max: 77 }, gpuPower: { average: 188, max: 211 }, gpuLoad: { average: 94, max: 99 }, cpuTemp: null, cpuLoad: { average: 38, max: 66 }, memUsedGb: { average: 17.8, max: 18.9 }, gpuWh: 132 }] });
}
receive({ type: 'update', state: 'available', version: '1.1.0' });
for (let i = 0; i < 120; i++) receive({ type: 'sample', data: fake(i, Date.now() - (120 - i) * 1000) });
let step = 120;
setInterval(() => receive({ type: 'sample', data: fake(step++, Date.now()) }), 1000);

// Dosyaya özel işlemler: uydurma sayfalar
toolSync = (real => force => {
  const before = tools.token; real(force);
  if (tools.token === before) return;
  const token = tools.token, colors = ['#fff', '#f4f1ea', '#eef3f8'];
  app.convert.files.forEach((f, file) => {
    if (app.demoLocked === file) return receive({ type: 'convPages', token, file, count: 0, locked: true });
    const count = app.convert.tools.kind === 'image' ? 1 : 4 - file;
    receive({ type: 'convPages', token, file, count });
    for (let page = 0; page < count; page++) {
      const c = document.createElement('canvas'); c.width = 170; c.height = 240; const g = c.getContext('2d');
      g.fillStyle = colors[file % 3]; g.fillRect(0, 0, 170, 240); g.fillStyle = '#333'; g.font = '600 34px Outfit'; g.fillText(String(page + 1), 18, 48); g.fillStyle = '#9aa'; for (let y = 70; y < 210; y += 14) g.fillRect(18, y, 90 + (y * 7 + page * 31) % 44, 5);
      receive({ type: 'convThumb', token, file, page, src: c.toDataURL('image/jpeg').split(',')[1] });
    }
  });
})(toolSync);
if (location.search.includes('calan')) { receive({ type: 'media', app: 'Spotify', title: 'Örnek Şarkı, uzun adı sığmayınca kısalır', artist: 'Örnek Sanatçı', runs: true, canToggle: true, canNext: true, art: null }); }
