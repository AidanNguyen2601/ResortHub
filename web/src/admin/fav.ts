import { usePref } from './prefs'

/** Một trang yêu thích: đường dẫn (kèm tham số, ví dụ tab báo cáo) và tên hiện trên menu. */
export type Fav = { to: string; name: string }
export const favKey = 'favorites'
export const favMax = 20
/** Đường dẫn của trang đang xem, bỏ phần /admin; giữ tham số để ghim được đúng tab, đúng báo cáo. */
export const here = () => (location.pathname.replace(/^\/admin/, '') || '/') + location.search

// ---------- Các phép trên danh sách, không phụ thuộc giao diện ----------
export const hasFav = (list: Fav[], to: string) => list.some(f => f.to === to)
/** Ghim nếu chưa có (bỏ qua khi đã đủ max), bỏ ghim nếu đã có. Tên trống thì dùng đường dẫn. */
export function toggleFav(list: Fav[], to: string, name: string, max = favMax): Fav[] {
  if (hasFav(list, to)) return list.filter(f => f.to !== to)
  return list.length >= max ? list : [...list, { to, name: name.trim() || to }]
}
export const removeFav = (list: Fav[], to: string) => list.filter(f => f.to !== to)
export const renameFav = (list: Fav[], to: string, name: string) => list.map(f => f.to === to ? { ...f, name: name.trim() || f.name } : f)
/** Kéo trang from thả vào chỗ của trang to; from đứng trước to sau khi thả. */
export function moveFav(list: Fav[], from: string, to: string): Fav[] {
  const a = list.find(f => f.to === from)
  if (!a || from === to || !hasFav(list, to)) return list
  const l = list.filter(f => f.to !== from)
  l.splice(l.findIndex(f => f.to === to), 0, a)
  return l
}
/** Trang gốc trong menu của một đường dẫn: bỏ tham số và số định danh cuối, ví dụ /dat-phong/12?x=1 thành /dat-phong. */
export const basePath = (to: string) => to.split('?')[0].replace(/\/\d+$/, '') || '/'
/**
 * Các trang yêu thích người dùng còn quyền xem. Mỗi trang ứng với mục menu trùng đường dẫn gốc, hoặc mục có tiền tố dài nhất;
 * trang không thuộc mục nào (như Hướng dẫn) thì luôn hiện. Không xóa khỏi danh sách: được cấp lại quyền là hiện lại.
 */
export function visibleFavs(list: Fav[], items: { to: string; perm?: string[] }[], can: (...keys: string[]) => boolean): Fav[] {
  return list.filter(f => {
    const path = basePath(f.to)
    const x = items.find(i => i.to === path) ?? items.filter(i => i.to !== '/' && path.startsWith(i.to + '/')).sort((a, b) => b.to.length - a.to.length)[0]
    return !x?.perm || can(...x.perm)
  })
}

/** Phím Alt + 1 đến Alt + 9: đường dẫn trang yêu thích tương ứng, hoặc null nếu không phải phím đó hay chưa có trang ở vị trí đó. */
export function favShortcut(e: { altKey: boolean; ctrlKey?: boolean; metaKey?: boolean; code: string }, favs: Fav[]): string | null {
  if (!e.altKey || e.ctrlKey || e.metaKey) return null
  const m = /^(?:Digit|Numpad)([1-9])$/.exec(e.code)
  return m ? favs[Number(m[1]) - 1]?.to ?? null : null
}

export function useFavs() {
  const [list, save] = usePref<Fav[]>(favKey, [])
  return {
    list, has: (to: string) => hasFav(list, to), full: list.length >= favMax,
    toggle: (to: string, name: string) => save(toggleFav(list, to, name)),
    remove: (to: string) => save(removeFav(list, to)),
    rename: (to: string, name: string) => save(renameFav(list, to, name)),
    move: (from: string, to: string) => save(moveFav(list, from, to)),
  }
}
