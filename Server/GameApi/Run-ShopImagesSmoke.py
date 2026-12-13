"""HTTP checks in a disposable PostgreSQL schema and separate image directory.

Uses only the existing local DB credentials. Never changes live shop/member data.
Run after building: python Server/GameApi/Run-ShopImagesSmoke.py
"""
import hashlib
from concurrent.futures import ThreadPoolExecutor
import secrets as random_secrets
import json
import os
from pathlib import Path
import shutil
import struct
import subprocess
import time
import uuid
import zlib

import psycopg
from psycopg import sql
import requests
from bs4 import BeautifulSoup

ROOT = Path(__file__).resolve().parents[2]
run = uuid.uuid4().hex[:12]
schema = 'shop_images_test_' + run
out = ROOT / 'Logs' / 'ShopImages' / run
out.mkdir(parents=True)
base = 'http://127.0.0.1:5083'
secrets = json.loads((Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets/MagicCushion-Local-GameApi/secrets.json').read_text(encoding='utf-8-sig'))
connection = secrets.get('ConnectionStrings:GameDb') or secrets['ConnectionStrings']['GameDb']
parts = {k.strip().lower(): v for k, v in (p.split('=', 1) for p in connection.split(';') if '=' in p)}
assert parts['host'] in ('localhost', '127.0.0.1'), 'Local database only'
db = psycopg.connect(host=parts['host'], port=parts.get('port', 5432), dbname=parts['database'], user=parts['username'], password=parts['password'], autocommit=True)
checks = []
process = None


def check(ok, label):
    assert ok, label
    checks.append(label)
    print('PASS:', label, flush=True)


def form(session, path):
    response = session.get(base + path, timeout=30)
    response.raise_for_status()
    soup = BeautifulSoup(response.text, 'html.parser')
    target = soup.select_one('#shop-edit-form') or soup.select_one('input[name="LoginId"]').find_parent('form')
    values = {}
    for field in target.select('input[name],textarea[name],select[name]'):
        name = field['name']
        if field.get('type') in ('file', 'submit'):
            continue
        if field.get('type') in ('checkbox', 'radio') and not field.has_attr('checked'):
            continue
        if field.name == 'textarea':
            values[name] = field.text
        elif field.name == 'select':
            selected = field.select_one('option[selected]') or field.select_one('option')
            values[name] = selected.get('value', selected.text)
        else:
            values[name] = field.get('value', '')
    return response, soup, values


def login(name):
    session = requests.Session()
    _, _, fields = form(session, '/admin/login')
    fields['LoginId'] = name
    result = session.post(base + '/admin/login', data=fields, timeout=30, allow_redirects=False)
    check(result.status_code == 302, name + ' login')
    return session


try:
    db.execute(sql.SQL('CREATE SCHEMA {}').format(sql.Identifier(schema)))
    env = os.environ.copy()
    env.update(Social__Origin=base, Social__google__ClientId='local-fixture',
               Social__google__ClientSecret='fixture-only', Social__naver__ClientId='')
    env.update(ASPNETCORE_ENVIRONMENT='Development', ConnectionStrings__GameDb=connection.rstrip(';') + ';Search Path=' + schema,
               ShopImages__UploadDirectory=str(out / 'uploads'))
    shutil.copytree(ROOT / 'Server/GameApi/wwwroot', out / 'wwwroot')
    binary = ROOT / 'Server/GameApi/bin/ShopImageReview/GameApi.dll'
    with (out / 'server.log').open('w', encoding='utf-8') as log:
        process = subprocess.Popen(['dotnet', str(binary), '--urls', base, '--contentRoot', str(out)], cwd=out, env=env, stdout=log, stderr=log, creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
        for _ in range(90):
            if process.poll() is not None:
                raise AssertionError('Test server stopped; see isolated server.log')
            try:
                if requests.get(base + '/health', timeout=2).ok:
                    break
            except requests.RequestException:
                pass
            time.sleep(1)
        else:
            raise AssertionError('Test server did not start')
        db.execute(sql.SQL('SET search_path TO {}').format(sql.Identifier(schema)))
        check(requests.get(base+'/api/social/providers',timeout=5).json()=={'Google':True,'Naver':False},
              'Only configured providers visible')
        check(requests.post(base+'/api/me/social/google/begin',timeout=5).status_code==401,
              'Linking requires a player session')
        check(requests.post(base+'/api/social/naver/begin',timeout=5).status_code==503,
              'Unconfigured login blocked')
        check(requests.post(base+'/api/social/finish',json={'Ticket':'unknown','Code':'12345678'},timeout=5).status_code==400,
              'Unknown verification rejected')
        check(requests.get(base+'/api/social/google/callback?state=invalid&code=unused',timeout=5).status_code==400,
              'Unknown browser state rejected')
        credentials = {'LoginId': 'kit_' + run, 'Password': 'Test-' + uuid.uuid4().hex}
        account = requests.post(base + '/api/auth/register', json=credentials, timeout=20)
        account.raise_for_status()
        headers = {'Authorization': 'Bearer ' + account.json()['AccessToken']}
        inventory = requests.get(base + '/api/me/inventory', headers=headers, timeout=10).json()['Products']
        gear = {p['Kind']: p for p in inventory}
        check(len(inventory) == 3 and all(p['Owned'] and p['Equipped'] for p in inventory), 'Three starter products owned and equipped')
        check(any(e['Code'] == '기본' and e['Asset'].endswith('/Student/Neutral') for e in gear['Character']['Emotions']), 'Student avatar')
        check(gear['MessagePack']['Name'] == '기본형' and gear['MessagePack']['Messages'], 'Basic chat pack')
        check(gear['Cue']['Visual'].endswith('/WalnutHeritage') and gear['Cue']['CueAbility'], 'Walnut Heritage cue')
        check(not db.execute('SELECT 1 FROM shop_purchases WHERE user_id=%s', (account.json()['UserId'],)).fetchone(), 'No starter purchase charged')
        for slot, item in gear.items():
            response = requests.post(base + '/api/me/equipment', headers=headers, timeout=10,
                                     json={'Slot': slot, 'ProductId': item['Id'], 'Equipped': False})
            response.raise_for_status()
        login_reply = requests.post(base + '/api/auth/login', json=credentials, timeout=20)
        login_reply.raise_for_status()
        headers = {'Authorization': 'Bearer ' + login_reply.json()['AccessToken']}
        items = requests.get(base + '/api/me/inventory', headers=headers, timeout=10).json()['Products']
        check(len(items) == 3 and not any(p['Equipped'] for p in items), 'Login respects unequipped starter items')
        refresh = login_reply.json()['RefreshToken']
        for _ in range(2):
            rotated = requests.post(base + '/api/auth/refresh', json={'RefreshToken': refresh}, timeout=10)
            rotated.raise_for_status()
            check(rotated.json()['UserId'] == account.json()['UserId'] and rotated.json()['RefreshToken'] != refresh,
                  'Auto-login rotates session without changing player')
            refresh = rotated.json()['RefreshToken']
        secret = random_secrets.token_hex(32)
        def guest(create):
            return requests.post(base + '/api/auth/guest', json={'Secret': secret, 'Create': create}, timeout=20)
        check(guest(False).status_code == 401, 'Resume never creates an unknown guest')
        with ThreadPoolExecutor(max_workers=2) as pool:
            replies = list(pool.map(guest, [True, True]))
        for reply in replies:
            reply.raise_for_status()
        guest_id = replies[0].json()['UserId']
        check(guest_id == replies[1].json()['UserId'] != account.json()['UserId'], 'Concurrent guest requests reuse one user')
        resumed = guest(False).json()
        check(resumed['UserId'] == guest_id, 'Resume the same guest')
        headers = {'Authorization': 'Bearer ' + resumed['AccessToken']}
        report = dict(Installation=uuid.uuid4().hex,Platform='Android',Manufacturer='Samsung',Model='SM-M205N',
                      OS='Android 10',Version='0.1.66',Build='1',Width=2340,Height=1080,Memory=4096,GPU='Mali',Graphics='OpenGL ES 3')
        def pulse(auth, payload=report):
            return requests.post(base+'/api/me/device',headers=auth,json=payload,timeout=10).status_code
        check(pulse({})==401 and pulse(headers,dict(report,Installation='bad'))==400,'Device data requires login and valid fields')
        check(pulse(headers)==204 and pulse(headers)==204,'Repeated device ping')
        guest_items = requests.get(base + '/api/me/inventory', headers=headers, timeout=10).json()['Products']
        check(len(guest_items) == 3 and all(p['Equipped'] and p['Id'] == gear[p['Kind']]['Id'] for p in guest_items), 'Same starter kit for guest')
        row = db.execute('SELECT signup_method,nickname,subject FROM users JOIN account_identities ON user_id=id WHERE id=%s', (guest_id,)).fetchone()
        check(row[0] == 'guest' and row[1].startswith('당구초보') and row[2].lower() != secret, 'Guest identity stored separately')
        check(db.execute('SELECT signup_method FROM users WHERE id=%s', (account.json()['UserId'],)).fetchone()[0] == 'password', 'Password login retained')
        db.execute('UPDATE wallets SET coin=123456,jem=42 WHERE user_id=%s', (guest_id,))
        db.execute('UPDATE user_stats SET ball_3_win=9,ball_4_lose=3 WHERE user_id=%s', (guest_id,))
        def sync(entries, auth):
            res = requests.post(base + '/api/me/stages/sync', headers=auth, json={'Entries':entries,'Full':True},timeout=10)
            res.raise_for_status()
            return sorted(res.json()['Entries'], key=lambda e:e['Key'])
        stages = sync([dict(Key=k,Best=b,Spent=s,Revision=0) for k,b,s in
                       [('Normal.stage-reference-slot01',5,0),('Training.test-slot01',0,4)]],headers)
        check(len(stages)==2 and not sync([],{'Authorization':'Bearer '+rotated.json()['AccessToken']}),'Progress isolated by player')
        def link(data):
            return requests.post(base + '/api/auth/guest/link', headers=headers, json=data,timeout=10)
        direct = dict(credentials,LoginId='linked_'+run)
        check(link(dict(credentials,Secret=secret)).status_code==409 and
              link(dict(direct,Secret='0'*64)).status_code==403, 'Duplicate login and wrong guest secret rejected')
        linked = link(dict(direct,Secret=secret))
        linked.raise_for_status()
        check(linked.json()['UserId']==guest_id and guest(True).status_code==409,'Link preserves user and retires guest secret')
        restored = requests.post(base + '/api/auth/login',json=direct,timeout=10).json()
        device = {'Authorization':'Bearer '+restored['AccessToken']}
        check(restored['UserId']==guest_id and sync([],device)==stages,'Fresh device restores both courses')
        check(pulse(device,dict(report,Installation=uuid.uuid4().hex,Model='Tab'))==204,'Second installation')
        check(sync([dict(stages[1],Spent=5)],device)[1]['Spent']==5 and sync(stages,headers)[1]['Spent']==5,'Stale progress ignored')
        check(db.execute('SELECT nickname,coin,jem,ball_3_win,ball_4_lose FROM users JOIN wallets ON users.id=wallets.user_id JOIN user_stats ON users.id=user_stats.user_id WHERE users.id=%s',(guest_id,)).fetchone()==(row[1],123456,42,9,3)
              and requests.get(base+'/api/me/inventory',headers=device,timeout=10).json()['Products']==guest_items,
              'Link retained nickname, wallet, match stats and equipment')
        check(db.execute('SELECT count(*) FROM member_access WHERE user_id=%s',(account.json()['UserId'],)).fetchone()[0]==2,
              'Transparent token rotations do not create visits')
        resumed_login=requests.post(base+'/api/auth/refresh',headers={'X-Game-Restore':'1'},json={'RefreshToken':restored['RefreshToken']},timeout=10).json()
        active={'Authorization':'Bearer '+resumed_login['AccessToken']}
        check(pulse(active)==204,'Automatic login reports the original installation')
        owner = login('image_test_owner')
        def member_tab(tab):
            response=owner.get(base+'/admin/members/'+guest_id+'?tab='+tab,timeout=10)
            response.raise_for_status()
            check(secret not in response.text and report['Installation'] not in response.text,'No private keys in '+tab)
            return BeautifulSoup(response.text,'html.parser')
        summary=member_tab('profile')
        check('자동 로그인' in summary.text and 'SM-M205N' in summary.text and '접속 중' in summary.text,'Member summary shows recent device')
        links=member_tab('links')
        check('사용 종료' in links.text and '직접 입력 연동' in links.text and '게스트 가입' in links.text,'Guest account conversion history')
        logged=member_tab('access')
        check(len(logged.select('details.access-device'))==2 and '2340 × 1080 (13:6)' in logged.text and 'OpenGL ES 3' in logged.text,'Two devices grouped with specs')
        check('자동 로그인' in logged.text and '기기 미확인' in logged.text,'Login history includes automatic and legacy sessions')
        db.execute("UPDATE member_access SET last_seen=last_seen-interval '151 seconds',started_at=started_at-interval '151 seconds' WHERE user_id=%s",(guest_id,))
        check(not member_tab('access').select('details .access-live'),'Stale heartbeat expires')
        check(pulse(active)==204 and len(member_tab('access').select('details .access-live'))==1,'Heartbeat restores online state')
        requests.post(base+'/api/auth/logout',headers=active,timeout=10).raise_for_status()
        check(not member_tab('access').select('details .access-live'),'Revocation clears online status')
        db.execute("""INSERT INTO member_access(user_id,session_id,method,automatic)
                      SELECT %s,gen_random_uuid(),'password',false FROM generate_series(1,30)""",(guest_id,))
        check(len(member_tab('access').select('tbody tr'))==30 and '자동 로그인' in member_tab('access&page=2').text,
              'Login history paginates after 30 sessions')
        db.execute('UPDATE users SET disabled=true WHERE id=%s', (guest_id,))
        check(guest(True).status_code == 403, 'Blocked guest cannot register again with the same key')
        msg_route = '/admin/charts/shop/edit?kind=MessagePack'
        _, _, msg = form(owner, msg_route)
        msg.update({'Input.Name': '테스트 묶음', 'Input.Personality': '기본형', 'Input.Price': '1', 'Input.Messages': '기존 문구'})
        check(owner.post(base + msg_route, data=msg, allow_redirects=False).status_code == 302, 'Create message pack')
        missing = '/shop-images/uploads/' + 'a' * 64 + '.png'
        db.execute('INSERT INTO shop_content_assets(asset_key) VALUES(%s)', (missing,))
        mid = db.execute("UPDATE shop_products SET thumbnail=%s WHERE kind='MessagePack' AND name='테스트 묶음' RETURNING id", (missing,)).fetchone()[0]
        msg_edit = f'/admin/charts/shop/edit/{mid}'
        _, _, msg = form(owner, msg_edit)
        msg['Input.Messages'] = '수정 문구'
        invalid = {**msg, 'Input.Thumbnail': missing.replace('a' * 64, 'b' * 64)}
        rejected_msg = BeautifulSoup(owner.post(base + msg_edit, data=invalid).text, 'html.parser')
        check('이미지 파일을 찾을 수 없습니다' in rejected_msg.get_text(), 'Reject changed missing image')
        check(owner.post(base + msg_edit, data=msg, allow_redirects=False).status_code == 302, 'Allow edits with unchanged missing image')
        check(db.execute('SELECT thumbnail,message FROM shop_products JOIN shop_messages ON product_id=id WHERE id=%s', (mid,)).fetchone() == (missing, '수정 문구'), 'Preserve original image key and update text')
        # Development-only fixture roles stay inside the disposable schema.
        for name, role in [('image_test_operator', 'Operator'), ('image_test_viewer', 'Viewer')]:
            db.execute('INSERT INTO admin_users(id,login_id,normalized_login,password_hash,role,development_only) VALUES(%s,%s,%s,\'\',%s,true)', (uuid.uuid4(), name, name.upper(), role))
        operator = login('image_test_operator')
        viewer = login('image_test_viewer')
        route = '/admin/charts/shop/edit?kind=GemPack'
        check(requests.get(base + route, allow_redirects=False).status_code == 302, 'Anonymous edit denied')
        check(viewer.get(base + route, allow_redirects=False).status_code == 403, 'Viewer edit denied')
        response, soup, fields = form(owner, route)
        options = soup.select('.shop-image-option input')
        check(len([o for o in options if 'ShopCurrencyPacks20261126/GemPack' in o['value']]) == 5, 'Five gem pack images selectable')
        check(len([o for o in options if 'ShopCurrencyPacks20261126/CoinPack' in o['value']]) == 5, 'Five coin pack images selectable')
        check('multipart/form-data' in response.text and soup.select_one('input[type="file"]'), 'PNG upload control')
        check("script-src 'self'" in response.headers['Content-Security-Policy'] and "blob:" in response.headers['Content-Security-Policy'], 'Scoped local preview CSP')
        check(requests.get(base + '/admin-assets/shop-images.js').ok, 'External preview script served')
        pack = 'Gameplay/ShopCurrencyPacks20261126/GemPack03'
        asset = ROOT / ('Assets/Resources/' + pack + '.png')
        image = asset.read_bytes()
        preview = requests.get(base + '/shop-images/builtin/' + pack)
        check(preview.status_code == 200 and preview.content == image and preview.headers['Content-Type'].startswith('image/png'), 'Generated image served byte-for-byte')
        fields.update({'Input.Name': '이미지 선택 검사', 'Input.Amount': '100', 'Input.Bonus': '10', 'Input.Visible': 'true', 'Input.Purchasable': 'false', 'SelectedImage': pack})
        check(owner.post(base + route, data={k: v for k, v in fields.items() if k != '__RequestVerificationToken'}, allow_redirects=False).status_code == 400, 'CSRF token required')
        check(viewer.post(base + route, data=fields, allow_redirects=False).status_code in (400, 403), 'Viewer write denied')
        result = owner.post(base + route, data=fields, allow_redirects=False)
        check(result.status_code == 302, 'Save selected built-in image')
        product, key, revision = db.execute("SELECT id,thumbnail,revision FROM shop_products WHERE name='이미지 선택 검사'").fetchone()
        check(key == pack, 'Selected image persisted')
        edit = '/admin/charts/shop/edit/' + str(product)
        response, soup, fields = form(owner, edit)
        check(soup.select_one('#shop-image-preview')['src'].endswith(pack), 'Persisted image preview')
        _, _, operator_fields = form(operator, edit)
        upload = operator.post(base + edit, data=operator_fields, files={'ImageFile': ('custom.png', image, 'image/png')}, allow_redirects=False)
        check(upload.status_code == 302, 'Operator uploads image')
        key, revision = db.execute('SELECT thumbnail,revision FROM shop_products WHERE id=%s', (product,)).fetchone()
        expected = '/shop-images/uploads/' + hashlib.sha256(image).hexdigest() + '.png'
        check(key == expected, 'Uploaded image stored as immutable relative URL')
        check(requests.get(base + key).content == image, 'Public game image endpoint returns upload')
        check(db.execute('SELECT content_hash,width,height,content_type FROM shop_content_assets WHERE asset_key=%s', (key,)).fetchone() == (hashlib.sha256(image).hexdigest(), 1254, 1254, 'image/png'), 'Upload metadata persisted')
        check('shop-product-thumb' in owner.get(base + '/admin/charts/shop?kind=GemPack').text, 'Catalog thumbnail displayed')
        response, soup, current = form(owner, edit)
        check(any(o['value'] == key for o in soup.select('.shop-image-option input')), 'Upload available for reuse')
        again = owner.post(base + edit, data=current, files={'ImageFile': ('same.png', image, 'image/png')}, allow_redirects=False)
        check(again.status_code == 302 and len(list((out / 'uploads').glob('*.png'))) == 1, 'Identical upload deduplicated')
        conflict = owner.post(base + edit, data=current, allow_redirects=False)
        check(conflict.status_code == 409, 'Stale product revision rejected')
        _, _, fields = form(owner, edit)
        snapshot = db.execute('SELECT thumbnail,revision FROM shop_products WHERE id=%s', (product,)).fetchone()
        for label, payload in [('HTML disguised as PNG', b'<script>alert(1)</script>'), ('Truncated PNG', image[:100]), ('Corrupt PNG chunk', image[:100] + bytes([image[100] ^ 1]) + image[101:])]:
            rejected = owner.post(base + edit, data=fields, files={'ImageFile': ('bad.png', payload, 'image/png')})
            check(rejected.status_code == 200 and 'validation-summary-errors' in rejected.text, label + ' rejected')
            check(db.execute('SELECT thumbnail,revision FROM shop_products WHERE id=%s', (product,)).fetchone() == snapshot, label + ' preserves product')
        oversized = bytearray(image)
        oversized[16:20] = struct.pack('>I', 5000)
        oversized[29:33] = struct.pack('>I', zlib.crc32(oversized[12:29]))
        rejected = owner.post(base + edit, data=fields, files={'ImageFile': ('huge.png', bytes(oversized), 'image/png')})
        check('4096' in rejected.text and 'validation-summary-errors' in rejected.text, 'Excessive dimensions rejected')
        invalid = dict(fields, **{'Input.Amount': '-1'})
        rejected = owner.post(base + edit, data=invalid, files={'ImageFile': ('new.png', (ROOT / 'Assets/Resources/Gameplay/ShopCurrencyPacks20261126/CoinPack01.png').read_bytes(), 'image/png')})
        check('validation-summary-errors' in rejected.text and len(list((out / 'uploads').glob('*.png'))) == 1, 'Invalid form does not publish upload')
        fields['SelectedImage'] = 'Gameplay/not-a-real-image'
        check('validation-summary-errors' in owner.post(base + edit, data=fields).text, 'Unknown picker key rejected')
        fields['SelectedImage'] = '__clear'
        cleared = owner.post(base + edit, data=fields, allow_redirects=False)
        check(cleared.status_code == 302 and db.execute('SELECT thumbnail FROM shop_products WHERE id=%s', (product,)).fetchone()[0] is None, 'Representative image can be removed')
        check(requests.get(base + key).status_code == 200, 'Removing reference preserves reusable image')
        for invalid_path in ['/shop-images/uploads/not-a-hash.png', '/shop-images/builtin/not-real', '/shop-images/builtin/..%2f..%2fappsettings']:
            check(requests.get(base + invalid_path).status_code == 404, 'Unregistered path denied: ' + invalid_path)
        dashboard = owner.get(base + '/admin')
        check("script-src 'none'" in dashboard.headers['Content-Security-Policy'], 'Other admin pages retain strict CSP')
        check(db.execute("SELECT count(*) FROM admin_audit_logs WHERE action IN ('ShopProductAdded','ShopProductUpdated') AND target=%s", ('ShopProduct/' + str(product),)).fetchone()[0] == 4, 'Successful changes audited; rejected changes excluded')
        result = {'passed': True, 'checks': len(checks), 'schema': schema, 'liveDataChanged': False}
        (out / 'result.json').write_text(json.dumps(result, indent=2), encoding='utf-8')
        print(json.dumps(result), flush=True)
finally:
    if process is not None:
        process.terminate()
        try:
            process.wait(timeout=15)
        except subprocess.TimeoutExpired:
            process.kill()
            process.wait()
    # This exact schema was created above solely for this run.
    db.execute('SET search_path TO public')
    db.execute(sql.SQL('DROP SCHEMA IF EXISTS {} CASCADE').format(sql.Identifier(schema)))
    db.close()
