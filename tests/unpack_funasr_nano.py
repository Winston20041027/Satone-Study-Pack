"""Extract the downloaded model without allowing links or paths outside its directory."""
import hashlib
import json
import tarfile
from pathlib import Path, PurePosixPath

game = Path(__file__).resolve().parents[3]
models = game/'AIChatMod-Voice/models'
archive = models/'funasr-nano-int8.tar.bz2'
folder = 'sherpa-onnx-funasr-nano-int8-2025-12-30'
digest = hashlib.sha256()
with archive.open('rb') as source:
    for chunk in iter(lambda: source.read(1024*1024), b''):
        digest.update(chunk)
print('Archive SHA256', digest.hexdigest(), flush=True)
with tarfile.open(archive, 'r:bz2') as bundle:
    members = bundle.getmembers()
    for member in members:
        parts = PurePosixPath(member.name).parts
        if not parts or parts[0] != folder or '..' in parts or ':' in member.name or '\\' in member.name:
            raise ValueError('Unexpected model member')
        if not (member.isfile() or member.isdir()):
            raise ValueError('Links and special files are not allowed')
    bundle.extractall(models, members=members)
manifest = dict(source='https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/'+folder+'.tar.bz2',
                sha256=digest.hexdigest(), bytes=archive.stat().st_size,
                runtime='sherpa-onnx 2.0.3', backend='funasr-nano', provider='cpu')
(models/folder/'installed-source.json').write_text(json.dumps(manifest, indent=2), encoding='utf-8')
print('Extracted', folder, flush=True)
