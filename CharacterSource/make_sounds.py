#!/usr/bin/env python3
"""Makes every sound of the game from scratch with numpy. No recordings are used.
Usage: make_sounds.py <output folder>"""
import sys, os, wave, numpy as np
SR = 44100; out = sys.argv[1]; os.makedirs(out, exist_ok=True)
rng = np.random.default_rng(7)
T = lambda d: np.arange(int(d*SR))/SR
def noise(n, lo, hi):
    """Noise between two frequencies. It loops without a seam."""
    f = np.fft.rfftfreq(n, 1/SR); m = 1/(1+(lo/np.maximum(f, 1))**4)/(1+(f/hi)**4)
    x = np.fft.irfft(np.fft.rfft(rng.standard_normal(n))*m, n); return x/np.sqrt(np.mean(x*x))
def sweep(t, a, b, k): return np.sin(2*np.pi*np.cumsum(b+(a-b)*np.exp(-t*k))/SR)
def env(t, attack, decay, start=0.):
    u = t-start; return np.where(u < 0, 0, np.minimum(1, np.maximum(u, 0)/attack)*np.exp(-np.maximum(u-attack, 0)/decay))
def pops(n, times, amps, lo, hi, decay, loop=False):
    y = np.zeros(n)
    for at, a in zip(times, amps):
        d = np.arange(int(decay*7*SR))/SR; p = noise(len(d)+512, lo, hi)[:len(d)]*np.exp(-d/decay)*a; i = int(at*SR)
        if loop: np.add.at(y, (i+np.arange(len(p))) % n, p)
        elif i < n: e = min(n, i+len(p)); y[i:e] += p[:e-i]
    return y
def save(name, x, peak, drive=0, loop=False):
    x = x/np.max(np.abs(x))
    if drive: x = np.tanh(x*drive)
    if not loop: e = min(len(x)//4, int(.03*SR)); x[-e:] *= np.linspace(1, 0, e); x[:24] *= np.linspace(0, 1, 24)
    x = x/np.max(np.abs(x))*peak
    with wave.open(f'{out}/{name}.wav', 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x*32767).astype('<i2').tobytes())

for i in range(6):                                                   # boot on short grass: heel, then toe
    t = T(.2); n = len(t); toe = rng.uniform(.045, .065); f = rng.uniform(.9, 1.12)
    x = .9*sweep(t, 150*f, 62*f, 45)*env(t, .002, .028) + .30*noise(n, 180, 1500*f)*env(t, .002, .022) \
      + .13*noise(n, 700, 4200*f)*env(t, .006, .024, toe) + .25*sweep(t, 120*f, 70, 40)*env(t, .003, .02, toe) \
      + pops(n, rng.uniform(.0, .11, 9), rng.uniform(.03, .12, 9), 1500, 6000, .003)
    save(f'Footstep{i+1}', x, .8)
for i in range(2):                                                   # landing after a jump: both feet
    t = T(.34); n = len(t); gap = .022+.012*i
    x = sweep(t, 140, 48, 28)*env(t, .002, .06) + .7*sweep(t, 150, 55, 30)*env(t, .002, .05, gap) + .33*noise(n, 150, 1700)*env(t, .002, .04) \
      + .25*noise(n, 200, 2400)*env(t, .002, .035, gap) + pops(n, rng.uniform(0, .2, 16), rng.uniform(.03, .14, 16), 1200, 6000, .004)
    save(f'Land{i+1}', x, .85)
for i in range(2):                                                   # throwing the fireball: fwoosh
    t = T(.55); n = len(t); a = np.exp(-((t-.10)/.07)**2); b = np.exp(-((t-.17)/.11)**2)
    x = .55*noise(n, 250, 900)*b + .42*noise(n, 700, 3200+500*i)*a + 1.0*sweep(t, 190+20*i, 55, 9)*env(t, .03, .13) + .3*noise(n, 90, 380)*env(t, .05, .16) \
      + pops(n, rng.uniform(.08, .42, 14), rng.uniform(.08, .28, 14), 900, 5000, .005)
    save(f'FireballThrow{i+1}', x, .85, 1.2)
