// Генерирует простые звуки игры в Assets/_Game/Audio/*.wav.
// Запуск: node ArtSource/audio/gen_sfx.js  (из корня проекта)
// Всё синтезируется: шум, синусы, огибающие. Чужих файлов нет.
const fs = require('fs');
const path = require('path');

const SR = 44100;
const OUT = path.join(__dirname, '..', '..', 'Assets', '_Game', 'Audio');
fs.mkdirSync(OUT, { recursive: true });

let seed = 12345;
const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
const noise = () => rnd() * 2 - 1;

function buf(sec) { return new Float32Array(Math.round(sec * SR)); }

function write(name, data, gain = 0.9) {
  let peak = 0;
  for (const v of data) peak = Math.max(peak, Math.abs(v));
  const k = peak > 0 ? gain / peak : 1;
  const b = Buffer.alloc(44 + data.length * 2);
  b.write('RIFF', 0); b.writeUInt32LE(36 + data.length * 2, 4); b.write('WAVE', 8);
  b.write('fmt ', 12); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22);
  b.writeUInt32LE(SR, 24); b.writeUInt32LE(SR * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34);
  b.write('data', 36); b.writeUInt32LE(data.length * 2, 40);
  for (let i = 0; i < data.length; i++) b.writeInt16LE(Math.max(-32767, Math.min(32767, Math.round(data[i] * k * 32767))), 44 + i * 2);
  fs.writeFileSync(path.join(OUT, name + '.wav'), b);
}

// простые фильтры
function lowpass(d, cutoff) { const a = Math.exp(-2 * Math.PI * cutoff / SR); let y = 0; for (let i = 0; i < d.length; i++) { y = (1 - a) * d[i] + a * y; d[i] = y; } return d; }
function highpass(d, cutoff) { const lp = lowpass(Float32Array.from(d), cutoff); for (let i = 0; i < d.length; i++) d[i] -= lp[i]; return d; }
function env(t, a, dcy) { return t < a ? t / a : Math.exp(-(t - a) / dcy); }
function add(dst, src, at = 0, g = 1) { const o = Math.round(at * SR); for (let i = 0; i < src.length && o + i < dst.length; i++) dst[o + i] += src[i] * g; return dst; }

// удар по картону/папье-маше: глухой тон + бумажный треск
function paperHit(pitch, crackle, len = 0.35) {
  const d = buf(len);
  let ph = 0;
  for (let i = 0; i < d.length; i++) {
    const t = i / SR;
    const f = pitch * (1 + 1.5 * Math.exp(-t / 0.01));
    ph += 2 * Math.PI * f / SR;
    d[i] = Math.sin(ph) * env(t, 0.002, 0.06) * 0.9;
  }
  const n = buf(len);
  for (let i = 0; i < n.length; i++) { const t = i / SR; n[i] = noise() * env(t, 0.001, 0.03) * (rnd() < crackle ? 1.6 : 0.5); }
  highpass(n, 900); lowpass(n, 6000);
  add(d, n, 0, 0.8);
  // пара мелких хрустов
  for (let c = 0; c < 4; c++) { const at = 0.01 + rnd() * 0.08; const s = buf(0.012); for (let i = 0; i < s.length; i++) s[i] = noise() * (1 - i / s.length); add(d, highpass(s, 2000), at, 0.4 * crackle); }
  return d;
}

function whoosh(len, f0, f1, g = 1) {
  const d = buf(len);
  for (let i = 0; i < d.length; i++) d[i] = noise();
  // скользящий полосовой: lowpass с меняющимся срезом
  let y = 0, y2 = 0;
  for (let i = 0; i < d.length; i++) {
    const t = i / d.length;
    const fc = f0 + (f1 - f0) * Math.sin(t * Math.PI);
    const a = Math.exp(-2 * Math.PI * fc / SR);
    y = (1 - a) * d[i] + a * y; y2 = (1 - a) * y + a * y2;
    d[i] = (y - y2 * 0.7) * Math.sin(t * Math.PI) ** 1.5 * g;
  }
  return d;
}

function tone(len, freqs, dcy, type = 'sin', att = 0.003) {
  const d = buf(len);
  freqs.forEach((f, k) => {
    let ph = 0;
    for (let i = 0; i < d.length; i++) {
      const t = i / SR;
      ph += 2 * Math.PI * f / SR;
      let s = Math.sin(ph);
      if (type === 'tri') s = 2 / Math.PI * Math.asin(Math.sin(ph));
      if (type === 'saw') s = ((ph / Math.PI) % 2) - 1;
      d[i] += s * env(t, att, dcy) / (k + 1);
    }
  });
  return d;
}

// ---- удары ----
[[150, 0.3], [170, 0.5], [135, 0.4], [185, 0.6]].forEach(([p, c], i) => write('hit_' + (i + 1), paperHit(p, c)));
write('hit_heavy_1', add(paperHit(95, 0.8, 0.5), tone(0.5, [60], 0.12), 0, 1.2));
write('hit_heavy_2', add(paperHit(110, 0.9, 0.5), tone(0.5, [70], 0.1), 0, 1.2));

