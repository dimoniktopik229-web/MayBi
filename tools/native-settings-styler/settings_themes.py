"""Extract and inspect Windows 11 Settings Styler data without loading XAML."""

import argparse
import hashlib
import json
from pathlib import Path
import re
import sys
from urllib.parse import quote


SOURCE_COMMIT = 'ecb4b86d0e225b72c8b04ba636c260554129fefa'
SOURCE_HASH = '0f83fd190adc2089e068b517694fbe180bb4e81be89d688f5a165718c7b9be2e'
SOURCE_URL = f'https://github.com/ramensoftware/windhawk-mods/blob/{SOURCE_COMMIT}/mods/windows-11-settings-styler.wh.cpp'
AUTHOR_METADATA = json.loads(Path(__file__).with_name('author-presets.json').read_text(encoding='utf-8'))
GUIDE_COMMIT = AUTHOR_METADATA['guideCommit']
GUIDE_URL = f'https://github.com/ramensoftware/windows-11-settings-styling-guide/blob/{GUIDE_COMMIT}/Themes'
THEMES = {theme['id']: theme for theme in AUTHOR_METADATA['themes']}

CPP_STRING = r'"(?:[^"\\\r\n]|\\(?:["\\/bfnrt]|u[0-9a-fA-F]{4}))*"'
WIDE_LITERAL = rf'L({CPP_STRING})'
WIDE_LIST = rf'(?:\s*L{CPP_STRING}\s*,)*\s*(?:L{CPP_STRING})?\s*'
TARGET = re.compile(rf'ThemeTargetStyles\{{\s*{WIDE_LITERAL}\s*,\s*\{{({WIDE_LIST})\}}\}}\s*,')
THEME = re.compile(r'^const Theme g_theme(\w+) = \{\{(.*?)^\}\};', re.MULTILINE | re.DOTALL)

MAX_INPUT_BYTES = 2 * 1024 * 1024
ASSIGNMENT = re.compile(r'[^=\s:][^=\r\n]*(?::=|=)')


def read_theme_strings(source):
    if not re.fullmatch(WIDE_LIST, source):
        raise ValueError('Unexpected string list in the pinned C++ initializer.')
    return [json.loads(literal) for literal in re.findall(WIDE_LITERAL, source)]


def extract_presets(source_path):
    content = source_path.read_bytes().replace(b'\r\n', b'\n')
    if hashlib.sha256(content).hexdigest() != SOURCE_HASH:
        raise ValueError('The source SHA-256 does not match Windows 11 Settings Styler 1.2.1.')

    release_presets = {}
    for match in THEME.finditer(content.decode('utf-8-sig')):
        theme_id, initializer = match.groups()
        groups = re.split(r'^\s*\},[ \t]*\{[ \t]*$', initializer, flags=re.MULTILINE)
        control_styles, *lists = groups
        if len(lists) > 2 or TARGET.sub('', control_styles).strip():
            raise ValueError(f'Unexpected data in the pinned {theme_id} initializer.')
        release_presets[theme_id] = {
            'styleConstants': read_theme_strings(lists[0]) if lists else [],
            'controlStyles': [
                {'target': json.loads(target), 'styles': read_theme_strings(styles)}
                for target, styles in TARGET.findall(control_styles)
            ],
            'themeResourceVariables': read_theme_strings(lists[1]) if len(lists) == 2 else [],
        }
    if release_presets.keys() != THEMES.keys():
        raise ValueError('The pinned source did not yield the complete release preset catalog.')

    return {
        'mod': 'windows-11-settings-styler',
        'version': '1.2.1',
        'source': SOURCE_URL,
        'sourceSha256': SOURCE_HASH,
        'license': 'GPL-3.0-only',
        'presets': [
            {'id': theme_id, 'title': theme['title'], 'author': theme['author'],
             'guide': f'{GUIDE_URL}/{quote(theme["directory"])}/README.md',
             'rules': release_presets[theme_id]}
            for theme_id, theme in THEMES.items()
        ],
    }


