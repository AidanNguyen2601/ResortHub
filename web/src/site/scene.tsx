import { memo, useMemo } from 'react'

/** Bảng màu trời theo giờ ở cơ sở. dark: trời tối nên chữ đặt trên trời phải sáng. */
export function skyNow(hour = Number(new Intl.DateTimeFormat('en-GB', { hour: '2-digit', hour12: false, timeZone: 'Asia/Ho_Chi_Minh' }).format(new Date())) % 24) {
  if (hour >= 5 && hour < 8) return { name: 'dawn', dark: false, sky: ['#9FC7D9', '#DCE3E0', '#F9D9A8'], sun: '#FBE3A4', sunY: 330, tint: '#EFC48A', shade: .16 }
  if (hour >= 8 && hour < 16) return { name: 'day', dark: false, sky: ['#8CC4DC', '#BFE0E8', '#E9F4F1'], sun: '#FFF3C9', sunY: 110, tint: '#FFFFFF', shade: 0 }
  if (hour >= 16 && hour < 19) return { name: 'dusk', dark: true, sky: ['#2C4A70', '#8C6A8E', '#F2A65A'], sun: '#F9C74F', sunY: 345, tint: '#D9774A', shade: .3 }
  return { name: 'night', dark: true, sky: ['#071C2C', '#10314A', '#24526A'], sun: '#EAF2EE', sunY: 105, tint: '#0B2A40', shade: .58 }
}
export type Sky = ReturnType<typeof skyNow>

/** Trộn màu đất với ánh sáng của giờ hiện tại. */
const mix = (hex: string, other: string, k: number) => '#' + [1, 3, 5].map(i => Math.round(parseInt(hex.slice(i, i + 2), 16) * (1 - k) + parseInt(other.slice(i, i + 2), 16) * k).toString(16).padStart(2, '0')).join('')
const rnd = (seed: number) => () => (seed = (seed * 16807) % 2147483647) / 2147483647
const wave = (y: number, amp: number, step: number, shift = 0) => { let s = `M-60 ${y}`; for (let x = -60; x < 1500; x += step) s += ` q${step / 4} ${-amp} ${step / 2} 0 t${step / 2} 0`; return s + (shift ? '' : '') }

