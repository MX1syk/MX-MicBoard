import numpy as np, soundfile as sf, os, json, zipfile, io

sr = 48000

def env(n, attack=0.01, release=0.08):
    a = int(sr * attack); r = int(sr * release)
    e = np.ones(n)
    if a > 0: e[:a] = np.linspace(0, 1, a)
    if r > 0: e[-r:] = np.linspace(1, 0, r)
    return e

def save(name, x, peak=0.86):
    x = x.astype(np.float64)
    x -= x.mean()
    m = np.max(np.abs(x)) or 1
    x = x / m * peak
    if x.ndim == 1: x = np.stack([x, x], axis=1)
    else: x = np.stack([x, x * 0.96], axis=1)
    sf.write(os.path.join(outdir, name), x, sr, subtype='PCM_16')

outdir = r'F:\AIchat\bgm播放器\assets\samples'
os.makedirs(outdir, exist_ok=True)

# Airhorn
dur = 1.7; n = int(sr * dur); t = np.arange(n) / sr
f = np.where(t < 0.45, 220, np.where(t < 0.9, 330, np.where(t < 1.35, 440, 554)))
f = f + 6 * np.sin(2*np.pi*5.5*t)
phase = 2*np.pi*np.cumsum(f)/sr
x = np.zeros(n)
for k in range(1, 9):
    x += (1.0/k) * np.sin(phase*k) * (1 if k % 2 else 0.6)
x *= 0.5 + 0.5*np.sin(2*np.pi*8*t)**2
save('airhorn.wav', x * env(n, 0.015, 0.15))

# Boing
dur = 1.3; n = int(sr*dur); t = np.arange(n)/sr
f = 700 * np.exp(-t*2.1) + 110
f += 45*np.sin(2*np.pi*14*t)*np.exp(-t*2)
phase = 2*np.pi*np.cumsum(f)/sr
save('boing.wav', np.sin(phase) * env(n, 0.01, 0.25))

# Ding
dur = 1.2; n = int(sr*dur); t = np.arange(n)/sr
x = np.sin(2*np.pi*1046.5*t)*np.exp(-t*3.2) + 0.6*np.sin(2*np.pi*1318.5*t)*np.exp(-t*2.6) + 0.25*np.sin(2*np.pi*2093*t)*np.exp(-t*5)
save('ding.wav', x)

# Buzzer
dur = 0.9; n = int(sr*dur); t = np.arange(n)/sr
x = np.sign(np.sin(2*np.pi*130*t)) * (0.55 + 0.45*np.sign(np.sin(2*np.pi*10*t)))
x = x * (t < 0.8)
save('buzzer.wav', x * env(n, 0.005, 0.04))

# Drumroll
dur = 2.0; n = int(sr*dur); t = np.arange(n)/sr
rng = np.random.default_rng(7)
noise = rng.standard_normal(n)
# low-pass-ish
kernel = np.ones(24)/24
noise = np.convolve(noise, kernel, mode='same')
x = noise * (0.3 + 0.7*np.abs(np.sin(2*np.pi*14*t)))
x += 0.15*np.sin(2*np.pi*90*t)*np.abs(np.sin(2*np.pi*7*t))
save('drumroll.wav', x * env(n, 0.005, 0.2), peak=0.75)

# Whoosh
dur = 1.1; n = int(sr*dur); t = np.arange(n)/sr
rng = np.random.default_rng(11)
noise = rng.standard_normal(n)
# crude band emphasis by modulating a resonant sine + noise
f = 300 + 2600*(t/dur)**1.6
x = noise * (0.25 + 0.75*np.sin(np.pi*np.clip(t/dur,0,1))**2)
x += 0.2*np.sin(2*np.pi*np.cumsum(f)/sr) * np.sin(np.pi*np.clip(t/dur,0,1))**2
save('whoosh.wav', x * env(n, 0.02, 0.25), peak=0.7)

# Create mbpack
manifest = {
    "format": "MicBoard.SoundPack",
    "version": 1,
    "name": "Starter 整活包",
    "author": "MicBoard",
    "createdAt": "2026-12-11T00:00:00",
    "sounds": []
}
entries = [
    ("airhorn.wav", "Airhorn 起飞", "整活", "#3B82F6", 0.9, False),
    ("boing.wav", "Boing 弹簧", "整活", "#22C55E", 0.85, False),
    ("ding.wav", "Ding 正确", "游戏", "#22C55E", 0.8, False),
    ("buzzer.wav", "Buzzer 错误", "游戏", "#EF4444", 0.8, False),
    ("drumroll.wav", "Drumroll 鼓点", "整活", "#EF4444", 0.8, False),
    ("whoosh.wav", "Whoosh 呼", "其他", "#60A5FA", 0.75, False),
]
for fn, name, cat, color, vol, loop in entries:
    manifest["sounds"].append({
        "name": name, "file": "audio/"+fn, "category": cat, "color": color,
        "volume": vol, "loop": loop, "allowOverlap": False
    })

pack_path = r'F:\AIchat\bgm播放器\assets\Starter.mbpack'
with zipfile.ZipFile(pack_path, 'w', zipfile.ZIP_DEFLATED) as z:
    z.writestr('manifest.json', json.dumps(manifest, ensure_ascii=False, indent=2))
    for fn, *_ in entries:
        z.write(os.path.join(outdir, fn), 'audio/'+fn)
print('done', outdir, pack_path)
