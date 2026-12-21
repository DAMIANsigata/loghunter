"""Development helper: inserts realistic demo findings/investigations into a LogHunter test database
so that marketing screenshots show a populated Pro edition. Never run against a real user database."""
import json
import sqlite3
import sys
import uuid
from datetime import datetime, timedelta, timezone

db_path = sys.argv[1] if len(sys.argv) > 1 else r'C:\LogHunter\_testdata\app\loghunter.db'
data_dir = sys.argv[2] if len(sys.argv) > 2 else r'C:\LogHunter\_testdata\app'

now = datetime.now(timezone.utc)


def iso(dt):
    return dt.strftime('%Y-%m-%dT%H:%M:%S.') + f'{dt.microsecond // 1000:03d}Z'


db = sqlite3.connect(db_path)
cur = db.cursor()

demo = [
    dict(rule_id='LH-C001', rule_name='Successful logon after repeated failures', kind='correlation', severity=3, category='Correlation',
         title='Successful logon after repeated failures: alice', group='alice', count=6,
         description='An account failed to log on at least five times and then logged on successfully within 15 minutes. This can be a legitimate user finally typing the right password, or a successful brute-force attempt.',
         recommendation="Confirm the successful logon source address and logon type. If they differ from the user's normal pattern, reset the password and review remote access.",
         mitre=['T1110'], offset_h=3.2, fp='demo-c001-alice'),
    dict(rule_id='LH-C010', rule_name='Failed logons and then a successful logon from the same address', kind='correlation', severity=3, category='Correlation',
         title='Failed logons and then a successful logon from the same address: 203.0.113.47', group='203.0.113.47', count=9,
         description='Three or more failed logons came from one IP address, followed by a successful logon from the same address within 20 minutes.',
         recommendation='Verify the account that logged on and whether the address is known. If the address is external, consider blocking it.',
         mitre=['T1110', 'T1078'], offset_h=3.1, fp='demo-c010-ip'),
    dict(rule_id='LH-C002', rule_name='New account added to a privileged group', kind='correlation', severity=3, category='Correlation',
         title='New account added to a privileged group: svc_backup', group='svc_backup', count=3,
         description='A user account was created and the same account was added to a security-enabled group within 30 minutes. This is a common way to establish lasting access.',
         recommendation='Confirm both actions were authorised. Check which group was joined (Administrators, Remote Desktop Users, etc.) and whether the account is still needed.',
         mitre=['T1136.001', 'T1098'], offset_h=27, fp='demo-c002-svc'),
    dict(rule_id='LH-C003', rule_name='Audit log cleared and a service installed', kind='correlation', severity=3, category='Correlation',
         title='Audit log cleared and a service installed', group=None, count=2,
         description='The Security audit log was cleared and a new service was installed shortly afterwards. Clearing logs before installing persistence is a pattern worth checking.',
         recommendation='Review the new service binary path and account, and confirm who cleared the audit log.',
         mitre=['T1070.001', 'T1543.003'], offset_h=27.1, fp='demo-c003-audit'),
    dict(rule_id='LH-P003', rule_name='Remote logon failures', kind='rule', severity=3, category='Authentication',
         title='Remote logon failures from 203.0.113.47', group='203.0.113.47', count=14,
         description='Five or more failed remote (RDP or network) logons from the same source address within ten minutes. This is a common sign of an RDP brute-force attempt.',
         recommendation='Check Remote Desktop exposure, review the source address and consider restricting RDP with a firewall rule or VPN.',
         mitre=['T1110', 'T1021.001'], offset_h=3.15, fp='demo-p003-rdp'),
    dict(rule_id='LH-P004', rule_name='Service installed from an unusual location', kind='rule', severity=3, category='Persistence',
         title='Service installed from an unusual location', group=None, count=1,
         description='A new service was installed whose binary path points to a temporary or user-writable folder, or to a script interpreter. This is a common persistence technique.',
         recommendation='Inspect the service binary path and account, verify the file exists and is signed, and remove the service if it is not recognised.',
         mitre=['T1543.003'], offset_h=27.2, fp='demo-p004-svc'),
]

scan_id = 'demo-seed'

