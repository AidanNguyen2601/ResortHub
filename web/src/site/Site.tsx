import { useEffect, useId, useMemo, useState, type FormEvent, type ReactNode } from 'react'
import { Link, NavLink, Route, Routes, useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { QRCodeSVG } from 'qrcode.react'
import { open } from '../api'
import { FloorPlan, Scene, skyNow } from './scene'
import { day, iso, lang, money, nights, pick, plus, setLang, t, time } from './lang'
import './site.css'

const useGet = <T = any,>(path: string | null, every?: number) => useQuery<T>({ queryKey: ['public', path], queryFn: () => open<T>('GET', path!), enabled: !!path, refetchInterval: every })
const sky = skyNow()
const today = iso(new Date())
type Search = { from: string; to: string; adults: number; children: number; promo: string }
const readSearch = (q: URLSearchParams): Search | null => { const [from, to] = [q.get('from') ?? '', q.get('to') ?? '']; return /^\d{4}-\d\d-\d\d$/.test(from) && /^\d{4}-\d\d-\d\d$/.test(to) && to > from ? { from, to, adults: Number(q.get('adults')) || 2, children: Number(q.get('children')) || 0, promo: q.get('promo') ?? '' } : null }
const href = (code: string, s: Search) => `/co-so/${code}?${new URLSearchParams({ from: s.from, to: s.to, adults: String(s.adults), children: String(s.children), ...(s.promo ? { promo: s.promo } : {}) })}`

const Fail = ({ error, retry }: { error: unknown; retry?: () => void }) => <div className="note bad" role="alert"><p>{(error as Error).message}</p>{retry && <button className="btn line" onClick={retry}>{t('Tải lại', 'Try again')}</button>}</div>
const Wait = () => <p className="wait" role="status">{t('Đang tải…', 'Loading…')}</p>
function Field({ label, hint, children }: { label: string; hint?: string; children: (id: string) => ReactNode }) { const id = useId(); return <div className="field"><label htmlFor={id}>{label}</label>{children(id)}{hint && <small>{hint}</small>}</div> }
function useSubmit() {
  const [busy, setBusy] = useState(false), [error, setError] = useState('')
  const run = async (f: () => Promise<void>) => { setBusy(true); setError(''); try { await f() } catch (e) { setError((e as Error).message) } setBusy(false) }
  return { busy, error, run }
}

// ---------- Khung trang ----------
function Shell({ children }: { children: ReactNode }) {
  const at = useLocation()
  useEffect(() => { if (!at.hash) scrollTo(0, 0) }, [at.pathname])
  return <>
    <a className="skip" href="#main">{t('Tới nội dung', 'Skip to content')}</a>
    <header className="top"><div className="wrap">
      <Link className="logo" to="/"><svg viewBox="0 0 32 20" aria-hidden="true"><circle cx="21" cy="7" r="5" fill="var(--mango)" /><path d="M2 14c4-3 7-3 11 0s9 3 17-1" fill="none" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" /></svg>ResortHub</Link>
      <nav aria-label={t('Chính', 'Main')}><NavLink to="/" end>{t('Cơ sở', 'Our places')}</NavLink><NavLink to="/don-cua-toi">{t('Đơn của tôi', 'My booking')}</NavLink>
        <button className="lang" onClick={() => setLang(lang === 'vi' ? 'en' : 'vi')} lang={lang === 'vi' ? 'en' : 'vi'}>{lang === 'vi' ? 'English' : 'Tiếng Việt'}</button></nav>
    </div></header>
    <main id="main">{children}</main>
  </>
}
function Foot({ c }: { c?: any }) {
  return <footer className="foot"><div className="wrap">
    {c ? <div><b>{c.name}</b><p>{c.address}</p><p>{c.phone}, {c.email}</p></div> : <div><b>ResortHub</b><p>{t('Đặt trực tiếp với cơ sở, không qua trung gian.', 'Book directly with each place, no middleman.')}</p></div>}
    <div><Link to="/don-cua-toi">{t('Tra cứu, hủy đơn', 'Find or cancel a booking')}</Link><a href="/admin">{t('Dành cho nhân viên', 'Staff sign-in')}</a></div>
    {c?.legalName && <p className="legal">{c.legalName}. {t('Mã số thuế', 'Tax code')} {c.taxCode}</p>}
  </div></footer>
}

// ---------- Tìm phòng ----------
function SearchBar({ list, value, code, onCode, onSearch }: { list?: any[]; value: Search | null; code: string; onCode?: (c: string) => void; onSearch: (s: Search) => void }) {
  const [s, set] = useState<Search>(value ?? { from: plus(today, 14), to: plus(today, 16), adults: 2, children: 0, promo: '' })
  const go = (e: FormEvent) => { e.preventDefault(); onSearch(s) }
  return <form className="search" onSubmit={go}>
    {list && <Field label={t('Nơi muốn đến', 'Where to')}>{id => <select id={id} value={code} onChange={e => onCode!(e.target.value)}>{list.map(p => <option key={p.card.code} value={p.card.code}>{p.card.name}, {p.card.city}</option>)}</select>}</Field>}
    <Field label={t('Ngày đến', 'Check-in')}>{id => <input id={id} type="date" required min={today} value={s.from} onChange={e => { const v = e.target.value; if (v) set({ ...s, from: v, to: s.to > v ? s.to : plus(v, 1) }) }} />}</Field>
    <Field label={t('Ngày đi', 'Check-out')}>{id => <input id={id} type="date" required min={plus(s.from, 1)} value={s.to} onChange={e => e.target.value && set({ ...s, to: e.target.value })} />}</Field>
    <Field label={t('Người lớn', 'Adults')}>{id => <select id={id} value={s.adults} onChange={e => set({ ...s, adults: +e.target.value })}>{[1, 2, 3, 4].map(n => <option key={n}>{n}</option>)}</select>}</Field>
    <Field label={t('Trẻ em', 'Children')}>{id => <select id={id} value={s.children} onChange={e => set({ ...s, children: +e.target.value })}>{[0, 1, 2].map(n => <option key={n}>{n}</option>)}</select>}</Field>
    {!list && <Field label={t('Mã khuyến mại', 'Promo code')}>{id => <input id={id} value={s.promo} size={10} autoCapitalize="characters" onChange={e => set({ ...s, promo: e.target.value.trim() })} />}</Field>}
    <button className="btn go">{t('Tìm phòng', 'Find rooms')}</button>
  </form>
}

function Home() {
  const q = useGet<any[]>('/properties'), nav = useNavigate()
  const [code, setCode] = useState('')
  useEffect(() => { document.title = t('ResortHub, đặt phòng trực tiếp', 'ResortHub, book direct') }, [])
  if (q.error) return <div className="wrap pad"><Fail error={q.error} retry={() => q.refetch()} /></div>
  if (!q.data) return <Wait />
  if (!q.data.length) return <div className="wrap pad"><p>{t('Chưa có cơ sở nào mở bán.', 'No places are open for booking yet.')}</p></div>
  const at = Math.max(0, q.data.findIndex(p => p.card.code === code)), now = q.data[at].card
  return <>
    <section className={`hero ${sky.dark ? 'dark' : ''}`}>
      <div className="pano" style={{ width: `${q.data.length * 100}%`, transform: `translateX(${-at * 100 / q.data.length}%)` }}>{q.data.map(p => <div key={p.card.code}><Scene kind={p.card.scene} sky={sky} /></div>)}</div>
      <div className="wrap hero-text"><h1 key={now.code}>{now.city}</h1><p>{now.name}. {t('Giá từ', 'From')} {money(q.data[at].from)} {t('một đêm', 'a night')}</p></div>
      <div className="wrap hero-search"><SearchBar list={q.data} code={now.code} onCode={setCode} value={null} onSearch={s => nav(href(now.code, s))} /></div>
    </section>
    <section className="wrap places">{q.data.map((p, i) => <article key={p.card.code} className={i % 2 ? 'flip' : ''}>
      <Link to={`/co-so/${p.card.code}`} className="place-pic" tabIndex={-1} aria-hidden="true">{p.card.images[0] ? <img src={`/api/images/${p.card.images[0]}`} alt="" /> : <Scene kind={p.card.scene} sky={skyNow(9)} />}</Link>
      <div><h2><Link to={`/co-so/${p.card.code}`}>{p.card.name}</Link></h2><p className="soft">{p.card.address}</p><p>{pick(p.card.intro, p.card.introEn)}</p><Link className="btn line" to={`/co-so/${p.card.code}`}>{t('Xem phòng và dịch vụ', 'See rooms and activities')}</Link></div>
    </article>)}</section>
    <Foot />
  </>
}

// ---------- Trang cơ sở, chọn phòng ----------
type Pick = { key: string; type: any; plan: any; n: number }
const bedName: Record<string, string> = { King: t('một giường lớn', 'one king bed'), Twin: t('hai giường đơn', 'two single beds'), Family: t('một giường lớn, hai giường đơn', 'one king and two single beds') }
const Plan = ({ r }: { r: any }) => <FloorPlan area={r.area} bed={r.bed} balcony={r.balcony} pool={r.privatePool} view={r.view ? t('Hướng ', 'Facing: ') + pick(r.view, r.viewEn).toLowerCase() : ''} label={t(`Mặt bằng ${r.name}, ${r.area} mét vuông, ${bedName[r.bed]}`, `Floor plan of ${r.nameEn || r.name}, ${r.area} square metres, ${bedName[r.bed]}`)} />
const Picture = ({ r, images }: { r: any; images?: string[] }) => {
  const [i, set] = useState(0)
  if (!images?.length) return <div className="room-pic"><Plan r={r} /></div>
  return <div className="room-pic photo">{i < images.length ? <img src={`/api/images/${images[i]}`} alt={t(`Ảnh ${r.name}`, `Photo of ${r.nameEn || r.name}`)} loading="lazy" /> : <Plan r={r} />}<div className="pager">{[...images, 'plan'].map((x, n) => <button key={x} aria-pressed={n === i} onClick={() => set(n)}>{x === 'plan' ? t('Mặt bằng', 'Floor plan') : n + 1}</button>)}</div></div>
}
const RoomFacts = ({ r }: { r: any }) => <><p className="facts">{r.area} m², {bedName[r.bed]}, {t(`tối đa ${r.maxAdults} người lớn`, `up to ${r.maxAdults} adults`)}{r.maxChildren > 0 && t(` và ${r.maxChildren} trẻ em`, ` and ${r.maxChildren} children`)}</p><p>{pick(r.description, r.descriptionEn)}</p>{lang === 'vi' && r.amenities.length > 0 && <p className="soft">{r.amenities.join(', ')}</p>}</>

function Place() {
  const { code = '' } = useParams(), [params, setParams] = useSearchParams()
  const q = useGet<any>(`/properties/${code}`), s = readSearch(params)
  const [cart, setCart] = useState<Pick[]>([]), [form, setForm] = useState(false)
  const offers = useGet<any>(s ? `/properties/${code}/offers?from=${s.from}&to=${s.to}&adults=${s.adults}&children=${s.children}${s.promo ? `&promo=${encodeURIComponent(s.promo)}` : ''}` : null)
  useEffect(() => { if (q.data) document.title = `${q.data.card.name}, ${q.data.card.city}` }, [q.data])
  if (q.error) return <div className="wrap pad"><Fail error={q.error} /><p><Link to="/">{t('Về danh sách cơ sở', 'Back to all places')}</Link></p></div>
  if (!q.data) return <Wait />
  const { card: c, types, outlets, services, venues, feedbacks } = q.data
  const total = cart.reduce((a, x) => a + x.n * x.plan.total, 0), rooms = cart.reduce((a, x) => a + x.n, 0)
  const put = (type: any, plan: any, d: number) => setCart(old => {
    const key = `${type.id}-${plan.id}`, has = old.find(x => x.key === key), used = old.filter(x => x.type.id === type.id).reduce((a, x) => a + x.n, 0)
    if (d > 0 && (used >= type.left || rooms >= 9)) return old
    return has ? old.map(x => x.key === key ? { ...x, n: x.n + d } : x).filter(x => x.n > 0) : d > 0 ? [...old, { key, type, plan, n: 1 }] : old
  })
  if (form && s && cart.length) return <Checkout c={c} s={s} cart={cart} total={total} back={() => setForm(false)} />
  return <>
    <section className={`hero low ${sky.dark ? 'dark' : ''}`}><div className="pano" style={{ width: '100%' }}><div>{c.images[0] ? <img className="scene" src={`/api/images/${c.images[0]}`} alt="" /> : <Scene kind={c.scene} sky={sky} />}</div></div>
      <div className="wrap hero-text"><h1>{c.name}</h1><p>{c.city}</p></div></section>
    <div className="wrap search-in"><SearchBar key={params.toString()} code={c.code} value={s} onSearch={v => { setCart([]); setParams(new URLSearchParams(href(c.code, v).split('?')[1]), { preventScrollReset: true }) }} /></div>
    <section className="wrap rooms" aria-live="polite">
      <h2>{s ? t(`Phòng trống ${day(s.from)} đến ${day(s.to)}, ${nights(s.from, s.to)} đêm`, `Rooms free ${day(s.from)} to ${day(s.to)}, ${nights(s.from, s.to)} nights`) : t('Các loại phòng', 'Rooms')}</h2>
      {s && offers.isLoading && <Wait />}{s && offers.error && <Fail error={offers.error} />}
      {s && offers.data?.offers.length === 0 && <div className="note"><p>{t('Không có loại phòng nào nhận đủ số khách này. Giảm số khách mỗi phòng rồi chọn nhiều phòng.', 'No room takes this many guests. Search with fewer guests per room, then add more than one room.')}</p></div>}
      {(s ? offers.data?.offers ?? [] : types).map((r: any) => <article className="room" key={r.id}>
        <Picture r={r} images={s ? offers.data.images[r.id] : r.images} />
        <div className="room-info"><h3>{pick(r.name, r.nameEn)}</h3><RoomFacts r={r} />
          {!s ? <p>{t('Giá từ', 'From')} <b className="price">{money(r.from)}</b> {t('một đêm. Chọn ngày để xem giá đúng.', 'a night. Pick dates for the exact price.')}</p>
            : r.left === 0 ? <p className="gone">{r.closed ? (lang === 'en' ? 'Not available for these dates. Try a longer stay or other dates.' : r.closed) : t('Hết phòng trong những ngày này.', 'Fully booked for these dates.')}</p>
              : <ul className="plans">{r.plans.map((p: any) => { const n = cart.find(x => x.key === `${r.id}-${p.id}`)?.n ?? 0; return <li key={p.id}>
                <div><b>{pick(p.name, p.nameEn)}</b><small>{p.refundable ? t(`Hủy miễn phí trước ngày đến ${p.freeCancelDays} ngày`, `Free cancellation until ${p.freeCancelDays} days before arrival`) : t('Không hoàn tiền khi hủy', 'Non-refundable')}</small></div>
                <div className="sum"><b className="price">{money(p.total)}</b><small>{money(p.total / nights(s.from, s.to))} {t('mỗi đêm, đã gồm thuế phí', 'a night, taxes included')}</small></div>
                {n === 0 ? <button className="btn" onClick={() => put(r, p, 1)}>{t('Chọn', 'Select')}</button>
                  : <div className="count"><button onClick={() => put(r, p, -1)} aria-label={t('Bớt một phòng', 'Remove one room')}>−</button><b aria-live="polite">{n}</b><button onClick={() => put(r, p, 1)} aria-label={t('Thêm một phòng', 'Add one room')}>+</button></div>}
              </li> })}</ul>}
          {s && r.left > 0 && r.left <= 3 && <p className="few">{t(`Còn ${r.left} phòng`, `${r.left} left`)}</p>}
        </div>
      </article>)}
    </section>
    <section className="band"><div className="wrap split"><div><h2>{t('Về nơi này', 'About this place')}</h2><p>{pick(c.intro, c.introEn)}</p></div><div><h2>{t('Cần biết', 'Good to know')}</h2><p>{t('Nhận phòng từ', 'Check-in from')} {time(c.checkIn)}, {t('trả phòng trước', 'check-out by')} {time(c.checkOut)}.</p><p>{pick(c.policy, c.policyEn)}</p></div></div></section>
    {outlets.length > 0 && <section className="wrap list"><h2>{t('Ăn uống', 'Food and drink')}</h2>{outlets.map((o: any) => <article key={o.id}><div><h3>{pick(o.name, o.nameEn)}</h3><p>{pick(o.intro, o.introEn)}</p></div><p className="soft">{t('Mở', 'Open')} {time(o.open)} – {time(o.close)}</p><Link className="btn line" to={`/co-so/${c.code}/nha-hang/${o.id}`}>{o.takesBookings ? t('Thực đơn, đặt bàn', 'Menu and tables') : t('Xem thực đơn', 'See the menu')}</Link></article>)}</section>}
    {services.length > 0 && <section className="wrap list"><h2>{t('Dịch vụ và hoạt động', 'Activities and services')}</h2>{services.map((x: any) => <article key={x.id}><div><h3>{pick(x.name, x.nameEn)}</h3><p>{pick(x.description, x.descriptionEn)}</p></div><p><b className="price">{money(x.price)}</b></p></article>)}<p className="soft">{t('Khách đã đặt phòng chọn giờ trong ứng dụng, hoặc gọi', 'Guests can pick a time in the app, or call')} {c.phone}.</p></section>}
    {venues.length > 0 && <Inquiry c={c} venues={venues} />}
    {feedbacks.length > 0 && <section className="wrap quotes"><h2>{t('Khách vừa ở nói gì', 'From recent guests')}</h2><div>{feedbacks.map((f: any) => <blockquote key={f.id}><p>{f.comment}</p><footer>{f.guest}</footer></blockquote>)}</div></section>}
    <Foot c={c} />
    {rooms > 0 && s && <div className="cart"><div className="wrap"><p><b>{rooms} {t('phòng', rooms > 1 ? 'rooms' : 'room')}</b>, {nights(s.from, s.to)} {t('đêm', 'nights')}</p><p className="price">{money(total)}</p><button className="btn go" onClick={() => { setForm(true); scrollTo(0, 0) }}>{t('Điền thông tin', 'Your details')}</button></div></div>}
  </>
}

function Checkout({ c, s, cart, total, back }: { c: any; s: Search; cart: Pick[]; total: number; back: () => void }) {
  const nav = useNavigate(), send = useSubmit()
  const [f, set] = useState({ fullName: '', phone: '', email: '', guestNote: '', arrivalTime: '' })
  const input = (k: keyof typeof f) => ({ value: f[k], onChange: (e: any) => set({ ...f, [k]: e.target.value }) })
  const submit = (e: FormEvent) => { e.preventDefault(); send.run(async () => {
    const r = await open('POST', `/properties/${c.code}/book`, { arrival: s.from, departure: s.to, promoCode: s.promo || null, ...f, rooms: cart.flatMap(x => Array.from({ length: x.n }, () => ({ roomTypeId: x.type.id, ratePlanId: x.plan.id, adults: s.adults, children: s.children }))) })
    nav(`/don/${r.code}?key=${r.key}`)
  }) }
  return <div className="wrap pad two">
    <form onSubmit={submit}><button type="button" className="back" onClick={back}>{t('Quay lại chọn phòng', 'Back to rooms')}</button><h1>{t('Thông tin người đặt', 'Your details')}</h1>
      <Field label={t('Họ và tên', 'Full name')} hint={t('Như trên giấy tờ dùng khi nhận phòng', 'As on the ID you will show at check-in')}>{id => <input id={id} required autoComplete="name" maxLength={150} {...input('fullName')} />}</Field>
      <Field label={t('Số điện thoại', 'Phone number')} hint={t('Dùng để tra cứu đơn và vào ứng dụng', 'You will need it to find this booking and to open the app')}>{id => <input id={id} type="tel" required autoComplete="tel" {...input('phone')} />}</Field>
      <Field label="Email">{id => <input id={id} type="email" required autoComplete="email" {...input('email')} />}</Field>
      <Field label={t('Giờ dự kiến đến', 'Expected arrival time')}>{id => <input id={id} type="time" {...input('arrivalTime')} />}</Field>
      <Field label={t('Yêu cầu riêng', 'Special requests')} hint={t('Cơ sở sẽ cố gắng đáp ứng nhưng không chắc chắn được trước', 'The place will do its best but cannot promise in advance')}>{id => <textarea id={id} rows={3} maxLength={1000} {...input('guestNote')} />}</Field>
      {send.error && <div className="note bad" role="alert"><p>{send.error}</p></div>}
      <button className="btn go wide" disabled={send.busy}>{send.busy ? t('Đang giữ phòng…', 'Holding your rooms…') : t('Giữ phòng', 'Hold my rooms')}</button>
      <p className="soft">{t(`Phòng được giữ ${c.holdMinutes} phút để bạn chuyển ${c.depositPercent}% tiền cọc.`, `Rooms are held for ${c.holdMinutes} minutes while you transfer the ${c.depositPercent}% deposit.`)}</p>
    </form>
    <aside className="bill"><h2>{c.name}</h2><p>{day(s.from, true)}<br />{day(s.to, true)}</p><ul>{cart.map(x => <li key={x.key}><span>{x.n} × {pick(x.type.name, x.type.nameEn)}<small>{pick(x.plan.name, x.plan.nameEn)}</small></span><b>{money(x.n * x.plan.total)}</b></li>)}</ul><p className="grand"><span>{t('Tổng cộng', 'Total')}</span><b>{money(total)}</b></p><small>{t('Đã gồm phí phục vụ và thuế', 'Service charge and tax included')}</small></aside>
  </div>
}

// ---------- Đơn của khách ----------
const status: Record<string, string> = { Hold: t('Chờ đặt cọc', 'Awaiting deposit'), Confirmed: t('Đã xác nhận', 'Confirmed'), InHouse: t('Đang ở', 'Staying now'), CheckedOut: t('Đã trả phòng', 'Checked out'), Cancelled: t('Đã hủy', 'Cancelled'), NoShow: t('Không đến', 'No-show') }
function useLeft(until?: string | null) { const [now, set] = useState(Date.now()); useEffect(() => { if (!until) return; const i = setInterval(() => set(Date.now()), 1000); return () => clearInterval(i) }, [until]); return until ? Math.max(0, Math.floor((+new Date(until) - now) / 1000)) : 0 }
function BookingPage() {
  const { code = '' } = useParams(), [params] = useSearchParams(), key = params.get('key') ?? ''
  const path = `/bookings/${code}?key=${encodeURIComponent(key)}`
  const q = useGet<any>(path, 20_000), send = useSubmit(), [ask, setAsk] = useState(false)
  const left = useLeft(q.data?.r.holdUntil)
  if (q.error) return <div className="wrap pad"><Fail error={q.error} /><p><Link to="/don-cua-toi">{t('Tra cứu bằng mã và số điện thoại', 'Find it with your code and phone number')}</Link></p></div>
  if (!q.data) return <Wait />
  const { r, property: p, deposit: d, total, cancelFee } = q.data
  const act = (what: string) => send.run(async () => { await open('POST', `/bookings/${code}/${what}?key=${encodeURIComponent(key)}`); setAsk(false); await q.refetch() })
  const live = r.stays.filter((x: any) => x.status !== 'Cancelled')
  return <div className="wrap pad two"><div>
    <h1>{t('Mã đặt phòng', 'Booking code')} <span className="code">{r.code}</span></h1><p className={`state ${r.status}`}>{status[r.status]}</p>
    {r.status === 'Hold' && (r.claimedAt ? <div className="note"><p><b>{t('Đã ghi nhận bạn chuyển khoản.', 'We have noted your transfer.')}</b> {t('Lễ tân đang đối chiếu, trang này tự cập nhật khi đơn được xác nhận.', 'The front desk is checking it. This page updates by itself once the booking is confirmed.')}</p></div>
      : d ? <div className="pay"><div className="qr"><QRCodeSVG value={d.qr} size={196} marginSize={2} level="M" title={t('Mã VietQR để đặt cọc', 'VietQR code for the deposit')} /></div><div><h2>{t('Chuyển khoản đặt cọc', 'Transfer the deposit')}</h2><dl><dt>{t('Số tiền', 'Amount')}</dt><dd className="price">{money(d.amount)}</dd><dt>{t('Số tài khoản', 'Account')}</dt><dd>{d.bankAccount}, {d.bankHolder}</dd><dt>{t('Nội dung', 'Reference')}</dt><dd>{d.content}</dd></dl>
        {left > 0 && <p>{t('Phòng được giữ thêm', 'Rooms held for another')} <b className="tick">{Math.floor(left / 3600) > 0 && `${Math.floor(left / 3600)}:`}{String(Math.floor(left / 60) % 60).padStart(2, '0')}:{String(left % 60).padStart(2, '0')}</b></p>}
        <button className="btn go" disabled={send.busy} onClick={() => act('claim')}>{t('Tôi đã chuyển khoản', 'I have made the transfer')}</button></div></div>
        : <div className="note"><p>{t('Lễ tân sẽ gọi để xác nhận đơn.', 'The front desk will call to confirm your booking.')}</p></div>)}
    {q.data.payhub > 0 && !r.claimedAt && <p><button className="btn go" disabled={send.busy} onClick={() => send.run(async () => { location.href = (await open('POST', `/bookings/${code}/payhub?key=${encodeURIComponent(key)}`, {})).url })}>{r.status === 'Hold' ? t(`Đặt cọc ${money(q.data.payhub)} bằng ví PayHub`, `Pay the ${money(q.data.payhub)} deposit with PayHub`) : t(`Trả ${money(q.data.payhub)} tiền phòng bằng ví PayHub`, `Pay ${money(q.data.payhub)} for your stay with PayHub`)}</button></p>}
    {r.status === 'Confirmed' && <div className="note good"><p>{t('Phòng đã sẵn cho bạn. Mở ứng dụng ResortHub, đăng nhập bằng mã đặt phòng và số điện thoại để khai báo giấy tờ trước, đặt dịch vụ và gọi món khi đến nơi.', 'Your rooms are booked. Open the ResortHub app and sign in with this code and your phone number to register your ID early, book activities, and order food once you arrive.')}</p></div>}
    {r.status === 'Cancelled' && <div className="note"><p>{r.cancelReason === 'Quá hạn đặt cọc' ? t('Đơn đã hết thời gian giữ chỗ nên phòng được mở bán lại.', 'The hold expired, so the rooms are back on sale.') : t('Đơn đã hủy.', 'This booking was cancelled.')} <Link to={`/co-so/${p.code}`}>{t('Đặt lại', 'Book again')}</Link></p></div>}
    <h2>{p.name}</h2><p>{p.address}. {p.phone}</p>
    <p>{t('Nhận phòng', 'Check-in')} {day(r.arrival, true)}, {t('từ', 'from')} {time(p.checkIn)}<br />{t('Trả phòng', 'Check-out')} {day(r.departure, true)}, {t('trước', 'by')} {time(p.checkOut)}</p>
    {send.error && <div className="note bad" role="alert"><p>{send.error}</p></div>}
    {cancelFee !== null && (ask ? <div className="note"><p><b>{t('Hủy đơn này?', 'Cancel this booking?')}</b> {cancelFee > 0 ? t(`Theo gói giá đã chọn, phí hủy là ${money(cancelFee)}.`, `Under the rate you chose, the cancellation fee is ${money(cancelFee)}.`) : t('Không mất phí hủy.', 'There is no cancellation fee.')}{r.paid > cancelFee && ' ' + t(`Cơ sở sẽ liên hệ để hoàn ${money(r.paid - cancelFee)}.`, `The place will contact you to refund ${money(r.paid - cancelFee)}.`)}</p><button className="btn danger" disabled={send.busy} onClick={() => act('cancel')}>{t('Hủy đơn', 'Cancel booking')}</button> <button className="btn line" onClick={() => setAsk(false)}>{t('Giữ đơn', 'Keep booking')}</button></div>
      : <button className="link" onClick={() => setAsk(true)}>{t('Hủy đơn', 'Cancel booking')}</button>)}
  </div>
    <aside className="bill"><h2>{r.guest.fullName}</h2><ul>{live.map((x: any) => <li key={x.id}><span>{pick(x.type, x.typeEn)}<small>{pick(x.plan, x.planEn)}. {x.adults} {t('người lớn', 'adults')}{x.children > 0 && `, ${x.children} ${t('trẻ em', 'children')}`}</small></span><b>{money(x.nights.reduce((a: number, n: any) => a + n.price, 0))}</b></li>)}</ul><p className="grand"><span>{t('Tổng cộng', 'Total')}</span><b>{money(total)}</b></p>{r.paid > 0 && <p className="grand thin"><span>{t('Đã trả', 'Paid')}</span><span>{money(r.paid)}</span></p>}</aside>
  </div>
}
function Lookup() {
  const nav = useNavigate(), send = useSubmit(), [f, set] = useState({ code: '', phone: '' })
  return <div className="wrap pad narrow"><h1>{t('Đơn của tôi', 'My booking')}</h1><form onSubmit={e => { e.preventDefault(); send.run(async () => { const r = await open('POST', '/bookings/find', f); nav(`/don/${r.code}?key=${r.key}`) }) }}>
    <Field label={t('Mã đặt phòng', 'Booking code')} hint={t('Sáu ký tự, ví dụ K7M2QP', 'Six characters, for example K7M2QP')}>{id => <input id={id} required maxLength={10} autoCapitalize="characters" className="upper" value={f.code} onChange={e => set({ ...f, code: e.target.value })} />}</Field>
    <Field label={t('Số điện thoại đã dùng khi đặt', 'Phone number used to book')}>{id => <input id={id} type="tel" required value={f.phone} onChange={e => set({ ...f, phone: e.target.value })} />}</Field>
    {send.error && <div className="note bad" role="alert"><p>{send.error}</p></div>}<button className="btn go wide" disabled={send.busy}>{t('Mở đơn', 'Open booking')}</button></form></div>
}

// ---------- Nhà hàng, sự kiện ----------
function Menu() {
  const { code = '', id = '' } = useParams(), place = useGet<any>(`/properties/${code}`), q = useGet<any[]>(`/properties/${code}/menu?outletId=${id}`), send = useSubmit()
  const [f, set] = useState({ name: '', phone: '', date: plus(today, 1), time: '19:00', covers: 2, note: '' }), [done, setDone] = useState('')
  const groups = useMemo(() => { const m = new Map<string, any[]>(); q.data?.forEach(x => { const k = pick(x.category, x.categoryEn); m.set(k, [...(m.get(k) ?? []), x]) }); return [...m] }, [q.data])
  const o = place.data?.outlets.find((x: any) => String(x.id) === id)
  if (q.error || place.error) return <div className="wrap pad"><Fail error={q.error ?? place.error} /></div>
  if (!q.data || !o) return <Wait />
  return <><div className={`wrap pad ${o.takesBookings ? 'two' : ''}`}><div><Link className="back" to={`/co-so/${code}`}>{place.data.card.name}</Link><h1>{pick(o.name, o.nameEn)}</h1><p>{pick(o.intro, o.introEn)} {t('Mở', 'Open')} {time(o.open)} – {time(o.close)}.</p>
    {groups.map(([g, items]) => <section className="menu" key={g}><h2>{g}</h2>{items.map(x => <div key={x.id} className={x.available ? '' : 'off'}>{x.image && <img src={`/api/images/${x.image}`} alt="" loading="lazy" />}<span><b>{pick(x.name, x.nameEn)}</b>{pick(x.description, x.descriptionEn) && <small>{pick(x.description, x.descriptionEn)}</small>}{!x.available && <small>{t('Hôm nay hết', 'Sold out today')}</small>}</span><span className="price">{money(x.price)}</span></div>)}</section>)}
  </div>
    {o.takesBookings && <aside className="bill">{done ? <><h2>{t('Đã đặt bàn', 'Table booked')}</h2><p>{t('Mã đặt bàn', 'Booking code')} <b className="code">{done}</b></p><p>{t('Báo mã hoặc số điện thoại khi đến.', 'Give this code or your phone number when you arrive.')}</p></>
      : <form onSubmit={e => { e.preventDefault(); send.run(async () => { const r = await open('POST', `/properties/${code}/tables`, { outletId: +id, tableId: null, name: f.name, phone: f.phone, at: `${f.date}T${f.time}:00+07:00`, covers: f.covers, note: f.note }); setDone(r.code) }) }}><h2>{t('Đặt bàn', 'Book a table')}</h2>
        <Field label={t('Họ và tên', 'Full name')}>{i => <input id={i} required value={f.name} onChange={e => set({ ...f, name: e.target.value })} />}</Field><Field label={t('Số điện thoại', 'Phone number')}>{i => <input id={i} type="tel" required value={f.phone} onChange={e => set({ ...f, phone: e.target.value })} />}</Field>
        <div className="row"><Field label={t('Ngày', 'Date')}>{i => <input id={i} type="date" required min={today} value={f.date} onChange={e => set({ ...f, date: e.target.value })} />}</Field><Field label={t('Giờ', 'Time')}>{i => <input id={i} type="time" required value={f.time} onChange={e => set({ ...f, time: e.target.value })} />}</Field></div>
        <Field label={t('Số khách', 'Guests')}>{i => <input id={i} type="number" required min={1} max={100} value={f.covers} onChange={e => set({ ...f, covers: +e.target.value })} />}</Field><Field label={t('Ghi chú', 'Notes')}>{i => <input id={i} value={f.note} onChange={e => set({ ...f, note: e.target.value })} />}</Field>
        {send.error && <div className="note bad" role="alert"><p>{send.error}</p></div>}<button className="btn go wide" disabled={send.busy}>{t('Đặt bàn', 'Book a table')}</button></form>}</aside>}
  </div><Foot c={place.data.card} /></>
}
function Inquiry({ c, venues }: { c: any; venues: any[] }) {
  const send = useSubmit(), [done, setDone] = useState(''), [show, setShow] = useState(false)
  const [f, set] = useState({ kind: 'Wedding', customer: '', phone: '', email: '', date: plus(today, 60), guests: 100, note: '' })
  const kinds: Record<string, string> = { Wedding: t('Tiệc cưới', 'Wedding'), Conference: t('Hội nghị', 'Conference'), Gala: t('Tiệc công ty', 'Company party'), Birthday: t('Sinh nhật', 'Birthday'), Other: t('Khác', 'Other') }
  return <section className="band"><div className="wrap split"><div><h2>{t('Tiệc cưới, hội nghị', 'Weddings and meetings')}</h2><ul className="venues">{venues.map(v => <li key={v.id}><b>{pick(v.name, v.nameEn)}</b> {v.area} m², {t(`tối đa ${Math.max(v.theatre, v.banquet)} khách`, `up to ${Math.max(v.theatre, v.banquet)} guests`)}</li>)}</ul></div>
    <div>{done ? <p><b>{t('Đã gửi yêu cầu', 'Request sent')} {done}.</b> {t('Bộ phận sự kiện sẽ gọi lại để báo giá.', 'The events team will call you with a quote.')}</p> : !show ? <><p>{t('Cho biết ngày và số khách, bộ phận sự kiện sẽ gọi lại để báo giá.', 'Tell us the date and number of guests, and the events team will call you with a quote.')}</p><button className="btn" onClick={() => setShow(true)}>{t('Hỏi giá sự kiện', 'Ask for a quote')}</button></>
      : <form onSubmit={e => { e.preventDefault(); send.run(async () => { const r = await open('POST', `/properties/${c.code}/events`, { ...f, name: `${kinds[f.kind]} ${f.customer}` }); setDone(r.code) }) }}>
        <div className="row"><Field label={t('Loại sự kiện', 'Type of event')}>{i => <select id={i} value={f.kind} onChange={e => set({ ...f, kind: e.target.value })}>{Object.entries(kinds).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select>}</Field><Field label={t('Số khách', 'Guests')}>{i => <input id={i} type="number" min={1} max={5000} required value={f.guests} onChange={e => set({ ...f, guests: +e.target.value })} />}</Field></div>
        <div className="row"><Field label={t('Họ và tên', 'Full name')}>{i => <input id={i} required value={f.customer} onChange={e => set({ ...f, customer: e.target.value })} />}</Field><Field label={t('Số điện thoại', 'Phone number')}>{i => <input id={i} type="tel" required value={f.phone} onChange={e => set({ ...f, phone: e.target.value })} />}</Field></div>
        <div className="row"><Field label={t('Ngày dự kiến', 'Preferred date')}>{i => <input id={i} type="date" min={today} required value={f.date} onChange={e => set({ ...f, date: e.target.value })} />}</Field><Field label="Email">{i => <input id={i} type="email" value={f.email} onChange={e => set({ ...f, email: e.target.value })} />}</Field></div>
        <Field label={t('Mong muốn của bạn', 'What you have in mind')}>{i => <textarea id={i} rows={3} value={f.note} onChange={e => set({ ...f, note: e.target.value })} />}</Field>
        {send.error && <div className="note bad" role="alert"><p>{send.error}</p></div>}<button className="btn" disabled={send.busy}>{t('Gửi yêu cầu', 'Send request')}</button></form>}</div></div></section>
}

export default function Site() {
  useEffect(() => { document.documentElement.lang = lang; document.body.className = 'site' }, [])
  return <Shell><Routes>
    <Route path="/" element={<Home />} /><Route path="/co-so/:code" element={<Place />} /><Route path="/co-so/:code/nha-hang/:id" element={<Menu />} />
    <Route path="/don/:code" element={<BookingPage />} /><Route path="/don-cua-toi" element={<Lookup />} />
    <Route path="*" element={<div className="wrap pad"><h1>{t('Không có trang này', 'Page not found')}</h1><p><Link to="/">{t('Về trang đầu', 'Go to the home page')}</Link></p></div>} />
  </Routes></Shell>
}
