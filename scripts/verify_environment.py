"""Local dependency checks; no network, model downloads or personal data access."""
import importlib.metadata as metadata
import sys
from pathlib import Path

def main():
    if sys.argv[1]=='voice':
        import torch, faster_whisper, ctranslate2, av, onnxruntime, sherpa_onnx
        for name, version in {'faster-whisper':'1.1.1','ctranslate2':'3.24.0','sherpa-onnx':'2.0.3','sherpa-onnx-core':'2.0.3'}.items():
            if metadata.version(name)!=version:raise RuntimeError('Dependency version mismatch: '+name)
    elif sys.argv[1]=='companion':
        if sys.version_info[:2]!=(3,12):raise RuntimeError('Companion requires Python 3.12')
        import mem0
        for line in Path(sys.argv[2]).read_text(encoding='utf-8-sig').splitlines():
            if not line.strip() or line.startswith('#'):continue
            name,version=line.strip().split('==')
            if metadata.version(name)!=version:raise RuntimeError('Dependency version mismatch: '+name)
    else:raise ValueError('Unknown environment')
    print('Verified local '+sys.argv[1]+' dependencies; no downloads')

if __name__=='__main__':main()