def unique_mapping(items):
    result = {}
    for key, value in items:
        if not isinstance(key, str) or key in result:
            raise ValueError(f'Invalid or duplicate key {key!r}.')
        result[key] = value
    return result


def load_yaml(text):
    try:
        import yaml
    except ImportError as error:
        raise ValueError('YAML import requires PyYAML from requirements.txt.') from error

    class ThemeLoader(yaml.SafeLoader):
        def construct_mapping(self, node, deep=False):
            return unique_mapping(self.construct_pairs(node, deep=deep))

    try:
        if any(isinstance(token, (yaml.tokens.AliasToken, yaml.tokens.AnchorToken))
               for token in yaml.scan(text)):
            raise ValueError('Theme documents do not use YAML anchors or aliases.')
        return yaml.load(text, Loader=ThemeLoader)
    except (yaml.YAMLError, RecursionError) as error:
        raise ValueError(f'Invalid YAML theme document. {error}') from error


def read_assignments(value, field):
    if not isinstance(value, list) or any(
        not isinstance(item, str) or not ASSIGNMENT.match(item) for item in value
    ):
        raise ValueError(f'{field} must be a list of property assignments.')
    return value


def import_rules(text, suffix):
    if len(text.encode('utf-8')) > MAX_INPUT_BYTES:
        raise ValueError('The theme document exceeds 2 MiB.')
    if suffix == '.json':
        try:
            document = json.loads(text, object_pairs_hook=unique_mapping)
        except RecursionError as error:
            raise ValueError('The JSON theme document is nested too deeply.') from error
    elif suffix in {'.yaml', '.yml'}:
        document = load_yaml(text)
    else:
        raise ValueError('Choose a .json, .yaml or .yml theme file.')

    fields = {'theme', 'styleConstants', 'controlStyles', 'themeResourceVariables'}
    if not isinstance(document, dict) or not document or document.keys() - fields:
        raise ValueError('Expected a theme, style constants, control styles or resource variables.')
    theme = document.get('theme', '')
    if not isinstance(theme, str) or (theme and theme not in THEMES):
        raise ValueError('Unknown built-in theme.')
    controls = document.get('controlStyles', [])
    if not isinstance(controls, list):
        raise ValueError('controlStyles must be a list.')
    for control in controls:
        if (not isinstance(control, dict) or control.keys() != {'target', 'styles'}
                or not isinstance(control['target'], str) or not control['target'].strip()):
            raise ValueError('Each control rule needs a non-empty target and a list of styles.')
        if not read_assignments(control['styles'], 'styles'):
            raise ValueError('Each control rule needs at least one style.')
    return {
        'theme': theme,
        'styleConstants': read_assignments(document.get('styleConstants', []), 'styleConstants'),
        'controlStyles': controls,
        'themeResourceVariables': read_assignments(
            document.get('themeResourceVariables', []), 'themeResourceVariables'),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest='operation', required=True)
    commands.add_parser('extract', help='Read the nine presets from the exact mod source.')
    commands.add_parser('import', help='Validate a theme document and emit normalized JSON.')
    for command in commands.choices.values():
        command.add_argument('source', type=Path)
        command.add_argument('output', type=Path)
    arguments = parser.parse_args()
    try:
        if arguments.source.resolve() == arguments.output.resolve():
            raise ValueError('Choose an output file separate from the source.')
        if arguments.operation == 'extract':
            result = extract_presets(arguments.source)
        else:
            with arguments.source.open('rb') as stream:
                source_data = stream.read(MAX_INPUT_BYTES + 1)
            if len(source_data) > MAX_INPUT_BYTES:
                raise ValueError('The theme document exceeds 2 MiB.')
            result = import_rules(source_data.decode('utf-8-sig'), arguments.source.suffix.lower())
        with arguments.output.open('x', encoding='utf-8', newline='\n') as stream:
            json.dump(result, stream, indent=2, ensure_ascii=False)
            stream.write('\n')
    except (OSError, ValueError) as error:
        parser.exit(1, f'{error}\n')
    return 0


if __name__ == '__main__':
    sys.exit(main())
