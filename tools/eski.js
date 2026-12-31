// Telefondaki sayfanın dosyaları eski tarayıcıların okuyabileceği yazımda mı? Kullanım: node tools/eski.js
const fs = require('fs'), dir = __dirname + '/../src/wwwroot/', bad = [];
const rules = [[/\?\.[a-zA-Z_[(]/, '?.'], [/\?\?/, '??'], [/\|\|=|&&=/, '||= &&='], [/\.(at|flat|flatMap|replaceChildren|replaceAll|matchAll|findLast|toSorted|toReversed)\(/, 'yeni işlev'], [/catch \{/, 'catch {'], [/AbortSignal\.timeout|structuredClone|Object\.(fromEntries|hasOwn)|allSettled/, 'yeni işlev']];
for (const f of ['en.js', 'lang.js', 'ui.js', 'sky.js', 'phone.js', 'old.js']) fs.readFileSync(dir + f, 'utf8').split('\n').forEach((l, i) => {
  if (f === 'en.js' || l.trim().startsWith('//')) return;
  for (const [r, why] of rules) if (r.test(l)) bad.push(`${f}:${i + 1} ${why}: ${l.trim().slice(0, 90)}`);
  if (f === 'old.js' && /=>|`|\b(const|let)\b/.test(l)) bad.push(`old.js:${i + 1} en eski yazım olmalı`);
});
console.log(bad.join('\n') || 'Eski telefon yazımı tamam'); process.exit(bad.length ? 1 : 0);
