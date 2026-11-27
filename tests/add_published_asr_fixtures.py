import json
import shutil
from pathlib import Path
from math import gcd
import numpy as np
import soundfile as sf
from scipy.signal import resample_poly

game=Path(__file__).resolve().parents[3]
source=game/'AIChatMod-Voice/models/sherpa-onnx-funasr-nano-int8-2025-12-30/test_wavs'
out=game/'ModIntegration/asr-nano-evaluation'
manifest=json.loads((out/'fixtures.json').read_text(encoding='utf-8'))
transcripts={}
for name in ('far_2.wav','ja_en_codeswitch.wav','noise_en.wav'):
    for line in (source/'README.md').read_text(encoding='utf-8').splitlines():
        if '['+name+']' in line:
            transcripts[name]=line.split('|')[-2]
            break
    shutil.copy2(source/name,out/name)
    manifest=[f for f in manifest if f['file']!=name]
    manifest.append(dict(file=name,expected=transcripts[name],kind='publisher-demo-not-independent-benchmark'))
audio,rate=sf.read(out/'ja_en_codeswitch.wav',dtype='float32')
if audio.ndim>1:audio=audio.mean(axis=1)
if rate!=16000:
    factor=gcd(rate,16000);audio=resample_poly(audio,16000//factor,rate//factor)
zh,rate=sf.read(out/'zh_short.wav',dtype='float32')
sf.write(out/'zh_plus_published_ja_en.wav',np.concatenate([zh,np.zeros(2400),audio]),16000)
manifest=[f for f in manifest if f['file']!='zh_plus_published_ja_en.wav']
manifest.append(dict(file='zh_plus_published_ja_en.wav',expected='你好，听得到吗？'+transcripts['ja_en_codeswitch.wav'],kind='stitched-synthetic-zh-and-published-ja-en'))
(out/'fixtures.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print('Added publisher examples and a stitched three-language sample')
