// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest'
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { App as AntApp } from 'antd'
import type { ComponentProps, ReactNode } from 'react'
import { favKey, favMax, type Fav } from './fav'
import { FavBar, FavGroup, useFavKeys } from './favui'
import { prefs } from './prefs'
import { Page } from './ui'

const f = (to: string, name = to): Fav => ({ to, name })
const saved = () => prefs.get<Fav[]>(favKey, [])
afterEach(() => act(() => prefs.reset(favKey)))

/** Dựng một trang thật (component Page có ngôi sao) tại đường dẫn quản lý đã cho. */
function page(path: string, title: ReactNode = 'Chốt ngày') {
  history.replaceState(null, '', '/admin' + path)
  return render(<AntApp><Page title={title}><p>Nội dung</p></Page></AntApp>)
}
const star = () => screen.getByRole('button', { name: /trang yêu thích/ })

describe('ngôi sao cạnh tiêu đề', () => {
  it('bấm để ghim trang đang xem, tên lấy từ tiêu đề, bấm lại để bỏ', async () => {
    page('/chot-ngay')
    expect(star()).toHaveAttribute('aria-pressed', 'false')
    expect(star()).toHaveAccessibleName('Thêm vào trang yêu thích')
    await userEvent.click(star())
    expect(saved()).toEqual([f('/chot-ngay', 'Chốt ngày')])
    expect(star()).toHaveAttribute('aria-pressed', 'true')
    expect(star()).toHaveAccessibleName('Bỏ khỏi trang yêu thích')
    expect(await screen.findByText('Đã thêm vào trang yêu thích.')).toBeInTheDocument()
    await userEvent.click(star())
    expect(saved()).toEqual([])
    expect(star()).toHaveAttribute('aria-pressed', 'false')
  })
  it('ghim đúng tab đang xem', async () => {
    page('/bao-cao?tab=huy', 'Báo cáo chuẩn')
    await userEvent.click(star())
    expect(saved()).toEqual([f('/bao-cao?tab=huy', 'Báo cáo chuẩn')])
  })
  it('tiêu đề không phải chữ thuần thì lấy chữ hiển thị của tiêu đề', async () => {
    page('/hoa-don/12', <>Hóa đơn <small>HD-PQ26-00012</small></>)
    await userEvent.click(star())
    expect(saved()[0]).toEqual(f('/hoa-don/12', 'Hóa đơn HD-PQ26-00012'))
  })
  it('trang đã ghim từ trước hiện sao vàng ngay khi mở', () => {
    act(() => prefs.set(favKey, [f('/kho', 'Tồn kho')]))
    page('/kho')
    expect(star()).toHaveAttribute('aria-pressed', 'true')
  })
  it(`đủ ${favMax} trang thì không ghim thêm được, nhưng trang đã ghim vẫn bỏ được`, () => {
    act(() => prefs.set(favKey, Array.from({ length: favMax }, (_, i) => f(`/trang-${i}`))))
    const a = page('/moi')
    expect(star()).toBeDisabled()
    a.unmount()
    page('/trang-3')
    expect(star()).toBeEnabled()
  })
  it('lưu lên máy chủ theo tài khoản', async () => {
    page('/chot-ngay')
    await userEvent.click(star())
    await waitFor(() => expect(fetch).toHaveBeenCalledWith('/api/me/prefs/favorites', expect.objectContaining({ method: 'PUT' })), { timeout: 2000 })
    const body = JSON.parse((vi.mocked(fetch).mock.calls.at(-1)![1] as RequestInit).body as string)
    expect(JSON.parse(body.value)).toEqual([f('/chot-ngay', 'Chốt ngày')])
  })
})

/** Hiện đường dẫn đang mở để kiểm tra có chuyển trang hay không. */
const Where = () => <output data-testid="at">{useLocation().pathname + useLocation().search}</output>
function group(favs: Fav[], more: Partial<ComponentProps<typeof FavGroup>> = {}, at = '/') {
  const fn = { onToggle: vi.fn(), onMove: vi.fn(), onRemove: vi.fn() }
  const r = render(<MemoryRouter initialEntries={[at]}><FavGroup favs={favs} small={false} shut={false} {...fn} {...more} /><Routes><Route path="*" element={<Where />} /></Routes></MemoryRouter>)
  return { ...r, ...fn }
}
const links = () => screen.queryAllByRole('link')

