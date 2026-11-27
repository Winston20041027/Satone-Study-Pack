"""Patch the pinned upstream AIChat voice API; no reference audio is published here."""
import ast
import json
from pathlib import Path
import sys


def patch_api(text, model_path, cuda):
    replacements = {
        'from faster_whisper import WhisperModel': 'from faster_whisper import WhisperModel\nfrom asr_languages import AllowedLanguageBackend',
        'asr_model_size = "small"': 'asr_model_size = ' + json.dumps(str(model_path), ensure_ascii=True),
        'device="cuda",': 'device=' + repr('cuda' if cuda else 'cpu') + ',',
        'compute_type="int8_float16"\n': 'compute_type=' + repr('int8_float16' if cuda else 'int8') + '\n',
        '    print(f"ASR 模型 ({asr_model_size}) 加载完成")': '    asr_model.model = AllowedLanguageBackend(asr_model.model)\n    print("ASR ready: zh/ja/en")',
        '            beam_size=1,': '            beam_size=5,\n            temperature=0.0,\n            condition_on_previous_text=False,\n            task="transcribe",\n            multilingual=True,',
        '            language="zh",': '            language=None,',
        'print(f"🎤 [ASR识别] 耗时: {info.duration:.2f}s | 结果: {full_text}")': 'print(f"ASR completed: {info.duration:.2f}s")',
    }
    for old, new in replacements.items():
        if text.count(old) != 1:
            raise ValueError('Unexpected upstream API layout; refusing an unverified patch')
        text = text.replace(old, new)
    start = text.index('asr_model_size = ')
    end = text.index('APP = FastAPI()', start)
    text = text[:start] + '''from asr_backend_loader import load_asr
try:
    asr_model = load_asr(now_dir)
except Exception as e:
    print(f"ASR backend initialization failed: {type(e).__name__}: {e}", flush=True)
    asr_model = None

''' + text[end:]
    ast.parse(text)
    return text


def main():
    import torch
    import yaml
    runtime, models = map(Path, sys.argv[1:3])
    cuda = torch.cuda.is_available()
    api = runtime / 'api_v2_ex.py'
    api.write_text(patch_api(api.read_text(encoding='utf-8-sig'), models, cuda), encoding='utf-8')
    cfg = runtime / 'GPT_SoVITS/configs/tts_infer.yaml'
    data = yaml.safe_load(cfg.read_text(encoding='utf-8'))
    data['custom'] = dict(data['v2Pro'])
    data['custom'].update(device='cuda' if cuda else 'cpu', is_half=cuda)
    cfg.write_text(yaml.safe_dump(data, allow_unicode=True), encoding='utf-8')
    # Validate actual model loading (no microphone recording and no API request).
    from funasr_nano_backend import FunASRNanoBackend
    FunASRNanoBackend(models)
    print('Voice configured; Fun-ASR-Nano CPU load OK; TTS device=' + ('cuda' if cuda else 'cpu'))


if __name__ == '__main__':
    main()


