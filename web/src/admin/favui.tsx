import { useEffect, useRef, useState, type ReactNode } from 'react'
import { NavLink, useLocation, useNavigate } from 'react-router-dom'
import { App, Button, Dropdown, Tooltip } from 'antd'
import { CloseOutlined, DownOutlined, StarFilled, StarOutlined } from '@ant-design/icons'
import { favMax, favShortcut, here, useFavs, type Fav } from './fav'

/** Ngôi sao cạnh tiêu đề trang: thêm, bỏ trang đang xem khỏi danh sách yêu thích. Tên lấy từ tiêu đề. */
export function FavStar({ title }: { title: ReactNode }) {
  const f = useFavs(), { message } = App.useApp(), to = here(), on = f.has(to)
  const label = on ? 'Bỏ khỏi trang yêu thích' : 'Thêm vào trang yêu thích'
  return <Tooltip title={on ? label : f.full ? `Đã đủ ${favMax} trang yêu thích` : label}><Button type="text" className={`favstar ${on ? 'on' : ''}`} aria-pressed={on} aria-label={label} disabled={!on && f.full}
    icon={on ? <StarFilled /> : <StarOutlined />} onClick={e => { const name = typeof title === 'string' ? title : (e.currentTarget.closest('.head')?.querySelector('h1')?.textContent ?? to); f.toggle(to, name); message.success(on ? 'Đã bỏ khỏi trang yêu thích.' : 'Đã thêm vào trang yêu thích.') }} /></Tooltip>
}

/**
 * Nhóm Yêu thích ở đầu menu bên. small: menu thu nhỏ, chỉ còn biểu tượng (không gập, không kéo, không nút bỏ).
 * Kéo một dòng thả lên dòng khác để đổi thứ tự; dấu × để bỏ ghim, không mở trang.
 */
export function FavGroup({ favs, small, shut, onToggle, onMove, onRemove, side = 'left' }: { favs: Fav[]; small: boolean; shut: boolean; onToggle: () => void; onMove: (from: string, to: string) => void; onRemove: (to: string) => void; side?: 'left' | 'right' }) {
  const [drag, setDrag] = useState<string | null>(null), closed = !small && shut
  const link = (f: Fav, k: number) => {
    const key = k < 9 ? ` (Alt + ${k + 1})` : ''
    const l = <NavLink key={f.to} to={f.to} end title={small ? undefined : f.name + key} aria-label={small ? f.name : undefined} className={`fav ${drag === f.to ? 'drag' : ''}`}
      draggable={!small} onDragStart={e => { setDrag(f.to); if (e.dataTransfer) e.dataTransfer.effectAllowed = 'move' }} onDragEnd={() => setDrag(null)} onDragOver={e => { if (drag) e.preventDefault() }} onDrop={e => { e.preventDefault(); if (drag) onMove(drag, f.to); setDrag(null) }}>
      <StarFilled /><span className="label">{f.name}</span>{!small && <button type="button" className="unfav" aria-label={`Bỏ ${f.name} khỏi trang yêu thích`} onClick={e => { e.preventDefault(); e.stopPropagation(); onRemove(f.to) }}><CloseOutlined /></button>}</NavLink>
    return small ? <Tooltip key={f.to} title={f.name + key} placement={side === 'right' ? 'left' : 'right'}>{l}</Tooltip> : l
  }
  if (small && !favs.length) return null
  return <div className={`favs ${closed ? 'shut' : ''}`}>
    {!small && <h2><button type="button" aria-expanded={!closed} onClick={onToggle}><span>Yêu thích</span><DownOutlined /></button></h2>}
    {!closed && (favs.length ? favs.map(link) : !small && <p className="favhint">Bấm ngôi sao cạnh tiêu đề trang để ghim trang vào đây.</p>)}</div>
}

/**
 * Mục Yêu thích đầu thanh menu ngang, khi menu đặt trên hoặc dưới màn hình: nút mở danh sách trang đã ghim.
 * Menu dưới thì danh sách mở lên trên. Nút sáng khi trang đang xem là một trang đã ghim. Chưa ghim trang nào thì không hiện.
 */
export function FavBar({ favs, bottom = false }: { favs: Fav[]; bottom?: boolean }) {
  const at = useLocation()
  if (!favs.length) return null
  return <Dropdown trigger={['click', 'hover']} placement={bottom ? 'topLeft' : 'bottomLeft'} menu={{ items: favs.map((f, k) => ({ key: f.to, icon: <StarFilled />, label: <NavLink to={f.to} end>{f.name}{k < 9 && <small className="favkey"> Alt+{k + 1}</small>}</NavLink> })) }}>
    <button type="button" className={favs.some(f => f.to.split('?')[0] === at.pathname) ? 'on' : ''}><StarFilled /><span>Yêu thích</span><DownOutlined /></button></Dropdown>
}

/**
 * Phím Alt + 1 đến Alt + 9 trên cả trang: mở trang yêu thích tương ứng. Chạy cả khi đang gõ trong ô nhập, vì có phím Alt.
 * Danh sách đổi thì phím dùng danh sách mới ngay, không phải gắn lại.
 */
export function useFavKeys(favs: Fav[]) {
  const nav = useNavigate(), list = useRef(favs)
  list.current = favs
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => { const to = favShortcut(e, list.current); if (to !== null) { e.preventDefault(); nav(to) } }
    addEventListener('keydown', onKey)
    return () => removeEventListener('keydown', onKey)
  }, [nav])
}
