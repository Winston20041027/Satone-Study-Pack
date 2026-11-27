"""Local CPU SenseVoice adapter; keeps the existing /asr response contract."""
from pathlib import Path
from types import SimpleNamespace
import threading
import numpy as np
import soundfile as sf
from scipy.signal import resample_poly
from math import gcd
import sherpa_onnx
from faster_whisper.vad import get_speech_timestamps, VadOptions


class SenseVoiceBackend:
    def __init__(self, directory):
        directory = Path(directory)
        self.lock = threading.Lock()
        self.recognizer = sherpa_onnx.OfflineRecognizer.from_sense_voice(
            model=str(directory / 'model.int8.onnx'),
            tokens=str(directory / 'tokens.txt'), num_threads=2,
            provider='cpu', language='auto', use_itn=True)

    def transcribe(self, path, **unused_whisper_options):
        audio, rate = sf.read(path, dtype='float32', always_2d=True)
        audio = audio.mean(axis=1)
        duration = len(audio) / rate
        if not len(audio) or not np.isfinite(audio).all():
            raise ValueError('Invalid audio')
        if rate != 16000:
            factor = gcd(rate, 16000)
            audio = resample_poly(audio, 16000 // factor, rate // factor).astype('float32')
        with self.lock:
            # The game already delimits the utterance. Use VAD only to reject
            # all-silence/noise, never to cut quiet final syllables or split words.
            ranges = get_speech_timestamps(audio, VadOptions(min_speech_duration_ms=100,
                min_silence_duration_ms=300, speech_pad_ms=150))
            texts, languages = [], []
            if ranges:
                stream = self.recognizer.create_stream()
                stream.accept_waveform(16000, audio)
                self.recognizer.decode_stream(stream)
                result = stream.result
                texts.append(result.text.strip())
                languages.append(getattr(result, 'lang', ''))
        return [SimpleNamespace(text=text) for text in texts], SimpleNamespace(duration=duration, language=','.join(languages))
