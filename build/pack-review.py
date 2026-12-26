"""Create local review archives only. Do not run, sign or distribute an installer."""
import argparse
import hashlib
from pathlib import Path
import re
import subprocess
from zipfile import ZipFile, ZIP_DEFLATED

repo = Path(__file__).resolve().parent.parent
roots = {'.gitignore','README.md','LICENSE-Daozai.txt','重建.ps1','CHANGELOG.md'}
source_ext = {'.cs','.css','.html','.ico','.jpg','.js','.cjs','.manifest','.md','.png','.ps1','.py','.svg','.ttf','.txt','.webp','.xml'}
binary_ext = {'.ico','.jpg','.png','.ttf','.webp',''}
web = {'index.html','app.js','style.css','dock.js','robots.txt','sitemap.xml','privacy.html','license.html'}
samples = {'assets/Samples/'+i for i in ('appearance','nightlight','sound','widgets')}

def files():
    names = subprocess.check_output(['git','ls-files','--cached','--others','--exclude-standard','-z'],cwd=repo)
    src, site = {}, {}
    for name in sorted(set(names.decode('utf-8').split('\x00'))):
        if not name or not (name in roots or name.startswith(('src/','docs/','build/','tests/','assets/','tools/MirrorDock/licenses/'))):
            continue
        path = repo / name
        if ('perf-results' in path.parts or path.suffix not in source_ext and name not in samples | roots):
            continue
        if '..' in path.parts or path.is_symlink() or path.resolve()!=path or not path.is_file():
            raise ValueError('Unexpected path '+name)
        data = path.read_bytes()
        if data.startswith((b'MZ',b'PK\x03\x04')) or name in samples and not data.startswith(b'\x89PNG\r\n'):
            raise ValueError('Unexpected content '+name)
        if path.suffix not in binary_ext:
            text = data.decode('utf-8-sig')
            if re.search(r'(?i)[a-z]:[\\/]users[\\/](?!public\b)',text):
                raise ValueError('Local profile reference in '+name)
        src[name] = path
        if name.startswith('docs/'):
            rel = name[5:]
            if rel in web or (rel.startswith('assets/') and path.suffix in {'.png','.jpg','.webp','.svg','.ico'}
                               and not path.name.startswith(('dock-', 'cover-1010.', 'cover-1011.'))):
                site[rel] = path
    if not web.issubset(site) or 'src/VineDock/Settings/UpdateTransport.cs' not in src:
        raise ValueError('Incomplete review archive')
    return src, site

def pack(dest, entries):
    with ZipFile(dest,'x',compression=ZIP_DEFLATED,compresslevel=6) as z:
        for name,path in entries.items():
            z.write(path,name)
    with ZipFile(dest,'r') as z:
        if z.testzip() or z.namelist()!=list(entries) or any(z.read(n)!=p.read_bytes() for n,p in entries.items()):
            raise ValueError('Verification failed for '+dest.name)
    print(dest.name,len(entries),dest.stat().st_size,hashlib.sha256(dest.read_bytes()).hexdigest())

if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('output', type=Path)
    target = ap.parse_args().output.resolve()
    target.mkdir(parents=True, exist_ok=True)
    src, site = files()
    pack(target/'VineDock-1.0.17-返工源码审阅版.zip',src)
    pack(target/'VineDock-官网返工预览.zip',site)
