import { useEffect, useSyncExternalStore, type ReactNode } from 'react'
import { App, Button, ColorPicker, Divider, Drawer, Segmented, Select, Slider, Space, Switch } from 'antd'
import { theme as antTheme, type ThemeConfig } from 'antd'
import { prefs, usePref } from './prefs'

/** Cấu hình giao diện của từng người; quản trị chuỗi đặt được mặc định cho mọi người. */
export type Theme = { layout: 'left' | 'right' | 'top' | 'bottom'; mode: 'light' | 'dark' | 'auto'; primary: string; menu: 'dark' | 'light'; font: string; size: number; compact: boolean; radius: number; wide: boolean }
export const base: Theme = { layout: 'left', mode: 'light', primary: '#12344D', menu: 'dark', font: 'be', size: 14.5, compact: false, radius: 6, wide: true }
export const swatches: [string, string][] = [['#12344D', 'Xanh đêm biển'], ['#1F746A', 'Men ngọc'], ['#2D5BA8', 'Xanh dương'], ['#5B3E96', 'Tím than'], ['#9A3B2A', 'Gạch nung'], ['#2F5D3A', 'Rêu'], ['#3A4651', 'Than chì'], ['#8A5A00', 'Hổ phách']]
export const fonts: Record<string, [string, string]> = {
  be: ["'Be Vietnam Pro', sans-serif", 'Be Vietnam Pro'], bricolage: ["'Bricolage Grotesque Variable', sans-serif", 'Bricolage Grotesque'], system: ['system-ui, "Segoe UI", Roboto, sans-serif', 'Phông của hệ thống'],
  arial: ['Arial, Helvetica, sans-serif', 'Arial'], tahoma: ['Tahoma, Verdana, sans-serif', 'Tahoma'], times: ['"Times New Roman", Times, serif', 'Times New Roman'],
}

const media = typeof matchMedia === 'function' ? matchMedia('(prefers-color-scheme: dark)') : null
const subscribeMedia = (f: () => void) => { media?.addEventListener('change', f); return () => media?.removeEventListener('change', f) }
export function useTheme(): [Theme, (t: Partial<Theme>) => void, boolean] {
  const [saved, save] = usePref<Partial<Theme>>('theme', {})
  const t = { ...base, ...saved }
  const systemDark = useSyncExternalStore(subscribeMedia, () => !!media?.matches)
  return [t, x => save({ ...saved, ...x }), t.mode === 'dark' || t.mode === 'auto' && systemDark]
}

/** Độ sáng tương đối của màu, để chọn chữ sáng hay tối trên nền đó. */
const light = (hex: string) => { const n = parseInt(hex.replace('#', '').slice(0, 6).padEnd(6, '0'), 16); const c = [n >> 16, n >> 8 & 255, n & 255].map(v => { v /= 255; return v <= .03928 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4 }); return .2126 * c[0] + .7152 * c[1] + .0722 * c[2] }
const mix = (hex: string, to: string, k: number) => { const a = parseInt(hex.slice(1, 7), 16), b = parseInt(to.slice(1, 7), 16); const ch = (s: number) => Math.round((a >> s & 255) * (1 - k) + (b >> s & 255) * k); return '#' + [16, 8, 0].map(s => ch(s).toString(16).padStart(2, '0')).join('') }

export function antdTheme(t: Theme, dark: boolean): ThemeConfig {
  const font = fonts[t.font]?.[0] ?? fonts.be[0]
  const primary = dark && light(t.primary) < .05 ? mix(t.primary, '#FFFFFF', .45) : t.primary
  return {
    algorithm: [dark ? antTheme.darkAlgorithm : antTheme.defaultAlgorithm, ...(t.compact ? [antTheme.compactAlgorithm] : [])],
    token: { colorPrimary: primary, colorLink: dark ? '#5FC2B4' : '#1F746A', colorSuccess: '#2F8F83', colorWarning: '#D79A12', colorError: dark ? '#E0637F' : '#B52E4F', ...(dark ? { colorBgLayout: '#0E171D', colorBgContainer: '#15222B', colorBgElevated: '#1B2A34' } : { colorTextBase: '#1D3443', colorBgLayout: '#F6F9F9', controlItemBgActive: '#E3EFEC' }), borderRadius: t.radius, fontFamily: font, fontSize: t.size, controlHeight: t.compact ? 30 : t.size >= 16 ? 40 : 36 },
    components: { Table: dark ? { headerBg: '#1B2A34', headerColor: '#CFE3EE', cellPaddingBlockMD: t.compact ? 6 : 9, cellPaddingInlineMD: 12 } : { headerBg: '#EDF3F3', headerColor: primary, cellPaddingBlockMD: t.compact ? 6 : 9, cellPaddingInlineMD: 12 }, Tabs: { titleFontSize: t.size + .5 } },
  }
}

