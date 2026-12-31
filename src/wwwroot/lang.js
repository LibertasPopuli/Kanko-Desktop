'use strict';
// Bu dosya, en.js, ui.js ve sky.js telefondaki sayfada da çalışır: 2017'den yeni yazım biçimi kullanma (?. ?? .at .flat replaceChildren), eski telefonda sayfa açılır ama çalışmaz. tools/eski.js denetler.
// Dil: metinler kodda Türkçe durur, başka dilde karşılığı en.js'ten bulunur. Yeni metin T('…') ya da T`…${değer}…` ile yazılır.
// Karşılıkta "|" varsa ilk parça 1 için, ikincisi öteki sayılar içindir. Karşılığı olmayan metin Türkçe görünür; tools/dil.py bunu yakalar.
const LANG = new URLSearchParams(location.search).get('dil') || document.documentElement.lang, LOC = LANG === 'en' ? 'en-GB' : 'tr-TR';
function T(x, ...v) {
  if (LANG !== 'en') return typeof x === 'string' ? x : x.reduce((a, q, i) => a + v[i - 1] + q);
  const key = typeof x === 'string' ? x : x.reduce((a, q, i) => `${a}{${i - 1}}${q}`), forms = (EN[key] || key).split('|');
  return (forms.length > 1 && !v.some(n => String(n) === '1') ? forms[1] : forms[0]).replace(/\{(\d)\}/g, (_, i) => v[i]);
}
/** Windows tarafında durum olarak saklanan ileti Türkçe gelir (Dil.cs Key). */
function said(m) { const p = 'Sensörler okunamadı: '; return m && m.startsWith(p) ? T`Sensörler okunamadı: ${m.slice(p.length)}` : m && T(m); }
// Sayfanın kendisinde yazılı metinler.
if (LANG === 'en') {
  document.documentElement.lang = 'en';
  for (const el of document.querySelectorAll('body, body *')) {
    if (el.hasAttribute('aria-label')) el.setAttribute('aria-label', T(el.getAttribute('aria-label')));
    for (const n of el.childNodes) if (n.nodeType === 3 && n.data.trim()) n.data = T(n.data);
  }
}
