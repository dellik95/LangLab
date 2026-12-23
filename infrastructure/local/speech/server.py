"""Private, stateless speech analysis for the desktop Docker network."""

import os
import re
import subprocess

from flask import Flask, abort, request
from faster_whisper import WhisperModel
import numpy as np
from rapidfuzz.distance import Levenshtein

app = Flask(__name__)
app.config["MAX_CONTENT_LENGTH"] = 6 * 1024 * 1024
sample_rate = 16000
max_seconds = int(os.getenv("MAX_AUDIO_SECONDS", "60"))
model = WhisperModel("/model", device="cpu", compute_type="int8",
                     cpu_threads=int(os.getenv("CPU_THREADS", "4")))


@app.get("/health")
def health():
    return {"ready": True}


def run(args, data):
    try:
        return subprocess.run(args, input=data, capture_output=True,
                              check=True, timeout=10).stdout
    except (subprocess.CalledProcessError, subprocess.TimeoutExpired):
        abort(422)


def phonemes(language, text):
    ipa = run(["espeak-ng", "--stdin", "-q", "--ipa=3", "-v", language], text.encode())
    return "".join(ipa.decode().split())


@app.post("/analyze")
def analyze():
    language = request.form["language"]
    expected = request.form["expected"]
    if not re.fullmatch("[a-z]{2,3}", language) or not 1 <= len(expected) <= 500:
        abort(422)
    # Decode only a bounded stream from stdin. Never let a playlist open files or URLs.
    raw = run(["ffmpeg", "-v", "error", "-protocol_whitelist", "pipe",
               "-threads", "1", "-i", "pipe:0", "-vn", "-t", str(max_seconds + 1),
               "-ac", "1", "-ar", str(sample_rate), "-f", "f32le", "pipe:1"],
              request.files["audio"].read())
    samples = np.frombuffer(raw, dtype="<f4")
    if not 0 < len(samples) <= max_seconds * sample_rate:
        abort(422)

    # Never prime the recognizer with the reference or a learner-supplied hint.
    try:
        stream, _ = model.transcribe(samples, language=language, vad_filter=True,
                                     word_timestamps=True, condition_on_previous_text=False)
        segments = list(stream)
    except ValueError:
        abort(422)
    words = [w for segment in segments for w in segment.words]
    text = "".join(s.text for s in segments).strip()
    if not words or not text or len(text) > 1000:
        abort(422)

    target, heard = phonemes(language, expected), phonemes(language, text)
    if not target or not heard:
        abort(422)
    accuracy = Levenshtein.normalized_similarity(target, heard)
    duration = words[-1].end - words[0].start
    pauses = sum(max(0, b.start - a.end) for a, b in zip(words, words[1:]))
    fluency = round(100 * (1 - pauses / duration)) if len(words) > 1 and duration > 0 else None
    return {"transcript": text, "accuracy": round(100 * accuracy), "fluency": fluency}
