import React from 'react';
import { registerRoot, Composition, AbsoluteFill, Img, Sequence, staticFile, useCurrentFrame, interpolate, Easing } from 'remotion';
import track from './fpv.json';

// Every time is a beat of the music (129.96 BPM at 30 fps). The drop is beat 68.
const FPB = 30 * 60 / 129.96, B = (n) => Math.round(n * FPB), TOTAL = B(154);
const FONT = '"Segoe UI Variable Display","Segoe UI",sans-serif', GOLD = '#F6CE7E', NAVY = '#0B1A40', CREAM = '#FFF8EA';
const out = Easing.bezier(0.16, 1, 0.3, 1), io = Easing.bezier(0.65, 0, 0.2, 1), inn = Easing.bezier(0.6, 0, 0.9, 0.3), lin = Easing.linear;
const cl = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' };
const k = (f, a, b, from, to, easing = out) => interpolate(f, [B(a), B(b)], [from, to], { ...cl, easing });
const T = (size, weight = 700) => ({ font: `${weight} ${size}px/1.15 ${FONT}`, letterSpacing: -size * 0.02, color: CREAM });
const SHADE = '0 2px 6px rgba(0,0,0,.45), 0 6px 40px rgba(0,0,0,.55)';

// Film as numbered pictures. useCurrentFrame counts from the start of the shot.
const Shot = ({ name, n, from = 0, style }) => { const f = useCurrentFrame(); return <Img src={staticFile(`${name}/${Math.max(0, Math.min(n - 1, from + f))}.jpg`)} style={{ position: 'absolute', width: 1920, height: 1080, ...style }} />; };
const Cut = ({ a, b, children }) => <Sequence from={B(a)} durationInFrames={B(b) - B(a)}>{children}</Sequence>;
const LEN = { gate: 204, rise: 315, walk: 135, drive: 135, fly: 94, library: 45, theatre: 45, auditorium: 45, hall: 45, fpv: 454, day: 232, rain: 121, night: 329 };

// Words come up out of a line, one after another, and leave the same way.
const Words = ({ f, text, at, end, gap = 0.22, style, hot }) => <span style={{ display: 'inline-block', whiteSpace: 'pre' }}>{text.split(' ').map((w, i, all) => {
  const a = at + i * gap, gone = k(f, end - 0.9 + i * 0.06, end + i * 0.06, 0, 1, inn);
  return <span key={i} style={{ display: 'inline-block', overflow: 'hidden', padding: '.1em .06em .22em', margin: '-.1em -.06em -.22em' }}><span style={{ display: 'inline-block', transform: `translateY(${k(f, a, a + 1.5, 118, 0) - 118 * gone}%)`, color: hot && hot.includes(i) ? GOLD : undefined, ...style }}>{w}{i < all.length - 1 ? '\u00A0' : ''}</span></span>; })}</span>;
const Line = ({ f, at, end, text, size = 62, y = 860, hot, weight = 650, x = 0, align = 'center' }) => <div style={{ position: 'absolute', left: align === 'left' ? 120 : 0, width: align === 'left' ? 1700 : 1920, top: y, textAlign: align, ...T(size, weight), textShadow: SHADE, transform: `translateX(${x}px)` }}><Words {...{ f, text, at, end, hot }} /></div>;
const Under = ({ from = 0.6, a = 0.5 }) => <AbsoluteFill style={{ background: `linear-gradient(180deg, transparent ${from * 100}%, rgba(4,8,20,${a}))` }} />;