t = T(2.); n = len(t); flutter = 1+.35*np.interp(t, np.linspace(0, 2, 41), (lambda r: np.append(r, r[0]))(rng.standard_normal(40)))   # flying fire, loops
save('FireballFly', .8*noise(n, 70, 420)*flutter + .28*noise(n, 400, 2200)*flutter + pops(n, rng.uniform(0, 2, 46), rng.uniform(.2, .8, 46), 900, 5500, .004, True), .7, 1., True)
for i in range(3):                                                   # explosion
    t = T(1.5); n = len(t); k = 1+.12*(i-1)
    x = 1.5*sweep(t, 130*k, 33, 9)*env(t, .003, .28) + .95*noise(n, 40, 260*k)*env(t, .006, .30) + .6*noise(n, 200, 1300*k)*env(t, .003, .13) \
      + .45*noise(n, 900, 7000)*env(t, .001, .035) + pops(n, .08+rng.exponential(.28, 40), rng.uniform(.05, .32, 40), 700, 4500, .006)
    save(f'Explosion{i+1}', x, .97, 2.0)
D = float(sys.argv[2]) if len(sys.argv) > 2 else 1.
t = T(D); n = len(t); u = t/D; ph = np.cumsum(58+75*u**1.5)/SR                                  # rival charging up
buzz = sum(np.sin(2*np.pi*h*ph+h*h)/h**.7 for h in range(1, 22)); gate = .55+.45*np.sign(np.sin(2*np.pi*np.cumsum(13+34*u)/SR)+.6*noise(n, 1, 25))
gate = np.convolve(gate, np.ones(130)/130, 'same')
at = D*np.sqrt(rng.uniform(0, 1, 110)); whine = np.sin(2*np.pi*np.cumsum(500+1700*u**2)/SR)
save('LightningCharge', (.16*buzz*gate + .16*whine*u)*(.15+.85*u) + pops(n, at, .15+.6*(at/D)*rng.uniform(.3, 1, 110), 1800, 9000, .0025), .7, 1.2)
for i in range(3):                                                   # lightning: crack, then thunder
    t = T(1.4); n = len(t); m = 12+3*i; at = np.sort(rng.exponential(.055, m)); ph = 118+11*i
    saw = 2*((t*ph+.02*np.cumsum(noise(n, 1, 60))/SR*60) % 1)-1
    x = 1.1*noise(n, 700, 11000)*env(t, .0006, .022) + pops(n, at, .85*np.exp(-at/.12)*rng.uniform(.5, 1, m), 900, 10000, .007) + .55*saw*noise(n, 5, 90)*env(t, .002, .075) \
      + 1.0*sweep(t, 230, 42, 22)*env(t, .002, .10) + .75*noise(n, 40, 230)*(1+.5*np.sin(2*np.pi*(5+i)*t))*env(t, .03, .33) + .22*noise(n, 150, 900)*env(t, .01, .2)
    save(f'LightningStrike{i+1}', x, .95, 1.8)
t = T(.8); n = len(t); at = rng.exponential(.17, 60)                  # sparks where it lands
save('LightningHit', .8*sweep(t, 170, 50, 30)*env(t, .002, .05) + .28*noise(n, 1500, 8000)*env(t, .002, .11) + pops(n, at, .7*np.exp(-at/.3)*rng.uniform(.3, 1, 60), 2000, 10000, .003), .8, 1.2)
for i in range(3):                                                   # somebody gets hit
    t = T(.24); n = len(t); f = 1+.14*(i-1)
    save(f'BodyHit{i+1}', 1.2*sweep(t, 230*f, 58*f, 32)*env(t, .001, .05) + .5*noise(n, 250, 1500*f)*env(t, .001, .018) + .2*noise(n, 1200, 5000)*env(t, .001, .009), .9, 1.6)

