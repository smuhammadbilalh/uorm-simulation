import { pack, video } from './lib.mjs'; const u = process.env.REUSE ? 'build' : await pack('src/index.jsx', 'build'); const a = process.argv.slice(2).map(Number);
await video(u, 'Trailer', a.length ? `part-${a[0]}.mp4` : 'video.mp4', { crf: 14, timeoutInMilliseconds: 120000, ...(a.length ? { frameRange: a } : {}) }); process.exit(0);
