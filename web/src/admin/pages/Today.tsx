import { Link } from 'react-router-dom'
import dayjs from 'dayjs'
import { Columns, d, dm, dt, eventStatus, hkStatus, lineKind, Load, money, None, Page, Panel, pct, short, Tag, useGet, useSession, Bars } from '../ui'

export default function Today() {
  const s = useSession(), q = useGet<any>('/dashboard', 30_000), desk = s.can('booking.view')
  return <Page title={`Hôm nay ở ${s.property.name}`} extra={<span className="soft">{dayjs().format('dddd, DD/MM/YYYY')}</span>}><Load q={q}>{x => {
    const w = x.waiting, sold = x.forecast[0]?.sold ?? 0, today = (x.today ?? []).reduce((a: number, r: any) => a + r.amount, 0)
    const todo: [number, string, string, boolean?][] = [[x.behind > 0 ? 1 : 0, `Ngày kinh doanh chậm ${x.behind} ngày, cần chốt`, '/chot-ngay', true], [w.claims, `${w.claims} khách báo đã chuyển cọc`, '/dat-phong?tab=claims'], [w.requests, `${w.requests} yêu cầu mới của khách`, '/yeu-cau'], [w.tickets, `${w.tickets} phiếu sửa chữa`, '/sua-chua'], [w.purchases, `${w.purchases} đơn mua chờ duyệt`, '/mua-hang'], [w.events, `${w.events} khách hỏi giá sự kiện`, '/su-kien'], [w.lowStock, `${w.lowStock} mặt hàng dưới mức tối thiểu`, '/kho'], [w.feedbacks, `${w.feedbacks} đánh giá chưa trả lời`, '/yeu-cau?tab=danh-gia']]
    return <>
      <div className="stats"><Link to={desk ? '/so-do' : '/'}><b>{pct(x.rooms ? 100 * sold / x.rooms : 0)}</b>Công suất đêm nay, {sold}/{x.rooms} phòng</Link><Link to="/dat-phong?tab=inhouse"><b>{x.inHouse}</b>Phòng đang ở, {x.guests} khách</Link><Link to="/dat-phong?tab=arrivals"><b>{x.arrivals.length}</b>Chờ nhận phòng, đã nhận {x.arrived}</Link><Link to="/dat-phong?tab=departures"><b>{x.departures.length}</b>Chờ trả phòng, đã trả {x.departed}</Link>{x.today && <div><b>{short(today)}</b>Doanh thu đã ghi hôm nay</div>}</div>
      {desk && <div className="todo">{todo.filter(t => t[0] > 0).map(t => <Link key={t[2]} to={t[2]} className={t[3] ? 'bad' : ''}>{t[1]}</Link>)}</div>}
      <div className="cols2 even">
        <Panel title={`Khách đến (${x.arrivals.length})`}><div className="rows">{x.arrivals.length === 0 && <None text="Không còn khách nào chờ nhận phòng" />}{x.arrivals.slice(0, 12).map((a: any) => <Link key={a.id} to={`/dat-phong/${a.reservationId}`}><span className="room">{a.room ?? '–'}</span><span><b>{a.guest}</b>{a.vip && <> <Tag v="VIP" m={{}} c="mango" /></>}<small>{a.type}, {a.adults + a.children} khách, đến {dm(a.departure)}{a.arrivalTime && `, dự kiến ${a.arrivalTime}`}</small></span>{a.room ? <Tag v={a.hk} m={hkStatus} /> : <Tag v="x" m={{ x: 'Chưa xếp phòng' }} c="rose" />}</Link>)}</div></Panel>
        <Panel title={`Khách đi (${x.departures.length})`}><div className="rows">{x.departures.length === 0 && <None text="Không còn khách nào chờ trả phòng" />}{x.departures.slice(0, 12).map((a: any) => <Link key={a.id} to={`/dat-phong/${a.reservationId}`}><span className="room">{a.room}</span><span><b>{a.guest}</b><small>{a.code}{a.departure < x.date && <span className="rose">, quá ngày đi {d(a.departure)}</span>}</small></span>{a.balance > 0 ? <span className="num rose">{money(a.balance)}</span> : a.balance < 0 ? <span className="num">hoàn {money(-a.balance)}</span> : <Tag v="ok" m={{ ok: 'Hết nợ' }} c="sea" />}</Link>)}</div></Panel>
      </div>
      <div className="cols2 even">
        <Panel title="Phòng đã bán 14 đêm tới"><Columns label="Phòng đã bán theo đêm" format={v => `${v} phòng`} data={x.forecast.map((f: any) => ({ key: f.date, value: f.sold, name: dm(f.date) }))} /></Panel>
        {x.revenue ? <Panel title="Doanh thu 7 ngày"><Columns label="Doanh thu theo ngày" data={x.revenue.map((f: any) => ({ key: f.date, value: f.total, name: dm(f.date) }))} /></Panel> : <Panel title="Tình trạng phòng"><Bars format={v => `${v} phòng`} data={Object.entries(hkStatus).map(([k, v]) => ({ name: v, value: x.hk[k] ?? 0 }))} /></Panel>}
      </div>
      <div className="cols2 even">
        {x.today?.length > 0 && <Panel title="Doanh thu hôm nay theo bộ phận"><Bars data={x.today.map((r: any) => ({ name: lineKind[r.kind], value: r.amount }))} /></Panel>}
        <Panel title="Sự kiện trong 7 ngày"><div className="rows">{x.events.length === 0 && <None text="Không có sự kiện" />}{x.events.map((e: any) => <Link key={e.id} to={`/su-kien/${e.id}`}><span className="room">{dm(e.start)}</span><span><b>{e.name}</b><small>{e.venue}, {e.guests} khách, bắt đầu {dt(e.start).slice(0, 5)}</small></span><Tag v={e.status} m={eventStatus} /></Link>)}</div></Panel>
      </div></>
  }}</Load></Page>
}
