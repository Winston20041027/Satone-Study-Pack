"""Explicit backend choice. Never silently load a second ASR model on failure."""
import json
from pathlib import Path

def load_asr(root):
    root=Path(root)
    config=root.parent/'asr-backend.json'
    backend=json.loads(config.read_text(encoding='utf-8-sig')).get('backend','whisper') if config.exists() else 'whisper'
    if backend=='funasr-nano':
        from funasr_nano_backend import FunASRNanoBackend
        model=FunASRNanoBackend(root.parent/'models/sherpa-onnx-funasr-nano-int8-2025-12-30')
        print('ASR ready: Fun-ASR-Nano INT8 / CPU / Chinese-English-Japanese automatic',flush=True)
        return model
    if backend=='sensevoice':
        from sensevoice_backend import SenseVoiceBackend
        model=SenseVoiceBackend(root.parent/'models/sensevoice-small-int8')
        print('ASR ready: SenseVoiceSmall INT8 / CPU / auto language',flush=True)
        return model
    if backend!='whisper':
        raise ValueError('Unknown ASR backend')
    from faster_whisper import WhisperModel
    from asr_languages import AllowedLanguageBackend
    model=WhisperModel(str(root.parent/'models/faster-whisper-large-v3-turbo'),device='cuda',compute_type='int8_float16',local_files_only=True)
    model.model=AllowedLanguageBackend(model.model)
    print('ASR ready: Whisper large-v3-turbo / zh-ja-en',flush=True)
    return model
