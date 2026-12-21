import json, io

BS = chr(92)
L = BS + BS      # regex escape for a literal backslash
S = BS + 's'     # whitespace class
D = BS + '.'     # literal dot
W = BS + 'b'     # word boundary

p = 'src/LogHunter.Core/Resources/rules.json'
data = json.load(io.open(p, encoding='utf-8'))
rules = {r['id']: r for r in data['rules']}


def setpc(rid, idx, regex):
    r = rules[rid]
    r.pop('messageRegex', None)
    r['propertyConditions'] = [{'index': idx, 'regex': regex}]


setpc('LH-P004', 1,
      '(?i)(' + L + 'Temp' + L + '|' + L + 'AppData' + L + '|' + L + 'Users' + L + 'Public' + L + '|' +
      L + 'ProgramData' + L + '|' + L + 'Windows' + L + 'Tasks' + L + '|powershell|cmd' + D + 'exe|wscript|cscript|mshta|rundll32|regsvr32)')

setpc('LH-P005', 8,
      '(?i)(-enc(odedcommand)?' + S + '|-w(indowstyle)?' + S + '+hidden|downloadstring|invoke-expression|' + W + 'iex' + W +
      '|certutil(' + D + 'exe)?' + S + '+.*-(urlcache|decode)|bitsadmin(' + D + 'exe)?' + S + '+/transfer|mshta(' + D + 'exe)?' +
      S + '+https?://|regsvr32(' + D + 'exe)?' + S + '+.*scrobj)')

setpc('LH-P006', 2,
      '(?i)(FromBase64String|-EncodedCommand|Invoke-Expression|DownloadString|Net' + D + 'WebClient|Start-BitsTransfer|-WindowStyle' +
      S + '+Hidden|-w' + S + '+hidden)')

setpc('LH-P017', 2,
      '(?i)(mimikatz|sekurlsa|lsass|ntdsutil|vaultcmd|cmdkey|sam' + S + '+dump|reg' + S + '+save' + S + '+hklm' + L + 'sam)')

setpc('LH-P020', 5,
      '(?i)^' + S + '*(' + L + 'Users' + L + '[^' + L + ']+' + L + '(AppData|Downloads|Desktop|Temp|Music|Videos)' + L + '|' +
      L + 'Windows' + L + 'Temp' + L + '|' + L + 'Users' + L + 'Public' + L + '|' + L + 'ProgramData' + L + ')')

rules['LH-P008']['messageRegex'] = ('(?i)(powershell|cmd' + D + 'exe|wscript|cscript|mshta|rundll32|' + L + 'Temp' + L + '|' +
                                   L + 'AppData' + L + '|' + L + 'ProgramData' + L + '|Users' + L + 'Public)')

json.dump(data, io.open(p, 'w', encoding='utf-8'), indent=2, ensure_ascii=False)
print('patched', len(data['rules']), 'rules')
