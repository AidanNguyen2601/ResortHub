import { lazy, Suspense, useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import { NavLink, Navigate, Route, Routes, useLocation, useNavigate } from 'react-router-dom'
import { useQueryClient } from '@tanstack/react-query'
import { App as AntApp, Alert, Button, ConfigProvider, Drawer, Dropdown, Form, Input, Modal, Select, Spin, Tooltip } from 'antd'
import vi from 'antd/locale/vi_VN'
import enUS from 'antd/locale/en_US'
import dayjs from 'dayjs'
import 'dayjs/locale/en'
import {
  BarChartOutlined, BellOutlined, BgColorsOutlined, BookOutlined, CalendarOutlined, ClearOutlined, CodeOutlined, CoffeeOutlined, CompressOutlined, DashboardOutlined, DatabaseOutlined, DollarOutlined, DownOutlined,
  ExpandOutlined, FileSearchOutlined, FireOutlined, GiftOutlined, GlobalOutlined, HeartOutlined, HistoryOutlined, HomeOutlined, InboxOutlined, MenuFoldOutlined, MenuOutlined, MenuUnfoldOutlined, MoonOutlined, QuestionCircleOutlined,
  CloseOutlined, ReadOutlined, SafetyOutlined, StarFilled, ScheduleOutlined, SearchOutlined, SettingOutlined, ShopOutlined, ShoppingCartOutlined, SolutionOutlined, TagsOutlined, TeamOutlined, ToolOutlined, UserOutlined,
} from '@ant-design/icons'
import { call, property, setOnExpired, token } from '../api'
import { d, fold, roles, SessionCtx, useGet, type Session } from './ui'
import { prefs, usePref } from './prefs'
import { useFavs, type Fav } from './fav'
import { antdTheme, ThemePanel, useTheme, useThemeCss } from './theme'
import { lang, setLang, startTranslator, t } from './i18n'
import { shortcuts } from './keys'
import './admin.css'

dayjs.locale(lang === 'en' ? 'en' : 'vi')
startTranslator()
const Today = lazy(() => import('./pages/Today')), Rack = lazy(() => import('./pages/Rack')), Booking = lazy(() => import('./pages/Booking')), Money = lazy(() => import('./pages/Money')), Care = lazy(() => import('./pages/Care')), Dining = lazy(() => import('./pages/Dining')), Store = lazy(() => import('./pages/Store')), Leisure = lazy(() => import('./pages/Leisure')), Rates = lazy(() => import('./pages/Rates')), Reports = lazy(() => import('./pages/Reports')), Setup = lazy(() => import('./pages/Setup'))
const Board = lazy(() => import('./pages/Board')), ReportList = lazy(() => import('./pages/ReportList')), DynReports = lazy(() => import('./pages/DynReports')), Audit = lazy(() => import('./pages/Audit')), Access = lazy(() => import('./pages/Access')), Help = lazy(() => import('./pages/Help'))

/** Một mục menu: đường dẫn, tên, quyền cần (có một trong các quyền là thấy), biểu tượng. */
type Item = { to: string; name: string; perm?: string[]; icon: ReactNode }
type Group = { name: string; icon: ReactNode; items: Item[] }
const I = (to: string, name: string, icon: ReactNode, ...perm: string[]): Item => ({ to, name, icon, perm: perm.length ? perm : undefined })
export const menu: Group[] = [
  { name: 'Tổng quan', icon: <HomeOutlined />, items: [I('/', 'Hôm nay', <HomeOutlined />), I('/bang-dieu-khien', 'Bảng điều khiển', <DashboardOutlined />, 'dashboard.view')] },
  { name: 'Lễ tân', icon: <SolutionOutlined />, items: [I('/so-do', 'Sơ đồ phòng', <CalendarOutlined />, 'rack.view'), I('/dat-phong', 'Đặt phòng', <BookOutlined />, 'booking.view'), I('/khach', 'Khách hàng', <TeamOutlined />, 'guest.view'), I('/yeu-cau', 'Khách yêu cầu', <BellOutlined />, 'request.view'), I('/chot-ngay', 'Chốt ngày', <MoonOutlined />, 'nightaudit.view')] },
  { name: 'Buồng và kỹ thuật', icon: <ClearOutlined />, items: [I('/buong', 'Dọn phòng', <ClearOutlined />, 'hk.view'), I('/that-lac', 'Đồ thất lạc', <InboxOutlined />, 'lost.view'), I('/sua-chua', 'Sửa chữa', <ToolOutlined />, 'ticket.view')] },
  { name: 'Nhà hàng', icon: <CoffeeOutlined />, items: [I('/ban', 'Bàn và gọi món', <CoffeeOutlined />, 'pos.view'), I('/bep', 'Màn hình bếp', <FireOutlined />, 'kitchen.view'), I('/dat-ban', 'Đặt bàn, ăn sáng', <ScheduleOutlined />, 'tablebook.view'), I('/thuc-don', 'Thực đơn', <ReadOutlined />, 'menu.view')] },
  { name: 'Dịch vụ', icon: <HeartOutlined />, items: [I('/dich-vu', 'Lịch dịch vụ', <HeartOutlined />, 'service.view'), I('/su-kien', 'Sự kiện', <GiftOutlined />, 'event.view')] },
  { name: 'Kinh doanh', icon: <TagsOutlined />, items: [I('/gia', 'Giá và kênh bán', <TagsOutlined />, 'rates.view'), I('/doi-tac', 'Đối tác, công nợ', <ShopOutlined />, 'partner.view')] },
  { name: 'Kho', icon: <DatabaseOutlined />, items: [I('/kho', 'Tồn kho', <DatabaseOutlined />, 'stock.view'), I('/mua-hang', 'Mua hàng', <ShoppingCartOutlined />, 'purchase.view')] },
  { name: 'Báo cáo', icon: <BarChartOutlined />, items: [I('/danh-muc-bao-cao', 'Danh mục báo cáo', <FileSearchOutlined />, 'report.view', 'dynreport.view'), I('/bao-cao', 'Báo cáo chuẩn', <BarChartOutlined />, 'report.view'), I('/bao-cao-dong', 'Báo cáo động', <CodeOutlined />, 'dynreport.view')] },
  { name: 'Quản lý', icon: <SettingOutlined />, items: [I('/hoa-don', 'Hóa đơn, thu chi', <DollarOutlined />, 'shift.view'), I('/nhat-ky', 'Nhật ký thao tác', <HistoryOutlined />, 'audit.view'), I('/phan-quyen', 'Phân quyền', <SafetyOutlined />, 'perm.manage'), I('/thiet-lap', 'Thiết lập', <SettingOutlined />, 'setup.view')] },
  { name: 'Trợ giúp', icon: <QuestionCircleOutlined />, items: [I('/huong-dan', 'Hướng dẫn sử dụng', <QuestionCircleOutlined />)] },
]
const home: Record<string, string> = { Waiter: '/ban', Cashier: '/ban', Kitchen: '/bep', Housekeeper: '/buong', HkLead: '/buong', Technician: '/sua-chua', Spa: '/dich-vu', Storekeeper: '/kho' }

function Login({ onIn }: { onIn: () => void }) {
  const [busy, setBusy] = useState(false), [error, setError] = useState('')
  return <div className="login"><Form layout="vertical" size="large" onFinish={async v => { setBusy(true); setError(''); try { token.set((await call('POST', '/auth/login', v)).token); onIn() } catch (e) { setError((e as Error).message) } setBusy(false) }}>
    <div className="loginhead"><h1>ResortHub</h1><Button type="text" icon={<GlobalOutlined />} onClick={() => setLang(lang === 'vi' ? 'en' : 'vi')}>{lang === 'vi' ? 'English' : 'Tiếng Việt'}</Button></div><p>Đăng nhập trang quản lý</p>{error && <Alert type="error" title={error} style={{ marginBottom: 16 }} />}
    <Form.Item name="userName" label="Tên đăng nhập" rules={[{ required: true, message: 'Nhập tên đăng nhập' }]}><Input autoFocus autoComplete="username" /></Form.Item>
    <Form.Item name="password" label="Mật khẩu" rules={[{ required: true, message: 'Nhập mật khẩu' }]}><Input.Password autoComplete="current-password" /></Form.Item>
    <Button type="primary" htmlType="submit" block loading={busy}>Đăng nhập</Button><p className="center"><a href="/">Về website đặt phòng</a></p></Form></div>
}
function Password({ forced, onDone, onCancel }: { forced?: boolean; onDone: () => void; onCancel: () => void }) {
  const { message } = AntApp.useApp(), [busy, setBusy] = useState(false)
  return <div className="login"><Form layout="vertical" size="large" onFinish={async v => { setBusy(true); try { token.set((await call('POST', '/auth/change-password', { current: v.current, new: v.next })).token); message.success('Đã đổi mật khẩu.'); onDone() } catch (e) { message.error((e as Error).message) } setBusy(false) }}>
    <h1>Đổi mật khẩu</h1>{forced && <p>Tài khoản mới cấp cần đổi mật khẩu trước khi dùng.</p>}
    <Form.Item name="current" label="Mật khẩu hiện tại" rules={[{ required: true, message: 'Nhập mật khẩu hiện tại' }]}><Input.Password autoComplete="current-password" /></Form.Item>
    <Form.Item name="next" label="Mật khẩu mới" rules={[{ required: true, min: 8, message: 'Ít nhất 8 ký tự' }]}><Input.Password autoComplete="new-password" /></Form.Item>
    <Form.Item name="again" label="Nhập lại mật khẩu mới" dependencies={['next']} rules={[f => ({ validator: (_, v) => v === f.getFieldValue('next') ? Promise.resolve() : Promise.reject(new Error('Hai lần nhập chưa giống nhau')) })]}><Input.Password autoComplete="new-password" /></Form.Item>
    <Button type="primary" htmlType="submit" block loading={busy}>Đổi mật khẩu</Button><Button type="link" block onClick={onCancel}>{forced ? 'Đăng xuất' : 'Quay lại'}</Button></Form></div>
}

/** Tìm nhanh một chức năng trong menu theo tên, gõ không dấu cũng được. */
function Finder({ open, onClose, items }: { open: boolean; onClose: () => void; items: (Item & { group: string })[] }) {
  const [q, setQ] = useState(''), [at, setAt] = useState(0), nav = useNavigate()
  const list = items.filter(i => !q || fold(t(i.name) + ' ' + i.name + ' ' + t(i.group)).includes(fold(q))).slice(0, 12)
  const go = (i?: Item) => { if (i) { nav(i.to); onClose() } }
  return <Modal open={open} onCancel={onClose} footer={null} title="Tìm nhanh chức năng" afterOpenChange={o => { if (!o) { setQ(''); setAt(0) } }} destroyOnHidden>
    <Input autoFocus size="large" prefix={<SearchOutlined />} placeholder="Gõ tên chức năng, ví dụ: chốt ngày" value={q} onChange={e => { setQ(e.target.value); setAt(0) }} onKeyDown={e => { if (e.key === 'ArrowDown') { e.preventDefault(); setAt(Math.min(at + 1, list.length - 1)) } if (e.key === 'ArrowUp') { e.preventDefault(); setAt(Math.max(at - 1, 0)) } if (e.key === 'Enter') go(list[at]) }} />
    <ul className="finder" role="listbox">{list.map((i, k) => <li key={i.to} role="option" aria-selected={k === at} className={k === at ? 'on' : ''} onMouseEnter={() => setAt(k)} onClick={() => go(i)}>{i.icon}<span>{i.name}</span><small>{i.group}</small></li>)}{!list.length && <li className="soft">Không có chức năng phù hợp</li>}</ul></Modal>
}

function Shell({ s, onPassword }: { s: Session; onPassword: () => void }) {
  const nav = useNavigate(), at = useLocation(), qc = useQueryClient(), [open, setOpen] = useState(false), [themeOpen, setThemeOpen] = useState(false), [find, setFind] = useState(false), [keys, setKeys] = useState(false)
  const [theme, setTheme, dark] = useTheme()
  const [mini, setMini] = usePref<boolean>('menu.mini', false), [folded, setFolded] = usePref<string[]>('menu.folded', [])
  useEffect(() => { setOpen(false); scrollTo(0, 0) }, [at.pathname])
  const groups = useMemo(() => menu.map(g => ({ ...g, items: g.items.filter(i => !i.perm || s.can(...i.perm)) })).filter(g => g.items.length), [s])
  const fav = useFavs(), [dragFav, setDragFav] = useState<string | null>(null)
  // Trang yêu thích mà người dùng không còn quyền xem thì ẩn đi, không xóa: được cấp lại quyền là hiện lại.
  const allItems = menu.flatMap(m => m.items)
  const favs = fav.list.filter(f => { const path = f.to.split('?')[0].replace(/\/\d+$/, '') || '/'; const x = allItems.find(i => i.to === path) ?? allItems.filter(i => i.to !== '/' && path.startsWith(i.to)).sort((a, b) => b.to.length - a.to.length)[0]; return !x?.perm || s.can(...x.perm) })
  const flat = [...favs.map(f => ({ to: f.to, name: f.name, icon: <StarFilled />, group: 'Yêu thích' })), ...groups.flatMap(g => g.items.filter(i => !favs.some(f => f.to === i.to)).map(i => ({ ...i, group: g.name })))]
  const wait = useGet<any>('/dashboard', 60_000).data?.waiting
  const count: Record<string, number> = { '/dat-phong': wait?.claims, '/yeu-cau': wait?.requests, '/sua-chua': wait?.tickets, '/mua-hang': wait?.purchases, '/su-kien': wait?.events }
  const side = theme.layout === 'left' || theme.layout === 'right'
  const toggleGroup = (g: string) => setFolded(folded.includes(g) ? folded.filter(x => x !== g) : [...folded, g])
  const ref = useRef({ mini, setMini, setFolded, groups, theme, setTheme, dark, favs })
  ref.current = { mini, setMini, setFolded, groups, theme, setTheme, dark, favs }
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      const typing = (e.target as HTMLElement)?.closest?.('input, textarea, select, [contenteditable=true]')
      const r = ref.current, k = e.key.toLowerCase()
      if ((e.ctrlKey || e.metaKey) && k === 'b') { e.preventDefault(); r.setMini(!r.mini) }
      else if ((e.ctrlKey || e.metaKey) && k === 'k') { e.preventDefault(); setFind(true) }
      else if (e.altKey && /^Digit[1-9]$/.test(e.code)) { const f = r.favs[Number(e.code.slice(5)) - 1]; if (f) { e.preventDefault(); nav(f.to) } }
      else if (e.altKey && (k === '-' || e.code === 'Minus')) { e.preventDefault(); r.setFolded([...r.groups.map(g => g.name), 'Yêu thích']) }
      else if (e.altKey && (k === '=' || k === '+' || e.code === 'Equal')) { e.preventDefault(); r.setFolded([]) }
      else if (e.altKey && e.code === 'KeyT') { e.preventDefault(); r.setTheme({ mode: r.dark ? 'light' : 'dark' }) }
      else if (e.altKey && e.code === 'KeyL') { e.preventDefault(); setLang(lang === 'vi' ? 'en' : 'vi') }
      else if (e.altKey && e.code === 'KeyH') { e.preventDefault(); nav(`/huong-dan?trang=${encodeURIComponent(location.pathname.replace(/^\/admin/, '').replace(/\/\d+$/, '') || '/')}`) }
      else if (!typing && e.key === '?') { e.preventDefault(); setKeys(true) }
    }
    addEventListener('keydown', onKey)
    return () => removeEventListener('keydown', onKey)
  }, [])
  const link = (i: Item, tip: boolean) => { const l = <NavLink key={i.to} to={i.to} end={i.to === '/'} aria-label={tip ? i.name : undefined}>{i.icon}<span className="label">{i.name}</span>{count[i.to] > 0 && <b>{count[i.to]}</b>}</NavLink>; return tip ? <Tooltip key={i.to} title={i.name} placement={theme.layout === 'right' ? 'left' : 'right'}>{l}</Tooltip> : l }
  const favLink = (f: Fav, k: number, small: boolean) => { const key = k < 9 ? ` (Alt + ${k + 1})` : ''; const l = <NavLink key={f.to} to={f.to} end title={small ? undefined : f.name + key} aria-label={small ? f.name : undefined} className={`fav ${dragFav === f.to ? 'drag' : ''}`}
    draggable={!small} onDragStart={e => { setDragFav(f.to); e.dataTransfer.effectAllowed = 'move' }} onDragEnd={() => setDragFav(null)} onDragOver={e => { if (dragFav) e.preventDefault() }} onDrop={e => { e.preventDefault(); if (dragFav) fav.move(dragFav, f.to); setDragFav(null) }}>
    <StarFilled /><span className="label">{f.name}</span>{!small && <button type="button" className="unfav" aria-label={`Bỏ ${f.name} khỏi trang yêu thích`} onClick={e => { e.preventDefault(); e.stopPropagation(); fav.remove(f.to) }}><CloseOutlined /></button>}</NavLink>
    return small ? <Tooltip key={f.to} title={f.name + key} placement={theme.layout === 'right' ? 'left' : 'right'}>{l}</Tooltip> : l }
  const favGroup = (small: boolean) => { const shut = !small && folded.includes('Yêu thích'); return <div key="fav" className={`favs ${shut ? 'shut' : ''}`}>
    {!small && <h2><button type="button" aria-expanded={!shut} onClick={() => toggleGroup('Yêu thích')}><span>Yêu thích</span><DownOutlined /></button></h2>}
    {!shut && (favs.length ? favs.map((f, k) => favLink(f, k, small)) : !small && <p className="favhint">Bấm ngôi sao cạnh tiêu đề trang để ghim trang vào đây.</p>)}</div> }
  const sideNav = (small: boolean) => <nav className="side" aria-label="Chính">{(favs.length > 0 || !small) && favGroup(small)}{groups.map(g => { const shut = !small && folded.includes(g.name); return <div key={g.name} className={shut ? 'shut' : ''}>
    {small ? <hr /> : <h2><button type="button" aria-expanded={!shut} onClick={() => toggleGroup(g.name)}><span>{g.name}</span><DownOutlined /></button></h2>}
    {!shut && g.items.map(i => link(i, small))}</div> })}</nav>
  const tools = <div className="menutools"><Tooltip title="Mở rộng tất cả nhóm (Alt + =)"><Button type="text" size="small" icon={<ExpandOutlined />} aria-label="Mở rộng tất cả nhóm" onClick={() => setFolded([])} /></Tooltip><Tooltip title="Thu gọn tất cả nhóm (Alt + −)"><Button type="text" size="small" icon={<CompressOutlined />} aria-label="Thu gọn tất cả nhóm" onClick={() => setFolded([...groups.map(g => g.name), 'Yêu thích'])} /></Tooltip><Tooltip title="Tìm chức năng (Ctrl + K)"><Button type="text" size="small" icon={<SearchOutlined />} aria-label="Tìm chức năng" onClick={() => setFind(true)} /></Tooltip></div>
  const bar = <nav className="hbar" aria-label="Chính">{favs.length > 0 && <Dropdown trigger={['click', 'hover']} placement={theme.layout === 'bottom' ? 'topLeft' : 'bottomLeft'} menu={{ items: favs.map((f, k) => ({ key: f.to, icon: <StarFilled />, label: <NavLink to={f.to} end>{f.name}{k < 9 && <small className="favkey"> Alt+{k + 1}</small>}</NavLink> })) }}><button type="button" className={favs.some(f => f.to.split('?')[0] === at.pathname) ? 'on' : ''}><StarFilled /><span>Yêu thích</span><DownOutlined /></button></Dropdown>}{groups.map(g => { const on = g.items.some(i => i.to === '/' ? at.pathname === '/' : at.pathname.startsWith(i.to)); return <Dropdown key={g.name} trigger={['click', 'hover']} placement={theme.layout === 'bottom' ? 'topLeft' : 'bottomLeft'} menu={{ selectedKeys: [at.pathname], items: g.items.map(i => ({ key: i.to, icon: i.icon, label: <NavLink to={i.to} end={i.to === '/'}>{i.name}{count[i.to] > 0 && <b className="cnt">{count[i.to]}</b>}</NavLink> })) }}><button type="button" className={on ? 'on' : ''}>{g.icon}<span>{g.name}</span><DownOutlined /></button></Dropdown> })}<Tooltip title="Tìm chức năng (Ctrl + K)"><Button type="text" icon={<SearchOutlined />} aria-label="Tìm chức năng" onClick={() => setFind(true)} /></Tooltip></nav>
  const may = (path: string, page: ReactNode) => { const x = menu.flatMap(m => m.items).find(i => i.to === path); return !x?.perm || s.can(...x.perm) ? page : <Navigate to="/" replace /> }
  const user = <Dropdown menu={{ items: [{ key: 'pw', label: 'Đổi mật khẩu', onClick: onPassword }, { key: 'th', label: 'Giao diện', icon: <BgColorsOutlined />, onClick: () => setThemeOpen(true) }, { key: 'keys', label: 'Phím tắt', onClick: () => setKeys(true) }, { key: 'site', label: 'Mở website khách', onClick: () => window.open('/', '_blank') }, { type: 'divider' }, { key: 'out', label: 'Đăng xuất', onClick: s.logout }] }} trigger={['click']}><Button type="text" icon={<UserOutlined />} className="whobtn"><span className="who">{s.user.fullName}<small>{roles[s.user.role]}</small></span></Button></Dropdown>
  return <SessionCtx value={s}><div className={`shell ${theme.layout} ${mini && side ? 'mini' : ''} ${theme.wide ? '' : 'narrow'}`}>
    {side && <aside><div className="brandrow"><a className="brand" href="/admin">{mini ? 'R' : 'ResortHub'}</a><Tooltip title={mini ? 'Mở rộng menu (Ctrl + B)' : 'Thu nhỏ menu (Ctrl + B)'}><Button type="text" className="minibtn" aria-label={mini ? 'Mở rộng menu' : 'Thu nhỏ menu'} icon={mini !== (theme.layout === 'right') ? <MenuUnfoldOutlined /> : <MenuFoldOutlined />} onClick={() => setMini(!mini)} /></Tooltip></div>{!mini && tools}{sideNav(mini)}</aside>}
    <Drawer open={open} onClose={() => setOpen(false)} placement={theme.layout === 'right' ? 'right' : 'left'} size={270} className="drawer" title="ResortHub">{tools}{sideNav(false)}</Drawer>
    <div className="main"><header>
      <Button className="burger" icon={<MenuOutlined />} aria-label="Mở menu" onClick={() => setOpen(true)} />
      {!side && <a className="brand top" href="/admin">ResortHub</a>}
      {s.properties.length > 1 ? <Select aria-label="Cơ sở" variant="filled" value={s.property.id} popupMatchSelectWidth={false} options={s.properties.map(p => ({ value: p.id, label: p.name }))} onChange={id => { property.set(id); qc.clear(); nav('/'); location.reload() }} /> : <b>{s.property.name}</b>}
      <span className={`bizday ${s.property.businessDate < s.today ? 'behind' : ''}`} title="Ngày kinh doanh, đổi khi chốt ngày">Ngày {d(s.property.businessDate)}</span>
      {s.can('booking.view') && <Input.Search className="find" placeholder="Mã đơn, tên, điện thoại, số phòng" enterButton={<SearchOutlined />} allowClear onSearch={v => v.trim() && nav(`/dat-phong?q=${encodeURIComponent(v.trim())}`)} />}
      <div className="hdtools">
        <Tooltip title="Đổi ngôn ngữ (Alt + L)"><Button type="text" icon={<GlobalOutlined />} onClick={() => setLang(lang === 'vi' ? 'en' : 'vi')} className="notranslate">{lang === 'vi' ? 'EN' : 'VI'}</Button></Tooltip>
        <Tooltip title="Giao diện"><Button type="text" icon={<BgColorsOutlined />} aria-label="Giao diện" onClick={() => setThemeOpen(true)} /></Tooltip>
        <Tooltip title="Hướng dẫn của trang này (Alt + H)"><Button type="text" icon={<QuestionCircleOutlined />} aria-label="Hướng dẫn" onClick={() => nav(`/huong-dan?trang=${encodeURIComponent(at.pathname.replace(/\/\d+$/, ''))}`)} /></Tooltip>
        {user}</div>
    </header>
      {!side && bar}
      <main><Suspense fallback={<div className="spin"><Spin /></div>}><Routes>
        <Route path="/" element={at.key === 'default' && home[s.user.role] ? <Navigate to={home[s.user.role]!} replace /> : <Today />} />
        <Route path="/bang-dieu-khien" element={may('/bang-dieu-khien', <Board />)} />
        <Route path="/so-do" element={may('/so-do', <Rack />)} />
        {['/dat-phong', '/dat-phong/:id', '/khach', '/yeu-cau', '/chot-ngay'].map(p => <Route key={p} path={p} element={may(p.replace('/:id', ''), <Booking />)} />)}
        {['/buong', '/that-lac', '/sua-chua'].map(p => <Route key={p} path={p} element={may(p, <Care />)} />)}
        {['/ban', '/ban/:id', '/bep', '/dat-ban', '/thuc-don'].map(p => <Route key={p} path={p} element={may(p.replace('/:id', ''), <Dining />)} />)}
        {['/dich-vu', '/su-kien', '/su-kien/:id'].map(p => <Route key={p} path={p} element={may(p.replace('/:id', ''), <Leisure />)} />)}
        <Route path="/gia" element={may('/gia', <Rates />)} />
        {['/doi-tac', '/hoa-don', '/hoa-don/:id'].map(p => <Route key={p} path={p} element={may(p.replace('/:id', ''), <Money />)} />)}
        {['/kho', '/mua-hang'].map(p => <Route key={p} path={p} element={may(p, <Store />)} />)}
        <Route path="/danh-muc-bao-cao" element={may('/danh-muc-bao-cao', <ReportList />)} />
        <Route path="/bao-cao" element={may('/bao-cao', <Reports />)} />
        {['/bao-cao-dong', '/bao-cao-dong/:id'].map(p => <Route key={p} path={p} element={may('/bao-cao-dong', <DynReports />)} />)}
        <Route path="/nhat-ky" element={may('/nhat-ky', <Audit />)} />
        <Route path="/phan-quyen" element={may('/phan-quyen', <Access />)} />
        <Route path="/thiet-lap" element={may('/thiet-lap', <Setup />)} />
        <Route path="/huong-dan" element={<Help />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes></Suspense></main></div>
    <ThemePanel open={themeOpen} onClose={() => setThemeOpen(false)} admin={s.can('chain.manage')} />
    <Finder open={find} onClose={() => setFind(false)} items={flat} />
    <Modal open={keys} onCancel={() => setKeys(false)} footer={null} title="Phím tắt"><table className="keys"><tbody>{shortcuts.map(([k, v]) => <tr key={k}><td><kbd>{k}</kbd></td><td>{v}</td></tr>)}</tbody></table></Modal>
  </div></SessionCtx>
}

