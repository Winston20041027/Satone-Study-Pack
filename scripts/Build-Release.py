"""Build sanitized online and standard-volume offline releases from a tested installation.

Usage: python scripts/Build-Release.py GAME_ROOT OUTPUT_DIRECTORY
Only selected distribution sources/runtimes are included, never game config or personal data.
"""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import time
import zipfile

def sha(path):
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for data in iter(lambda: stream.read(8 * 1024**2), b''):
            h.update(data)
    return h.hexdigest()

def main():
    game, out = [Path(p).resolve() for p in sys.argv[1:3]]
    pack = Path(__file__).resolve().parents[1]
    version = json.loads((pack/'dependencies.lock.json').read_text(encoding='utf-8-sig'))['version']
    out.mkdir(parents=True, exist_ok=True)
    # Git's explicit source list excludes personal/config/cache artifacts.
    names = subprocess.check_output(['git','ls-files','--cached','--others','--exclude-standard','-z'], cwd=pack).decode().split('\0')
    sources = [(pack/n, n, None) for n in names if n and (pack/n).is_file()]
    for _, name, _ in sources:
        if any(p in {'personal','__pycache__','.git','offline','dist'} for p in Path(name).parts):
            raise ValueError('Unexpected distribution source: '+name)
        if 'Probe' in name and name.endswith('.dll'):
            raise ValueError('Test plugin in release')
    def write_zip(path, entries, prefix):
        if path.exists(): raise FileExistsError(path)
        manifests = {'voice': [], 'companion': []}
        last = time.monotonic(); done = 0
        total = sum(p.stat().st_size for p,_,_ in entries)
        with zipfile.ZipFile(path, 'w', zipfile.ZIP_DEFLATED, compresslevel=1, allowZip64=True) as z:
            for source, name, track in entries:
                h = hashlib.sha256()
                with source.open('rb') as src, z.open(prefix+'/'+name, 'w', force_zip64=True) as dst:
                    for data in iter(lambda: src.read(4*1024**2), b''):
                        dst.write(data); h.update(data); done += len(data)
                if track:
                    manifests[track].append({'path': name.split('offline/'+track+'/',1)[1], 'sha256': h.hexdigest()})
                if time.monotonic()-last > 20:
                    print(f'Packed {done/1024**3:.2f}/{total/1024**3:.2f} GiB', flush=True); last=time.monotonic()
            for kind, items in manifests.items():
                if items: z.writestr(prefix+'/offline/'+kind+'/files.sha256.json', json.dumps(items,indent=1))
        print('Checking ZIP integrity: '+path.name, flush=True)
        with zipfile.ZipFile(path) as z:
            if z.testzip(): raise RuntimeError('ZIP CRC check failed')
    online = out/f'Satone-Study-Pack-{version}.zip'
    write_zip(online, sources, f'Satone-Study-Pack-{version}')
    entries = list(sources)
    for name in ['AIChatMod-1.11.0.zip','BepInEx.zip','iGPU.Savior.dll']:
        entries.append((game/'ModIntegration/PackBuildCache'/name,'offline/dependencies/'+name,None))
    exclude = {'__pycache__','.git','logs','output','TEMP','.pytest_cache','tests','personal','.cache'}
    def tree(root, target, track):
        for f in root.rglob('*'):
            rel=f.relative_to(root)
            if f.is_file() and not f.is_symlink() and not any(p in exclude for p in rel.parts) and f.suffix not in {'.pyc','.log'}:
                entries.append((f,target+'/'+rel.as_posix(),track))
    voice = game/'AIChatMod-Voice/GPT-SoVITS-v2pro-20250604'
    for folder in ['runtime','GPT_SoVITS','tools']:
        tree(voice/folder,'offline/voice/GPT-SoVITS-v2pro-20250604/'+folder,'voice')
    for name in ['api.py','api_v2.py','config.py','LICENSE','requirements.txt']:
        entries.append((voice/name,'offline/voice/GPT-SoVITS-v2pro-20250604/'+name,'voice'))
    model='sherpa-onnx-funasr-nano-int8-2025-12-30'
    tree(game/'AIChatMod-Voice/models'/model,'offline/voice/models/'+model,'voice')
    tree(game/'SatoneStudyPack-Companion/runtime','offline/companion/runtime','companion')
    full=out/f'Satone-Study-Pack-Offline-{version}.zip'
    write_zip(full,entries,f'Satone-Study-Pack-Offline-{version}')
    parts=[]; combined=hashlib.sha256()
    with full.open('rb') as stream:
        index=1
        while stream.tell() < full.stat().st_size:
            path=out/(full.name+f'.{index:03d}');h=hashlib.sha256();count=0
            with path.open('wb') as dest:
                while count < 1900*1024**2:
                    data=stream.read(min(8*1024**2,1900*1024**2-count))
                    if not data: break
                    dest.write(data);h.update(data);combined.update(data);count+=len(data)
            parts.append({'name':path.name,'size':count,'sha256':h.hexdigest()});index+=1
            print('Volume ready: '+path.name,flush=True)
    assert combined.hexdigest()==sha(full)
    assets=[{'name':online.name,'size':online.stat().st_size,'sha256':sha(online)}]+parts
    sums=out/'SHA256SUMS.txt'
    sums.write_text(''.join(a['sha256']+'  '+a['name']+'\n' for a in assets),encoding='ascii')
    readme=out/'OFFLINE-README.txt'
    readme.write_text(f'''Satone Study Pack {version} 完整离线版
下载 .001 到 .{len(parts):03d} 全部 {len(parts)} 卷，放在同一目录，用 7-Zip 打开 .001 解压。
不要直接双击后面的卷，不需要合并脚本。建议预留 50 GB 空间并解压到短路径。
退出游戏，双击“一键安装.cmd”。语音和记忆服务分别选择 y，使用包内运行环境。
新用户在 F6 主动开启需要的功能。老用户更新保留配置与记忆。
默认 ASR 为 Fun-ASR-Nano INT8 CPU，日语 TTS 使用 GPU（没有 CUDA 时 CPU）。
离线表示安装依赖已包含；AI 聊天、视觉判断、记忆模型、天气仍需要网络/自己的 API。
仅含模组及第三方依赖，不含游戏本体、个人配置、密钥、记忆或日志。
已知限制：三语混说仍可能误识别；部分虚拟摄像头可能导致原生崩溃。
各卷 SHA256 见 SHA256SUMS.txt。第三方组件保留各自许可证。
''',encoding='utf-8-sig')
    for path in [sums,readme]: assets.append({'name':path.name,'size':path.stat().st_size,'sha256':sha(path)})
    (out/'assets.json').write_text(json.dumps(assets,indent=2))
    print('Build verified: '+str(len(parts))+' standard volumes',flush=True)

if __name__=='__main__':main()
