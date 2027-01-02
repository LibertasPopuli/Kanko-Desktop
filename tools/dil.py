"""Çeviri denetimi: koddaki her T('…'), T`…`, L.T("…") ve L.F($"…") metninin en.js'te karşılığı olmalı, sarılmamış Türkçe metin kalmamalı.
Kullanım: python tools/dil.py   (yalnızca okur; eksik varsa listeler ve 1 döner)"""
import glob, json, os, re, sys
sys.stdout.reconfigure(encoding='utf-8')
os.chdir(os.path.join(os.path.dirname(__file__), '..', 'src'))
TR = re.compile('[çğıöşüÇĞİÖŞÜ]')
raw = open('wwwroot/en.js', encoding='utf-8').read()
pairs = json.loads(raw[raw.index('{'):raw.rindex('}') + 1], object_pairs_hook=list)
EN, bad = dict(pairs), []
bad += [f'en.js içinde iki kez: {k}' for k in EN if sum(1 for a, _ in pairs if a == k) > 1]

def js(s):
    """(sarılı mı, metin, önceki kısım, değer sayısı) dizisi. Düzenli ifade ve açıklamalar atlanır; iç içe şablonlar da gezilir."""
    out, i, prev = [], 0, ''
    def text(i, q):
        t = ''
        while s[i] != q:
            if s[i] == '\\': t += {'n': '\n'}.get(s[i + 1], s[i + 1]); i += 2
            else: t += s[i]; i += 1
        return t, i + 1
    def code(i, stop):
        depth = 0
        while i < len(s):
            c = s[i]
            if stop and c == '}' and depth == 0: return i + 1
            if c == '{': depth += 1
            if c == '}': depth -= 1
            if s.startswith('//', i): i = s.find('\n', i); i = len(s) if i < 0 else i; continue
            if s.startswith('/*', i): i = s.index('*/', i) + 2; continue
            if c == '/' and re.search(r'[(,=:!&|?;{}\[]\s*$|^\s*$', s[max(0, i - 20):i]):
                i += 1; cls = False
                while cls or s[i] != '/':
                    if s[i] == '\\': i += 1
                    elif s[i] == '[': cls = True
                    elif s[i] == ']': cls = False
                    i += 1
                i += 1; continue
            if c in '\'"':
                at = i; t, i = text(i + 1, c); out.append((s[:at].endswith('T(') and not s[:at - 2][-1:].isalnum(), t, s[max(0, at - 60):at])); continue
            if c == '`':
                at = i; i += 1; t = ''; n = 0; slot = len(out); out.append(None)
                while s[i] != '`':
                    if s[i] == '\\': t += s[i + 1]; i += 2
                    elif s.startswith('${', i): t += '{%d}' % n; n += 1; i = code(i + 2, True)
                    else: t += s[i]; i += 1
                i += 1; out[slot] = (s[:at].endswith('T') and not s[:at - 1][-1:].isalnum(), t, s[max(0, at - 60):at]); continue
            i += 1
        return i
    code(0, False)
    return out

used = set()
for f in ['ui', 'sky', 'guide', 'tools', 'timer', 'notes', 'app', 'phone']:
    s = open(f'wwwroot/{f}.js', encoding='utf-8').read()
    if f == 'guide': s = re.sub(r"  \{ version: '1\.(1[0-5]|\d)\.0'.*\n", '', s)  # İngilizceden önceki sürümlerin yenilikleri
    for wrapped, t, before in js(s):
        if wrapped: used.add(t)
        elif (TR.search(t) or t in EN and EN[t] != t and t != 'Oyun') and t not in ('Türkçe', 'Hangi dilde devam edelim?') and not re.search(r"-14, '|field\(.*$|label === $", before): bad.append(f'{f}.js, sarılmamış: {t[:90]}')
for f in ['index', 'phone']:
    s = re.sub(r'<(script|title).*?</\1>', '', open(f'wwwroot/{f}.html', encoding='utf-8').read())
    used |= {t.strip() for t in re.findall(r'>([^<>]+)<', s) if t.strip() and t.strip() != 'Kanko Desktop'} | set(re.findall(r'aria-label="([^"]+)"', s))

def cs(s):
    """L.T ve L.F içindeki metinler."""
    for m in re.finditer(r'L\.(?:T|F|Key)\((\$?)"', s):
        i, t, n = m.end(), '', 0
        while s[i] != '"':
            if s[i] == '\\': t += {'n': '\n'}.get(s[i + 1], s[i + 1]); i += 2; continue
            if m[1] and s[i] == '{':
                depth, i, fmt, quote = 0, i + 1, '', False
                while quote or s[i] != '}' or depth:
                    if s[i] == '"': quote = not quote
                    elif not quote and s[i] in '([{': depth += 1
                    elif not quote and s[i] in ')]}': depth -= 1
                    elif not quote and s[i] == ':' and not depth: fmt = s[i:s.index('}', i)]
                    i += 1
                t += '{%d%s}' % (n, fmt); n += 1; i += 1; continue
            t += s[i]; i += 1
        yield t
for f in glob.glob('**/*.cs', recursive=True):
    if re.match(r'(obj|bin)[\\/]', f) or f == 'Program.cs': continue
    s = open(f, encoding='utf-8').read()
    used |= set(cs(re.sub(r'(?m)^\s*///?.*$', '', s)))
    f = f.replace('\\', '/')
    # Yalnızca günlüğe yazılan adlar, denemeler, cihaz adları (sayfada çevrilir) ve UDF simge tablosu dışında çıplak metin kalmamalı.
    if f not in ('Dil.cs', 'Folders.cs', 'Settings.cs', 'Documents/Udf.cs') and not re.match('Battery/|Sensors/', f):
        for n, line in enumerate(s.split('\n'), 1):
            if 'Otomatik test' in line: break
            if re.match(r'\s*//', line) or re.search(r'Log\.|Startup\.|new Target|Target\[\] All|new\("merge"|base\(|Smaller = new', line): continue
            for m in re.finditer(r'(L\.(?:[TF]|Key)\()?(\$?)"((?:[^"\\]|\\.)*)"', line.split(' // ')[0]):
                slot = iter(range(99)); t = re.sub(r'\{[^{}]*?(:[^{}"]*)?\}', lambda q: '{%d%s}' % (next(slot), q[1] or ''), m[3]) if m[2] else m[3]
                if not m[1] and (TR.search(t) or t in EN and EN[t] != t): bad.append(f'{f}:{n}, sarılmamış: {t[:90]}')
    if f.startswith('Sensors/Inventory'): used |= {t for t in re.findall(r'\("([^"]+)", ', s) if TR.search(t)}
used |= {'Metin', 'Tek PDF yap', 'Küçült', 'Ada kapat', 'Mini pencere kapat'}

bad += [f'karşılığı yok: {t!r}' for t in sorted(used) if t not in EN]
slots = lambda t: sorted(re.findall(r'\{\d[^}]*\}', t))
for k, v in EN.items():
    for form in v.split('|') if not k.endswith('|') and '|*' not in k else [v]:
        if set(slots(form)) - set(slots(k)) or len(v.split('|')) == 1 and slots(form) != slots(k): bad.append(f'değer yerleri uymuyor: {k!r} -> {form!r}')
    if TR.search(v.replace('Language / Dil', '')): bad.append(f'çeviride Türkçe harf: {v!r}')
print('\n'.join(bad) or f'Çeviri tamam: {len(EN)} metin, {len(used)} tanesi kodda')
if '-v' in sys.argv: print('kullanılmayan:', [k for k in EN if k not in used])
sys.exit(bool(bad))
