"""Unpack the hash-verified model; reject links and path traversal."""
from pathlib import Path, PurePosixPath
import sys
import tarfile

def unpack(archive, destination):
    root = Path(destination).resolve()
    with tarfile.open(archive, 'r:bz2') as bundle:
        members = bundle.getmembers()
        for item in members:
            parts = PurePosixPath(item.name).parts
            if (not parts or parts[0] != 'sherpa-onnx-funasr-nano-int8-2025-12-30'
                    or '..' in parts or ':' in item.name or '\\' in item.name
                    or not (item.isfile() or item.isdir())):
                raise ValueError('Unsafe model archive member')
            target = (root / item.name).resolve()
            if root not in target.parents:
                raise ValueError('Model path leaves destination')
        bundle.extractall(root, members=members)

if __name__ == '__main__':
    unpack(sys.argv[1], sys.argv[2])