describe('nhóm Yêu thích trên menu', () => {
  const three = [f('/so-do', 'Sơ đồ phòng'), f('/chot-ngay', 'Chốt ngày'), f('/bao-cao?tab=huy', 'Hủy và không đến')]

  it('hiện các trang theo đúng thứ tự, kèm phím tắt Alt + số', () => {
    group(three)
    expect(links().map(l => l.textContent)).toEqual(['Sơ đồ phòng', 'Chốt ngày', 'Hủy và không đến'])
    expect(links().map(l => l.getAttribute('href'))).toEqual(['/so-do', '/chot-ngay', '/bao-cao?tab=huy'])
    expect(links()[0]).toHaveAttribute('title', 'Sơ đồ phòng (Alt + 1)')
    expect(links()[2]).toHaveAttribute('title', 'Hủy và không đến (Alt + 3)')
  })
  it('chỉ chín trang đầu có phím tắt', () => {
    group(Array.from({ length: 11 }, (_, i) => f(`/t${i}`, `Trang ${i}`)))
    expect(links()[8]).toHaveAttribute('title', 'Trang 8 (Alt + 9)')
    expect(links()[9]).toHaveAttribute('title', 'Trang 9')
  })
  it('chưa ghim trang nào thì hiện lời nhắc', () => {
    group([])
    expect(screen.getByText('Bấm ngôi sao cạnh tiêu đề trang để ghim trang vào đây.')).toBeInTheDocument()
    expect(links()).toHaveLength(0)
  })
  it('bấm vào trang thì mở trang đó; trang đang mở được tô sáng', async () => {
    group(three, {}, '/so-do')
    expect(links()[0]).toHaveClass('active')
    await userEvent.click(screen.getByText('Chốt ngày'))
    expect(screen.getByTestId('at')).toHaveTextContent('/chot-ngay')
  })
  it('dấu × bỏ ghim mà không mở trang', async () => {
    const g = group(three)
    await userEvent.click(screen.getByRole('button', { name: 'Bỏ Chốt ngày khỏi trang yêu thích' }))
    expect(g.onRemove).toHaveBeenCalledWith('/chot-ngay')
    expect(screen.getByTestId('at')).toHaveTextContent(/^\/$/)
  })
  it('kéo một trang thả lên trang khác để đổi thứ tự', () => {
    const g = group(three)
    fireEvent.dragStart(links()[2])
    fireEvent.dragOver(links()[0])
    fireEvent.drop(links()[0])
    expect(g.onMove).toHaveBeenCalledWith('/bao-cao?tab=huy', '/so-do')
  })
  it('thả mà không kéo từ trong nhóm thì không đổi gì', () => {
    const g = group(three)
    fireEvent.drop(links()[0])
    expect(g.onMove).not.toHaveBeenCalled()
  })
  it('gập nhóm: ẩn các trang; bấm tên nhóm để gập, mở', async () => {
    const g = group(three, { shut: true })
    const head = screen.getByRole('button', { name: /Yêu thích/ })
    expect(head).toHaveAttribute('aria-expanded', 'false')
    expect(links()).toHaveLength(0)
    await userEvent.click(head)
    expect(g.onToggle).toHaveBeenCalledOnce()
  })
  it('menu thu nhỏ: chỉ biểu tượng, có tên để đọc, không gập, không kéo, không nút bỏ', () => {
    group(three, { small: true, shut: true })
    expect(screen.queryByRole('button', { name: /Yêu thích/ })).toBeNull()
    expect(links()).toHaveLength(3)
    expect(links()[0]).toHaveAccessibleName('Sơ đồ phòng')
    expect(links()[0]).toHaveAttribute('draggable', 'false')
    expect(within(links()[0]).queryByRole('button')).toBeNull()
  })
  it('menu thu nhỏ và chưa có trang nào thì không chiếm chỗ', () => {
    const { container } = group([], { small: true })
    expect(container.querySelector('.favs')).toBeNull()
  })
})