function Bay({ s }: { s: Sky }) {
  const c = (h: string) => mix(h, s.tint, s.shade)
  return <>
    <path d="M880 372c40-46 70-62 118-62 40 0 58 22 86 30 40 12 70-34 120-34 62 0 96 44 150 66H880z" fill={c('#5E8F9E')} />
    <path d="M1130 374c30-26 62-40 98-40 50 0 84 26 128 40z" fill={c('#4A7D8D')} />
    <rect y="370" width="1440" height="260" fill={c('#3E9AA3')} />
    <rect y="430" width="1440" height="200" fill={c('#2F8790')} />
    <path d="M0 500c240-22 480 18 720 4s480-26 720-2v130H0z" fill={c('#23727C')} />
    {[398, 416, 452, 474, 530].map((y, i) => <path key={y} d={wave(y, 5 + i, 90 + i * 34)} transform={`translate(${i * -23} 0)`} fill="none" stroke="#fff" strokeOpacity={.2 - i * .02} strokeWidth="2.5" />)}
    {/* thuyền thúng */}
    {[[620, 470, 1], [760, 446, .68], [1040, 512, 1.25]].map(([x, y, k]) => <g key={x} transform={`translate(${x} ${y}) scale(${k})`}>
      <ellipse cy="13" rx="52" ry="7" fill="#0d3b45" opacity=".28" /><path d="M-46-8c0 24 20 30 46 30s46-6 46-30z" fill={c('#8A6236')} /><ellipse cy="-8" rx="46" ry="11" fill={c('#C79A5B')} /><ellipse cy="-7" rx="37" ry="7" fill={c('#5E4022')} />
      <path d="M-40 0c10 8 26 12 40 12s30-4 40-12M-44-3l12 20M-24 3l6 18M0 5v17M24 3l-6 18M44-3L32 17" fill="none" stroke={c('#6E4B27')} strokeWidth="2" /><path d="M12-6L46-44" stroke={c('#D8B27A')} strokeWidth="4" strokeLinecap="round" /></g>)}
    <path d="M0 590c180-34 420-10 640 6s520 24 800-14v60H0z" fill={c('#E8D3A2')} />
    {/* tàu dừa ở góc gần */}
    <g fill={c('#1C5B4F')} transform="translate(1392 616)"><path d="M-14 24C-26-60-30-150-6-262l14 2C-8-150-2-60 12 24z" fill={c('#6B5136')} />
      {[-168, -142, -112, -66, -34, -8, 20].map(a => <path key={a} transform={`translate(2 -262) rotate(${a})`} d="M0 0c52-26 116-26 176 20-58-8-118-4-172 8z" />)}</g>
  </>
}
function Dune({ s }: { s: Sky }) {
  const c = (h: string) => mix(h, s.tint, s.shade)
  return <>
    <rect y="352" width="1440" height="60" fill={c('#4E9FAE')} />
    <path d="M0 380c220-60 380-66 560-20 150 38 260 40 420-2 170-44 300-38 460 12v280H0z" fill={c('#E9C98C')} />
    <path d="M560 360c150 38 260 40 420-2-120 60-160 120-300 130-120 8-190-40-300-34 90-30 120-70 180-94z" fill={c('#CFA25F')} />
    <path d="M0 470c190-86 330-96 470-44 130 48 260 74 430 40 190-38 330-46 540 14v160H0z" fill={c('#F1D79F')} />
    <path d="M470 426c-40 60-30 110 60 150 60 28 90 46 100 66H0V560c160-10 330-50 470-134z" fill={c('#D9AE6B')} />
    <path d="M0 580c260-60 520-44 760-6s460 30 680-12v80H0z" fill={c('#F7E3B4')} />
    {[0, 14, 28, 42].map(i => <path key={i} d={`M${760 + i * 3} ${492 + i}c130 22 300 18 470-14`} fill="none" stroke={c('#C99A56')} strokeOpacity=".45" strokeWidth="2" />)}
    {/* diều */}
    {[[930, 150, 1, '#C93A5B'], [1130, 220, .7, '#F5B82E'], [760, 235, .55, '#2F8F83']].map(([x, y, k, f]) => <g key={x as number} transform={`translate(${x} ${y}) scale(${k}) rotate(-14)`}><path d="M-62 14C-40-34 40-34 62 14 34-6-34-6-62 14z" fill={f as string} /><path d="M-20-19c12-4 28-4 40 0l-6 18c-10-2-18-2-28 0z" fill="#fff" opacity=".75" /><path d="M-60 14L30 250M60 14L34 250" stroke={s.dark ? '#fff' : '#12344D'} strokeOpacity=".4" strokeWidth="1.5" /></g>)}
  </>
}
function Pine({ s }: { s: Sky }) {
  const c = (h: string) => mix(h, s.tint, s.shade)
  const rows = useMemo(() => { const r = rnd(77); return [[430, 46, .55], [500, 34, .85], [592, 25, 1.35]].map(([y, n, k], row) => Array.from({ length: n }, (_, i) => ({ x: (i + r() * .8) * 1500 / n - 20, y: y + Math.sin(i * .7 + row) * 16 + r() * 12, k: k * (.75 + r() * .55) }))) }, [])
  const ground = ['M0 430c200-40 420-30 640-6s520 14 800-20v240H0z', 'M0 500c260 24 480-30 760-16s460 40 680 6v160H0z', 'M0 590c220-30 520 20 760 8s460-34 680-10v60H0z'], tone = ['#6E9A8E', '#3F7565', '#1F5145']
  return <>
    <path d="M0 390c140-70 230-90 330-70 110 22 150 60 260 44 150-22 210-110 360-104 130 6 200 80 490 92v300H0z" fill={c('#A3C0BF')} />
    <path d="M0 420c200-50 330-40 480-10 180 36 330-10 500-40 180-30 300 0 460 30v240H0z" fill={c('#89AFA8')} />
    {rows.map((trees, i) => <g key={i}><path d={ground[i]} fill={c(tone[i])} />
      {trees.map((t, j) => <path key={j} transform={`translate(${t.x} ${t.y}) scale(${t.k})`} d="M0-92l13 26-6-2 15 26-8-2 18 30H4V2h-8v-16h-28l18-30-8 2 15-26-6 2z" fill={c(j % 3 ? tone[i] : mix(tone[i], '#0d2f2a', .3))} />)}
      {i < 2 && <path d={`M0 ${470 + i * 74}c300-26 520 16 760 2s440-20 680 4v20c-260-14-460 18-700 16S260 ${486 + i * 74} 0 ${500 + i * 74}z`} fill="#fff" opacity={s.dark ? .09 : .42} />}</g>)}
    <g transform="translate(980 470)"><path d="M-78 0v-44L-20-84l58 40V0z" fill={c('#7A4A35')} /><path d="M-92-40L-20-92 52-40l-6 7-66-45-66 45z" fill={c('#43291F')} />{[-60, -30, 8].map(x => <rect key={x} x={x} y="-36" width="18" height="22" fill="#F8D27A" />)}</g>
  </>
}

/** Tranh phong cảnh của cơ sở. Chỉ để trang trí, trình đọc màn hình bỏ qua. */
export const Scene = memo(({ kind, sky }: { kind: string; sky: Sky }) => {
  const id = `sky-${kind}-${sky.name}`
  const stars = useMemo(() => { const r = rnd(5); return Array.from({ length: 60 }, () => [r() * 1440, r() * 300, .6 + r() * 1.4]) }, [])
  return <svg className="scene" viewBox="0 0 1440 640" preserveAspectRatio="xMidYMax slice" aria-hidden="true">
    <defs><linearGradient id={id} x1="0" y1="0" x2="0" y2="1">{sky.sky.map((c, i) => <stop key={i} offset={i * .32} stopColor={c} />)}</linearGradient></defs>
    <rect width="1440" height="640" fill={`url(#${id})`} />
    {sky.name === 'night' && stars.map(([x, y, r], i) => <circle key={i} cx={x} cy={y} r={r} fill="#fff" opacity=".7" />)}
    <circle cx="1090" cy={sky.sunY} r={sky.name === 'night' ? 34 : 52} fill={sky.sun} />
    {kind === 'pine' ? <Pine s={sky} /> : kind === 'dune' ? <Dune s={sky} /> : <Bay s={sky} />}
  </svg>
})

