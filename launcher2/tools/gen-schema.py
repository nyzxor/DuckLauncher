"""Makes settings-schema.tsv from LarpCity's own option tables (GPL-3.0, github.com/larpcity/larp):
crates/larp-game/src/settings.rs (settings.ini) and crates/larp-hle/src/settings/extra.rs (menu_style.ini).

    python gen-schema.py <settings.rs> <extra.rs> <out.tsv>

Columns: file, key, page, label, about, values (| between them), when, env.
"""
import re
import sys

CONSTS = {
    'SWITCH': ['off', 'on'],
    'QUALITY': ['low', 'medium', 'high', 'ultra'],
}


def strings(text):
    return [bytes(s, 'utf-8').decode('unicode_escape').encode('latin-1').decode('utf-8') if '\\' in s else s
            for s in re.findall(r'"((?:[^"\\]|\\.)*)"', text)]


def choices(text):
    text = text.strip()
    if text in CONSTS:
        return CONSTS[text]
    return re.findall(r'c\("([^"]*)"', text)


def when(text):
    if 'Start' in text:
        return 'start'
    return 'reset' if 'Reset' in text else 'now'


def settings(src):
    body = src[src.index('pub const SETTINGS'):]
    rows = []
    pos = 0
    pat = re.compile(r'^    (Setting \{|untested\()', re.M)
    marks = [m.start() for m in pat.finditer(body)] + [len(body)]
    for a, b in zip(marks, marks[1:]):
        block = body[a:b]
        if block.lstrip().startswith('untested('):
            m = re.match(r'\s*untested\("([^"]+)", "((?:[^"\\]|\\.)*)", "((?:[^"\\]|\\.)*)", 0x[0-9a-f]+, Kind::\w+, (.*), (When::.*?)\),\s*$',
                         block.strip().split('\n')[0], re.S)
            if not m:
                raise SystemExit('untested row not read: ' + block[:120])
            rows.append(('settings', m.group(1), 'untested', m.group(2), m.group(3), choices(m.group(4)), when(m.group(5)), ''))
            continue
        block = re.sub(r'^\s*//.*$', '', block, flags=re.M)
        key = re.search(r'key: "([^"]+)"', block).group(1)
        page = 'untested' if 'Page::Untested' in block else 'picture'
        label = re.search(r'label: "((?:[^"\\]|\\.)*)"', block).group(1)
        about = re.search(r'about: "((?:[^"\\]|\\.)*)"', block).group(1)
        ch = re.search(r'choices: (&\[.*?\]|\w+),\s*\n\s*when:', block, re.S).group(1)
        wh = re.search(r'when: (.*?),\s*\n\s*env:', block, re.S).group(1)
        env = re.search(r'env: (?:Some\("([^"]+)"\)|None)', block).group(1) or ''
        rows.append(('settings', key, page, label, about.replace('\\"', '"'), choices(ch), when(wh), env))
    return rows


def starts(src):
    body = src[src.index('pub(super) const STARTS'):src.index('pub(super) fn start(')]
    body = body.replace('OFF_ON', '&[("0", "off"), ("1", "on")]').replace('ON_OFF', '&[("1", "on"), ("0", "off")]')
    rows = []
    for block in re.split(r'\n    Start \{', body)[1:]:
        key = re.search(r'key: "([^"]+)"', block).group(1)
        store = 'controls' if 'Store::Controls' in block else 'menu'
        vals = re.search(r'values: &\[(.*?)\],\s*first:', block, re.S).group(1)
        values = [v for v, _ in re.findall(r'\("([^"]*)", "([^"]*)"\)', vals)]
        first = re.search(r'first: (?:Some\("([^"]+)"\)|None)', block).group(1) or ''
        rows.append((store, key, 'start', key, '', values, 'start', first))
    return rows


def main():
    rows = settings(open(sys.argv[1], encoding='utf-8').read()) + starts(open(sys.argv[2], encoding='utf-8').read())
    with open(sys.argv[3], 'w', encoding='utf-8', newline='\n') as out:
        for r in rows:
            out.write('\t'.join([r[0], r[1], r[2], r[3], r[4], '|'.join(r[5]), r[6], r[7]]) + '\n')
    print(len(rows), 'rows')


main()
