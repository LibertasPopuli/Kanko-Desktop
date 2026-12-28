'use strict';
// Dil: metinler kodda Türkçe durur, başka dilde karşılığı en.js'ten bulunur. Yeni metin T('…') ya da T`…${değer}…` ile yazılır.
// Karşılıkta "|" varsa ilk parça 1 için, ikincisi öteki sayılar içindir. Karşılığı olmayan metin Türkçe görünür; test/dil.js bunu yakalar.
const LANG = new URLSearchParams(location.search).get('dil') || document.documentElement.lang, LOC = LANG === 'en' ? 'en-GB' : 'tr-TR';
function T(x, ...v) {
  if (LANG !== 'en') return typeof x === 'string' ? x : x.reduce((a, q, i) => a + v[i - 1] + q);
  const key = typeof x === 'string' ? x : x.reduce((a, q, i) => `${a}{${i - 1}}${q}`), forms = (EN[key] ?? key).split('|');
  return (forms.length > 1 && !v.some(n => String(n) === '1') ? forms[1] : forms[0]).replace(/\{(\d)\}/g, (_, i) => v[i]);
}
// Sayfanın kendisinde yazılı metinler.
if (LANG === 'en') {
  document.documentElement.lang = 'en';
  for (const el of document.querySelectorAll('body, body *')) {
    if (el.hasAttribute('aria-label')) el.setAttribute('aria-label', T(el.getAttribute('aria-label')));
    for (const n of el.childNodes) if (n.nodeType === 3 && n.data.trim()) n.data = T(n.data);
  }
}
