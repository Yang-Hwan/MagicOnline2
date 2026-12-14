"""Generate only the two short turn cues; leave existing audio assets unchanged."""
from pathlib import Path
import math
import re
import struct
import uuid
import wave

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets/Resources/Audio"
RATE, DURATION = 22050, .30

def create(name, notes):
    samples = []
    for frame in range(int(RATE * DURATION)):
        t = frame / RATE
        value = 0.
        for start, frequency in notes:
            age = t - start
            if age >= 0:
                envelope = min(age / .006, 1.) * math.exp(-13 * age) * min((DURATION - t) / .045, 1.)
                value += envelope * (math.sin(2 * math.pi * frequency * age) + .12 * math.sin(2 * math.pi * frequency * 2 * age))
        samples.append(value)
    gain = .55 / max(abs(value) for value in samples)
    path = OUT / (name + ".wav")
    with wave.open(str(path), "wb") as stream:
        stream.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        stream.writeframes(b"".join(struct.pack("<h", round(value * gain * 32767)) for value in samples))
    meta = Path(str(path) + ".meta")
    if not meta.exists():
        template = (OUT / "Turn.wav.meta").read_text(encoding="utf-8")
        meta.write_text(re.sub(r"guid: [0-9a-f]+", "guid: " + uuid.uuid4().hex, template), encoding="utf-8")
    return path

if __name__ == "__main__":
    for key, notes in (("TurnLocal", ((0., 880), (.075, 1320))), ("TurnOther", ((0., 660), (.075, 440)))):
        print(create(key, notes).relative_to(ROOT))
