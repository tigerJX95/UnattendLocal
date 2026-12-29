"""Exercise the shared checks with altered copies, never the working packs."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).parents[1]))
from localization import DEFAULT, read, validate
from pack_contracts import BASELINE, builtin_codes, contract_errors


class BuiltInPackTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.catalog = read(DEFAULT / 'catalog.json')
        cls.zh = read(DEFAULT / 'zh-CN.json')
        cls.codes = builtin_codes(cls.catalog)
        cls.packs = {code: read(DEFAULT / (code + '.json')) for code in cls.codes}

    def test_drafts_do_not_weaken_existing_packs(self):
        self.assertTrue(BASELINE <= self.codes)
        self.assertEqual(self.codes | {'de-DE'}, builtin_codes({**self.catalog, 'language.menu.de-DE': {}}))
        self.assertNotIn('System', self.codes)

    def test_localized_menus_and_choices(self):
        for code, pack in self.packs.items():
            self.assertEqual([], contract_errors(code, pack, self.zh, self.catalog))
            for key in ('text.aa0819dfc4d8', 'language.menu.en-US'):
                self.reject(code, {'appearance.system': pack[key]}, 'duplicate')

    def test_taskbar_calendar_options_are_distinct(self):
        for code, pack in self.packs.items():
            self.reject(code, {'v169.calendar.simplified': pack['v169.calendar.traditional']}, 'duplicate taskbar calendar')
            self.reject(code, {'v169.calendar.solar': pack['power.timeout.keep']}, 'duplicate taskbar calendar')

    def test_notification_center_options_are_distinct(self):
        for code, pack in self.packs.items():
            self.reject(code, {'v169.center.off': pack['v169.center.on']}, 'duplicate notification center')
            self.reject(code, {'v169.center.on': pack['power.timeout.keep']}, 'duplicate notification center')

    def reject(self, code, changes, expected):
        touched = {**self.packs[code], **changes}
        errors = contract_errors(code, touched, self.zh, self.catalog)
        self.assertTrue(any(expected in e for e in errors), errors)

    def test_bad_script_fallback_and_pipe(self):
        self.reject('ko-KR', {'navigation.title': '导航'}, 'untranslated')
        self.reject('en-US', {'appearance.theme': 'Theme|'}, 'separator')
        self.reject('id-ID', {'navigation.title': 'Navi\ufffd'}, 'invalid character')

    def test_command_copy_is_valid_in_all_packs(self):
        key = 'text.8f8a242f6c20'
        for code, pack in self.packs.items():
            bad = pack[key].replace('key=clear', 'key = clear')
            self.reject(code, {key: bad}, 'missing netsh')
            with self.assertRaises(ValueError):
                validate(key, bad, self.catalog[key], self.zh[key])

    def test_deployment_terminology(self):
        for code in self.codes & BASELINE:
            self.reject(code, {'text.e0458a35f06e': 'WIM'}, 'missing image term')
        for key, bad, expected in (
            ('text.952b481ef960', 'Choose between mirrors.', 'mirror used'),
            ('text.eaff4584199a', 'Windows 10 Paste XML', 'Start tile'),
            ('text.fdf8af4926c0', 'Select a disk mode.', 'Start tile'),
            ('text.fd7a9b584e6d', 'Export response XML', 'answer file'),
            ('text.1eb4e655c26e', 'Unmount Edge.', 'uninstall'),
        ):
            self.reject('en-US', {key: bad}, expected)
        entry = {'sample': {'Contexts': []}}
        self.assertEqual([], contract_errors('en-US', {'sample': 'Download mirror'},
                                             {'sample': '下载站点'}, entry))

    def test_deployment_commands_are_protected(self):
        for code, pack in self.packs.items():
            for key, token, broken in (
                ('text.85dea54e4351', 'DISM /Get-ImageInfo', 'DISM / Get-ImageInfo'),
                ('text.85dea54e4351', 'WIM', ''),
                ('text.75629fb37adc', '/ImageFile:', '/ ImageFile:'),
                ('text.75629fb37adc', 'install.wim"', 'install.wim'),
                ('text.66cbc0734496', 'setup.exe /Unattend:', 'setup.exe/Unattend:'),
                ('text.4f318d67142c', '/Unattend:', '/Unattend: '),
                ('text.8072410d481b', '/Compact', '/ Compact'),
                ('text.aeed9b0d0e0e', '/Compact', '/compact'),
                ('text.83a108bf06ce', '/Compact', 'Compact'),
                ('v132.integrity.help', '/CheckIntegrity /Verify', '/CheckIntegrity / Verify'),
                ('text.ad65473f6c93', 'pinnedList', 'pinnedlist'),
            ):
                with self.subTest(code=code, key=key, token=token):
                    self.assertIn(token, pack[key])
                    with self.assertRaisesRegex(ValueError, 'protected token'):
                        validate(key, pack[key].replace(token, broken), self.catalog[key], self.zh[key])

    def test_normalized_duplicate_and_time_offset(self):
        keys = [k for k, v in self.catalog.items() if any(':TimeOffset/' in x for x in v['Contexts'])]
        self.reject('ja-JP', {keys[0]: '(UTC+99:00) Test'}, 'UTC offset')
        self.reject('zh-Hant', {keys[0]: '  ' + self.packs['zh-Hant'][keys[1]] + ' '}, 'duplicate TimeOffset')

    def test_non_display_tokens(self):
        for code, pack in self.packs.items():
            for key, tokens in {
                'text.72f9d9a3a127': ('10.0.0.0/8', '172.16.0.0/12', '192.168.0.0/16'),
                'text.b2edd83ef741': ('/0', '0.0.0.0'),
                'text.78878665bdd6': ('/0',),
                'text.7cf2cafe2866': ('/65', '/128'),
                'text.d093f96888cf': ('true', 'false', '1', '0'),
                'text.1d216a991195': ('02-00-00-00-00-10',),
                'text.961acec24684': ('SYSTEM', 'AutoRun'),
            }.items():
                for token in tokens:
                    self.assertIn(token, pack[key], code + '/' + key)