describe('mục Yêu thích trên thanh menu ngang (menu đặt trên, dưới)', () => {
  const three = [f('/so-do', 'Sơ đồ phòng'), f('/chot-ngay', 'Chốt ngày'), f('/bao-cao?tab=huy', 'Hủy và không đến')]
  function bar(favs: Fav[], at = '/', bottom = false) {
    return render(<MemoryRouter initialEntries={[at]}><nav className="hbar"><FavBar favs={favs} bottom={bottom} /></nav><Routes><Route path="*" element={<Where />} /></Routes></MemoryRouter>)
  }
  const button = () => screen.getByRole('button', { name: /Yêu thích/ })
  /** Mở danh sách và trả về các mục theo thứ tự. */
  async function open() { await userEvent.click(button()); return within(await screen.findByRole('menu')).getAllByRole('menuitem') }

  it('chưa ghim trang nào thì không hiện mục Yêu thích', () => {
    bar([])
    expect(screen.queryByRole('button', { name: /Yêu thích/ })).toBeNull()
  })
  it('bấm để mở danh sách theo đúng thứ tự, kèm phím tắt Alt + số', async () => {
    bar(three)
    const items = await open()
    expect(items.map(i => i.textContent)).toEqual(['Sơ đồ phòng Alt+1', 'Chốt ngày Alt+2', 'Hủy và không đến Alt+3'])
    expect(items.map(i => within(i).getByRole('link').getAttribute('href'))).toEqual(['/so-do', '/chot-ngay', '/bao-cao?tab=huy'])
  })
  it('chỉ chín trang đầu có phím tắt', async () => {
    bar(Array.from({ length: 10 }, (_, i) => f(`/t${i}`, `Trang ${i}`)))
    const items = await open()
    expect(items[8]).toHaveTextContent('Trang 8 Alt+9')
    expect(items[9].textContent).toBe('Trang 9')
  })
  it('bấm một trang trong danh sách thì mở trang đó, giữ cả tab', async () => {
    bar(three)
    await open()
    await userEvent.click(screen.getByRole('link', { name: /Hủy và không đến/ }))
    expect(screen.getByTestId('at')).toHaveTextContent('/bao-cao?tab=huy')
  })
  it('nút sáng khi trang đang xem là trang đã ghim, kể cả trang ghim theo tab', () => {
    const a = bar(three, '/chot-ngay')
    expect(button()).toHaveClass('on')
    a.unmount()
    const b = bar(three, '/bao-cao')
    expect(button()).toHaveClass('on')
    b.unmount()
    bar(three, '/kho')
    expect(button()).not.toHaveClass('on')
  })
  it('menu đặt dưới thì danh sách mở lên trên, menu đặt trên thì mở xuống', async () => {
    const a = bar(three, '/', true)
    await open()
    expect(document.querySelector('.ant-dropdown')).toHaveClass('ant-dropdown-placement-topLeft')
    a.unmount()
    bar(three, '/', false)
    await open()
    expect(document.querySelector('.ant-dropdown:not(.ant-dropdown-hidden)')).toHaveClass('ant-dropdown-placement-bottomLeft')
  })
})

describe('phím Alt + 1 … 9 trên cả trang', () => {
  const three = [f('/so-do', 'Sơ đồ phòng'), f('/chot-ngay', 'Chốt ngày'), f('/bao-cao?tab=huy', 'Hủy và không đến')]
  const Hook = ({ favs }: { favs: Fav[] }) => { useFavKeys(favs); return null }
  /** on: còn gắn phím hay đã rời trang quản lý. Luôn có ô nhập để thử gõ phím trong ô. */
  const tree = (favs: Fav[], on = true) => <MemoryRouter initialEntries={['/']}>{on && <Hook favs={favs} />}<input aria-label="Ô tìm" /><Routes><Route path="*" element={<Where />} /></Routes></MemoryRouter>
  const at = () => screen.getByTestId('at').textContent
  const alt = (code: string, more: object = {}) => fireEvent.keyDown(window, { altKey: true, code, key: code.slice(-1), ...more })

  it('Alt + số mở trang yêu thích ở vị trí đó, giữ cả tab', async () => {
    render(tree(three))
    await userEvent.keyboard('{Alt>}2{/Alt}')
    expect(at()).toBe('/chot-ngay')
    await userEvent.keyboard('{Alt>}3{/Alt}')
    expect(at()).toBe('/bao-cao?tab=huy')
  })
  it('nhận cả phím số bên phải bàn phím', () => {
    render(tree(three))
    act(() => { alt('Numpad1') })
    expect(at()).toBe('/so-do')
  })
  it('chặn hành vi mặc định của trình duyệt khi mở trang, để nguyên khi không có trang ở vị trí đó', () => {
    render(tree(three))
    let free = true
    act(() => { free = alt('Digit1') })
    expect(free).toBe(false)
    act(() => { free = alt('Digit7') })
    expect(free).toBe(true)
    expect(at()).toBe('/so-do')
  })
  it('không làm gì khi bấm số không kèm Alt, hoặc kèm Ctrl + Alt', async () => {
    render(tree(three))
    await userEvent.keyboard('1')
    act(() => { alt('Digit1', { ctrlKey: true }) })
    expect(at()).toBe('/')
  })
  it('vẫn chạy khi đang gõ trong ô nhập, và không gõ thêm chữ vào ô', async () => {
    render(tree(three))
    const box = screen.getByRole('textbox', { name: 'Ô tìm' })
    await userEvent.type(box, 'abc')
    await userEvent.keyboard('{Alt>}2{/Alt}')
    expect(at()).toBe('/chot-ngay')
    expect(box).toHaveValue('abc')
  })
  it('danh sách đổi thì phím theo danh sách mới ngay', async () => {
    const r = render(tree(three))
    r.rerender(tree([f('/kho', 'Tồn kho'), ...three]))
    await userEvent.keyboard('{Alt>}1{/Alt}')
    expect(at()).toBe('/kho')
  })
  it('rời trang quản lý thì gỡ phím, không còn mở trang', async () => {
    const r = render(tree(three))
    r.rerender(tree(three, false))
    await userEvent.keyboard('{Alt>}1{/Alt}')
    expect(at()).toBe('/')
  })
})
