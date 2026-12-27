"""Semantic regressions that key counts and placeholder checks cannot catch."""
import importlib.util
import json
from pathlib import Path
import re
import unittest

tools = Path(__file__).parents[1]
folder = tools.parent / 'Localization' / 'Resources'
spec = importlib.util.spec_from_file_location('localization', tools / 'localization.py')
loc = importlib.util.module_from_spec(spec)
spec.loader.exec_module(loc)


def load(name):
    return json.loads((folder / (name + '.json')).read_text(encoding='utf-8'))


class ResourceContracts(unittest.TestCase):
    def test_dialog_patterns(self):
        catalog = load('catalog')
        for key, source in load('zh-CN').items():
            if '|*' not in source:
                continue
            entry = catalog[key]
            self.assertEqual(entry.get('FilterPatterns'), source.split('|')[1::2], key)
            for bad in ('|' + source.split('|', 1)[1], source + '|unpaired', source.replace('|*', '|* ', 1)):
                with self.assertRaises(ValueError, msg=key):
                    loc.validate(key, bad, entry, source)

    def test_english_constraints(self):
        en = load('en-US')
        catalog = load('catalog')
        for key, required in {
            'text.72f9d9a3a127': ['10.0.0.0/8', '172.16.0.0/12', '192.168.0.0/16'],
            'text.b2edd83ef741': ['/0', '0.0.0.0'],
            'text.78878665bdd6': ['/0'],
            'text.7cf2cafe2866': ['/65', '/128'],
            'text.d093f96888cf': ['true', 'false', '1', '0'],
        }.items():
            for token in required:
                self.assertIn(token, en[key], key)
        self.assertNotIn('certificate', en['text.47c61ce5cda2'].lower())
        self.assertNotRegex(en['text.9937e365aaf3'], r'[\u4e00-\u9fff]')
        for key, value in en.items():
            if not catalog[key].get('Opaque'):
                self.assertNotIn('⁇', value, key)
                self.assertEqual(value.count('|'), catalog[key]['Source'].count('|'), key)
                self.assertIsNone(re.search(r'%1\b', value), key)

    def test_referenced_labels(self):
        ja, ko, idn = map(load, ('ja-JP', 'ko-KR', 'id-ID'))
        self.assertIn(ja['text.96a96782f6ca'], ja['text.f5d2bce29427'])
        self.assertEqual(idn['text.e7f56e03cd83'].count(idn['text.81aafb049041']), 2)
        for key in ('text.548f2416d7e2', 'text.4fb8d85fce2f'):
            self.assertIn(ko['text.6fa95bb023ab'], ko[key])
        for key in ('text.548f2416d7e2', 'text.f5d2bce29427'):
            self.assertIn(ko['text.735aa74a3c8e'], ko[key])
        for key, value in load('zh-Hant').items():
            self.assertNotRegex(value, '選用擇|隻影響|隻讀|隻隱藏', key)
