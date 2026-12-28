'use strict';
// Dönüştür'ün "PDF işlemleri", "JPG işlemleri" gibi bölümleri. Sayfaların sırası ve dönüklüğü burada tutulur, dosyaya ancak kaydederken yazılır.
const tools = { open: false, files: [], items: [], on: new Set(), thumbs: new Map(), locked: new Map(), waiting: false, token: '', opt: {} };

const toolHint = c => ({ pdf: c.files.length > 1 ? 'Birleştir, sayfaları düzenle, numara ve damga ekle, küçült' : 'Sayfa sil, döndür, sırala, böl, küçült, damga ve şifre ekle', image: c.files.length > 1 ? 'Birleştir, döndür, küçült, konum bilgisini sil' : 'Döndür, küçült, konum bilgisini sil',
  tiff: 'Sayfaları ayır, sil, sırala, birleştir', doc: c.files.length > 1 ? 'Birleştir, içindeki resimleri çıkar' : 'İçindeki resimleri çıkar', mixed: 'Hepsini tek PDF’te birleştir' })[c.tools.kind];
const paged = c => ['pdf', 'image', 'tiff'].includes(c.tools?.kind);

function openTools(on) {
  tools.open = on && !!app.convert.tools;
  if (tools.open) toolSync();
  draw();
  const el = document.getElementById(on ? 'tools-back' : 'conv-tools'); el?.focus({ preventScroll: true });
  document.getElementById('body')?.scrollTo(0, 0);
}
/** Dosya listesi değiştiyse sayfaları yeniden ister. Sona dosya eklendiyse yapılan düzenleme korunur. */
function toolSync(force) {
  const c = app.convert, now = [c.tools?.kind, ...(c.keys || c.files)];
  if (!paged(c)) return;
  const grown = !force && tools.files.length > 1 && tools.files.every((f, i) => f === now[i]);
  if (grown && tools.files.length === now.length) return;
  const from = grown ? tools.files.length - 1 : 0;
  if (!grown) { tools.items = []; tools.thumbs.clear(); tools.locked.clear(); tools.on.clear(); }
  if (!grown) tools.opt = { stamp: 'Ek-1' };
  tools.files = now; tools.waiting = true; tools.token = Math.random().toString(36).slice(2);
  send(`conv-pages:${from}:${tools.token}`);
}
function toolMessage(m) {
  if (m.token !== tools.token) return;
  if (m.type === 'convThumb') {
    const k = `${m.file}-${m.page}`, src = 'data:image/jpeg;base64,' + m.src;
    tools.thumbs.set(k, src);
    const img = document.getElementById('im-' + k); if (img) img.src = src;
    return;
  }
  if (m.type === 'convUnlock') {
    if (m.ok) return toolSync(true), redraw();
    tools.locked.set(m.file, 'Şifre doğru değil.');
  } else if (m.locked || m.error) tools.locked.set(m.file, m.locked ? '' : m.error);
  else tools.items.push(...Array.from({ length: m.count }, (_, i) => ({ k: `${m.file}-${i}`, file: m.file, page: i, turn: 0 })));
  tools.waiting = tools.items.length === 0 && !tools.locked.size;
  if (m.count === 1 && app.convert.files.length === 1) tools.on.add(tools.items[0].k);
  if (tools.open && app.page === 'convert') redraw();
}

