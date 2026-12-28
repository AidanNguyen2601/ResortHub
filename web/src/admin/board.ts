import { prefs } from './prefs'

/** Một ô trên bảng điều khiển. w: số cột chiếm (1 đến 4), h: số hàng (1 đến 4). opts tùy loại. */
export type Widget = { id: string; type: string; title?: string; w: number; h: number; opts?: Record<string, any> }
export const boardKey = 'dashboard'
export const newId = () => Math.random().toString(36).slice(2, 9)
/** Bảng mặc định khi người dùng chưa tự sắp xếp và quản trị chưa đặt bảng chung. */
export const starter = (money: boolean): Widget[] => [
  { id: 'a', type: 'kpi', w: 1, h: 1, opts: { metric: 'occupancy' } }, { id: 'b', type: 'kpi', w: 1, h: 1, opts: { metric: 'arrivals' } }, { id: 'c', type: 'kpi', w: 1, h: 1, opts: { metric: 'departures' } }, { id: 'd', type: 'kpi', w: 1, h: 1, opts: { metric: money ? 'revenueToday' : 'inHouse' } },
  { id: 'e', type: 'forecast', w: 2, h: 2 }, ...(money ? [{ id: 'f', type: 'revenue7', w: 2, h: 2 }] : [{ id: 'f', type: 'hk', w: 2, h: 2 }]),
  { id: 'g', type: 'todo', w: 2, h: 2 }, { id: 'h', type: 'arrivals', w: 2, h: 2 },
]
export function addWidget(w: Omit<Widget, 'id'>, money: boolean) {
  const list = prefs.get<Widget[] | null>(boardKey, null) ?? starter(money)
  prefs.set(boardKey, [...list, { ...w, id: newId() }])
}
