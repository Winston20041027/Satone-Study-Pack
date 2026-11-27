"""No model/network/microphone: verify exactly what waveform reaches the decoder."""
import sys
import threading
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'scripts'))
import sensevoice_backend as backend


class Recognizer:
    def __init__(self):
        self.waveforms = []
    def create_stream(self):
        return SimpleNamespace(accept_waveform=lambda rate, audio: self.waveforms.append((rate, audio.copy())),
                               result=SimpleNamespace(text='完整句尾', lang='zh'))
    def decode_stream(self, stream):
        pass


class BoundaryTests(unittest.TestCase):
    def run_audio(self, audio, ranges, rate=16000):
        model = backend.SenseVoiceBackend.__new__(backend.SenseVoiceBackend)
        model.lock = threading.Lock()
        model.recognizer = Recognizer()
        with patch.object(backend.sf, 'read', return_value=(audio[:, None], rate)), \
             patch.object(backend, 'get_speech_timestamps', return_value=ranges):
            result = model.transcribe('synthetic-not-a-file.wav')
        return model.recognizer.waveforms, result

    def test_vad_must_not_crop_quiet_onset_tail_or_internal_pause(self):
        audio = np.concatenate([np.full(3000, .0005), np.full(6000, .1),
                                np.zeros(3000), np.full(3000, .0003)]).astype('float32')
        waves, (segments, _) = self.run_audio(audio, [{'start': 3000, 'end': 9000}])
        self.assertEqual(len(waves), 1)
        np.testing.assert_array_equal(waves[0][1], audio)
        self.assertEqual(segments[0].text, '完整句尾')

    def test_vad_multiple_spans_do_not_split_words_or_duplicate_audio(self):
        audio = np.full(16000 * 12, .1, dtype='float32')
        waves, _ = self.run_audio(audio, [{'start': 0, 'end': 80000}, {'start': 90000, 'end': 180000}])
        self.assertEqual(len(waves), 1)
        np.testing.assert_array_equal(waves[0][1], audio)

    def test_no_speech_still_returns_empty(self):
        waves, (segments, _) = self.run_audio(np.zeros(16000, dtype='float32'), [])
        self.assertEqual(waves, [])
        self.assertEqual(segments, [])

    def test_resampling_preserves_full_duration(self):
        waves, _ = self.run_audio(np.full(48000, .1, dtype='float32'), [{'start': 100, 'end': 1000}], 48000)
        self.assertEqual(waves[0][0], 16000)
        self.assertEqual(len(waves[0][1]), 16000)


if __name__ == '__main__':
    unittest.main()
