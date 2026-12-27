"""Validate the built-in Indonesian resources independently of English fallback."""
from collections import Counter
from pathlib import Path
import json
import re
import unicodedata
from localization import digest, validate

ROOT = Path(__file__).resolve().parents[1]
CODE = 'id-ID'
KEY = 'language.menu.id-ID'
MENU = {'zh-CN': '印度尼西亚语', 'zh-Hant': '印尼語', 'en-US': 'Indonesian',
        'ja-JP': 'インドネシア語', 'ko-KR': '인도네시아어', CODE: 'Bahasa Indonesia'}
PREFIX = 'Core/Resources/ChoiceLabels.zh-CN.json:'
COMMON = {'File Explorer', 'Home', 'Home Single Language', 'Pro Education', 'Pro for Workstations',
          'Education', 'Education N', 'Enterprise', 'Enterprise N', 'OK', 'Mouse', ';', ':', '.',
          'Windows Update', 'x64 (Intel / AMD 64-bit)', 'ARM64 (ARM 64-bit)', 'x86 (32-bit)',
          '{0}', 'CompactOS: {0}', '{0} → {1}', '{0} | {1} | {2} | {3}', '{0} ({1})'}
EXPECTED = {'ImageLanguage': 38, 'UserLocale': 686, 'GeoId': 267, 'KeyboardIdentifier': 243, 'TimeOffset': 144}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def load(path):
    def unique(pairs):
        result = {}
        for k, v in pairs:
            require(k not in result, f'Duplicate key {k} in {path.name}')
            result[k] = v
        return result
    return json.loads(path.read_text(encoding='utf-8-sig'), object_pairs_hook=unique)


def check(root=ROOT):
    base = root / 'Localization' / 'Resources'
    built = load(base / 'languages.json')
    official = [item for item in built if item['Code'] in MENU]
    require([x['Code'] for x in official] == list(MENU), 'Invalid built-in language manifest or order')
    require(official[-1]['Name'] == MENU[CODE], 'Wrong Indonesian language name')
    catalog = load(base / 'catalog.json')
    source = load(base / 'zh-CN.json')
    english = load(base / 'en-US.json')
    target = load(base / 'id-ID.json')
    hashes = load(base / 'translation-state.json').get(CODE, {})
    require(isinstance(target, dict) and target.keys() == source.keys() == hashes.keys() == catalog.keys(),
            'Indonesian coverage differs from source or review inventory')
    for language, name in MENU.items():
        current = target if language == CODE else load(base / (language + '.json'))
        require(current.get(KEY) == name, 'Wrong Indonesian menu name for ' + language)
    for lang, label in zip(list(MENU)[:-1], ['Tionghoa Sederhana','Tionghoa Tradisional','Inggris','Jepang','Korea']):
        require(target.get('language.menu.'+lang) == label, 'Wrong menu entry '+lang)
    # Use the original choice file for identity. IMEs contain colons in the ID itself.
    original = load(root / 'Core' / 'Resources' / 'ChoiceLabels.zh-CN.json')
    require({group:len(data) for group,data in original.items()} == EXPECTED, 'Review the updated upstream choice inventory')
    ids = {}
    for key, item in catalog.items():
        for context in item['Contexts']:
            if not context.startswith(PREFIX):
                continue
            group, identifier = context[len(PREFIX):].split('/', 1)
            pair = (group, identifier)
            require(pair not in ids and original.get(group, {}).get(identifier) == source[key],
                    f'Unknown, duplicate or mismatched choice {pair}')
            ids[pair] = key
    require(set(ids) == {(g,i) for g,rows in original.items() for i in rows}, 'Choice IDs are incomplete')
    choice_keys = set(ids.values())
    require(choice_keys <= target.keys(), 'Missing Indonesian choice label')
    for group, rows in original.items():
        displays = Counter()
        for identifier, text in rows.items():
            translated = target[ids[group, identifier]]
            require(isinstance(translated,str), 'Non-text choice')
            displays[unicodedata.normalize('NFKC',translated).strip().casefold()] += 1
            if group == 'TimeOffset':
                require(translated.partition(')')[0] == text.partition(')')[0] and ')' in translated,
                        'UTC offset changed for '+identifier)
        require(max(displays.values()) == 1, 'Duplicate localized choices in '+group)
    for k, translated in target.items():
        require(hashes[k] == digest(source[k]), 'Stale Indonesian source '+k)
        validate(k, translated, catalog[k], source[k])
        if catalog[k].get('Opaque'):
            continue
        require(not re.search('[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7a3]',translated),
                'Unexpected CJK text in '+k)
        if k not in choice_keys and ' '.join(translated.split()).casefold() == ' '.join(english[k].split()).casefold():
            require(translated.strip() in COMMON, 'English text copied into '+k)
    require(target.get('text.89c3759ef74f') == 'Tombol Sticky', 'Check accessibility terminology')
    require(target.get('navigation.title') == 'Navigasi', 'Indonesian navigation missing')
    require(all(t in target['text.f948cb389136'] for t in ('Windows Setup', 'PE + DISM', 'BIOS/UEFI','SKU')),
            'Installation terminology lost')
    for k in ('text.b6bf8b5c5ff3','text.f330d7e3f928','text.68c8428ddf70','text.614e37a84f4f'):
        require(target[k].count('\n') == source[k].count('\n'), 'Authored line break changed in '+k)
    for word in ('layar kunci', 'kunci publik'):
        require(word not in target['text.f948cb389136'].casefold(), 'Ambiguous product key wording')
    require('Jakarta' in target[ids['TimeOffset','SE Asia Standard Time']], 'Jakarta missing')
    require('Indonesia' in target[ids['UserLocale','id-ID']] and target[ids['GeoId','111']]=='Indonesia',
            'Indonesian region mismatch')
    return len(target), len(source)-len(target), len(ids)


if __name__ == '__main__':
    filled, remaining, choices = check()
    print(f'id-ID built-in: {filled} translated entries, {remaining} fallback entries, {choices} choices.')
