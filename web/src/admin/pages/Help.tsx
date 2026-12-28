import { Fragment, useEffect, useMemo, useState, type ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Input, Segmented } from 'antd'
import guide from '../help/huong-dan.md?raw'
import cases from '../help/kich-ban.md?raw'
import { fold, Page } from '../ui'
import { shortcuts } from '../keys'

/** Khối của tài liệu markdown: tiêu đề, đoạn, danh sách, bảng, trích dẫn, mã. Chỉ hỗ trợ phần cú pháp các tài liệu này dùng. */
type Block = { k: 'h'; level: number; text: string; id: string; page?: string } | { k: 'p' | 'quote'; text: string } | { k: 'ul' | 'ol'; items: string[] } | { k: 'table'; head: string[]; rows: string[][] } | { k: 'code'; text: string }
const slug = (s: string) => fold(s).replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '')
function parse(md: string): Block[] {
  const out: Block[] = [], lines = md.replace(/\r/g, '').split('\n')
  let page: string | undefined
  for (let i = 0; i < lines.length; i++) {
    const l = lines[i]
    const mark = /^<!--\s*trang:\s*(\S+)\s*-->$/.exec(l.trim()); if (mark) { page = mark[1]; continue }
    if (!l.trim()) continue
    const h = /^(#{1,3})\s+(.*)$/.exec(l); if (h) { out.push({ k: 'h', level: h[1].length, text: h[2], id: slug(h[2]), page }); page = undefined; continue }
    if (l.startsWith('```')) { const buf: string[] = []; while (++i < lines.length && !lines[i].startsWith('```')) buf.push(lines[i]); out.push({ k: 'code', text: buf.join('\n') }); continue }
    if (l.startsWith('|')) { const rows: string[][] = []; for (; i < lines.length && lines[i].startsWith('|'); i++) rows.push(lines[i].slice(1, -1).split('|').map(c => c.trim())); i--; out.push({ k: 'table', head: rows[0], rows: rows.slice(2) }); continue }
    if (/^[-*] /.test(l)) { const items: string[] = []; for (; i < lines.length && /^[-*] /.test(lines[i]); i++) items.push(lines[i].slice(2)); i--; out.push({ k: 'ul', items }); continue }
    if (/^\d+\. /.test(l)) { const items: string[] = []; for (; i < lines.length && /^\d+\. /.test(lines[i]); i++) items.push(lines[i].replace(/^\d+\. /, '')); i--; out.push({ k: 'ol', items }); continue }
    if (l.startsWith('> ')) { const buf: string[] = []; for (; i < lines.length && lines[i].startsWith('> '); i++) buf.push(lines[i].slice(2)); i--; out.push({ k: 'quote', text: buf.join(' ') }); continue }
    const buf = [l]; while (i + 1 < lines.length && lines[i + 1].trim() && !/^(#|\||[-*] |\d+\. |> |```|<!--)/.test(lines[i + 1])) buf.push(lines[++i]); out.push({ k: 'p', text: buf.join(' ') })
  }
  return out
}
/** Chữ đậm, mã, liên kết trong một dòng; tô các chữ đang tìm. */
function inline(s: string, hit: string): ReactNode[] {
  const parts: ReactNode[] = [], re = /(\*\*[^*]+\*\*|`[^`]+`|\[[^\]]+\]\([^)]+\))/g
  let at = 0, m: RegExpExecArray | null, n = 0
  const text = (t: string) => { if (!hit) return t; const f = fold(t), q = fold(hit), out: ReactNode[] = []; let p = 0, x = f.indexOf(q); while (x >= 0 && q) { out.push(t.slice(p, x), <mark key={n++}>{t.slice(x, x + q.length)}</mark>); p = x + q.length; x = f.indexOf(q, p) } out.push(t.slice(p)); return <Fragment key={n++}>{out}</Fragment> }
  while ((m = re.exec(s))) {
    parts.push(text(s.slice(at, m.index)))
    const t = m[0]
    if (t.startsWith('**')) parts.push(<b key={n++}>{text(t.slice(2, -2))}</b>)
    else if (t.startsWith('`')) parts.push(<code key={n++} className="notranslate">{t.slice(1, -1)}</code>)
    else { const [, label, href] = /\[([^\]]+)\]\(([^)]+)\)/.exec(t)!; parts.push(href.startsWith('/') ? <Link key={n++} to={href}>{label}</Link> : <a key={n++} href={href} target="_blank" rel="noreferrer">{label}</a>) }
    at = m.index + t.length
  }
  parts.push(text(s.slice(at)))
  return parts
}
function Doc({ blocks, hit }: { blocks: Block[]; hit: string }) {
  return <article className="doc">{blocks.map((b, i) => {
    switch (b.k) {
      case 'h': return b.level === 1 ? <h1 key={i} id={b.id}>{inline(b.text, hit)}</h1> : b.level === 2 ? <h2 key={i} id={b.id}>{inline(b.text, hit)}</h2> : <h3 key={i} id={b.id}>{inline(b.text, hit)}</h3>
      case 'p': return <p key={i}>{inline(b.text, hit)}</p>
      case 'quote': return <blockquote key={i}>{inline(b.text, hit)}</blockquote>
      case 'ul': return <ul key={i}>{b.items.map((x, k) => <li key={k}>{inline(x, hit)}</li>)}</ul>
      case 'ol': return <ol key={i}>{b.items.map((x, k) => <li key={k}>{inline(x, hit)}</li>)}</ol>
      case 'code': return <pre key={i} className="notranslate">{b.text}</pre>
      case 'table': return <table key={i}><thead><tr>{b.head.map((c, k) => <th key={k}>{inline(c, hit)}</th>)}</tr></thead><tbody>{b.rows.map((r, k) => <tr key={k}>{r.map((c, j) => <td key={j}>{inline(c, hit)}</td>)}</tr>)}</tbody></table>
    }
  })}</article>
}

