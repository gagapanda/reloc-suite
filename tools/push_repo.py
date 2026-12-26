import base64, json, os, subprocess, sys, time, urllib.error, urllib.request

ROOT = r'D:\work\Virtual location\reloc-suite'
REPO = 'gagapanda/reloc-suite'
GH = r'C:\Program Files\GitHub CLI\gh.exe'
SKIP = {'dist/RelocSuite-Setup.exe', '.github/workflows/ios.yml'}

env = os.environ.copy()
for k in list(env):
    if k.startswith('GIT_CONFIG_'):
        env.pop(k, None)
token = subprocess.check_output([GH, 'auth', 'token'], text=True, env=env).strip()
api = 'https://api.github.com/repos/' + REPO

def req(method, url, data=None):
    for attempt in range(6):
        r = urllib.request.Request(url, data=json.dumps(data).encode() if data is not None else None, method=method,
            headers={'Authorization': 'Bearer ' + token, 'Accept': 'application/vnd.github+json',
                     'Content-Type': 'application/json', 'User-Agent': 'reloc-suite-push'})
        try:
            with urllib.request.urlopen(r, timeout=180) as resp:
                return json.loads(resp.read())
        except urllib.error.HTTPError as e:
            print('HTTP ERROR', method, url, e.code, e.read().decode('utf-8', 'replace')[:500]); raise
        except Exception as e:
            print('NET retry', attempt + 1, method, url, repr(e)[:160], flush=True)
            time.sleep(3 * (attempt + 1))
    raise RuntimeError('request failed after retries: ' + url)

files = subprocess.check_output(['git', '-C', ROOT, 'ls-files'], text=True, env=env).splitlines()
files = [f for f in files if f not in SKIP]
print('files', len(files))

blob_cache_path = os.path.join(ROOT, 'tools', 'blob_cache.json')
cache = json.load(open(blob_cache_path, encoding='utf-8')) if os.path.exists(blob_cache_path) else {}
entries = []
for rel in files:
    data = open(os.path.join(ROOT, rel), 'rb').read()
    key = str(len(data)) + ':' + rel
    if cache.get(rel) and cache[rel].get('size') == len(data):
        sha = cache[rel]['sha']
    else:
        sha = req('POST', api + '/git/blobs', {'content': base64.b64encode(data).decode(), 'encoding': 'base64'})['sha']
        cache[rel] = {'sha': sha, 'size': len(data)}
        json.dump(cache, open(blob_cache_path, 'w', encoding='utf-8'), indent=1)
    entries.append({'path': rel, 'mode': '100644', 'type': 'blob', 'sha': sha})
print('blobs ready', len(entries))

# Try full tree, bisect on failure
def make_tree(items):
    return req('POST', api + '/git/trees', {'tree': items})['sha']

tree_sha = make_tree(entries)
print('full tree ok', tree_sha)

# Build a commit on top of the current main, then update the ref.
ref = req('GET', api + '/git/ref/heads/main')
parent = ref['object']['sha']
commit = req('POST', api + '/git/commits', {
    'message': 'Release Reloc Suite 1.0.0: Windows console, Android app, iOS project',
    'tree': tree_sha,
    'parents': [parent],
})
print('commit', commit['sha'])
req('PATCH', api + '/git/refs/heads/main', {'sha': commit['sha'], 'force': True})
print('ref updated')