t = T(.6); n = len(t); g = lambda c, w: np.exp(-((t-c)/w)**2)          # ground pound: jumping up
save('PoundJump', .6*noise(n, 300, 1100)*g(.12, .10) + .5*noise(n, 900, 4000)*g(.2, .13) + .9*np.sin(2*np.pi*np.cumsum(90+420*t/.6)/SR)*env(t, .02, .16) + .8*sweep(t, 170, 50, 30)*env(t, .002, .05), .85, 1.2)
t = T(.45); n = len(t); u = t/.45                                      # coming down: a falling whistle and wind
save('PoundFall', (.5*np.sin(2*np.pi*np.cumsum(1500-1050*u)/SR) + .18*np.sin(2*np.pi*np.cumsum(3000-2100*u)/SR) + .75*noise(n, 500, 3500))*np.minimum(1, u*3)*(.35+.65*u), .8, 1.1)
for i in range(2):                                                    # firebomb: deeper and longer than a fireball
    t = T(2.4); n = len(t); k = 1-.1*i
    x = 1.9*sweep(t, 115*k, 27, 6)*env(t, .003, .45) + 1.1*noise(n, 30, 190*k)*env(t, .008, .5) + .7*noise(n, 150, 1100)*env(t, .003, .2) + .5*noise(n, 900, 7500)*env(t, .001, .045) \
      + .45*noise(n, 200, 1500)*env(t, .12, .42) + pops(n, .1+rng.exponential(.5, 70), rng.uniform(.05, .3, 70), 700, 5000, .006)
    save(f'FirePound{i+1}', x, .98, 2.2)
for i in range(2):                                                    # electricity bomb: crack, buzzing arcs, thunder
    t = T(2.4); n = len(t); at = np.sort(rng.exponential(.2, 55)); ph = 98+12*i
    saw = 2*((t*ph+.02*np.cumsum(noise(n, 1, 60))/SR*60) % 1)-1
    x = 1.2*noise(n, 600, 11000)*env(t, .0006, .03) + pops(n, at, .8*np.exp(-at/.35)*rng.uniform(.4, 1, 55), 900, 10000, .006) + .5*saw*np.abs(noise(n, 5, 60))*env(t, .004, .28) \
      + 1.5*sweep(t, 190, 30, 10)*env(t, .002, .26) + .95*noise(n, 35, 200)*(1+.5*np.sin(2*np.pi*(4+i)*t))*env(t, .03, .55)
    save(f'ElectricPound{i+1}', x, .97, 2.0)

t = T(2.); n = len(t); beat = (t*12) % 1                               # barrage: roaring fire with a push for every fireball, loops
save('BarrageLoop', (.8*noise(n, 60, 380) + .4*noise(n, 400, 2600))*(.45+.75*np.exp(-beat*3.2)*np.minimum(1, beat*14)) + .55*np.sin(2*np.pi*74*t)*np.exp(-beat*4) \
  + pops(n, rng.uniform(0, 2, 40), rng.uniform(.15, .5, 40), 900, 5000, .004, True), .8, 1.3, True)
for i in range(3):                                                    # one small fireball of the barrage lands
    t = T(.4); n = len(t); k = 1+.13*(i-1)
    save(f'SmallFire{i+1}', 1.2*sweep(t, 190*k, 60, 24)*env(t, .002, .06) + .6*noise(n, 150, 1500*k)*env(t, .002, .05) + pops(n, .02+rng.exponential(.07, 9), rng.uniform(.05, .25, 9), 900, 5000, .004), .85, 1.5)
t = T(2.); n = len(t); buzz = sum(np.sin(2*np.pi*h*60*t+h*h)/h**.75 for h in range(1, 26))   # two thunderbolts: mains hum and crackle, loops
save('BeamLoop', .3*buzz*(.7+.3*np.sign(np.sin(2*np.pi*31*t))) + .35*noise(n, 1500, 9000)*(1+.6*noise(n, 8, 40)) + .5*noise(n, 50, 260) + pops(n, rng.uniform(0, 2, 150), rng.uniform(.2, .9, 150), 1500, 10000, .003, True), .8, 1.2, True)

