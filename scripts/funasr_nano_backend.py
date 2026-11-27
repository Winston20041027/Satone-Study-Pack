"""Fun-ASR-Nano adapter for the existing game /asr endpoint.

Use the Chinese/English/Japanese checkpoint, not the separate MLT model.
CPU INT8 keeps GPU memory available for the game and GPT-SoVITS.
"""
from pathlib import Path
import threading
import sherpa_onnx
from sensevoice_backend import SenseVoiceBackend


class FunASRNanoBackend(SenseVoiceBackend):
    def __init__(self, directory):
        directory = Path(directory)
        self.lock = threading.Lock()
        self.recognizer = sherpa_onnx.OfflineRecognizer.from_funasr_nano(
            encoder_adaptor=str(directory / 'encoder_adaptor.int8.onnx'),
            llm=str(directory / 'llm.int8.onnx'),
            embedding=str(directory / 'embedding.int8.onnx'),
            tokenizer=str(directory / 'Qwen3-0.6B'),
            num_threads=4, provider='cpu', language='', itn=True,
            max_new_tokens=256, temperature=1e-6)
        # Inherited waveform handling keeps the complete accepted recording.
        # No previous conversation or suggested transcript is supplied to ASR.
