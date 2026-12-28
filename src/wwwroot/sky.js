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
    const i = Math.max(1, looks.findIndex(l => l[0] >= alt)), j = alt >= looks.at(-1)[0] ? looks.length - 1 : i, [a, x] = looks[j - 1], [b, y] = looks[j], t = clamp((alt - a) / (b - a));
    return x.map((c, k) => c.map((v, n) => Math.round(v + (y[k][n] - v) * t)));
  }
  const hex = c => '#' + c.map(v => v.toString(16).padStart(2, '0')).join('');

  let parts;
  function build() {
    const stop = (at, k) => s('stop', { offset: at, style: `stop-color:var(--${k})` }), grad = (id, ...stops) => s('linearGradient', { id, x1: 0, y1: 0, x2: 0, y2: 1 }, stops);
    // Yıldızların yeri hep aynı kalsın diye sabit sayıdan üretilir.
    let seed = 7; const rnd = () => (seed = seed * 16807 % 2147483647) / 2147483647;
    const stars = s('g', { fill: '#fff' }, Array.from({ length: 90 }, () => s('circle', { cx: (rnd() * 1280).toFixed(1), cy: (rnd() ** 1.4 * 360).toFixed(1), r: (.5 + rnd() * .9).toFixed(2), opacity: (.35 + rnd() * .6).toFixed(2) })));
    const halo = s('circle', { r: 190, fill: 'url(#halo)' }), disc = s('circle', { r: 52, style: 'fill:var(--sun)' }), sunG = s('g', {}, halo, disc);
    const lit = s('path', { fill: '#f3f1e6' }), moonG = s('g', {}, s('circle', { r: 120, fill: 'url(#moonhalo)' }), s('circle', { r: 30, fill: '#8f9bc4', opacity: .16 }), lit);
    const glints = s('g', { 'stroke-width': 3, 'stroke-linecap': 'round' }, s('path', { d: 'M-34 593H30M-52 603H58M-26 614H40M-74 626H60M-40 640H78M-88 656H34M-30 674H92M-70 694H20M-18 716H64M-54 740H12' }));
    const cloud = (x, y, k) => s('g', { transform: `translate(${x} ${y}) scale(${k})` }, s('path', { d: 'M-120 26a26 26 0 0 1 6-51 46 46 0 0 1 82-20 38 38 0 0 1 66 14 30 30 0 0 1 50 14 22 22 0 0 1 4 43z' }));
    const clouds = s('g', { fill: 'url(#cloud)' }, cloud(610, 300, .62), cloud(1130, 250, .8), cloud(930, 345, .45));
    document.getElementById('scene').append(s('svg', { viewBox: '0 0 1280 800', preserveAspectRatio: 'xMidYMax slice' },
      s('defs', {}, grad('sky', stop(0, 's0'), stop(.42, 's1'), stop(.64, 's2'), stop(1, 's3')), grad('lake', stop(0, 'l0'), stop(1, 'l1')),
        s('linearGradient', { id: 'cloud', x1: 0, y1: 0, x2: 0, y2: 1 }, s('stop', { offset: .1, 'stop-color': '#fff' }), s('stop', { offset: 1, 'stop-color': '#fff', 'stop-opacity': 0 })),
        s('radialGradient', { id: 'halo' }, s('stop', { offset: 0, style: 'stop-color:var(--sun)', 'stop-opacity': .55 }), s('stop', { offset: 1, style: 'stop-color:var(--sun)', 'stop-opacity': 0 })),
        s('radialGradient', { id: 'moonhalo' }, s('stop', { offset: 0, 'stop-color': '#c9d3ff', 'stop-opacity': .3 }), s('stop', { offset: 1, 'stop-color': '#c9d3ff', 'stop-opacity': 0 }))),
      s('rect', { x: -400, width: 2080, height: 800, fill: 'url(#sky)' }), stars, clouds, moonG, sunG,
      s('path', { style: 'fill:var(--h0)', d: 'M-400 440C-200 400-100 470 0 430 120 350 190 300 290 345 380 385 430 300 560 330 690 360 740 440 860 420 1000 395 1060 300 1160 330 1220 348 1250 370 1280 380 1400 420 1500 360 1680 400V600H-400z' }),
      s('path', { style: 'fill:var(--h1)', d: 'M-400 480C-250 440-120 540 0 500 150 420 260 470 380 430 520 385 640 490 780 480 930 470 1040 400 1280 470 1400 500 1500 430 1680 460V640H-400z' }),
      s('path', { style: 'fill:var(--h2)', d: 'M-400 540C-250 570-150 590 0 560 200 510 360 555 560 535 800 512 1000 560 1280 530 1420 516 1540 560 1680 540V660H-400z' }),
      s('rect', { x: -400, y: 585, width: 2080, height: 215, fill: 'url(#lake)' }), glints,
      s('path', { style: 'fill:var(--ground)', d: 'M-400 800V600C-260 580-100 620 0 640c60-30 110-20 170 10 90 44 150 70 260 90 120 22 200 40 260 60z' })));
    for (const [g, n] of [[stars, 'stars'], [clouds, 'clouds'], [moonG, 'moon'], [glints, 'glints']]) g.setAttribute('class', n);
    parts = { stars, clouds, sunG, moonG, lit, glints };
  }
  let shown, theme = 'normal';
  // Koyu görünüm: manzara aynı kalır, ışığı kısılır; cam siyaha yaklaşır. Aynı sayılar src/Widgets/Sky.cs içinde de var.
  const isDark = alt => theme === 'dark' || theme === 'night' && alt < -.83;
  const dim = alt => .62 - .3 * clamp((alt + 8) / 20), night = [16, 17, 23];
  function look(alt) {
    const c = colors(alt); if (!isDark(alt)) return c;
    const k = dim(alt); return c.map((v, i) => names[i] === 'glass' ? night : names[i] === 'sun' ? [214, 158, 96] : v.map(n => Math.round(n * k)));
  }
  function update(date = new Date()) {
    if (!parts) build();
    const now = sun(date), c = look(now.alt), root = document.documentElement.style;
    document.documentElement.classList.toggle('dark', isDark(now.alt));
    names.forEach((n, i) => root.setProperty('--' + n, n === 'glass' ? c[i].join(' ') : hex(c[i])));
    // Sol üstteki yazının arkasına girmesin diye yay ekranın sağ yarısında kalır.
    const place = part => [560 + 560 * part, 455 - 325 * Math.sin(Math.PI * part)];
    const [x, y] = place(now.part), top = hex(c[0]), full = (1 - Math.cos(2 * Math.PI * now.phase)) / 2;
    parts.sunG.setAttribute('transform', `translate(${x} ${y})`); parts.sunG.style.display = now.up ? '' : 'none';
    parts.moonG.setAttribute('transform', `translate(${x} ${y})`); parts.moonG.style.display = now.up ? 'none' : '';
    // Ayın evresi gerçektir; yeni ayda da ince bir hilal görünür.
    const k = clamp(full, .12, 1), r = 30, bulge = r * Math.abs(1 - 2 * k), wax = now.phase < .5;
    parts.lit.setAttribute('d', `M0 -${r}A${r} ${r} 0 0 ${wax ? 1 : 0} 0 ${r}A${bulge} ${r} 0 0 ${(k > .5) === wax ? 1 : 0} 0 -${r}`);
    parts.stars.style.opacity = clamp((-now.alt - 2) / 9); parts.clouds.style.opacity = .12 + .42 * clamp((now.alt + 2) / 18);
    parts.glints.setAttribute('transform', `translate(${x} 0)`); parts.glints.setAttribute('stroke', now.up ? hex(c[10]) : '#dfe6ff');
    parts.glints.style.opacity = now.up ? .3 + .35 * clamp(1 - now.alt / 40) : .1 + .3 * full * clamp((-now.alt - 1) / 6);
    if (top !== shown) { shown = top; send('sky:' + top.slice(1)); } // pencerenin başlık çubuğu da aynı renge boyanır
    return now;
  }
  return { sun, colors, look, update, get theme() { return theme; }, set theme(t) { theme = ['dark', 'night'].includes(t) ? t : 'normal'; } };
})();