/* 1. The plan draws itself, then turns into the real campus (14–36) */
const Plan = () => {
  const f = useCurrentFrame() + B(14), draw = k(f, 14, 19.5, 0, 1500, Easing.bezier(0.3, 0, 0.4, 1)), wipe = k(f, 24, 29, 0, 2100, Easing.bezier(0.55, 0, 0.35, 1)), cx = 750, cy = 300, wx = 962, wy = 560;
  const ring = `radial-gradient(circle at ${cx}px ${cy}px, #000 ${Math.max(0, draw - 260)}px, transparent ${draw}px)`, hole = `radial-gradient(circle at ${wx}px ${wy}px, transparent ${Math.max(0, wipe - 6)}px, #000 ${wipe}px)`, grid = `rgba(150,190,255,${k(f, 14, 16, 0, 0.13)})`;
  return <AbsoluteFill style={{ background: NAVY }}>
    <Shot name="rise" n={LEN.rise} style={{ transform: `scale(${1})` }} />
    {wipe < 2080 && <AbsoluteFill style={{ WebkitMaskImage: hole, maskImage: hole }}>
      <AbsoluteFill style={{ background: `radial-gradient(1300px 900px at ${cx}px ${cy + 100}px, #17337A, ${NAVY} 78%)` }} />
      <AbsoluteFill style={{ backgroundImage: `linear-gradient(${grid} 2px, transparent 2px), linear-gradient(90deg, ${grid} 2px, transparent 2px)`, backgroundSize: '96px 96px', backgroundPosition: '6px 26px' }} />
      <AbsoluteFill style={{ WebkitMaskImage: ring, maskImage: ring, mixBlendMode: 'screen' }}><Shot name="lines" n={222} /></AbsoluteFill>
      <div style={{ position: 'absolute', left: cx - draw, top: cy - draw, width: 2 * draw, height: 2 * draw, borderRadius: '50%', border: '3px solid rgba(246,206,126,.55)', boxShadow: '0 0 60px rgba(246,206,126,.35)', opacity: 1 - k(f, 18, 19.4, 0, 1, lin) }} />
    </AbsoluteFill>}
    {wipe > 0 && wipe < 2080 && <div style={{ position: 'absolute', left: wx - wipe, top: wy - wipe, width: 2 * wipe, height: 2 * wipe, borderRadius: '50%', border: `6px solid ${GOLD}`, boxShadow: `0 0 90px 12px rgba(246,206,126,.6), inset 0 0 90px 12px rgba(246,206,126,.35)` }} />}
    <Under a={0.55} />
    <Line f={f} at={15.2} end={24} text="Drawn from photos and video of the real campus." y={840} size={56} hot={[2, 4]} />
    <Line f={f} at={27.4} end={35.6} text="Then built, piece by piece." y={840} size={66} />
  </AbsoluteFill>; };

/* 2. Big letters stand on the campus itself; a small line explains them (36–60) */
const Way = ({ name, a, text }) => { const f = useCurrentFrame() + B(a), e = { walk: 45, drive: 54, fly: 60 }[name]; return <AbsoluteFill><Shot name={name} n={LEN[name]} /><Under from={0.66} a={0.6} /><Line f={f} at={a + (name === 'fly' ? 0.3 : 1.6)} end={e - (name === 'fly' ? 1.4 : 0.2)} text={text} y={856} size={54} align="left" /></AbsoluteFill>; };

/* 3. Doors open faster and faster (60–66), then nothing (66–68) */
const Room = ({ name, a, n, label }) => { const f = useCurrentFrame() + B(a); return <AbsoluteFill style={{ overflow: 'hidden' }}><Shot name={name} n={n} from={name === 'library' ? 6 : 4} style={{ transform: `scale(${k(f, a, a + 0.9, 1.22, 1.02)})`, filter: `blur(${k(f, a, a + 0.45, 9, 0)}px) saturate(1.08)` }} /><Under a={0.62} /><div style={{ position: 'absolute', left: 0, width: 1920, top: 852, textAlign: 'center', ...T(62, 650), textShadow: SHADE, letterSpacing: k(f, a, a + 1.4, 8, -1), opacity: k(f, a, a + 0.25, 0, 1) }}>{label}</div></AbsoluteFill>; };
const Hush = () => { const f = useCurrentFrame() + B(66); return <AbsoluteFill style={{ background: '#000' }}><Line f={f} at={66.05} end={69} text="Ready?" y={490} size={84} weight={600} /></AbsoluteFill>; };

/* 4. One drone flight. Labels hang in the air over the real places (68–100) */
const TAGS = ['Main gate', 'Fountain garden', 'Academic Block A', 'Academic Block B', 'Administration Block'];
const SHOW = [[0.05, 1.3], [6.2, 8.0], [8.9, 11.7], [11.9, 14.4], [99, 99]];   // seconds in which each label may be seen
const Flight = () => {
  const f = useCurrentFrame(), s = f / 30, g = f + B(68), row = track[Math.min(track.length - 1, f)];
  return <AbsoluteFill><Shot name="fpv" n={LEN.fpv} />
    {TAGS.map((t, i) => { const [x, y] = row[i], [a, b] = SHOW[i], p = interpolate(s, [a, a + 0.45], [0, 1], { ...cl, easing: out }), leave = interpolate(s, [b - 0.25, b], [1, 0], cl), px = x * 1920, py = y * 1080; if (p <= 0 || leave <= 0 || row[i][2] < 2 || px < -200 || px > 2120) return null;
      return <div key={t} style={{ position: 'absolute', left: px, top: py, opacity: Math.min(1, p * 1.6) * leave }}>
        <div style={{ position: 'absolute', left: -7, top: -7, width: 14, height: 14, borderRadius: 7, background: GOLD, boxShadow: '0 0 18px rgba(246,206,126,.9)' }} />
        <div style={{ position: 'absolute', left: -2, top: -96 * p, width: 4, height: 96 * p, background: GOLD }} />
        <div style={{ position: 'absolute', left: 0, top: -96 * p - 66, transform: 'translateX(-50%)', whiteSpace: 'nowrap', padding: '8px 26px 12px', borderRadius: 14, background: 'rgba(11,26,64,.88)', ...T(40, 650), clipPath: `inset(0 ${50 - 50 * p}% round 14px)` }}>{t}</div></div>; })}
    <Under from={0.66} a={0.5 * k(g, 92, 94, 0, 1)} />
    <Line f={g} at={93} end={99.9} text="One flight. The whole campus." y={880} size={66} hot={[0, 1]} />
    <AbsoluteFill style={{ background: '#fff', opacity: k(g, 68, 69, 0.95, 0, Easing.out(Easing.quad)) }} />
  </AbsoluteFill>; };