t = T(.9); n = len(t); u = t/.9                                       # shield going up: a rising glassy shimmer
glass = lambda f, d, s=0: sum(np.sin(2*np.pi*f*k*t+k*k)*env(t, .003, d/(1+.5*i), s)/(1+i) for i, k in enumerate((1, 2.32, 4.25, 6.63)))
save('ShieldCast', sum(.5*glass(f, .28, .055*i) for i, f in enumerate((523, 659, 784, 1047, 1319))) + .35*noise(n, 1500, 7000)*np.exp(-((t-.16)/.12)**2) + .7*np.sin(2*np.pi*np.cumsum(110+190*u)/SR)*env(t, .06, .2), .8, 1.1)
t = T(2.); n = len(t)                                                 # standing: soft hum, loops
save('ShieldHum', sum(a*np.sin(2*np.pi*f*t)*(1+.25*np.sin(2*np.pi*m*t)) for f, a, m in ((110, 1, .5), (165, .5, 1), (220, .45, 1.5), (440, .12, 2.5))) + .06*noise(n, 1200, 5000), .6, 0, True)
for i in range(3):                                                    # something hits it
    t = T(.5); n = len(t); f = 700*(1+.12*(i-1))
    save(f'ShieldHit{i+1}', glass(f, .13) + .9*sweep(t, 260, 90, 24)*env(t, .002, .07) + .3*noise(n, 1500, 9000)*env(t, .001, .02), .8, 1.3)
t = T(1.3); n = len(t); at = .01+rng.exponential(.16, 55)              # breaking glass
x = .9*noise(n, 1200, 11000)*env(t, .0008, .05) + 1.1*sweep(t, 300, 55, 14)*env(t, .002, .14)
for a in at: x += rng.uniform(.08, .32)*np.sin(2*np.pi*rng.uniform(1800, 6500)*t)*env(t, .0008, rng.uniform(.02, .07), a)
save('ShieldBreak', x, .9, 1.5)
t = T(.7); n = len(t)                                                 # time is up: falling shimmer
save('ShieldEnd', sum(.5*glass(f, .22, .06*i) for i, f in enumerate((1047, 784, 659, 523))), .7, 1.0)

t = T(2.); n = len(t); f8 = .5+.5*np.sin(2*np.pi*8*t)                 # charging: throbbing hum with crackle, loops; the game raises the pitch
save('ChargeLoop', (np.sin(2*np.pi*130*t) + .6*np.sin(2*np.pi*195*t) + .35*np.sin(2*np.pi*390*t))*(.55+.45*f8) + .5*noise(n, 200, 1800)*(.5+.5*f8) \
     + pops(n, rng.uniform(0, 2, 60), rng.uniform(.1, .5, 60), 1200, 6000, .004, True), .8, .9, True)
t = T(.8); n = len(t)                                                 # fully charged: bright ting over a soft thump
save('ChargeFull', sum(.6*np.sin(2*np.pi*f*t)*env(t, .002, d) for f, d in ((880, .22), (1320, .18), (2640, .09))) + .8*sweep(t, 240, 90, 18)*env(t, .003, .1) + .25*noise(n, 2000, 9000)*env(t, .002, .04), .8, 1.1)
t = T(.9); n = len(t); a = np.exp(-((t-.13)/.10)**2)                  # heaving it away: a deep whoosh
save('ChargeThrow', .8*noise(n, 120, 700)*np.exp(-((t-.2)/.16)**2) + .5*noise(n, 600, 3000)*a + 1.3*sweep(t, 170, 42, 7)*env(t, .03, .22) + pops(n, rng.uniform(.1, .7, 24), rng.uniform(.1, .3, 24), 800, 5000, .006), .9, 1.4)
for i in range(2):                                                    # big explosion: long low boom
    t = T(1.9); n = len(t); f = 1-.1*i
    save(f'ChargeBoom{i+1}', 1.6*sweep(t, 150*f, 32, 6)*env(t, .003, .42) + 1.0*noise(n, 50, 500*f)*env(t, .004, .38) + .6*noise(n, 400, 5000)*env(t, .001, .10) \
         + pops(n, .1+rng.exponential(.35, 40), rng.uniform(.05, .25, 40), 700, 4500, .008), .95, 2.0)
