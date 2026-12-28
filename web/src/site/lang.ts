import { store } from '../api'
export type Lang = 'vi' | 'en'
export const lang: Lang = store.get('resort.lang') === 'en' ? 'en' : 'vi'
export const setLang = (l: Lang) => { store.set('resort.lang', l); location.reload() }
/** Chữ của giao diện theo ngôn ngữ đang chọn. */
export const t = (vi: string, en: string) => lang === 'en' ? en : vi
/** Chữ của dữ liệu: có bản tiếng Anh thì dùng, không thì giữ tiếng Việt. */
export const pick = (vi?: string | null, en?: string | null) => (lang === 'en' && en ? en : vi) ?? ''
const locale = lang === 'en' ? 'en-GB' : 'vi-VN'
export const money = (v: number) => Math.round(v).toLocaleString(locale) + ' ₫'
export const day = (iso: string, long = false) => new Date(iso + 'T00:00').toLocaleDateString(locale, long ? { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' } : { weekday: 'short', day: '2-digit', month: '2-digit' })
export const time = (v: string) => v.slice(0, 5)
export const stamp = (v: string) => new Date(v).toLocaleString(locale, { hour: '2-digit', minute: '2-digit', day: '2-digit', month: '2-digit' })
const pad = (n: number) => String(n).padStart(2, '0')
export const iso = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
export const plus = (s: string, n: number) => { const d = new Date(s + 'T00:00'); d.setDate(d.getDate() + n); return iso(d) }
export const nights = (a: string, b: string) => Math.round((+new Date(b + 'T00:00') - +new Date(a + 'T00:00')) / 864e5)