/** Đặt biến CSS cho trang quản lý theo cấu hình. */
export function useThemeCss(t: Theme, dark: boolean) {
  useEffect(() => {
    const b = document.body, s = b.style
    b.classList.toggle('dark', dark)
    b.classList.toggle('compact', t.compact)
    b.classList.toggle('menu-light', t.menu === 'light')
    const brand = t.primary, side = t.menu === 'light' ? (dark ? '#15222B' : '#FFFFFF') : dark && light(brand) > .2 ? mix(brand, '#000000', .55) : brand
    const onSide = light(side) > .35 ? '#14283A' : '#E6EEF2'
    s.setProperty('--brand', brand)
    s.setProperty('--side', side)
    s.setProperty('--side-text', onSide)
    s.setProperty('--side-soft', light(side) > .35 ? mix(onSide, side, .45) : mix(onSide, side, .4))
    s.setProperty('--side-hover', light(side) > .35 ? mix(side, brand, .1) : mix(side, '#FFFFFF', .08))
    s.setProperty('--side-on', light(side) > .35 ? mix(side, brand, .16) : mix(side, '#FFFFFF', .14))
    s.setProperty('--ink', dark ? '#CFE3EE' : light(brand) < .08 ? brand : mix(brand, '#000000', .35))
    s.setProperty('--font', fonts[t.font]?.[0] ?? fonts.be[0])
    s.setProperty('--size', `${t.size}px`)
    s.setProperty('--radius', `${t.radius}px`)
  }, [t.primary, t.menu, t.font, t.size, t.radius, t.compact, dark])
}

export function ThemePanel({ open, onClose, admin }: { open: boolean; onClose: () => void; admin: boolean }) {
  const [t, set] = useTheme(), { message } = App.useApp()
  const row = (label: string, c: ReactNode) => <div className="setrow"><b>{label}</b>{c}</div>
  return <Drawer open={open} onClose={onClose} title="Giao diện" size={380} footer={<Space wrap><Button onClick={() => { prefs.reset('theme'); message.success('Đã về giao diện mặc định.') }}>Khôi phục mặc định</Button>{admin && <Button onClick={async () => { try { await prefs.share('theme', t); message.success('Đã đặt làm giao diện mặc định cho mọi người.') } catch (e) { message.error((e as Error).message) } }}>Đặt làm mặc định cho mọi người</Button>}</Space>}>
    {row('Vị trí menu', <Segmented block value={t.layout} onChange={v => set({ layout: v as Theme['layout'] })} options={[{ value: 'left', label: 'Trái' }, { value: 'right', label: 'Phải' }, { value: 'top', label: 'Trên' }, { value: 'bottom', label: 'Dưới' }]} />)}
    <div className="layouts" aria-hidden>{(['left', 'right', 'top', 'bottom'] as const).map(l => <button key={l} className={`lay ${l} ${t.layout === l ? 'on' : ''}`} onClick={() => set({ layout: l })} tabIndex={-1}><i /><span /></button>)}</div>
    {row('Kiểu menu', <Segmented block value={t.menu} onChange={v => set({ menu: v as Theme['menu'] })} options={[{ value: 'dark', label: 'Nền màu chủ đạo' }, { value: 'light', label: 'Nền sáng' }]} />)}
    {row('Chế độ', <Segmented block value={t.mode} onChange={v => set({ mode: v as Theme['mode'] })} options={[{ value: 'light', label: 'Sáng' }, { value: 'dark', label: 'Tối' }, { value: 'auto', label: 'Theo máy' }]} />)}
    <Divider />
    {row('Màu chủ đạo', <div className="swatches">{swatches.map(([c, n]) => <button key={c} title={n} aria-label={n} aria-pressed={t.primary.toLowerCase() === c.toLowerCase()} style={{ background: c }} onClick={() => set({ primary: c })} />)}<ColorPicker value={t.primary} disabledAlpha onChangeComplete={c => set({ primary: c.toHexString() })} /></div>)}
    {row('Phông chữ', <Select style={{ width: '100%' }} value={t.font} onChange={v => set({ font: v })} options={Object.entries(fonts).map(([k, [f, n]]) => ({ value: k, label: <span style={{ fontFamily: f }}>{n}</span> }))} />)}
    {row('Cỡ chữ', <Segmented block value={t.size} onChange={v => set({ size: v as number })} options={[{ value: 13, label: 'Nhỏ' }, { value: 14.5, label: 'Vừa' }, { value: 16, label: 'Lớn' }, { value: 17.5, label: 'Rất lớn' }]} />)}
    {row('Bo góc', <Slider min={0} max={14} value={t.radius} onChange={v => set({ radius: v })} />)}
    <Divider />
    <div className="setrow inline"><b>Thu gọn khoảng cách</b><Switch checked={t.compact} onChange={v => set({ compact: v })} /></div>
    <div className="setrow inline"><b>Nội dung trải hết chiều ngang</b><Switch checked={t.wide} onChange={v => set({ wide: v })} /></div>
    <p className="soft">Giao diện lưu theo tài khoản, dùng được trên mọi máy. Phím tắt: Ctrl+B thu nhỏ menu, Alt+T đổi sáng tối.</p>
  </Drawer>
}
