"""The translations in launcher/languages fit the texts in the launcher's source.
python tests/test_languages.py prints every English text that a language still needs."""
import json, re, sys, unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
LANGUAGES = {f.stem: json.loads(f.read_text('utf8')) for f in sorted((ROOT / 'launcher/languages').glob('*.json'))}
ESCAPES = {'n': '\n', 't': '\t', '"': '"', '\\': '\\', '0': '\0'}


def literal(s, i):
    """(text, end) of the C# string that starts at i. The values of $"..." become {0}, {1}, as in Words.cs."""
    values = s[i] == '$'
    i, out, n = i + 1 + values, '', 0
    while s[i] != '"':
        if s[i] == '\\':
            out, i = out + ESCAPES[s[i + 1]], i + 2
        elif values and s[i] in '{}' and s[i + 1] == s[i]:
            out, i = out + s[i], i + 2
        elif values and s[i] == '{':
            depth = 0
            while True:
                if s[i] == '"' or s[i] == '$' and s[i + 1] == '"':
                    i = literal(s, i)[1]
                    continue
                depth += (s[i] in '{([') - (s[i] in '})]')
                i += 1
                if not depth:
                    break
            out, n = out + '{%d}' % n, n + 1
        else:
            out, i = out + s[i], i + 1
    return out, i + 1


def texts(news=False):
    """Every English text of the launcher. The news are left out: they stay English."""
    found = {}
    for f in sorted((ROOT / 'launcher/src').glob('*.cs')):
        if f.name in ('SelfTest.cs', 'Words.cs') or f.name == 'News.cs' and not news:
            continue
        s = f.read_text('utf-8-sig')
        for m in re.finditer(r'(?<![\w.])(?:Core\.)?T\((?=\$?")', s):
            found[literal(s, m.end())[0]] = f.name
        if f.name == 'Core.cs':   # the names of the actions: (id, keys, button, English, German)
            for m in re.finditer(r'\("\w+", "[\w,]*", "\w*", (?=")', s):
                found[literal(s, m.end())[0]] = f.name
    return found


class Languages(unittest.TestCase):
    def test_reads_the_source(self):
        self.assertEqual(literal(r'$"a {x:0.0} \"b\" {(y ? "}" : $"{z}")}{{c}}"', 0)[0], 'a {0} "b" {1}{c}')
        self.assertGreater(len(texts()), 200)

    def test_translations_fit(self):
        known = texts(news=True)
        for name, language in LANGUAGES.items():
            for english, text in language['texts'].items():
                with self.subTest(name, text=english):
                    self.assertIn(english, known, 'no longer in the launcher')
                    self.assertEqual(sorted(re.findall(r'\{\d\}', english)), sorted(re.findall(r'\{\d\}', text)))
                    self.assertTrue(text.strip())

    def test_complete(self):   # a new text needs its translations; without one the launcher shows it in English
        for name, language in LANGUAGES.items():
            self.assertEqual([t for t in texts() if t not in language['texts']], [], name)


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf8')
    for t in texts():
        if missing := [n for n, l in LANGUAGES.items() if t not in l['texts']]:
            print(','.join(missing), json.dumps(t, ensure_ascii=False))
