import { store } from '../api'
import { en } from './en'

/**
 * Song ngữ Việt, Anh cho trang quản lý. Chữ trong mã viết bằng tiếng Việt; khi chọn tiếng Anh, bộ dịch thay chữ hiển thị
 * (nội dung, nhãn, chú thích, ô nhập gợi ý) theo từ điển en.ts ngay trên trang, kể cả hộp thoại và thông báo.
 * Dữ liệu người dùng nhập (tên khách, ghi chú) giữ nguyên. Mẫu có {0}, {1} dịch được câu ghép với số, tên.
 * Muốn thêm câu mới: thêm vào en.ts; câu chưa có bản dịch thì vẫn hiện tiếng Việt.
 */
export type Lang = 'vi' | 'en'
export const lang: Lang = store.get('resort.lang') === 'en' ? 'en' : 'vi'
export function setLang(l: Lang) { store.set('resort.lang', l); location.reload() }

const exact = new Map<string, string>()
const patterns: { re: RegExp; out: string }[] = []
for (const [k, v] of Object.entries(en)) {
  if (/\{\d\}/.test(k)) {
    const re = new RegExp('^' + k.replace(/[.*+?^$()|[\]\\]/g, '\\$&').replace(/\{(\d)\}/g, '(.+?)') + '$')
    patterns.push({ re, out: v })
  } else exact.set(k, v)
}
patterns.sort((a, b) => b.re.source.length - a.re.source.length)
const cache = new Map<string, string | null>()
const viet = /[ăâđêôơưáàảãạấầẩẫậắằẳẵặéèẻẽẹếềểễệíìỉĩịóòỏõọốồổỗộớờởỡợúùủũụứừửữựýỳỷỹỵ]/i

/** Bản tiếng Anh của một câu, hoặc null nếu chưa có. */
export function tr(s: string, depth = 0): string | null {
  const t = s.trim()
  if (!t || depth > 3) return null
  if (cache.has(t)) return cache.get(t)!
  let out = exact.get(t) ?? null
  if (out === null && /[:.]$/.test(t) && exact.has(t.slice(0, -1))) out = exact.get(t.slice(0, -1))! + t.slice(-1)
  if (out === null && viet.test(t)) {
    for (const p of patterns) {
      const m = p.re.exec(t)
      if (m) { out = p.out.replace(/\{(\d)\}/g, (_, i) => { const g = m[+i + 1] ?? ''; return tr(g, depth + 1) ?? g }); break }
    }
  }
  if (cache.size > 20000) cache.clear()
  cache.set(t, out)
  return out
}
/** Dịch trong mã: giữ khoảng trắng hai đầu. Dùng cho chữ không nằm trên trang, như tên tệp, tiêu đề tab trình duyệt. */
export const t = (s: string) => { if (lang === 'vi') return s; const x = tr(s); return x === null ? s : s.replace(s.trim(), x) }

const skip = (el: Element | null) => !!el?.closest('textarea, [contenteditable=true], .notranslate, code, pre, .ant-input, .ant-select-selection-search')
const attrs = ['placeholder', 'title', 'aria-label', 'alt']
function textNode(n: Text) {
  const v = n.nodeValue
  if (!v || !viet.test(v) || skip(n.parentElement)) return
  const x = tr(v)
  if (x !== null) n.nodeValue = v.replace(v.trim(), x)
}
function element(el: Element) {
  if (skip(el)) return
  for (const a of attrs) { const v = el.getAttribute(a); if (v && viet.test(v)) { const x = tr(v); if (x !== null) el.setAttribute(a, x) } }
}
function walk(root: Node) {
  if (root.nodeType === 3) return textNode(root as Text)
  if (root.nodeType !== 1) return
  element(root as Element)
  const w = document.createTreeWalker(root, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_ELEMENT)
  for (let n = w.nextNode(); n; n = w.nextNode()) n.nodeType === 3 ? textNode(n as Text) : element(n as Element)
}

/** Bật bộ dịch trên toàn trang khi đang chọn tiếng Anh. */
export function startTranslator() {
  if (lang !== 'en') return
  document.documentElement.lang = 'en'
  walk(document.body)
  new MutationObserver(list => {
    for (const m of list) {
      if (m.type === 'characterData') textNode(m.target as Text)
      else if (m.type === 'attributes') element(m.target as Element)
      else m.addedNodes.forEach(walk)
    }
  }).observe(document.body, { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: attrs })
}