function Gate() {
  const qc = useQueryClient(), { message } = AntApp.useApp()
  const [signed, setSigned] = useState(!!token.get()), [pw, setPw] = useState(false)
  const me = useGet<any>(signed ? '/auth/me' : null)
  const out = () => { token.set(null); qc.clear(); setSigned(false); setPw(false) }
  useEffect(() => { document.title = t('ResortHub, quản lý'); document.body.classList.add('admin'); setOnExpired(() => { if (token.get()) { message.info('Phiên đăng nhập đã hết hạn.'); out() } }) }, [])
  const uid = me.data?.user?.id
  useEffect(() => { if (uid) prefs.load(uid) }, [uid])
  if (!signed) return <Login onIn={() => setSigned(true)} />
  if (me.error) return <div className="login"><div><p>{(me.error as Error).message}</p><Button onClick={() => me.refetch()}>Tải lại</Button> <Button type="link" onClick={out}>Đăng xuất</Button></div></div>
  if (!me.data) return <div className="spin"><Spin /></div>
  const { user, properties, propertyId, shift, today, grants = [] } = me.data
  if (user.mustChangePassword || pw) return <Password forced={user.mustChangePassword} onDone={() => { setPw(false); me.refetch() }} onCancel={() => user.mustChangePassword ? out() : setPw(false)} />
  const prop = properties.find((p: any) => p.id === propertyId)
  if (!prop) return <div className="login"><div><p>Tài khoản chưa được giao cơ sở nào. Liên hệ quản trị chuỗi.</p><Button onClick={out}>Đăng xuất</Button></div></div>
  const all = grants.includes('*'), set = new Set<string>(grants)
  return <Shell onPassword={() => setPw(true)} s={{ user, property: prop, properties, shift, today, grants, is: (...r) => user.role === 'Admin' || r.includes(user.role), can: (...k) => all || k.some(x => set.has(x)), logout: out }} />
}

function Themed({ children }: { children: ReactNode }) {
  const [theme, , dark] = useTheme()
  useThemeCss(theme, dark)
  return <ConfigProvider locale={lang === 'en' ? enUS : vi} theme={antdTheme(theme, dark)}>{children}</ConfigProvider>
}
export default function Admin() {
  return <Themed><AntApp><Gate /></AntApp></Themed>
}
