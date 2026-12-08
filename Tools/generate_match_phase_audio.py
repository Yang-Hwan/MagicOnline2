"""Original synthesized match stingers; deterministic, no recordings or downloads."""
from pathlib import Path
import math
import random
import struct
import uuid
import wave

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/Resources/Audio'
RATE = 44100

def build(name, duration, kind):
    rng = random.Random(819)
    samples = []
    phase = 0
    filtered = 0
    for i in range(int(RATE * duration)):
        t = i / RATE
        p = t / duration
        noise = rng.uniform(-1, 1)
        filtered = filtered * .78 + noise * .22
        edge = min(1, t / .008, (duration - t) / .03)
        if kind == 0:
            # Rising, restrained anticipation with an airy tail.
            phase += 2 * math.pi * (220 + 520 * p * p) / RATE
            env = math.sin(math.pi * p) ** .7
            value = (math.sin(phase) * .42 + math.sin(phase * 2) * .08 + filtered * .12) * env
        elif kind == 1:
            # Bright upward attack, short two-note confirmation and a fast whoosh.
            phase += 2 * math.pi * (660 if t < .10 else 990) / RATE
            value = (math.sin(phase) + .22 * math.sin(phase * 2)) * .48 * math.exp(-8 * t)
            value += filtered * .85 * math.exp(-20 * t)
        else:
            # Low impact with a short metallic overtone; no long result-music tail.
            phase += 2 * math.pi * (68 + 120 * math.exp(-30 * t)) / RATE
            value = math.sin(phase) * .65 * math.exp(-6 * t)
            value += filtered * .65 * math.exp(-24 * t)
            value += math.sin(2 * math.pi * 415 * t) * .12 * math.exp(-10 * t)
        samples.append(value * edge)
    peak = max(abs(x) for x in samples)
    samples = [x * .72 / peak for x in samples]
    path = OUT / (name + '.wav')
    with wave.open(str(path), 'wb') as sound:
        sound.setparams((1, 2, RATE, 0, 'NONE', 'not compressed'))
        sound.writeframes(b''.join(struct.pack('<h', round(x * 32767)) for x in samples))
    meta = Path(str(path) + '.meta')
    if not meta.exists():
        template = (OUT / 'Start.wav.meta').read_text(encoding='utf-8')
        import re
        template = re.sub(r'guid: [a-f0-9]+', 'guid: ' + uuid.uuid4().hex, template)
        template = template.replace('compressionFormat: 1', 'compressionFormat: 0')
        meta.write_text(template, encoding='utf-8')
    print(name, 'seconds=', duration, 'peak=', round(max(abs(x) for x in samples), 3))

if __name__ == '__main__':
    build('MatchReady', .85, 0)
    build('MatchGo', .36, 1)
    build('MatchFinish', .68, 2)
