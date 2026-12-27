from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import check_indonesian as gate


class IndonesianGate(unittest.TestCase):
    """Run against copies in memory. Never edit checked-in translations in a test."""

    def reject(self, name, mutate, reason):
        read = gate.load

        def changed(path):
            data = read(path)
            if str(path.relative_to(gate.ROOT).as_posix()) == name:
                mutate(data)
            return data

        with patch.object(gate, 'load', changed), self.assertRaisesRegex(ValueError, reason):
            gate.check()

    def reject_pack(self, mutate, reason):
        self.reject('Localization/Resources/id-ID.json', mutate, reason)

    def test_inventory(self):
        filled, missing, choices = gate.check()
        self.assertGreaterEqual(filled, 4347)
        self.assertEqual(missing, 0)
        self.assertEqual(choices, 1378)

    def test_deleted_translation_cannot_hide_behind_english(self):
        self.reject_pack(lambda d: d.pop('navigation.title'), 'coverage differs')

    def test_english_copy_is_not_a_translation(self):
        self.reject_pack(lambda d: d.update({'navigation.title':'Navigation'}), 'English text copied')

    def test_stale_source(self):
        self.reject('Localization/Resources/translation-state.json',
                    lambda d: d['id-ID'].update({'navigation.title':'0'*64}), 'Stale')

    def test_summary_separator(self):
        for key in ('text.b85c2d1c6bca', 'text.2827208a2731', 'text.aa7c1f31a0d0', 'text.60c0b09a1b45'):
            with self.subTest(key=key):
                self.reject_pack(lambda d: d.update({key: d[key].replace(':', '')}), 'summary label separator')

    def test_placeholder(self):
        self.reject_pack(lambda d: d.update({'diagnostic.json.position':'Baris {0}.'}), 'placeholders')

    def test_filter(self):
        self.reject_pack(lambda d: d.update({'plan.open.filter':'Konfigurasi|*.exe'}), 'filter')

    def test_indonesian_menu_in_korean(self):
        self.reject('Localization/Resources/ko-KR.json',
                    lambda d: d.update({gate.KEY:'Bahasa Indonesia'}), 'Wrong Indonesian menu')

    def test_duplicate_manifest_language(self):
        self.reject('Localization/Resources/languages.json',
                    lambda d: d.append({'Code':'id-ID','Name':'Bahasa Indonesia'}), 'Invalid built-in')

    def test_language_removed(self):
        self.reject('Localization/Resources/languages.json',
                    lambda d: d.remove({'Code':'id-ID','Name':'Bahasa Indonesia'}), 'Invalid built-in')

    def test_wrong_language_name(self):
        def change(data):
            next(item for item in data if item['Code'] == gate.CODE)['Name'] = 'Indonesia'
        self.reject('Localization/Resources/languages.json', change, 'Wrong Indonesian language name')

    def test_english_case_and_space(self):
        self.reject_pack(lambda d: d.update({'navigation.title':' NAVIGATION '}), 'English text copied')

    def test_missing_review(self):
        self.reject('Localization/Resources/translation-state.json',
                    lambda d: d['id-ID'].pop('navigation.title'), 'coverage differs')

    def test_utc_offset_preserved(self):
        def change(d):
            key=next(k for k,v in d.items() if 'Jakarta' in v and v.startswith('(UTC+07:00)'))
            d[key]=d[key].replace('07:00','09:00')
        self.reject_pack(change, 'UTC offset')

    def test_complete_ime_identifier(self):
        def change(d):
            kb = d['KeyboardIdentifier']
            key=next(k for k in kb if ':' in k)
            kb[key.split(':',1)[0]]=kb.pop(key)
        self.reject('Core/Resources/ChoiceLabels.zh-CN.json',change,'mismatched choice')

    def test_duplicate_key(self):
        with tempfile.TemporaryDirectory() as folder:
            f = Path(folder) / 'duplicate.json'
            f.write_text('{"test":"a","test":"b"}',encoding='utf-8')
            with self.assertRaisesRegex(ValueError, 'Duplicate key'):
                gate.load(f)

    def test_authored_line_break(self):
        def change(d):
            key='text.f330d7e3f928'
            d[key]=d[key].replace('\n',' ')
        self.reject_pack(change, 'line break')

    def test_ambiguous_product_key(self):
        def change(d):
            d['text.f948cb389136']+=' Kunci publik.'
        self.reject_pack(change, 'Ambiguous product key')

    def test_no_foreign_script_pasted(self):
        self.reject_pack(lambda d: d.update({'navigation.title':'導航'}), 'Unexpected CJK')

    def test_unrelated_external_contribution(self):
        read = gate.load
        def extra(path):
            data = read(path)
            if path.parent.name == 'Resources' and path.name == 'languages.json':
                data.append({'Code':'fr-FR','Name':'Français'})
            return data
        with patch.object(gate, 'load', extra):
            gate.check()

    def test_proper_names_may_match_english(self):
        # Windows edition names and UI symbols are not ordinary prose.
        self.assertTrue({'Home','Enterprise','OK'} <= gate.COMMON)