/* 5. A whole day in seven seconds, then rain (100–124) */
// the same curve as the film camera's clock: 5.7 h, 12.6 h after 3.7 s, 20.2 h at the end
const hour = (t) => { const K = [[0, 5.7], [3.7, 12.6], [7.736, 20.2]], i = t < 3.7 ? 0 : 1, [t0, a] = K[i], [t1, b] = K[i + 1], d = t1 - t0, s0 = 6.9 / 3.7, s1 = 7.6 / 4.036, m = (s0 * 4.036 + s1 * 3.7) / 7.736, u = Math.min(1, (t - t0) / d), u2 = u * u, u3 = u2 * u; return (2 * u3 - 3 * u2 + 1) * a + (u3 - 2 * u2 + u) * d * (i ? m : 0) + (3 * u2 - 2 * u3) * b + (u3 - u2) * d * (i ? 0 : m); };
const Day = () => { const f = useCurrentFrame(), g = f + B(100), h = hour(f / 30), hh = Math.floor(h), mm = Math.floor((h - hh) * 6) * 10, p = (h - 5.7) / 14.5, up = Math.sin(Math.PI * Math.min(1, Math.max(0, (h - 6) / 12))), day = h > 6 && h < 18;
  const X = 260, W = 1400, px = X + W * p, py = 210 - 120 * Math.sin(Math.PI * p);
  return <AbsoluteFill><Shot name="day" n={LEN.day} /><AbsoluteFill style={{ background: 'linear-gradient(180deg, rgba(4,8,20,.34), transparent 34%, transparent 62%, rgba(4,8,20,.55))' }} />
    <svg width="1920" height="1080" style={{ position: 'absolute', opacity: k(g, 100.2, 101.4, 0, 1) }}><path d={Array.from({ length: 61 }, (_, i) => `${i ? 'L' : 'M'}${X + W * i / 60} ${210 - 120 * Math.sin(Math.PI * i / 60)}`).join('')} fill="none" stroke="rgba(255,255,255,.55)" strokeWidth="4" strokeDasharray="2 14" strokeLinecap="round" />
      <circle cx={px} cy={py} r={58} fill={day ? 'rgba(255,214,120,.35)' : 'rgba(190,210,255,.25)'} /><circle cx={px} cy={py} r={27} fill={day ? '#FFD678' : '#DDE7FF'} />{!day && <circle cx={px + 13} cy={py - 8} r={22} fill="#141D3C" />}</svg>
    <Line f={g} at={100.3} end={115.8} text="Any hour." y={836} size={110} weight={750} align="left" />
    <div style={{ position: 'absolute', right: 120, top: 836, ...T(110, 600), fontVariantNumeric: 'tabular-nums', textShadow: SHADE, opacity: k(g, 100.4, 101.4, 0, 1) }}>{String(hh).padStart(2, '0')}:{String(mm).padStart(2, '0')}</div>
  </AbsoluteFill>; };
const Rain = () => { const f = useCurrentFrame(), g = f + B(116), fl = Math.max(k(g, 116, 116.5, 0.75, 0, lin), g > B(116.75) ? k(g, 116.75, 117.6, 0.4, 0, lin) : 0); return <AbsoluteFill><Shot name="rain" n={LEN.rain} style={{ filter: 'brightness(1.22) contrast(1.06)' }} /><AbsoluteFill style={{ background: '#CFE0FF', opacity: fl, mixBlendMode: 'screen' }} /><Under a={0.55} /><Line f={g} at={116.4} end={123.8} text="Any weather." y={836} size={110} weight={750} align="left" /></AbsoluteFill>; };

