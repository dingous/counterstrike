"""Offline mastering for the CC0 recordings in Originals/CombatAudio. Requires numpy and soundfile."""
from pathlib import Path
import numpy as np
import soundfile as sf

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "Originals/CombatAudio"
OUT = ROOT / "Assets/Resources/CombatAudio"
RATE = 48000


def cut(name, start, end, speed=1, bass=1, treble=1):
    audio, rate = sf.read(SRC / name, always_2d=True)
    x = audio[int(start*rate):int(end*rate)].mean(axis=1)
    # Remove leading room noise, keeping a short lead-in for the attack.
    onset = np.flatnonzero(abs(x) > .045 * abs(x).max())[0]
    x = x[max(0, onset-int(.002*rate)):]
    x -= x.mean()
    x[:32] *= np.linspace(0, 1, 32)
    fade = min(len(x)//3, int(.035*rate))
    x[-fade:] *= np.linspace(1, 0, fade)**2
    # Band-limit before changing speed. A broad low shelf restores the body of the blast.
    n = round(len(x)*RATE/rate/speed)
    freq = np.fft.rfftfreq(len(x), 1/(rate*speed))
    gain = (1+(bass-1)/(1+(freq/300)**2)) * (1+(treble-1)*freq**2/(freq**2+3400**2))
    gain *= (1-np.exp(-(freq/60)**2)) * np.clip((22000-freq)/3000, 0, 1)
    y = np.fft.irfft(np.fft.rfft(x)*gain, n)
    return y/abs(y).max()


def mix(name, duration, *layers):
    x = np.zeros(round(duration*RATE))
    for time, level, data in layers:
        pos = round(time*RATE)
        target = x[pos:pos+len(data)]
        target += data[:len(target)]*level
    x = np.tanh(1.6*x)
    x[:32] *= np.linspace(0, 1, 32)
    x[-1200:] *= np.linspace(1, 0, 1200)**2
    x *= .81/abs(x).max()
    path = OUT / (name + ".wav")
    sf.write(path, x, RATE, subtype="PCM_16")
    y, rate = sf.read(path)
    assert rate == RATE and y.ndim == 1 and abs(y).max() < .82
    assert .012 < np.sqrt(np.mean(y*y)) < .32 and abs(y[0])+abs(y[-1]) < .001
    print(name, len(y), "samples, RMS dB", round(10*np.log10(np.mean(y*y)), 1))


OUT.mkdir(parents=True, exist_ok=True)
latch = cut("singlebullet1.wav", .06, .26, .96)
mag = cut("clipload2.wav", 0, .204, .9)
slide = cut("gunreload1.wav", .07, .37, .95)
ring = cut("clink2.wav", .02, .22, 1.22)
plate = cut("thud2.wav", 0, .26, 1.12)
body = cut("thud3.wav", 0, .23, .79, 1.35, .6)
for i, (start, end) in enumerate(((.13, .51), (.58, .90), (1.38, 1.70))):
    blast = cut("22 Pistol.wav", start, end, .95, 1.7, .92)
    weight = cut("22 Pistol.wav", start, end, .68, 2.2, .22)
    mix("Shot"+str(i+1), .48, (0, .95, blast), (.002, .63, weight),
        (.042, .15, mag), (.071, .115, blast), (.116, .056, weight))
mix("Reload", 1.4, (.055, .64, mag), (.23, .3, latch), (.663, .84, slide),
    (.782, .6, mag), (1.08, .63, latch), (1.14, .75, mag))
mix("Equip", .36, (0, .75, slide), (.112, .7, mag))
mix("Confirm", .205, (.038, .65, ring), (.024, .62, plate))
mix("Eliminate", .38, (.024, .7, plate), (.033, .55, ring),
    (.115, .54, cut("clink2.wav", .02, .23, 1.63)))
mix("Cover", .34, (.026, .88, plate), (.03, .35, ring), (.062, .38, body))
for i, (file, start) in enumerate((("hit03.mp3.flac", .025), ("hit06.mp3.flac", .25))):
    punch = cut(file, start, start+.4, 1.14, 1.1, .8)
    mix("Damage"+str(i+1), .37, (0, .95, body), (.002, .61, punch), (.013, .22, mag))
