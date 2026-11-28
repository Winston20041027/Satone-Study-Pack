"""Build core by default; use --component voice/asr/companion explicitly for dependencies."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import zipfile

def sha(path):
    h=hashlib.sha256()
    with path.open('rb') as stream:
        for chunk in iter(lambda:stream.read(8*1024**2),b''):h.update(chunk)
    return h.hexdigest()

def tree(root, target):
    if not root.is_dir():raise FileNotFoundError(root)
    excluded={'__pycache__','.git','logs','output','TEMP','.pytest_cache','tests','personal','.cache'}
    for f in sorted(root.rglob('*')):
        rel=f.relative_to(root)
        if f.is_file() and not f.is_symlink() and not any(p in excluded for p in rel.parts) and f.suffix not in {'.pyc','.log'}:
            yield f,target+'/'+rel.as_posix()

def entries_for(kind, game, pack, lock):
    if kind=='core':
        names=subprocess.check_output(['git','ls-files','--cached','--others','--exclude-standard','-z'],cwd=pack).decode().split('\0')
        for name in names:
            if not name or not (pack/name).is_file():continue
            if any(p in {'personal','__pycache__','.git','offline','dist'} for p in Path(name).parts) or ('Probe' in name and name.endswith('.dll')):
                raise ValueError('Unexpected distribution source: '+name)
            yield pack/name,name
        for key in ['aichat','bepinex','window']:
            item=lock['downloads'][key];f=game/'ModIntegration/PackBuildCache'/item['file']
            if sha(f)!=item['sha256']:raise ValueError('Core dependency hash mismatch: '+f.name)
            yield f,'offline/dependencies/'+f.name
    elif kind=='voice':
        folder=lock['environments']['voice']['runtime_folder'];root=game/'AIChatMod-Voice'/folder
        for name in ['runtime','GPT_SoVITS','tools']:yield from tree(root/name,folder+'/'+name)
        for name in ['api.py','api_v2.py','config.py','LICENSE','requirements.txt']:yield root/name,folder+'/'+name
    elif kind=='asr':
        folder=lock['environments']['asr']['model_folder']
        yield from tree(game/'AIChatMod-Voice/models'/folder,'models/'+folder)
    elif kind=='companion':yield from tree(game/'SatoneStudyPack-Companion/runtime','runtime')

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('game',type=Path);parser.add_argument('output',type=Path)
    parser.add_argument('--component',choices=['core','voice','asr','companion'],default='core')
    args=parser.parse_args();kind=args.component
    pack=Path(__file__).resolve().parents[1]
    lock=json.loads((pack/'dependencies.lock.json').read_text(encoding='utf-8-sig'))
    identity=lock['version'] if kind=='core' else lock['environments'][kind]['id']
    name=f'Satone-Study-Pack-{identity}' if kind=='core' else f'Satone-Dependency-{kind}-{identity}'
    prefix=name if kind=='core' else 'Satone-Dependencies/'+kind
    out=args.output.resolve();out.mkdir(parents=True,exist_ok=True)
    path=out/(name+'.zip');manifest=[]
    with zipfile.ZipFile(path,'x',zipfile.ZIP_DEFLATED,compresslevel=1,allowZip64=True) as z:
        for index,(source,relative) in enumerate(entries_for(kind,args.game.resolve(),pack,lock)):
            z.write(source,prefix+'/'+relative)
            if kind!='core':manifest.append({'path':relative,'sha256':sha(source)})
            if index and index%2000==0:print(f'Packed {index} files',flush=True)
        if kind!='core':
            data=json.dumps(manifest,indent=1).encode()
            z.writestr(prefix+'/files.sha256.json',data)
            z.writestr(prefix+'/dependency.json',json.dumps({'component':kind,'id':identity,'manifest_sha256':hashlib.sha256(data).hexdigest()}))
    with zipfile.ZipFile(path) as z:
        if z.testzip():raise RuntimeError('ZIP integrity failed')
    files=[path]
    if path.stat().st_size>1900*1024**2:
        files=[];combined=hashlib.sha256()
        with path.open('rb') as stream:
            while stream.tell()<path.stat().st_size:
                part=out/(path.name+f'.{len(files)+1:03d}');size=0
                with part.open('xb') as dest:
                    while size<1900*1024**2:
                        data=stream.read(min(8*1024**2,1900*1024**2-size))
                        if not data:break
                        dest.write(data);combined.update(data);size+=len(data)
                files.append(part);print('Volume ready: '+part.name,flush=True)
        if combined.hexdigest()!=sha(path):raise RuntimeError('Volume checksum failed')
    assets=[{'name':f.name,'size':f.stat().st_size,'sha256':sha(f)} for f in files]
    sums=out/('SHA256SUMS.txt' if kind=='core' else name+'-SHA256SUMS.txt')
    sums.write_text(''.join(a['sha256']+'  '+a['name']+'\n' for a in assets),encoding='ascii')
    assets.append({'name':sums.name,'size':sums.stat().st_size,'sha256':sha(sums)})
    (out/('assets.json' if kind=='core' else name+'-assets.json')).write_text(json.dumps(assets,indent=2))
    print(f'Verified {kind} package: {sum(a["size"] for a in assets)/1024**2:.2f} MiB',flush=True)

if __name__=='__main__':main()