/* 6. The real screens of the app, tilted in space (124–132) */
const Screen = ({ src, style }) => <div style={{ position: 'absolute', width: 1920, height: 1080, borderRadius: 26, overflow: 'hidden', boxShadow: '0 60px 140px rgba(0,0,0,.65), 0 0 0 3px rgba(255,255,255,.18)', ...style }}><Img src={staticFile(src)} style={{ width: 1920, height: 1080 }} /></div>;
const Back = () => <AbsoluteFill><Shot name="blur" n={1} style={{ transform: 'scale(1.1)' }} /><AbsoluteFill style={{ background: 'rgba(8,18,46,.62)' }} /></AbsoluteFill>;
const PINS = [[1.85, 0.545, 0.62, 'Fountain garden']];
const Map = () => { const g = useCurrentFrame() + B(124), p = k(g, 124, 125.8, 0, 1), z = k(g, 124, 128.4, 0.92, 1.12, Easing.out(Easing.sin)); return <AbsoluteFill style={{ perspective: 2200 }}><Back />
  <Screen src="ui-map.jpg" style={{ transform: `translate3d(${330 + 60 * (1 - p)}px, ${(1 - p) * 420 + 20}px, 0) rotateX(${10 + 26 * (1 - p)}deg) rotateY(${k(g, 124, 128.4, -24, -15, Easing.out(Easing.sin))}deg) rotateZ(2deg) scale(${z})` }} />
  <AbsoluteFill style={{ background: 'linear-gradient(90deg, rgba(6,14,36,.94) 8%, rgba(6,14,36,.72) 30%, transparent 52%)' }} />
  <div style={{ position: 'absolute', left: 120, top: 410 }}>{['Find', 'any', 'place.'].map((w, i) => <div key={w} style={{ ...T(118, 750), height: 128 }}><Words f={g} text={w} at={124.2 + i * 0.35} end={130} hot={i === 2 ? [0] : null} /></div>)}</div></AbsoluteFill>; };
const Home = () => { const g = useCurrentFrame() + B(128), p = k(g, 128, 129.8, 0, 1); return <AbsoluteFill style={{ perspective: 2200 }}><Back />
  <Screen src="ui-home.jpg" style={{ transform: `translate3d(${-190 - 60 * (1 - p)}px, ${(1 - p) * 420 + 6}px, 0) rotateX(${8 + 26 * (1 - p)}deg) rotateY(${k(g, 128, 132.4, 24, 14, Easing.out(Easing.sin))}deg) rotateZ(-2deg) scale(${k(g, 128, 132.4, 0.86, 0.96, Easing.out(Easing.sin))})` }} />
  <AbsoluteFill style={{ background: 'linear-gradient(250deg, rgba(6,14,36,.96) 6%, rgba(6,14,36,.78) 30%, transparent 50%)' }} />
  <div style={{ position: 'absolute', right: 110, top: 220, textAlign: 'right' }}>{['Go your', 'own way.'].map((w, i) => <div key={w} style={{ ...T(118, 750), height: 128 }}><Words f={g} text={w} at={128.2 + i * 0.4} end={134} hot={i ? [0, 1] : null} /></div>)}</div></AbsoluteFill>; };