/** Hướng dẫn sử dụng và kịch bản nghiệp vụ; ?trang=/duong-dan mở thẳng phần hướng dẫn của trang đó. */
export default function Help() {
  const [params, setParams] = useSearchParams(), which = params.get('tai-lieu') ?? 'hd', page = params.get('trang'), [q, setQ] = useState(''), [on, setOn] = useState('')
  const docs = useMemo(() => ({ hd: parse(guide), kb: parse(cases) }), [])
  const blocks = which === 'kb' ? docs.kb : docs.hd
  const heads = blocks.filter((b): b is Extract<Block, { k: 'h' }> => b.k === 'h' && b.level > 1)
  // Tìm: chỉ giữ các mục có chữ cần tìm.
  const shown = useMemo(() => {
    if (!q.trim()) return blocks
    const keep: Block[] = []; let sect: Block[] = [], match = false
    const flush = () => { if (match) keep.push(...sect); sect = []; match = false }
    for (const b of blocks) { if (b.k === 'h' && b.level <= 2) flush(); sect.push(b); if (fold(JSON.stringify(b)).includes(fold(q))) match = true }
    flush(); return keep
  }, [blocks, q])
  useEffect(() => {
    if (!page) return
    const h = docs.hd.find(b => b.k === 'h' && b.page === page) as any ?? docs.hd.find(b => b.k === 'h' && b.page && page.startsWith(b.page) && b.page !== '/') as any
    if (h) { if (which !== 'hd') setParams({ trang: page }, { replace: true }); setTimeout(() => { document.getElementById(h.id)?.scrollIntoView({ block: 'start' }); setOn(h.id) }, 60) }
  }, [page])
  return <Page title="Hướng dẫn sử dụng" extra={<><Segmented value={which} onChange={v => setParams({ 'tai-lieu': v as string })} options={[{ value: 'hd', label: 'Hướng dẫn sử dụng' }, { value: 'kb', label: 'Kịch bản nghiệp vụ' }, { value: 'pk', label: 'Phím tắt' }]} /><Input.Search allowClear placeholder="Tìm trong tài liệu" onChange={e => setQ(e.target.value)} style={{ width: 240 }} /></>}>
    {which === 'pk' ? <article className="doc"><h1>Phím tắt</h1><table><tbody>{shortcuts.map(([k, v]) => <tr key={k}><td style={{ width: 160 }}><kbd>{k}</kbd></td><td>{v}</td></tr>)}</tbody></table><p className="soft">Phím tắt không chạy khi đang gõ trong ô nhập, trừ Ctrl + B, Ctrl + K và các phím có Alt.</p></article>
      : <div className="help"><nav aria-label="Mục lục">{heads.map(h => <a key={h.id} href={`#${h.id}`} className={`${h.level === 3 ? 'h3' : ''} ${on === h.id ? 'on' : ''}`} onClick={e => { e.preventDefault(); document.getElementById(h.id)?.scrollIntoView({ behavior: 'smooth', block: 'start' }); setOn(h.id) }}>{h.text}</a>)}</nav>
        {shown.length ? <Doc blocks={shown} hit={q.trim()} /> : <article className="doc"><p>Không tìm thấy nội dung phù hợp.</p></article>}</div>}
  </Page>
}
