import { usePref } from './prefs'

/** Một trang yêu thích: đường dẫn (kèm tham số, ví dụ tab báo cáo) và tên hiện trên menu. */
export type Fav = { to: string; name: string }
export const favKey = 'favorites'
export const favMax = 20
/** Đường dẫn của trang đang xem, bỏ phần /admin; giữ tham số để ghim được đúng tab, đúng báo cáo. */
export const here = () => (location.pathname.replace(/^\/admin/, '') || '/') + location.search

export function useFavs() {
  const [list, save] = usePref<Fav[]>(favKey, [])
  const has = (to: string) => list.some(f => f.to === to)
  return {
    list, has,
    toggle: (to: string, name: string) => has(to) ? save(list.filter(f => f.to !== to)) : list.length < favMax && save([...list, { to, name: name.trim() || to }]),
    remove: (to: string) => save(list.filter(f => f.to !== to)),
    rename: (to: string, name: string) => save(list.map(f => f.to === to ? { ...f, name: name.trim() || f.name } : f)),
    move: (from: string, to: string) => { const a = list.find(f => f.to === from); if (!a || from === to) return; const l = list.filter(f => f.to !== from); l.splice(l.findIndex(f => f.to === to), 0, a); save(l) },
    full: list.length >= favMax,
  }
}