/** Mặt bằng phòng, vẽ theo diện tích, giường, ban công và hồ bơi của loại phòng. */
export function FloorPlan({ area, bed, balcony, pool, view, label }: { area: number; bed: string; balcony: boolean; pool: boolean; view: string; label: string }) {
  // Phòng theo tỷ lệ 4:3, một mét bằng 26 đơn vị ở phòng 35 m².
  const inside = pool ? area * .55 : area
  const wM = Math.sqrt(inside * 1.45), hM = inside / wM, k = 250 / wM
  const [w, h] = [250, hM * k], out = balcony ? 46 : 14, extra = pool ? 92 : 0
  const W = w + 64, H = h + out + extra + 66
  const m = (v: number) => v.toLocaleString('vi-VN', { maximumFractionDigits: 1 }) + ' m'
  const bath = { w: 78, h: Math.min(82, h * .5) }
  const Bed = ({ x, y, bw }: { x: number; y: number; bw: number }) => <g transform={`translate(${x} ${y})`}><rect width={bw} height="84" rx="5" fill="#fff" /><rect y="30" width={bw} height="54" rx="4" fill="var(--glaze)" />{(bw > 50 ? [6, bw / 2 + 3] : [6]).map(p => <rect key={p} x={p} y="6" width={bw > 50 ? bw / 2 - 9 : bw - 12} height="17" rx="5" />)}</g>
  const beds = bed === 'King' ? [74] : bed === 'Family' ? [66, 38, 38] : [42, 42]
  const span = beds.reduce((a, b) => a + b + 12, -12)
  let at = bath.w + (w - bath.w - span) / 2
  return <svg className="plan" viewBox={`0 0 ${W} ${H}`} role="img" aria-label={label}>
    <g transform="translate(32 34)" fill="#fff" stroke="var(--ink)" strokeWidth="1.6">
      {pool && <g><rect x="0" y={h + out} width={w} height={extra} fill="var(--mist)" /><rect x="34" y={h + out + 16} width={w - 68} height={extra - 34} rx="8" fill="var(--water)" />{[0, 1, 2].map(i => <path key={i} d={`M${54 + i * 16} ${h + out + 34 + i * 12}q10-6 20 0t20 0t20 0`} fill="none" stroke="#fff" strokeWidth="2" />)}</g>}
      {balcony && <g><rect y={h} width={w} height={out} fill="var(--mist)" /><circle cx={w / 2} cy={h + 24} r="9" /><rect x={w / 2 - 42} y={h + 14} width="20" height="20" rx="5" /><rect x={w / 2 + 22} y={h + 14} width="20" height="20" rx="5" /></g>}
      <rect width={w} height={h} strokeWidth="4" />
      <path d={`M${bath.w} 0v${bath.h - 26}M0 ${bath.h}h${bath.w}`} strokeWidth="4" fill="none" /><path d={`M${bath.w} ${bath.h}a26 26 0 0 0-26-26`} fill="none" strokeDasharray="3 3" />
      <rect x="6" y="6" width="30" height="30" fill="var(--glaze)" /><path d="M6 6l30 30M36 6L6 36" strokeWidth=".8" /><rect x="44" y="6" width="26" height="15" rx="4" /><ellipse cx="18" cy={bath.h - 18} rx="8" ry="10" />
      {beds.map((b, i) => { const x = at; at += b + 12; return <Bed key={i} x={x} y={6} bw={b} /> })}
      <rect x="6" y={h - 28} width="56" height="22" rx="2" /><path d={`M34 ${h - 28}v22`} />
      {h > 130 && <rect x={w - 64} y={h - 26} width="58" height="20" rx="8" fill="var(--glaze)" />}
      <path d={`M${w * .36} ${h}h${w * .34}`} stroke="var(--sea)" strokeWidth="6" />
      <path d={`M0 ${h - 62}v-30`} stroke="#fff" strokeWidth="6" /><path d={`M0 ${h - 62}a30 30 0 0 0 30-30H0`} fill="none" strokeDasharray="3 3" />
    </g>
    <g className="plan-text"><text x={32 + w / 2} y="20" textAnchor="middle">{m(wM)}</text><text transform={`translate(20 ${34 + h / 2}) rotate(-90)`} textAnchor="middle">{m(hM)}</text><text x={32 + w / 2} y={H - 8} textAnchor="middle">{view}</text></g>
  </svg>
}