for i in range(4):                                                   # the brawler's steps: a deep thud that shakes the ground
    t = T(.42); n = len(t); f = rng.uniform(.92, 1.08)
    x = 1.2*sweep(t, 105*f, 36*f, 24)*env(t, .003, .085) + .5*sweep(t, 210*f, 85, 40)*env(t, .002, .035) + .42*noise(n, 60, 480)*env(t, .003, .06) \
      + .16*noise(n, 500, 2600)*env(t, .003, .03) + pops(n, .02+rng.exponential(.07, 14), rng.uniform(.03, .12, 14), 900, 3800, .004)
    save(f'HeavyStep{i+1}', x, .9, 1.5)
for i in range(2):                                                   # the brawler landing after a jump or a flip
    t = T(.8); n = len(t); gap = .03+.012*i
    x = 1.4*sweep(t, 120, 30, 13)*env(t, .003, .16) + .8*sweep(t, 150, 42, 18)*env(t, .003, .09, gap) + .6*noise(n, 45, 420)*env(t, .003, .13) \
      + .28*noise(n, 300, 2600)*env(t, .002, .06) + pops(n, .03+rng.exponential(.13, 26), rng.uniform(.04, .18, 26), 800, 3800, .005)
    save(f'HeavyLand{i+1}', x, .95, 1.7)
for i in range(2):                                                   # the brawler growls before he leaps
    t = T(.75); n = len(t); u = t/.75; f = (62+9*i)*(1+.35*np.sin(np.pi*u)**2)*(1+.05*noise(n, 3, 30)); ph = np.cumsum(f)/SR
    throat = np.tanh(2.2*sum(np.sin(2*np.pi*h*ph+.7*h*h)/h**.8 for h in range(1, 26)))*(.6+.4*np.sin(2*np.pi*np.cumsum(27+6*i+8*u)/SR))
    spec = np.fft.rfft(throat+.35*noise(n, 120, 1500)); q = np.fft.rfftfreq(n, 1/SR)
    mouth = sum(a*np.exp(-((q-c)/w)**2) for a, c, w in ((1, 260, 170), (.75, 640, 190), (.35, 1350, 330), (.12, 2500, 600)))
    save(f'BrawlerGrowl{i+1}', np.fft.irfft(spec*mouth, n)*np.minimum(1, t/.07)*np.minimum(1, (.75-t)/.22), .9, 1.6)
for i in range(2):                                                   # his fist through the air
    t = T(.36); n = len(t); a = np.exp(-((t-.13)/.055)**2); b = np.exp(-((t-.16)/.08)**2)
    save(f'PunchSwing{i+1}', .8*noise(n, 160, 700+150*i)*b + .45*noise(n, 600, 2600)*a, .8)
for i in range(2):                                                   # his fist hits
    t = T(.5); n = len(t); k = 1+.1*i
    x = 1.3*sweep(t, 190*k, 42, 26)*env(t, .001, .09) + .75*noise(n, 90, 900*k)*env(t, .001, .035) + .5*noise(n, 900, 5000)*env(t, .001, .012) + .3*noise(n, 60, 300)*env(t, .004, .11)
    save(f'PunchHit{i+1}', x, .95, 1.9)
