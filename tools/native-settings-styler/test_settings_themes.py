import hashlib
import json
import os
from pathlib import Path
import re
import tempfile
import unittest

from settings_themes import extract_presets, import_rules


class SettingsThemeImportTests(unittest.TestCase):
    def test_json_round_trip_accepts_custom_rules_without_selecting_a_preset(self):
        text = '{"controlStyles": [{"target": "TextBlock#Title", "styles": ["Text=Параметры"]}]}'
        profile = import_rules(text, '.json')
        self.assertEqual(profile['theme'], '')
        self.assertEqual(profile, import_rules(json.dumps(profile, ensure_ascii=False), '.json'))

    def test_import_preserves_style_values_and_order(self):
        text = '''
theme: Translucent_Seamless
styleConstants:
  - Radius=12
controlStyles:
  - target: Grid#PaneRoot
    styles:
      - 'Background:=<AcrylicBrush TintColor="#101010" />'
      - CornerRadius=$Radius
  - target: TextBox@CommonStates
    styles:
      - 'Background@Normal:='
themeResourceVariables:
  - Accent@Dark={ThemeResource SystemAccentColorLight2}
'''
        profile = import_rules(text, '.yaml')
        self.assertEqual(profile['theme'], 'Translucent_Seamless')
        self.assertEqual(profile['styleConstants'], ['Radius=12'])
        self.assertEqual(profile['controlStyles'], [
            {'target': 'Grid#PaneRoot', 'styles': [
                'Background:=<AcrylicBrush TintColor="#101010" />', 'CornerRadius=$Radius']},
            {'target': 'TextBox@CommonStates', 'styles': ['Background@Normal:=']},
        ])
        self.assertEqual(profile['themeResourceVariables'], [
            'Accent@Dark={ThemeResource SystemAccentColorLight2}'])

    def test_invalid_documents_are_rejected(self):
        for text, suffix in [
            ('{"controlStyles": [], "controlStyles": []}', '.json'),
            ('styleConstants: []\nstyleConstants: []', '.yaml'),
            ('theme: Unknown', '.yaml'),
            ('controlStyles: [{target: Grid, styles: [123]}]', '.yaml'),
            ('controlStyles: [{target: Grid, styles: [WrongAssignment]}]', '.yaml'),
            ('controlStyles: [{target: Grid, styles: [], pid: 123}]', '.yaml'),
            ('styleConstants: !!python/name:os.system', '.yaml'),
            ('controlStyles: []\n---\nstyleConstants: []', '.yaml'),
        ]:
            with self.subTest(text=text):
                with self.assertRaises(ValueError):
                    import_rules(text, suffix)

    def test_preset_source_is_verified_before_parsing(self):
        with tempfile.TemporaryDirectory() as directory:
            source = Path(directory) / 'modified.wh.cpp'
            source.write_text('// @version 1.2.1\n', encoding='utf-8')
            with self.assertRaisesRegex(ValueError, 'SHA-256'):
                extract_presets(source)


@unittest.skipUnless(os.environ.get('MAYBI_SETTINGS_STYLER_SOURCE'), 'pinned source not supplied')
class ExactReleaseTests(unittest.TestCase):
    def test_all_nine_author_presets_and_the_complete_seamless_rules(self):
        source = Path(os.environ['MAYBI_SETTINGS_STYLER_SOURCE'])
        presets = extract_presets(source)['presets']
        self.assertEqual({preset['id']: len(preset['rules']['controlStyles']) for preset in presets}, {
            'Densy': 107,
            'ClassicSearchBar': 12,
            'StoreFrame11': 53,
            'Blue': 13,
            'Translucent_Settings11': 75,
            'WindowGlass': 28,
            'OLED_variant_ModrinthGreen': 152,
            'OLED_variant_SystemAscent': 152,
            'Translucent_Seamless': 36,
        })
        seamless = presets[-1]
        self.assertEqual(seamless['title'], 'Translucent Seamless')
        self.assertEqual(seamless['author'], 'ArvindSaini978')
        rules = seamless['rules']
        self.assertEqual(rules['styleConstants'], [
            'OutRadius=8', 'InRadius=10', 'BgBorder=<SolidColorBrush Color="#00000000"/>'])
        self.assertEqual(len(rules['themeResourceVariables']), 32)
        self.assertTrue(any(rule['target'] == 'Grid#PaneRoot' and 'HostBackdrop' in rule['styles'][0]
                            for rule in rules['controlStyles']))

    @unittest.skipUnless(os.environ.get('MAYBI_SETTINGS_STYLER_GUIDE'), 'pinned author guide not supplied')
    def test_published_seamless_yaml_equals_the_compiled_preset_data(self):
        source = Path(os.environ['MAYBI_SETTINGS_STYLER_SOURCE'])
        guide = Path(os.environ['MAYBI_SETTINGS_STYLER_GUIDE']).read_bytes().replace(b'\r\n', b'\n')
        self.assertEqual(hashlib.sha256(guide).hexdigest(),
                         'ec12d486dfe8b357bfd17a30025e67ee4daa0408b280730a0eb842efcb76de93')
        payload = re.search(r'^```yaml\n(.*?)\n```$', guide.decode('utf-8'),
                            re.MULTILINE | re.DOTALL)
        self.assertIsNotNone(payload)
        imported = import_rules(payload.group(1), '.yaml')
        self.assertEqual(imported.pop('theme'), '')
        self.assertEqual(imported, extract_presets(source)['presets'][-1]['rules'])


if __name__ == '__main__':
    unittest.main()