existing = {r[0] for r in cur.execute('select fingerprint from findings')}
for d in demo:
    if d['fp'] in existing:
        continue
    seen = now - timedelta(hours=d['offset_h'])
    first = seen - timedelta(minutes=8)
    evidence = []
    event_ids = [4625, 4625, 4625, 4624] if d['rule_id'].startswith('LH-C') else [4625, 4625]
    for i, eid in enumerate(event_ids):
        evidence.append({
            'channel': 'Security',
            'recordId': 400000 + i + d['severity'] * 1000 + d['count'] * 7,
            'eventId': eid,
            'timeUtc': iso(first + timedelta(minutes=i * 2)),
            'snippet': ('An account failed to log on. Subject: SYSTEM  Account Name: alice  Source Network Address: 203.0.113.47  Logon Type: 10'
                        if eid == 4625 else
                        'An account was successfully logged on. Account Name: alice  Source Network Address: 203.0.113.47  Logon Type: 10')
        })
    cur.execute('''INSERT INTO findings(scan_id, kind, rule_id, rule_name, severity, category, title, description, recommendation, mitre_json,
                   first_seen_utc, last_seen_utc, event_count, group_key, evidence_json, investigation_id, acknowledged, created_utc, fingerprint)
                   VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)''',
                (scan_id, d['kind'], d['rule_id'], d['rule_name'], d['severity'], d['category'], d['title'], d['description'],
                 d['recommendation'], json.dumps(d['mitre']), iso(first), iso(seen), d['count'], d['group'], json.dumps(evidence), None, 0, iso(seen), d['fp']))

# Investigation with linked findings
inv_id = 'INV-20261221-DEMO01'
row = cur.execute('select id from investigations where id = ?', (inv_id,)).fetchone()
if not row:
    cur.execute('insert into investigations(id, title, status, severity, notes, created_utc, updated_utc) values (?,?,?,?,?,?,?)',
                (inv_id, 'Suspicious RDP activity on FIN-PC-014', 'In review', 3,
                 '203.0.113.47 failed 14 RDP logons in 10 minutes and then logged on successfully as alice at 18:42.\n\n'
                 'Next steps:\n- Confirm with alice whether the remote logon was expected.\n'
                 '- Check the RDP exposure of FIN-PC-014 (port 3389 forwarded?).\n'
                 '- If unexpected: reset the password, review MFA and consider allow-listing the source address.',
                 iso(now - timedelta(hours=2)), iso(now - timedelta(hours=1))))
for fp in ('demo-c001-alice', 'demo-c010-ip', 'demo-p003-rdp'):
    fid = cur.execute('select id from findings where fingerprint = ?', (fp,)).fetchone()
    if fid:
        cur.execute('update findings set investigation_id = ? where id = ?', (inv_id, fid[0]))
        cur.execute('insert or ignore into investigation_findings(investigation_id, finding_id, added_utc) values (?,?,?)', (inv_id, fid[0], iso(now - timedelta(hours=1))))

db.commit()
cur.execute('select count(*) from findings')
print('findings after seeding:', cur.fetchone()[0])

# custom rule demo file
custom = {
    'schemaVersion': 1,
    'rules': [{
        'id': 'CUSTOM-7C4E1A2B',
        'name': 'Service installed with PowerShell in the path',
        'description': 'A new service was installed whose binary path uses PowerShell. Legitimate installers sometimes do this, but it is also a common persistence trick.',
        'severity': 'High', 'category': 'Custom', 'edition': 'Pro', 'source': 'custom',
        'channels': ['System'], 'eventIds': [7045],
        'propertyConditions': [{'index': 1, 'regex': '(?i)powershell'}],
        'aggregation': {'threshold': 1, 'windowMinutes': 0},
        'mitre': ['T1543.003'], 'recommendation': 'Read the service image path and confirm the script is the one you expect.',
        'titleTemplate': 'Service installed with PowerShell in the path', 'tags': ['service'], 'enabled': True
    }]
}
with open(data_dir + r'\custom-rules.json', 'w', encoding='utf-8') as f:
    json.dump(custom, f, indent=2)
print('custom rule written to', data_dir + r'\custom-rules.json')
db.close()
