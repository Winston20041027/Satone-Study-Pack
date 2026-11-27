import json
import time
from pathlib import Path
import requests

game=Path(__file__).resolve().parents[3]
out=game/'ModIntegration/asr-nano-evaluation'
session=requests.Session();session.trust_env=False
results=[]
for name in ('zh_short.wav','zh_sentence.wav','ja_en_codeswitch.wav','zh_plus_published_ja_en.wav'):
    started=time.perf_counter()
    with (out/name).open('rb') as audio:
        response=session.post('http://127.0.0.1:9880/asr',files={'file':(name,audio,'audio/wav')},timeout=60)
    response.raise_for_status()
    result=dict(file=name,text=response.json()['text'],seconds=round(time.perf_counter()-started,2))
    results.append(result);print(json.dumps(result,ensure_ascii=False),flush=True)
(out/'deployed-results.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')
