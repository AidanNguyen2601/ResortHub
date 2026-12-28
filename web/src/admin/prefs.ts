import { useSyncExternalStore } from 'react'
import { call, store } from '../api'

/**
 * Thiết lập riêng của người dùng: giao diện, menu, cột bảng, bảng điều khiển.
 * Đọc ngay từ bộ nhớ trình duyệt để không nháy, đồng bộ lên máy chủ để dùng được trên máy khác.
 * Thứ tự ưu tiên: của người dùng, rồi mặc định chung do quản trị đặt, rồi mặc định của phần mềm.
 */
type Map = Record<string, unknown>
let mine: Map = {}, defaults: Map = {}, user = 0
const listeners = new Set<() => void>()
const timers: Record<string, ReturnType<typeof setTimeout>> = {}
const emit = () => listeners.forEach(f => f())
const cacheKey = () => `resort.prefs.${user}`
const parse = (v: unknown) => { if (typeof v !== 'string') return v; try { return JSON.parse(v) } catch { return v } }

export const prefs = {
  /** Nạp thiết lập đã lưu trong trình duyệt, rồi lấy bản mới từ máy chủ. */
  async load(id: number) {
    user = id
    try { const c = JSON.parse(store.get(cacheKey()) ?? '{}'); mine = c.mine ?? {}; defaults = c.defaults ?? {} } catch { mine = {}; defaults = {} }
    emit()
    try {
      const r = await call<{ mine: Record<string, string>; defaults: Record<string, string> }>('GET', '/me/prefs')
      mine = Object.fromEntries(Object.entries(r.mine).map(([k, v]) => [k, parse(v)]))
      defaults = Object.fromEntries(Object.entries(r.defaults).map(([k, v]) => [k, parse(v)]))
      store.set(cacheKey(), JSON.stringify({ mine, defaults })); emit()
    } catch { /* ngoại tuyến: dùng bản trong trình duyệt */ }
  },
  get<T>(key: string, fallback: T): T { return (key in mine ? mine[key] : key in defaults ? defaults[key] : fallback) as T },
  has: (key: string) => key in mine,
  hasDefault: (key: string) => key in defaults,
  set(key: string, value: unknown) {
    mine = { ...mine, [key]: value }; store.set(cacheKey(), JSON.stringify({ mine, defaults })); emit()
    clearTimeout(timers[key])
    timers[key] = setTimeout(() => { call('PUT', `/me/prefs/${encodeURIComponent(key)}`, { value: JSON.stringify(value) }).catch(() => {}) }, 700)
  },
  reset(key: string) {
    const { [key]: _, ...rest } = mine; mine = rest; store.set(cacheKey(), JSON.stringify({ mine, defaults })); emit()
    clearTimeout(timers[key]); call('DELETE', `/me/prefs/${encodeURIComponent(key)}`).catch(() => {})
  },
  /** Đặt làm mặc định cho mọi người; người đã tự chỉnh vẫn giữ bản của mình. */
  async share(key: string, value: unknown) { await call('PUT', `/prefs/default/${encodeURIComponent(key)}`, { value: JSON.stringify(value) }); defaults = { ...defaults, [key]: value }; emit() },
  async unshare(key: string) { await call('DELETE', `/prefs/default/${encodeURIComponent(key)}`); const { [key]: _, ...rest } = defaults; defaults = rest; emit() },
  subscribe(f: () => void) { listeners.add(f); return () => { listeners.delete(f) } },
}

let version = 0
prefs.subscribe(() => { version++ })
/** Đọc một thiết lập và hàm ghi; giao diện tự vẽ lại khi thiết lập đổi. */
export function usePref<T>(key: string, fallback: T): [T, (v: T) => void] {
  useSyncExternalStore(prefs.subscribe, () => version)
  return [prefs.get(key, fallback), (v: T) => prefs.set(key, v)]
}
