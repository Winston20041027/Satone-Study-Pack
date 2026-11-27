"""Generate labelled synthetic test speech through the configured LOCAL TTS only."""
import io
import json
import urllib.request
from pathlib import Path
from math import gcd
import numpy as np
import soundfile as sf
from scipy.signal import resample_poly

root = Path(__file__).resolve().parents[2]
out = root / 'asr-nano-evaluation'
out.mkdir(exist_ok=True)
game = root.parent
values = {}
for line in (game / 'BepInEx/config/com.username.chillaimod.cfg').read_text(encoding='utf-8-sig').splitlines():
    key, sep, value = line.partition('=')
    if sep and key.strip() in ('Audio_File_Path', 'Audio_File_Text'):
        values[key.strip()] = value.strip()
samples = [
    ('zh_short', '你好，听得到吗？', 'zh'),
    ('zh_sentence', '我想测试一下语音识别的准确率。', 'zh'),
    ('mix_zh', '你好，今天一起学习。', 'zh'),
    ('mix_en', "Let's study together.", 'en'),
    ('mix_ja', '準備はいいですか？', 'ja'),
]
opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
manifest = []
waveforms = {}
for name, text, language in samples:
    path = out / (name + '.wav')
    if path.exists():
        audio, rate = sf.read(path, dtype='float32')
    else:
        body = dict(text=text, text_lang=language, ref_audio_path=values['Audio_File_Path'],
                    prompt_text=values['Audio_File_Text'], prompt_lang='ja',
                    text_split_method='cut5', media_type='wav', streaming_mode=False, seed=42)
        request = urllib.request.Request('http://127.0.0.1:9880/tts',
            data=json.dumps(body).encode(), headers={'Content-Type': 'application/json'})
        with opener.open(request, timeout=180) as response:
            audio, rate = sf.read(io.BytesIO(response.read()), dtype='float32')
        if audio.ndim > 1: audio = audio.mean(axis=1)
        if rate != 16000:
            factor = gcd(rate, 16000)
            audio = resample_poly(audio, 16000//factor, rate//factor).astype('float32')
            rate = 16000
        if len(audio) < 8000 or np.sqrt(np.mean(audio**2)) < .0001:
            raise RuntimeError('TTS returned silence for '+name)
        sf.write(path, audio, rate)
    waveforms[name] = audio
    manifest.append(dict(file=path.name, expected=text, kind='synthetic-'+language))
    print('Prepared', name, round(len(audio)/rate, 2), 'seconds', flush=True)
combined = np.concatenate([waveforms['mix_zh'], np.zeros(2400), waveforms['mix_en'], np.zeros(2400), waveforms['mix_ja']])
sf.write(out/'zh_en_ja_mixed.wav', combined, 16000)
manifest.append(dict(file='zh_en_ja_mixed.wav', expected='你好，今天一起学习。Let\'s study together. 準備はいいですか？', kind='stitched-synthetic-zh-en-ja'))
(out/'fixtures.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding='utf-8')

