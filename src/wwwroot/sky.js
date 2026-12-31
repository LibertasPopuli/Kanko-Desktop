'use strict';
// Arka plandaki manzara: güneş, ay ve gökyüzü renkleri bilgisayarın saatini izler. Dakikada bir güncellenir, arada hiç iş yapmaz.
// Güneş hesabının aynısı ada ve mini pencerenin rengi için src/Widgets/Sky.cs içinde de var.
const sky = (() => {
  // Güneşin ufka göre açısı: gökyüzü (üst, orta, ufuk, alt), dağlar, göl, ön kıyı, güneş, cam
  const looks = [
    [-14, '#070b1f #131a40 #26315f #3a4a7c', '#1f2a54 #161e42 #0f1632', '#22305f #0a1028', '#070b1c', '#ffd2a0', '#141c40'],
    [-5, '#161d49 #413e7c #84578a #c47f86', '#51457a #353468 #222650', '#7a5a86 #161d45', '#0f1536', '#ffc58e', '#1a2048'],
    [1, '#2a3b74 #8d6fa3 #f0a48c #f7cfa0', '#8c6c98 #5f5387 #3e4176', '#e09a8c #2b3566', '#1d2550', '#ffe6bd', '#1c2545'],
    [10, '#2a5190 #5279b0 #cfb9b6 #f6dab4', '#7b8bb0 #536a9a #385082', '#cdb9b2 #2d4f88', '#1b3462', '#fff0cc', '#1b2e59'],
    [24, '#1f5ca8 #3676b8 #8fc0e4 #d3e6f0', '#6d9dbb #437a9a #2b5c7d', '#93c4de #27639e', '#163d5c', '#fff8e2', '#163862'],
  ].map(([at, ...sets]) => [at, sets.join(' ').split(' ').map(c => [1, 3, 5].map(i => parseInt(c.slice(i, i + 2), 16)))]);
  const names = ['s0', 's1', 's2', 's3', 'h0', 'h1', 'h2', 'l0', 'l1', 'ground', 'sun', 'glass'];
  const rad = Math.PI / 180, clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v));

  /** Verilen anda güneşin yeri. Konum sorulmaz: Türkiye saatinde ülkenin ortası, başka saat dilimlerinde o dilimin ortası alınır. */
  function sun(date) {
    const zone = -date.getTimezoneOffset(), lon = zone === 180 ? 35 : zone / 4, lat = 39;
    const minutes = (date - Date.UTC(date.getFullYear(), 0, 0)) / 6e4, day = Math.floor(minutes / 1440), b = 2 * Math.PI * (day - 81) / 364;
    const dec = 23.44 * rad * Math.sin(b), equation = 9.87 * Math.sin(2 * b) - 7.53 * Math.cos(b) - 1.5 * Math.sin(b);
    const local = ((minutes % 1440 + lon * 4 + equation) % 1440 + 1440) % 1440, hour = (local / 4 - 180) * rad; // güneş saati, dakika
    const alt = Math.asin(Math.sin(lat * rad) * Math.sin(dec) + Math.cos(lat * rad) * Math.cos(dec) * Math.cos(hour)) / rad;
    const half = Math.acos((Math.sin(-.83 * rad) - Math.sin(lat * rad) * Math.sin(dec)) / (Math.cos(lat * rad) * Math.cos(dec))) / rad * 4;
    const rise = 720 - half, set = 720 + half, up = local > rise && local < set;
    return { alt, up, part: up ? (local - rise) / (2 * half) : ((local - set + 1440) % 1440) / (1440 - 2 * half), phase: ((date / 864e5 - 10962.76) / 29.530588 % 1 + 1) % 1 };
  }
  function colors(alt) {
    const i = Math.max(1, looks.findIndex(l => l[0] >= alt)), j = alt >= looks[looks.length - 1][0] ? looks.length - 1 : i, [a, x] = looks[j - 1], [b, y] = looks[j], t = clamp((alt - a) / (b - a));
    return x.map((c, k) => c.map((v, n) => Math.round(v + (y[k][n] - v) * t)));
  }
  const hex = c => '#' + c.map(v => v.toString(16).padStart(2, '0')).join('');

  // horizon: güneşin ve ayın doğup battığı yükseklik; yayın iki ucu her manzarada bir şeyin arkasında kalır.
  const scenes = {
    mountain: { horizon: 455, back: () => [
      s('path', { style: 'fill:var(--h0)', d: 'M-400 440C-200 400-100 470 0 430 120 350 190 300 290 345 380 385 430 300 560 330 690 360 740 440 860 420 1000 395 1060 300 1160 330 1220 348 1250 370 1280 380 1400 420 1500 360 1680 400V600H-400z' }),
      s('path', { style: 'fill:var(--h1)', d: 'M-400 480C-250 440-120 540 0 500 150 420 260 470 380 430 520 385 640 490 780 480 930 470 1040 400 1280 470 1400 500 1500 430 1680 460V640H-400z' }),
      s('path', { style: 'fill:var(--h2)', d: 'M-400 540C-250 570-150 590 0 560 200 510 360 555 560 535 800 512 1000 560 1280 530 1420 516 1540 560 1680 540V660H-400z' })],
      front: () => [s('path', { style: 'fill:var(--ground)', d: 'M-400 800V600C-260 580-100 620 0 640c60-30 110-20 170 10 90 44 150 70 260 90 120 22 200 40 260 60z' })] },
    city: { horizon: 640, back: () => city(), front: () => [s('path', { style: 'fill:var(--ground)', d: 'M-400 800V742C-100 728 300 724 640 730 1000 736 1300 728 1680 736V800z' })] },
    sea: { horizon: 555, water: 500, back: () => [s('path', { style: 'fill:var(--h0)', d: 'M-400 501C-260 470-160 452-40 468 60 480 120 492 210 501zM980 501c70-10 120-40 190-44 90-4 150 30 260 34 90 4 170-6 250-8v18z' })],
      front: () => [s('g', { transform: 'translate(395 512)', style: 'fill:var(--h2)' }, s('path', { d: 'M-22 0H24L16 9H-15z' }), s('path', { d: 'M0-2V-52L22-6z', style: 'fill:var(--solid2)' }), s('path', { d: 'M-3-2V-44L-17-6z', style: 'fill:var(--solid2)', opacity: .75 })),
        s('path', { class: 'foam', d: 'M-400 706C-160 690 60 700 300 722 560 746 840 752 1100 730 1320 712 1500 712 1680 720V800H-400z', fill: '#fff', opacity: .28 }),
        s('path', { class: 'sand', d: 'M-400 718C-160 702 60 712 300 734 560 758 840 764 1100 742 1320 724 1500 724 1680 732V800H-400z' })] },
    sky: { horizon: 455, fade: true, back: () => [], front: () => [s('g', { class: 'clouds low', fill: 'url(#cloud)' }, cloud(180, 640, 1.5), cloud(700, 700, 2), cloud(1120, 620, 1.3))] },
  };
  const cloud = (x, y, k) => s('g', { transform: `translate(${x} ${y}) scale(${k})` }, s('path', { d: 'M-120 26a26 26 0 0 1 6-51 46 46 0 0 1 82-20 38 38 0 0 1 66 14 30 30 0 0 1 50 14 22 22 0 0 1 4 43z' }));
  // Yıldızların ve binaların yeri hep aynı kalsın diye sabit sayıdan üretilir.
  const random = seed => () => (seed = seed * 16807 % 2147483647) / 2147483647;
  /** Üç sıra bina; öndeki iki sıranın pencereleri hava kararınca yanar. */
  function city() {
    const rnd = random(11);
    return [].concat(...[['h0', 70, 250, 34, 70, 0], ['h1', 50, 185, 40, 84, .55], ['h2', 24, 110, 44, 96, .8]].map(([fill, low, high, thin, wide, glow]) => {
      let walls = '', panes = '', x = -400;
      while (x < 1680) {
        const w = thin + rnd() * (wide - thin), y = 585 - low - rnd() * (high - low) * (.55 + .45 * Math.sin((x + 500) / 330) ** 2), roof = rnd();
        walls += `M${x} 625V${y}H${x + w}V625z`;
        if (roof < .16) walls += `M${x + w / 2 - 1.5} ${y}v-${20 + rnd() * 24}h3V${y}z`; else if (roof < .34) walls += `M${x + w * .2} ${y}v-9h${w * .6}v9z`;
        if (glow) for (let py = y + 12; py < 579; py += 14) for (let px = x + 7; px < x + w - 9; px += 12) if (rnd() < .3) panes += `M${px} ${py}h5v7h-5z`;
        x += w + (rnd() < .25 ? rnd() * 10 : 0);
      }
      const round = d => d.replace(/\d+\.\d+/g, n => (+n).toFixed(1));
      return [s('path', { style: `fill:var(--${fill})`, d: round(walls) }), glow ? s('path', { class: 'lamps', 'data-glow': glow, d: round(panes), fill: '#ffd9a0' }) : null].filter(Boolean);
    }));
  }
  /** Bir manzara çizer. small: ayarlardaki küçük örnek; renk geçişlerini arkadaki büyük manzaradan alır. */
  function make(kind, small) {
    const of = scenes[kind], stop = (at, k) => s('stop', { offset: at, style: `stop-color:var(--${k})` }), grad = (id, ...stops) => s('linearGradient', { id, x1: 0, y1: 0, x2: 0, y2: 1 }, stops), rnd = random(7);
    const stars = s('g', { class: 'stars', fill: '#fff' }, Array.from({ length: 90 }, () => s('circle', { cx: (rnd() * 1280).toFixed(1), cy: (rnd() ** 1.4 * 360).toFixed(1), r: (.5 + rnd() * .9).toFixed(2), opacity: (.35 + rnd() * .6).toFixed(2) })));
    const halo = s('circle', { r: 190, fill: 'url(#halo)' }), disc = s('circle', { r: 52, style: 'fill:var(--sun)' }), sunG = s('g', {}, halo, disc);
    const lit = s('path', { fill: '#f3f1e6' }), moonG = s('g', { class: 'moon' }, s('circle', { r: 120, fill: 'url(#moonhalo)' }), s('circle', { r: 30, fill: '#8f9bc4', opacity: .16 }), lit);
    const glints = s('g', { class: 'glints', 'stroke-width': 3, 'stroke-linecap': 'round' }, s('path', { d: 'M-34 593H30M-52 603H58M-26 614H40M-74 626H60M-40 640H78M-88 656H34M-30 674H92M-70 694H20M-18 716H64M-54 740H12' }));
    const clouds = s('g', { class: 'clouds', fill: 'url(#cloud)' }, cloud(610, 300, .62), cloud(1130, 250, .8), cloud(930, 345, .45)), water = of.water || 585;
    const el = s('svg', { viewBox: '0 0 1280 800', preserveAspectRatio: 'xMidYMax slice', 'data-scene': kind },
      small ? null : s('defs', {}, grad('sky', stop(0, 's0'), stop(.42, 's1'), stop(.64, 's2'), stop(1, 's3')), grad('lake', stop(0, 'l0'), stop(1, 'l1')),
        s('linearGradient', { id: 'cloud', x1: 0, y1: 0, x2: 0, y2: 1 }, s('stop', { offset: .1, 'stop-color': '#fff' }), s('stop', { offset: 1, 'stop-color': '#fff', 'stop-opacity': 0 })),
        s('radialGradient', { id: 'halo' }, s('stop', { offset: 0, style: 'stop-color:var(--sun)', 'stop-opacity': .55 }), s('stop', { offset: 1, style: 'stop-color:var(--sun)', 'stop-opacity': 0 })),
        s('radialGradient', { id: 'moonhalo' }, s('stop', { offset: 0, 'stop-color': '#c9d3ff', 'stop-opacity': .3 }), s('stop', { offset: 1, 'stop-color': '#c9d3ff', 'stop-opacity': 0 }))),
      s('rect', { x: -400, width: 2080, height: 800, fill: 'url(#sky)' }), stars, clouds, moonG, sunG, of.back(),
      of.fade ? null : [s('rect', { x: -400, y: water, width: 2080, height: 800 - water, fill: 'url(#lake)' }), glints], of.front());
    return { el, of, stars, sunG, moonG, lit, glints, water, clouds: el.querySelectorAll('.clouds'), lamps: el.querySelectorAll('.lamps'), sand: el.querySelector('.sand') };
  }
  /** Güneşi, ayı, yıldızları ve ışıkları verilen ana göre yerleştirir. */
  function paint(q, now, c) {
    // Sol üstteki yazının arkasına girmesin diye yay ekranın sağ yarısında kalır.
    const x = 560 + 560 * now.part, y = q.of.horizon - (q.of.horizon - 130) * Math.sin(Math.PI * now.part), full = (1 - Math.cos(2 * Math.PI * now.phase)) / 2;
    q.sunG.setAttribute('transform', `translate(${x} ${y})`); q.sunG.style.display = now.up ? '' : 'none';
    q.moonG.setAttribute('transform', `translate(${x} ${y})`); q.moonG.style.display = now.up ? 'none' : '';
    // Sade gökyüzünde arkasına gireceği bir şey yok: yavaşça belirir ve kaybolur.
    q.sunG.style.opacity = q.moonG.style.opacity = q.of.fade ? clamp(Math.min(now.part, 1 - now.part) * 20) : '';
    // Ayın evresi gerçektir; yeni ayda da ince bir hilal görünür.
    const k = clamp(full, .12, 1), r = 30, bulge = r * Math.abs(1 - 2 * k), wax = now.phase < .5;
    q.lit.setAttribute('d', `M0 -${r}A${r} ${r} 0 0 ${wax ? 1 : 0} 0 ${r}A${bulge} ${r} 0 0 ${(k > .5) === wax ? 1 : 0} 0 -${r}`);
    q.stars.style.opacity = clamp((-now.alt - 2) / 9);
    for (const g of q.clouds) g.style.opacity = (.12 + .42 * clamp((now.alt + 2) / 18)) * (g.matches('.low') ? .9 : 1);
    for (const g of q.lamps) g.style.opacity = g.dataset.glow * clamp((12 - now.alt) / 14);
    if (q.sand) {
      const night = [24, 24, 44], dusk = [178, 136, 120], day = [232, 205, 164], t = clamp((now.alt + 12) / 30), dark = isDark(now.alt) ? dim(now.alt) : 1;
      q.sand.style.fill = hex(night.map((v, i) => Math.round((t < .55 ? v + (dusk[i] - v) * t / .55 : dusk[i] + (day[i] - dusk[i]) * (t - .55) / .45) * dark)));
    }
    q.glints.setAttribute('transform', `translate(${x} ${q.water - 585})`); q.glints.setAttribute('stroke', now.up ? hex(c[10]) : '#dfe6ff');
    q.glints.style.opacity = now.up ? .3 + .35 * clamp(1 - now.alt / 40) : .1 + .3 * full * clamp((-now.alt - 1) / 6);
  }
  let parts, scene = 'mountain', last;
  let shown, theme = 'normal';
  // Koyu görünüm: manzara aynı kalır, ışığı kısılır; cam siyaha yaklaşır. Aynı sayılar src/Widgets/Sky.cs içinde de var.
  const isDark = alt => theme === 'dark' || theme === 'night' && alt < -.83;
  const dim = alt => .62 - .3 * clamp((alt + 8) / 20), night = [16, 17, 23];
  function look(alt) {
    const c = colors(alt); if (!isDark(alt)) return c;
    const k = dim(alt); return c.map((v, i) => names[i] === 'glass' ? night : names[i] === 'sun' ? [214, 158, 96] : v.map(n => Math.round(n * k)));
  }
  function update(date = new Date()) {
    if (!parts || parts.el.dataset.scene !== scene) { parts = make(scene); refill(document.getElementById('scene'), parts.el); }
    const now = sun(date), c = look(now.alt), root = document.documentElement.style, top = hex(c[0]);
    last = now;
    document.documentElement.dataset.scene = scene;
    document.documentElement.classList.toggle('dark', isDark(now.alt));
    names.forEach((n, i) => root.setProperty('--' + n, n === 'glass' ? c[i].join(' ') : hex(c[i])));
    paint(parts, now, c);
    if (top !== shown) { shown = top; send('sky:' + top.slice(1)); } // pencerenin başlık çubuğu da aynı renge boyanır
    return now;
  }
  /** Ayarlar'daki küçük örnek: o manzaranın şu anki hâli. */
  function sample(kind) { const q = make(kind, true); paint(q, last, look(last.alt)); return q.el; }
  return { sun, colors, look, update, sample, get scene() { return scene; }, set scene(k) { scene = scenes[k] ? k : 'mountain'; }, get theme() { return theme; }, set theme(t) { theme = ['dark', 'night'].includes(t) ? t : 'normal'; } };
})();
