"""Cross-language checks for built-in packs. Keep contributor drafts out of the shipping matrix."""
from collections import defaultdict
import re
from unicodedata import normalize

# Existing releases must not lose a language even if its registration AND menu key disappear together.
BASELINE = {'zh-CN', 'zh-Hant', 'en-US', 'ja-JP', 'ko-KR', 'id-ID'}
PREFIX = 'Core/Resources/ChoiceLabels.zh-CN.json:'
MENU = 'language.menu.'
TECHNICAL = (
    'specialize', 'windowsPE', 'generalize', 'offlineServicing', 'auditSystem', 'auditUser',
    'oobeSystem', 'netsh wlan export profile key=clear', 'fsutil.exe behavior set disableLastAccess 1',
    r'sources\sxs', 'Disable-ComputerRestore', 'DisableWpbtExecution', 'DisableStartupSound',
    'DriverPaths', 'Set-AppLockerPolicy', 'installerPath', 'expectedSha256', 'silentArguments',
    'Shift', 'PersistentStore', '-WindowStyle Hidden', 'Administrator', 'Hidden', 'System',
    '[REDACTED]', 'Read-Host', 'UnattendLocal', '$OEM$', 'PowerShell', 'CompactOS', 'Setup.exe',
)
# Scope terminology to deployment and Start resources, not arbitrary occurrences
# of words such as "mirror" (e.g. a download mirror) or "disk".
IMAGE_TERMS = {
    'zh-CN': '镜像', 'zh-Hant': '映像', 'en-US': 'image',
    'ja-JP': 'イメージ', 'ko-KR': '이미지', 'id-ID': 'citra',
}
IMAGE_KEYS = {'text.e0458a35f06e', 'text.85dea54e4351', 'text.75629fb37adc', 'text.725aff06d913'}
FOREIGN = {
    'en-US': re.compile('[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7a3]'),
    'id-ID': re.compile('[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7a3]'),
    'ko-KR': re.compile('[\u3040-\u30ff\u3400-\u9fff]'),
}


def builtin_codes(catalog):
    return {key[len(MENU):] for key in catalog if key.startswith(MENU)}


def contract_errors(code, target, source, catalog):
    """Check rendered labels in their actual group, never compare different groups."""
    errors = []
    labels = defaultdict(dict)

    def unique(group, key, value):
        label = normalize('NFKC', value).strip().casefold()
        other = labels[group].setdefault(label, key)
        if other != key:
            errors.append(f'{code}: duplicate {group} label: {key} / {other}')

    for key, entry in catalog.items():
        if entry.get('Opaque') or key not in target:
            continue
        value, original = target[key], source[key]
        if not isinstance(value, str):
            continue  # Structural errors are reported by check_i18n.
        if key.startswith(MENU) or key == 'appearance.system':
            unique('language menu', key, value)
        if key in ('appearance.system', 'text.aa0819dfc4d8', 'text.a6b75d068032'):
            unique('theme menu', key, value)
        if key in ('power.timeout.keep', 'v169.calendar.solar', 'v169.calendar.simplified', 'v169.calendar.traditional'):
            unique('taskbar calendar', key, value)
        if key in ('power.timeout.keep', 'v169.center.on', 'v169.center.off'):
            unique('notification center', key, value)
        if code in FOREIGN and FOREIGN[code].search(value):
            errors.append(f'{code}: unexpected untranslated script: {key}')
        if '�' in value or '⁇' in value or value.count('|') != original.count('|'):
            errors.append(f'{code}: invalid character or separator: {key}')
        if key in IMAGE_KEYS and code in IMAGE_TERMS and IMAGE_TERMS[code] not in value.casefold():
            errors.append(f'{code}: missing image term: {key}')
        if code == 'en-US':
            if ('镜像' in original or '映像' in original) and re.search(r'\bmirrors?\b', value, re.I):
                errors.append(f'{code}: mirror used for deployment image: {key}')
            if '磁贴' in original and not re.search(r'\btiles?\b', value, re.I):
                errors.append(f'{code}: missing Start tile term: {key}')
            if '应答' in original and re.search(r'\bresponse\b', value, re.I):
                errors.append(f'{code}: expected answer file terminology: {key}')
            if '卸载' in original and re.search(r'\bunmount\w*\b', value, re.I):
                errors.append(f'{code}: expected uninstall terminology: {key}')
        for context in entry['Contexts']:
            if not context.startswith(PREFIX):
                continue
            group = context[len(PREFIX):].split('/', 1)[0]
            unique(group, key, value)
            if group == 'TimeOffset' and (')' not in value or value.partition(')')[0] != original.partition(')')[0]):
                errors.append(f'{code}: UTC offset changed: {key}')
        for token in TECHNICAL:
            if token in original and token not in value:
                errors.append(f'{code}: missing {token} in {key}')
        if '匹配项：' in original:
            ids = original.partition('匹配项：')[2].strip().rstrip('。').split('；')
            if any(identifier not in value for identifier in ids):
                errors.append(f'{code}: missing package identifier: {key}')
    return errors
