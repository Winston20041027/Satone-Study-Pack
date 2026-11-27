"""Compare identical labelled local fixtures; does not record a microphone."""
import argparse
import gc
import json
import sys
import time
import unicodedata
from pathlib import Path

pack = Path(__file__).resolve().parents[1]
game = pack.parents[1]
sys.path.insert(0, str(pack/'scripts'))

def normalized(text):
    return ''.join(c for c in unicodedata.normalize('NFKC', text).lower()
                   if c.isalnum())

def distance(a, b):
    row = list(range(len(b)+1))
    for i, x in enumerate(a, 1):
        nxt = [i]
        for j, y in enumerate(b, 1):
            nxt.append(min(nxt[-1]+1, row[j]+1, row[j-1]+(x!=y)))
        row = nxt
    return row[-1]

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--backend', choices=['sensevoice','funasr-nano'], required=True)
    args = parser.parse_args()
    out = game/'ModIntegration/asr-nano-evaluation'
    fixtures = json.loads((out/'fixtures.json').read_text(encoding='utf-8'))
    started = time.perf_counter()
    if args.backend == 'sensevoice':
        from sensevoice_backend import SenseVoiceBackend
        model = SenseVoiceBackend(game/'AIChatMod-Voice/models/sensevoice-small-int8')
    else:
        from funasr_nano_backend import FunASRNanoBackend
        model = FunASRNanoBackend(game/'AIChatMod-Voice/models/sherpa-onnx-funasr-nano-int8-2025-12-30')
    report = dict(backend=args.backend, load_seconds=round(time.perf_counter()-started, 2), results=[])
    print('Loaded', args.backend, report['load_seconds'], flush=True)
    for fixture in fixtures:
        started = time.perf_counter()
        segments, info = model.transcribe(out/fixture['file'])
        text = ''.join(s.text for s in segments)
        expected, actual = normalized(fixture['expected']), normalized(text)
        row = dict(fixture, actual=text, seconds=round(time.perf_counter()-started, 2),
                   duration=round(info.duration, 2), normalized_edit_distance=distance(expected, actual),
                   reference_characters=len(expected))
        report['results'].append(row)
        print(json.dumps(row, ensure_ascii=False), flush=True)
        (out/(args.backend+'-results.json')).write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