/* 7. Dark. Then the name lights up (132–154) */
const rnd = (n) => { const x = Math.sin(n * 127.1 + 311.7) * 43758.5453; return x - Math.floor(x); };
const Night = () => { const f = useCurrentFrame(), g = f + B(132), lit = k(g, 136, 136.8, 0.3, 0, Easing.out(Easing.quad)), e = k(g, 141.2, 143, 0, 1);
  return <AbsoluteFill><Shot name="night" n={LEN.night} style={{ filter: `brightness(${k(g, 132, 135, 0.55, 0.9, lin) + k(g, 136, 136.4, 0, 0.22)})` }} />
    <AbsoluteFill style={{ background: '#FFD98F', opacity: g >= B(136) ? lit : 0, mixBlendMode: 'screen' }} />
    {Array.from({ length: 46 }, (_, i) => { const life = ((g - B(136)) / 30 * (0.05 + 0.06 * rnd(i)) + rnd(i + 90)) % 1, on = k(g, 136.2, 139, 0, 1); return <div key={i} style={{ position: 'absolute', left: 1920 * rnd(i + 7) + 40 * Math.sin(life * 6 + i), top: 1080 - 900 * life, width: 4 + 5 * rnd(i + 3), height: 4 + 5 * rnd(i + 3), borderRadius: 9, background: '#FFDc96', filter: `blur(${rnd(i + 5) * 2}px)`, opacity: on * Math.sin(Math.PI * life) * 0.75 }} />; })}
    <AbsoluteFill style={{ background: 'linear-gradient(180deg, rgba(3,7,24,.75), rgba(3,7,24,.35) 50%, transparent 66%)', opacity: e }} />
    <Img src={staticFile('crest.png')} style={{ position: 'absolute', left: 960 - 88, top: 62, width: 176, height: 176, objectFit: 'contain', opacity: k(g, 141.2, 142.4, 0, 1), transform: `scale(${k(g, 141.2, 143.4, 0.7, 1)}) translateY(${k(g, 141.2, 143.4, 30, 0)}px)` }} />
    <div style={{ position: 'absolute', top: 246, width: 1920, textAlign: 'center', ...T(124, 700) }}><Words f={g} text="University of Rasul" at={142} end={170} gap={0.3} /></div>
    <div style={{ position: 'absolute', top: 392, width: 1920, textAlign: 'center', ...T(62, 500), color: GOLD }}><Words f={g} text="Campus Explorer" at={143.2} end={170} gap={0.25} /></div>
    <div style={{ position: 'absolute', top: 492, width: 1920, textAlign: 'center', ...T(38, 500), letterSpacing: 0, opacity: k(g, 144.6, 146, 0, 0.92, lin) }}>Free for Windows&nbsp; · &nbsp;by EEPIT&nbsp; · &nbsp;Developed by Muhammad Bilal</div>
    <AbsoluteFill style={{ background: '#000', opacity: k(g, 152, 153.9, 0, 1, lin) }} />
  </AbsoluteFill>; };

const Gate = () => { const f = useCurrentFrame(); return <AbsoluteFill style={{ background: '#000' }}><Shot name="gate" n={LEN.gate} style={{ opacity: k(f, 0.3, 4.4, 0, 1, Easing.inOut(Easing.quad)), transform: `scale(${1 + k(f, 12.6, 14, 0, 0.5, inn)})`, filter: `blur(${k(f, 12.9, 14, 0, 10, inn)}px)` }} /><Under a={0.55} /><Line f={f} at={5} end={12.9} text="It starts at a gate." y={840} size={66} hot={[4]} /><AbsoluteFill style={{ background: NAVY, opacity: k(f, 13, 14, 0, 1, lin) }} /></AbsoluteFill>; };

// Wide cinema bars until the drop, when the picture opens up.
const Bars = () => { const f = useCurrentFrame(), h = f < B(68) ? 118 : k(f, 68, 69.4, 118, 0); return h > 0.5 ? <><div style={{ position: 'absolute', top: 0, width: 1920, height: h, background: '#000' }} /><div style={{ position: 'absolute', bottom: 0, width: 1920, height: h, background: '#000' }} /></> : null; };
const Trailer = () => <AbsoluteFill style={{ background: '#000' }}>
  <Cut a={0} b={14}><Gate /></Cut><Cut a={14} b={36}><Plan /></Cut>
  <Cut a={36} b={45}><Way name="walk" a={36} text="On foot, at your own pace." /></Cut><Cut a={45} b={54}><Way name="drive" a={45} text="By car, along the campus roads." /></Cut><Cut a={54} b={60}><Way name="fly" a={54} text="By drone, over all of it." /></Cut>
  <Cut a={60} b={61.5}><Room name="library" a={60} n={45} label="Central library" /></Cut><Cut a={61.5} b={63}><Room name="theatre" a={61.5} n={45} label="Lecture theatre" /></Cut><Cut a={63} b={64.5}><Room name="auditorium" a={63} n={45} label="Auditorium" /></Cut><Cut a={64.5} b={66}><Room name="hall" a={64.5} n={45} label="Multipurpose Hall" /></Cut>
  <Cut a={66} b={68}><Hush /></Cut><Cut a={68} b={100}><Flight /></Cut><Cut a={100} b={116}><Day /></Cut><Cut a={116} b={124}><Rain /></Cut><Cut a={124} b={128}><Map /></Cut><Cut a={128} b={132}><Home /></Cut><Cut a={132} b={154}><Night /></Cut>
  <AbsoluteFill style={{ background: 'radial-gradient(ellipse at center, transparent 58%, rgba(0,0,0,.30) 100%)' }} /><Bars />
</AbsoluteFill>;
registerRoot(() => <Composition id="Trailer" component={Trailer} durationInFrames={TOTAL} fps={30} width={1920} height={1080} />);
