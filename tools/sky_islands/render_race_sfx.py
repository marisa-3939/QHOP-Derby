"""Render the original Sky Derby one-shots. Run with Python 3, NumPy and SciPy."""
from pathlib import Path
import numpy as np
from scipy import signal
from scipy.io import wavfile

OUT = Path(__file__).resolve().parents[2] / "Assets/Resources/SkyRaceAudio"
SR = 48000
tau = 2*np.pi


class Strike:
    def __init__(self, length, seed):
        self.wave = np.zeros(round(SR*length))
        self.rng = np.random.default_rng(seed)
        self.rand = self.rng.uniform

    def add(self, start, data):
        i = round(start*SR)
        dest = self.wave[i:i+len(data)]
        dest += data[:len(dest)]

    def layer(self, start, level, attack, decay, band=None, pitch=None):
        t = np.arange(round(7*decay*SR))/SR
        if band:
            filt = signal.butter(2, band, 'bandpass', fs=SR, output='sos')
            y = signal.sosfilt(filt, self.rng.normal(size=t.size))
            y /= y.std()
        else:
            base, bend, glide = pitch
            y = np.sin(tau*(base*t+bend*glide*(1-np.exp(-t/glide))))
        self.add(start, y*level*(-np.expm1(-t/attack))*np.exp(-t/decay))

    def grit(self, count, level, band, start, spread, decay):
        for _ in range(count):
            freq = self.rand(*band)
            self.layer(start+spread*self.rand()**1.6, level*self.rand(.25,1),
                       .00022, decay*self.rand(.45,1.4), (freq, freq*1.55))

    def save(self, name, drive, gain=1):
        x = signal.sosfilt(signal.butter(2, 42, 'highpass', fs=SR, output='sos'), self.wave)
        x = np.tanh(x*drive)
        x[-720:] *= np.linspace(1,0,720)**2
        wavfile.write(OUT/(name+'.wav'), SR, np.rint(x*gain*27600/np.max(abs(x))).astype('<i2'))


def hoof(surface, variant):
    # Heel, hollow hoof wall and toe land a few milliseconds apart.
    s = Strike(.19, 401+variant+100*['Sand','Grass','Snow'].index(surface))
    k = [1.03,.92,1.10,.97][variant]
    hard = dict(Sand=1, Grass=.72, Snow=.44)[surface]
    toe = s.rand(.009,.018)
    s.layer(.001, .61, .002, .024, pitch=(92*k, 88, .009))
    s.layer(.001, .30, .002, .023, (85,330))
    for start, gain, tuning in [(0,1,k),(toe,s.rand(.45,.8),k*1.21)]:
        for f, amp, tail in [(365,.38,.013),(645,.33,.010),(1090,.23,.007),(1780,.13,.005)]:
            s.layer(start, amp*gain*hard,.00036,tail,
                    pitch=(f*tuning*s.rand(.94,1.06),f*.13,.003))
        s.layer(start, .20*gain*hard,.00025,.006,(780,4600))
    if surface == 'Sand':
        s.layer(.003,.092,.003,.032,(1400,7600))
        s.grit(64,.083,(1800,6500),.005,.078,.0017)
    elif surface == 'Grass':
        s.layer(.002,.19,.003,.028,(260,1100))
        s.layer(.012,.078,.008,.026,(3200,6800))
        s.grit(23,.07,(900,3400),.011,.058,.003)
    else:
        for t in [0,.014,.034,.056]:
            s.layer(t,.15,.003,.016,(720,2600))
        s.grit(100,.107,(1400,5800),.002,.084,.002)
        s.layer(.025,.05,.007,.03,(4200,9800))
    s.save(f'{surface}-{variant}',1.18)


def impact(i):
    s = Strike(.38, 62+i)
    # Short leather crack above a broad body thump and a trailing harness rattle.
    k = [1,.88,1.08][i]
    s.layer(0,.34,.0006,.012,(560,4800))
    s.layer(.002,1.04,.002,.064,pitch=(57*k,141,.014))
    s.layer(.004,.55,.001,.041,(80,380))
    s.layer(.009,.37,.001,.025,pitch=(152*k,215,.008))
    s.layer(.012,.24,.002,.028,(400,1200))
    s.layer(.034,.12,.008,.046,(850,5400))
    s.grit(40,.13,(600,3400),.022,.085,.004)
    for t in [.041,.086,.116]:
        for f in (1360,2100,3480):
            s.layer(t,.057,.0005,.016,pitch=(f*k,0,.01))
    s.save(f'Impact-{i}',.94)


def dazed():
    s = Strike(1.37, 781)
    # Two answering birds. Each whistle bends continuously, with a quick
    # intake, a bright crest and a softer, breathy tail.
    calls = [
        # onset, duration, start / crest / end Hz, crest position, amplitude
        (.008, .132, 1380, 2730, 1820, .61, .86),
        (.150, .088, 1790, 3060, 2340, .70, .66),
        (.292, .157, 2070, 2530, 1220, .27, .79),
        (.490, .095, 1450, 2480, 2090, .72, .72),
        (.590, .116, 1700, 2880, 1610, .50, .68),
        (.749, .151, 2060, 2610, 1290, .31, .60),
        (.930, .078, 1610, 2730, 2240, .74, .47),
        (1.022, .173, 1830, 2430, 1190, .32, .43),
    ]
    for start, duration, low, high, end, crest, amp in calls:
        t = np.arange(round(duration*SR))/SR
        u = t/duration
        rise = np.sin(np.minimum(u/crest, 1)*np.pi/2)
        fall = np.sin(np.maximum((u-crest)/(1-crest), 0)*np.pi/2)
        freq = low+(high-low)*rise-(high-end)*fall**2
        freq *= 1+.021*np.sin(tau*(25*t+37*t*t))*u
        phase = tau*np.cumsum(freq)/SR
        env = np.sin(np.pi*u)**.85*(1-.35*u)
        chirp = amp*env*(np.sin(phase)+.105*np.sin(2*phase)+.026*np.sin(3*phase))
        s.add(start, chirp)
        s.add(start+.058, .087*chirp)
        s.layer(start, .026*amp, .008, .038, (2800,6600))
    # Whistles have much higher perceived loudness than short impacts.
    s.save('Dazed', .68, gain=.29)


if __name__ == '__main__':
    for ground in ('Sand','Grass','Snow'):
        for index in range(4):
            hoof(ground,index)
    for index in range(3):
        impact(index)
    dazed()