// промах: свист + смешной "вжух" вверх
write('miss_1', whoosh(0.28, 300, 1800, 1));
write('miss_2', add(whoosh(0.32, 250, 1400, 1), tone(0.32, [900], 0.05, 'sin'), 0.2, 0.05));
write('miss_3', whoosh(0.25, 400, 2400, 1));

// глухой стук о мебель
write('thud_1', add(tone(0.25, [90, 180], 0.05), lowpass(Float32Array.from(buf(0.25), () => noise()), 800), 0, 0.3));
write('thud_2', add(tone(0.25, [110, 230], 0.04), lowpass(Float32Array.from(buf(0.25), () => noise()), 1000), 0, 0.3));

// хруст картона
for (let v = 1; v <= 3; v++) {
  const d = buf(0.4);
  for (let c = 0; c < 18 + v * 4; c++) {
    const at = rnd() * 0.25; const s = buf(0.005 + rnd() * 0.02);
    for (let i = 0; i < s.length; i++) s[i] = noise() * (1 - i / s.length);
    add(d, s, at, 0.3 + rnd() * 0.7);
  }
  highpass(d, 500); lowpass(d, 7000);
  write('crunch_' + v, d);
}

// поломка: бах + рассыпающиеся конфеты
{
  const d = buf(1.6);
  add(d, paperHit(80, 1, 0.6), 0, 1.5);
  add(d, tone(0.6, [55], 0.2), 0, 1);
  for (let c = 0; c < 70; c++) { const at = 0.05 + rnd() * 1.2; add(d, tone(0.04, [1800 + rnd() * 2500], 0.008), at, 0.25 * Math.exp(-at)); }
  write('break_burst', d);
}

// подбор конфет: короткие "тык"
[1500, 1750, 2000].forEach((f, i) => write('candy_' + (i + 1), tone(0.08, [f, f * 2.01], 0.02), 0.6));

// покупка: два весёлых тона (касса из детского магазина)
write('buy', add(tone(0.5, [880, 1320], 0.18, 'tri'), tone(0.5, [1175, 1760], 0.22, 'tri'), 0.09, 1));
// стол ожил: колокольчик
write('table_ready', tone(1.2, [1568, 2350, 3136], 0.35));
// скрип верёвки
{
  const d = buf(0.7); let ph = 0;
  for (let i = 0; i < d.length; i++) { const t = i / SR; const f = 380 + 120 * Math.sin(t * 9) + 40 * noise(); ph += 2 * Math.PI * f / SR; d[i] = (((ph / Math.PI) % 2) - 1) * Math.sin(Math.PI * t / 0.7) * (0.6 + 0.4 * Math.sin(t * 70)); }
  write('creak', lowpass(highpass(d, 250), 2500), 0.5);
}
// дудка: хриплое жужжание с подъёмом
{
  const d = buf(0.9); let ph = 0;
  for (let i = 0; i < d.length; i++) { const t = i / SR; const f = 330 + 90 * Math.min(1, t * 4) + 6 * Math.sin(t * 40); ph += 2 * Math.PI * f / SR; d[i] = (((ph / Math.PI) % 2) - 1) * env(t, 0.03, 0.6) * (1 + 0.3 * noise()); }
  write('horn', lowpass(d, 3000), 0.7);
}
// шарик лопнул
{ const d = buf(0.3); for (let i = 0; i < d.length; i++) { const t = i / SR; d[i] = noise() * env(t, 0.0005, 0.03); } write('balloon_pop', highpass(d, 300)); }
// свеча загорелась: чирк + "фьють" + звон
{
  const d = buf(1.3);
  add(d, whoosh(0.15, 2000, 5000, 1), 0, 0.8);
  add(d, whoosh(0.35, 400, 1200, 1), 0.12, 0.6);
  add(d, tone(1.0, [1046, 1568, 2093], 0.3), 0.18, 0.5);
  write('candle_light', d);
}
// задуть: долгий выдох
write('blow', whoosh(1.4, 200, 900, 1), 0.8);
// писк гостя "ай"
{
  const d = buf(0.3); let ph = 0;
  for (let i = 0; i < d.length; i++) { const t = i / SR; const f = 900 + 700 * Math.sin(Math.PI * t / 0.3); ph += 2 * Math.PI * f / SR; d[i] = Math.sin(ph + 0.6 * Math.sin(ph * 2)) * Math.sin(Math.PI * t / 0.3); }
  write('squeak', d, 0.7);
}
// взять предмет
write('pickup', add(whoosh(0.15, 600, 2500, 1), tone(0.2, [660, 990], 0.06), 0.05, 0.6));
// мягкое напоминание
write('nudge', tone(0.6, [784, 1175], 0.15), 0.5);
// лампа звякнула / щелчок выключателя
write('lamp_clank', add(tone(0.4, [1200, 2650, 3900], 0.08), highpass(Float32Array.from(buf(0.03), () => noise()), 2000), 0, 0.5));
// фон комнаты: тихий низкий гул
{ const d = buf(6); for (let i = 0; i < d.length; i++) d[i] = noise(); lowpass(d, 300); for (let i = 0; i < 2000; i++) { d[i] *= i / 2000; d[d.length - 1 - i] *= i / 2000; } write('room_tone', d, 0.25); }

console.log('ok:', fs.readdirSync(OUT).filter(f => f.endsWith('.wav')).length, 'files in', OUT);