function toolsPanel(c) {
  const kind = c.tools.kind, many = c.files.length > 1, grid = paged(c), o = tools.opt, last = c.last && c.results.length ? c.results.slice(0, c.last.ok + c.last.failed) : [];
  const run = (op, name, main) => h('button', { class: 'btn' + (main ? ' main' : ''), id: 'tool-' + op, disabled: c.busy || grid && !tools.items.length, onclick: () => toolRun(op) }, name);
  const head = h('div', { class: 'head toolhead' }, h('button', { class: 'btn', id: 'tools-back', onclick: () => openTools(false) }, '‹ Geri'), h('h2', {}, c.tools.name), h('span', { class: 'info' }, many ? `${c.files.length} dosya` : c.files[0]));
  const working = c.busy ? h('div', { class: 'working', role: 'status' }, h('p', {}, c.total > 1 ? `Hazırlanıyor, ${Math.min(c.done + 1, c.total)} / ${c.total}` : 'Hazırlanıyor…'), h('div', { class: 'progress' }, h('i', { style: `width:${Math.max(6, 100 * c.done / Math.max(1, c.total))}%` }))) : null;
  const done = !c.busy && last.length ? h('div', { class: 'clips done', role: 'status' }, last.map(convRow)) : null;
  const notice = c.notice ? h('p', { class: 'note empty', role: 'status' }, c.notice) : null;
  if (!grid) return [head, notice, working || h('div', { class: 'tooldo' }, kind === 'mixed' ? [h('p', { class: 'info' }, 'Dosyaları listedeki sırayla tek PDF’te birleştirir.'), h('div', { class: 'actions' }, run('pdf', 'Tek PDF yap', true))]
    : [many ? [h('h3', {}, 'Birleştir'), h('p', { class: 'info' }, 'Dosyalar listedeki sırayla arka arkaya eklenir.'), h('div', { class: 'actions' }, run('join', c.files[0].toLowerCase().endsWith('.udf') ? 'Tek UDF yap' : 'Tek Word dosyası yap', true), run('pdf', 'Tek PDF yap'))] : null,
      h('h3', {}, 'Resimler'), h('p', { class: 'info' }, 'Belgenin içindeki resimleri asıl boyutlarıyla ayrı dosyalar olarak kaydeder.'), h('div', { class: 'actions' }, run('images', 'Resimleri çıkar'))].flat()), done];

  const part = tools.on.size > 0 && tools.on.size < tools.items.length;
  const check = (key, name, ...more) => h('div', { class: 'opt' }, h('label', {}, h('input', { type: 'checkbox', id: 'opt-' + key, checked: !!o[key], onchange: e => { o[key] = e.target.checked; redraw(); } }), name), o[key] ? more.flat() : null);
  const mb = () => [h('span', {}, 'en fazla'), h('input', { id: 'conv-mb', class: 'mb', inputmode: 'decimal', value: String(c.mb).replace('.', ','), 'aria-label': 'En fazla kaç MB', onchange: e => { const v = parseFloat(e.target.value.replace(',', '.')); if (v >= .1 && v <= 500) send('conv-mb:' + v); else e.target.value = String(app.convert.mb).replace('.', ','); } }), h('span', {}, 'MB')];
  const stamp = () => [h('input', { id: 'opt-stamp-text', class: 'stamp', maxlength: 40, value: o.stamp, 'aria-label': 'Damga yazısı', oninput: e => { o.stamp = e.target.value; } }),
    h('select', { id: 'opt-stamp-all', 'aria-label': 'Hangi sayfalara', onchange: e => { o.all = e.target.value === '1'; } }, h('option', { value: 0, selected: !o.all }, many ? 'Her dosyanın ilk sayfasına' : 'İlk sayfaya'), h('option', { value: 1, selected: !!o.all }, 'Her sayfaya')), many ? h('span', { class: 'info' }, 'Sayı her dosyada bir artar.') : null];
  const pass = () => [h('input', { id: 'opt-pass-text', class: 'stamp', maxlength: 60, value: o.password || '', placeholder: 'Şifre', autocomplete: 'off', spellcheck: 'false', 'aria-label': 'Yeni şifre', oninput: e => { o.password = e.target.value; } }), h('span', { class: 'info' }, 'Unutulursa dosya açılamaz, bir yere yaz.')];
  const options = { pdf: () => [check('number', 'Sayfa numarası ekle'), check('mark', 'Damga ekle', stamp()), check('shrink', 'Küçült', mb()), check('lock', 'Şifre koy', pass())],
    image: () => [check('strip', 'Konum, tarih ve cihaz bilgisini sil'), check('shrink', 'Küçült', mb())], tiff: () => [] }[kind]();
  const split = h('input', { id: 'opt-every', class: 'mb', inputmode: 'numeric', value: o.every || 1, 'aria-label': 'Kaç sayfada bir', oninput: e => { o.every = Math.max(1, parseInt(e.target.value) || 1); } });
  const pages = tools.items.length;
  const actions = { pdf: () => [run('pdf', many ? 'Tek PDF yap' : 'PDF olarak kaydet', true), many ? run('each', 'Ayrı ayrı kaydet') : null, pages > 1 ? h('span', { class: 'limit' }, 'Her', split, 'sayfada bir', run('split', 'Böl')) : null],
    image: () => many ? [run('each', 'Ayrı ayrı kaydet', true), run('pdf', 'Tek PDF yap'), run('tiff', 'Tek TIFF yap')] : [run('each', 'Kaydet', true)],
    tiff: () => [run('tiff', many ? 'Tek TIFF yap' : 'TIFF olarak kaydet', true), run('jpg', pages > 1 ? 'Ayrı JPG’ler yap' : 'JPG yap'), run('pdf', 'PDF yap')] }[kind]();
  const locked = [...tools.locked].map(([i, why]) => {
    const canOpen = why === '' || why === 'Şifre doğru değil.', input = h('input', { id: 'unlock-' + i, class: 'stamp', type: 'password', 'aria-label': `${c.files[i]} şifresi`, placeholder: 'Şifresi', onkeydown: e => { if (e.key === 'Enter') go(); } });
    const go = () => input.value && send(`conv-unlock:${tools.token}:${i}:${input.value}`);
    return h('div', { class: 'note empty lockrow' }, h('p', {}, canOpen ? `${c.files[i]} şifreli. ${why || 'Şifresini biliyorsan yaz, kaydettiğin kopya şifresiz olur.'}` : `${c.files[i]}: ${why}`), canOpen ? h('div', { class: 'actions wrap' }, input, h('button', { class: 'btn', id: 'unlock-go-' + i, onclick: go }, 'Aç')) : null);
  });
  return [head, notice, ...locked,
    tools.waiting ? h('p', { class: 'info', role: 'status' }, 'Sayfalar hazırlanıyor…') : null,
    pages ? [pageBar(many), h('div', { class: 'pages', id: 'pages', role: 'group', 'aria-label': 'Sayfalar' }, tools.items.map((q, i) => pageTile(q, i, many))),
      working || h('div', { class: 'tooldo' }, options.length || part ? h('h3', {}, 'Kaydederken') : null, h('div', { class: 'opts2' }, options, part ? check('only', `Yalnızca seçili ${tools.on.size} ${kind === 'image' ? 'resmi' : 'sayfayı'} kaydet`) : null),
        h('div', { class: 'actions wrap' }, actions), h('p', { class: 'info' }, 'Asıl dosyan değişmez, sonuç yeni dosya olur.'))] : tools.files.length && !tools.waiting && !locked.length ? [h('p', { class: 'info' }, 'Bütün sayfaları çıkardın.'), h('button', { class: 'btn', id: 'pg-reset', onclick: () => { toolSync(true); redraw(); } }, 'Baştaki hâline dön')] : null,
    done].flat(3);
}
function pageBar(many) {
  const n = tools.on.size, all = n === tools.items.length, act = (id, name, go) => h('button', { class: 'btn', id: 'pg-' + id, disabled: !n || app.convert.busy, onclick: () => { go(); redraw(); } }, name);
  const chosen = () => tools.items.filter(q => tools.on.has(q.k));
  const shift = by => { // seçilenler, seçili olmayan ilk komşunun öbür yanına geçer
    const a = tools.items, order = by < 0 ? a.map((_, i) => i) : a.map((_, i) => a.length - 1 - i);
    for (const i of order) { const j = i + by; if (tools.on.has(a[i].k) && a[j] && !tools.on.has(a[j].k)) [a[i], a[j]] = [a[j], a[i]]; }
  };
  return h('div', { class: 'pagebar' }, h('button', { class: 'btn', id: 'pg-all', disabled: app.convert.busy, onclick: () => { if (all) tools.on.clear(); else tools.items.forEach(q => tools.on.add(q.k)); redraw(); } }, all ? 'Seçimi kaldır' : 'Tümünü seç'),
    act('left', 'Sola döndür', () => chosen().forEach(q => { q.turn = (q.turn + 270) % 360; })), act('right', 'Sağa döndür', () => chosen().forEach(q => { q.turn = (q.turn + 90) % 360; })),
    tools.items.length > 1 ? [act('back', 'Öne al', () => shift(-1)), act('next', 'Arkaya al', () => shift(1)), act('delete', 'Sil', () => { tools.items = tools.items.filter(q => !tools.on.has(q.k)); tools.on.clear(); })] : null,
    h('button', { class: 'link', id: 'pg-reset', disabled: app.convert.busy, onclick: () => { toolSync(true); redraw(); } }, 'Baştaki hâline dön'),
    h('p', { class: 'info' }, n ? `${n} seçili` : `Seçmek için tıkla, sıralamak için sürükle.`));
}
let dragged = null;
function pageTile(q, i, many) {
  const name = many ? `${q.file + 1}. dosya${app.convert.tools.kind === 'image' ? '' : `, ${q.page + 1}`}` : String(q.page + 1);
  const clear = () => document.querySelectorAll('.pg.before, .pg.after').forEach(x => x.classList.remove('before', 'after'));
  const later = e => { const r = el.getBoundingClientRect(); return e.clientX > r.left + r.width / 2; };
  const el = h('button', { class: 'pg', id: 'pg-' + q.k, 'aria-pressed': String(tools.on.has(q.k)), 'aria-label': `${i + 1}. sırada: ${many ? app.convert.files[q.file] + ', ' : ''}sayfa ${q.page + 1}`, title: many ? app.convert.files[q.file] : null, draggable: 'true', disabled: app.convert.busy,
    onclick: () => { if (!tools.on.delete(q.k)) tools.on.add(q.k); redraw(); },
    ondragstart: e => { dragged = q.k; e.dataTransfer.effectAllowed = 'move'; e.dataTransfer.setData('text/plain', name); },
    ondragend: () => { dragged = null; clear(); },
    ondragover: e => { if (!dragged) return; e.preventDefault(); e.stopPropagation(); e.dataTransfer.dropEffect = 'move'; clear(); el.classList.add(later(e) ? 'after' : 'before'); },
    ondrop: e => {
      if (!dragged) return;
      e.preventDefault(); e.stopPropagation();
      const move = tools.on.has(dragged) ? tools.items.filter(x => tools.on.has(x.k)) : tools.items.filter(x => x.k === dragged), after = later(e); dragged = null;
      if (move.includes(q)) return redraw();
      const rest = tools.items.filter(x => !move.includes(x)); rest.splice(rest.indexOf(q) + (after ? 1 : 0), 0, ...move); tools.items = rest; redraw();
    } },
    h('span', { class: 'sheetbox' }, h('img', { id: 'im-' + q.k, alt: '', draggable: 'false', src: tools.thumbs.get(q.k) || false, style: `transform: rotate(${q.turn}deg)` })), h('span', { class: 'no' }, name));
  return el;
}
function toolRun(op) {
  const o = tools.opt, kind = app.convert.tools.kind;
  if (!paged(app.convert)) return send('conv-tool:' + JSON.stringify({ op }));
  const only = o.only && tools.on.size > 0 && tools.on.size < tools.items.length, pages = tools.items.filter(q => !only || tools.on.has(q.k)).map(q => ({ file: q.file, page: q.page, turn: q.turn }));
  if (kind === 'pdf' && o.lock && !o.password) { document.getElementById('opt-pass-text')?.focus(); return; }
  send('conv-tool:' + JSON.stringify({ op, pages, number: kind === 'pdf' && !!o.number, stamp: kind === 'pdf' && o.mark ? o.stamp : null, stampAll: !!o.all, password: kind === 'pdf' && o.lock ? o.password : null, shrink: kind !== 'tiff' && !!o.shrink, strip: kind === 'image' && !!o.strip, every: o.every || 1 }));
}