t = T(1.5); n = len(t); rub = 1+.3*np.interp(t, np.linspace(0, 1.5, 31), (lambda r: np.append(r, r[0]))(rng.standard_normal(30)))   # sliding over grass, loops
save('SlideLoop', (.8*noise(n, 180, 900) + .5*noise(n, 700, 3600))*rub + pops(n, rng.uniform(0, 1.5, 60), rng.uniform(.1, .5, 60), 1200, 6000, .004, True), .75, 1., True)
t = T(1.1); n = len(t)                                               # going up a level: four quick rising notes with a bit of sparkle
save('LevelUp', sum(np.sin(2*np.pi*f*t)*env(t, .004, .10+.09*(i == 3), .085*i) + .35*np.sin(4*np.pi*f*t)*env(t, .003, .07, .085*i) for i, f in enumerate((523, 659, 784, 1047))) \
     + .10*noise(n, 4000, 11000)*env(t, .01, .25, .25), .8, 1.1)

t = T(1.5); n = len(t)                                                # the ground breaks open under the brawler: a crack, then earth and stones
save('GroundBreak1', 1.3*sweep(t, 110, 30, 9)*env(t, .004, .30) + .9*noise(n, 45, 400)*env(t, .004, .34) + .7*noise(n, 500, 5000)*env(t, .001, .05) \
     + pops(n, .02+rng.exponential(.28, 70), rng.uniform(.08, .5, 70), 350, 2800, .009), .95, 1.7)
t = T(1.25); n = len(t); u = t/1.25                                   # his roar once he is out: like the growl, but longer, higher and with his mouth open
f = (70+42*np.sin(np.pi*np.minimum(1, u*1.25))**1.5)*(1+.06*noise(n, 3, 34)); ph = np.cumsum(f)/SR
throat = np.tanh(3.0*sum(np.sin(2*np.pi*h*ph+.7*h*h)/h**.65 for h in range(1, 34)))*(.7+.3*np.sin(2*np.pi*np.cumsum(33+10*u)/SR))
spec = np.fft.rfft(throat+.55*noise(n, 150, 3000)); q = np.fft.rfftfreq(n, 1/SR)
mouth = sum(a*np.exp(-((q-c)/w)**2) for a, c, w in ((.9, 330, 200), (1, 820, 260), (.55, 1500, 380), (.22, 2700, 700)))
save('BrawlerRoar1', np.fft.irfft(spec*mouth, n)*np.minimum(1, t/.09)*np.minimum(1, (1.25-t)/.42), .95, 1.9)
t = T(1.3); n = len(t)                                                # an enemy ranks up: a deep drum and three low brassy notes that climb
brass = lambda f, at, d: np.tanh(1.6*sum(np.sin(2*np.pi*f*h*t+.4*h)/h**1.1 for h in range(1, 9)))*env(t, .015, d, at)
save('RankUp', .55*brass(98, .02, .16) + .55*brass(117, .20, .16) + .65*brass(147, .38, .34) + 1.1*sweep(t, 130, 38, 12)*env(t, .003, .20) + .9*sweep(t, 130, 38, 12)*env(t, .003, .2, .38), .85, 1.3)
t = T(.9); n = len(t)                                                 # an upgrade hops out of the brawler: three quick glassy notes that rise
bell = lambda f, at, d: (np.sin(2*np.pi*f*t)+.45*np.sin(2*np.pi*2.76*f*t)*np.exp(-t*9)+.2*np.sin(2*np.pi*5.4*f*t)*np.exp(-t*16))*env(t, .003, d, at)
save('DropAppear', .7*bell(784, 0, .16) + .8*bell(988, .09, .18) + .9*bell(1319, .18, .30), .7)
t = T(1.2); n = len(t)                                                # the player picks it up: a rush of air, a chord and a spark
save('DropTaken', sum(a*np.sin(2*np.pi*f*t)*env(t, .006, .32, at) for f, a, at in ((523, .6, .03), (784, .6, .09), (1047, .7, .15), (1568, .45, .21))) \
     + .35*noise(n, 1500, 9000)*env(t, .10, .12) + .5*sweep(t, 220, 900, 7)*env(t, .01, .16), .75, 1.2)
