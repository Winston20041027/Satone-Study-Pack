"""Constrain both initial and per-segment Whisper language detection."""


class AllowedLanguageBackend:
    def __init__(self, backend):
        self._backend = backend
        self._allowed = frozenset(("<|zh|>", "<|ja|>", "<|en|>"))

    def __getattr__(self, name):
        return getattr(self._backend, name)

    def detect_language(self, *args, **kwargs):
        batches = self._backend.detect_language(*args, **kwargs)
        filtered = []
        for candidates in batches:
            allowed = sorted(
                (item for item in candidates if item[0] in self._allowed),
                key=lambda item: item[1], reverse=True,
            )
            if not allowed:
                raise RuntimeError("Whisper returned no zh/ja/en language candidates")
            # Keep original probabilities; do not inflate confidence after filtering.
            filtered.append(allowed)
        return filtered

