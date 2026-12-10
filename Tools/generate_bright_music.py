"""Original 32-bar upbeat instrumental loop, synthesized locally (no samples)."""
from pathlib import Path
import re, uuid, wave
import numpy as np

root = Path(__file__).resolve().parents[1]
rate, beat, bars = 32000, 60 / 116, 32
length = int(rate * beat * 4 * bars)
mix = np.zeros((length, 2), dtype=np.float64)
rng = np.random.default_rng(12010)

def add(at, note, duration, gain, kind='keys', pan=0):
    t = np.arange(int(duration * rate)) / rate
    f = 440 * 2 ** ((note - 69) / 12)
    if kind == 'hat':
        noise = rng.normal(0, 1, len(t))
        tone = np.concatenate(([0], np.diff(noise))) * np.exp(-t * 65)
    elif kind == 'kick':
        tone = np.sin(2*np.pi*(48*t + 65*.018*(1-np.exp(-t/.018))))*np.exp(-t*17)
    elif kind == 'snare':
        tone = (rng.normal(0,.45,len(t)) + .25*np.sin(2*np.pi*180*t))*np.exp(-t*28)
    else:
        tone = np.sin(2*np.pi*f*t)
        tone += (.16 if kind == 'bass' else .32)*np.sin(2*np.pi*2*f*t)*np.exp(-t*8)
        tone += .08*np.sin(2*np.pi*3*f*t)*np.exp(-t*12)
        tone *= np.exp(-t*(3 if kind=='bass' else 5))
    tone *= np.minimum(1,t/.006)*np.minimum(1,(duration-t)/.025)*gain
    start = int(at*rate)
    indexes = (start + np.arange(len(t))) % length  # wrap tails for seamless looping
    mix[indexes,0] += tone*np.sqrt((1-pan)/2)
    mix[indexes,1] += tone*np.sqrt((1+pan)/2)

chords = [(48,52,55),(45,48,52),(53,57,60),(55,59,62)]
melodies = [[76,79,81,79,76,74,72,74], [76,72,69,72,76,79,76,72],
            [77,81,84,81,79,77,76,77], [79,74,71,74,79,77,74,71]]
for bar in range(bars):
    base = bar*4*beat
    chord = chords[bar%4]
    for step in range(8):
        at = base+step*.5*beat
        add(at,0,.09,.025 if step%2==0 else .04,'hat',.28)
        if step in (0,4): add(at,0,.26,.25,'kick')
        if step in (2,6): add(at,0,.18,.085,'snare',-.12)
        if step%2==0: add(at,chord[0]-12 if step!=4 else chord[2]-12,.42,.17,'bass')
        if step in (1,3,5,7):
            for note in chord: add(at,note+12,.32,.045,'keys',-.3)
        # A/B phrases and breathing spaces prevent a constant mechanical ostinato.
        if bar%8 not in (3,7) or step<4:
            note=melodies[bar%4][step]
            if bar>=16 and step in (2,6): note-=12
            add(at,note,.44,.105,'keys',.18)
            add(at+.75*beat,note,.34,.018,'keys',-.35)

mix = np.tanh(mix*1.25)
mix *= .72 / np.max(np.abs(mix))
output=root/'Assets/Resources/Audio/BrightDay.wav'
with wave.open(str(output),'wb') as out:
    out.setparams((2,2,rate,0,'NONE','not compressed'))
    out.writeframes((mix*32767).astype('<i2').tobytes())
meta=Path(str(output)+'.meta')
if not meta.exists():
    template=(output.parent/'Lobby.wav.meta').read_text()
    template=re.sub(r'guid: [a-f0-9]+','guid: '+uuid.uuid4().hex,template)
    meta.write_text(template.replace('forceToMono: 1','forceToMono: 0'))
print(f'{output.name}: {length/rate:.2f}s stereo, peak={np.max(np.abs(mix)):.2f}')
