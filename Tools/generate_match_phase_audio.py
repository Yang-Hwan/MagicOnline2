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
    # Original major-key bell/mallet stingers. Smooth attacks avoid clicks;
    # short staggered notes and quiet echoes keep the result bright, not harsh.
    patterns = [
        [(0, 783.99, .70, .65), (.20, 1046.50, .75, .55)],
        [(0, 523.25, .42, .60), (.09, 659.25, .40, .55), (.18, 783.99, .39, .52), (.25, 1046.50, .35, .48)],
        [(0, 659.25, .50, .43), (.16, 783.99, .50, .43), (.34, 523.25, .80, .50), (.34, 659.25, .80, .28), (.34, 1046.50, .80, .24)],
    ]
    def bell(age, frequency, length):
        if age < 0 or age >= length: return 0.0
        attack = min(1.0, age / .012)
        tail = min(1.0, (length - age) / .09)
        tone = math.sin(2 * math.pi * frequency * age)
        tone += .22 * math.sin(2 * math.pi * frequency * 2 * age) * math.exp(-10 * age)
        tone += .06 * math.sin(2 * math.pi * frequency * 3 * age) * math.exp(-15 * age)
        return tone * attack * tail * math.exp(-4.5 * age / length)
    samples = []
    for i in range(int(RATE * duration)):
        t = i / RATE
        value = 0.0
        for start, frequency, length, gain in patterns[kind]:
            value += gain * bell(t-start, frequency, length)
            value += .12 * gain * bell(t-start-.065, frequency, length)
        value *= min(1.0, (duration-t)/.08)
        samples.append(value)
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
    build('MatchReady', 1.05, 0)
    build('MatchGo', .62, 1)  # Stable cue name for replay compatibility; displayed title is START.
    build('MatchFinish', 1.25, 2)
