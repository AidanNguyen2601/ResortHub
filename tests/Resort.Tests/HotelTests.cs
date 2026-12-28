using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;
using Xunit;

namespace Resort.Tests;

public class HotelTests(App app) : IClassFixture<App>
{
    private static readonly DateOnly Today = Clock.Today;
    private static int _n;
    private static GuestReq Guest(string? id = "001099000001") => new("Khách Kiểm Thử " + ++_n, $"091{_n:0000000}", "a@example.com", IdNumber: id is null ? null : id + _n);
    private static async Task<(RoomType Type, RatePlan Plan)> Pick(ResortDb db, string plan = "BB", int skip = 0) => (await db.RoomTypes.OrderBy(t => t.SortOrder).Skip(skip).FirstAsync(), await db.RatePlans.FirstAsync(p => p.Code == plan));
    private static async Task<AppError> Refused(Func<Task> act, string text) { var e = await Assert.ThrowsAsync<AppError>(act); Assert.Contains(text, e.Message); return e; }

    /// <summary>Đặt và nhận phòng hôm nay, trả về mã đơn.</summary>
    private Task<int> CheckedIn(string plan = "BB", int nights = 2) => app.Do("quanly", 1, async (o, db) =>
    {
        var (t, p) = await Pick(db, plan);
        var room = db.Rooms.Add(new Room { Number = "T" + ++_n, RoomTypeId = t.Id, Hk = HkStatus.Inspected }).Entity; // phòng mới, không phụ thuộc dữ liệu mẫu
        await db.SaveChangesAsync();
        var r = await o.Book(new BookReq(Today, Today.AddDays(nights), Guest(), [new RoomWant(t.Id, p.Id, 2, RoomId: room.Id)]));
        await o.CheckIn(await o.Load(r.Id), r.Stays[0].Id);
        return r.Id;
    });

    [Fact]
    public async Task Dat_cung_luc_khong_ban_qua_so_phong()
    {
        var (from, to) = (Today.AddDays(200), Today.AddDays(202));
        var (type, plan, rooms) = await app.Do("quanly", 2, async (_, db) => { var (t, p) = await Pick(db, skip: 1); return (t.Id, p.Id, await db.Rooms.CountAsync(r => r.RoomTypeId == t.Id)); });
        var c = await app.As("letan2");
        var all = await Task.WhenAll(Enumerable.Range(0, rooms + 6).Select(i => c.PostAsJsonAsync("/api/reservations", new { arrival = from, departure = to, guest = new { fullName = "Đua " + i, phone = "0912345" + (100 + i) }, rooms = new[] { new { roomTypeId = type, ratePlanId = plan, adults = 2 } } })));
        Assert.Equal(rooms, all.Count(r => r.IsSuccessStatusCode));
        Assert.All(all.Where(r => !r.IsSuccessStatusCode), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        // Khách tới đúng ngày khách trước đi thì vẫn bán được.
        await c.Post("/reservations", new { arrival = to, departure = to.AddDays(1), guest = new { fullName = "Nối tiếp", phone = "0912345999" }, rooms = new[] { new { roomTypeId = type, ratePlanId = plan, adults = 1 } } });
    }

    [Fact]
    public async Task Co_so_du_lieu_chan_trung_phong()
    {
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => app.Do("quanly", 1, async (o, db) =>
        {
            var (t, p) = await Pick(db);
            var room = await db.Rooms.FirstAsync(r => r.RoomTypeId == t.Id);
            for (var i = 0; i < 2; i++) { var r = await o.Book(new BookReq(Today.AddDays(210), Today.AddDays(212), Guest(), [new RoomWant(t.Id, p.Id)])); r.Stays[0].RoomId = room.Id; await db.SaveChangesAsync(); }
        }));
        Assert.Contains("EX_Stay_Room", ex.InnerException!.Message);
    }

    [Fact]
    public async Task Gia_theo_ngay_thang_mua_thang_gia_goc()
    {
        await app.Do("quanly", 2, async (o, db) =>
        {
            var (t, p) = await Pick(db);
            DateOnly D(int m, int d) => new(2028, m, d); // 03/03/2028 là thứ sáu
            db.Seasons.AddRange(new Season { Name = "A", From = D(3, 6), To = D(3, 10), Priority = 1, Prices = [new SeasonPrice { RoomTypeId = t.Id, Weekday = 2_000_000, Weekend = 2_500_000 }] }, new Season { Name = "B", From = D(3, 9), To = D(3, 9), Priority = 9, Prices = [new SeasonPrice { RoomTypeId = t.Id, Weekday = 3_000_000, Weekend = 3_000_000 }] });
            db.DayRates.Add(new DayRate { RoomTypeId = t.Id, Date = D(3, 8), Price = 999_000 });
            await db.SaveChangesAsync();
            var b = await o.Rates(D(3, 1), D(3, 12));
            Assert.Equal([t.Weekday, t.Weekend, t.Weekend, t.Weekday, 2_000_000, 999_000, 3_000_000, 2_500_000], new[] { D(3, 2), D(3, 3), D(3, 4), D(3, 5), D(3, 7), D(3, 8), D(3, 9), D(3, 10) }.Select(d => b.Base(t, d)));
            // Gói kèm bữa sáng: giá phòng + suất ăn từng người.
            Assert.Equal(999_000 + 2 * p.PerAdult + p.PerChild + t.ExtraChild, b.Price(t, p, D(3, 8), 2, 1));
            Assert.Equal(((999_000 + p.PerAdult) * 0.9m).Thousand(), b.Price(t, p, D(3, 8), 1, 0, promo: 10));
        });
    }

    [Theory, InlineData(1_000_000, 5, 8), InlineData(333_333, 5, 10), InlineData(1, 5, 8), InlineData(-250_000, 5, 8)]
    public void Tach_thue_phi_cong_lai_dung_gia(decimal amount, decimal service, decimal tax)
    {
        var (net, s, t) = Money.Split(amount, service, tax);
        Assert.Equal(amount, net + s + t);
        if (amount == 1_000_000) Assert.Equal((881_834m, 44_092m, 74_074m), (net, s, t));
    }

    [Fact]
    public async Task Thue_doi_sang_10_phan_tram_tu_2027()
    {
        await app.Do("quanly", 1, async (o, _) =>
        {
            Assert.Equal(8, await o.TaxPercent(TaxKind.Standard, new(2026, 12, 31)));
            Assert.Equal(10, await o.TaxPercent(TaxKind.Standard, new(2027, 1, 1)));
            Assert.Equal(10, await o.TaxPercent(TaxKind.Alcohol, new(2026, 12, 31)));
        });
    }

    [Fact]
    public async Task Nhan_phong_can_giay_to_va_phong_sach()
    {
        var (res, stay) = await app.Do("letan", 1, async (o, db) =>
        {
            var (t, p) = await Pick(db);
            var r = await o.Book(new BookReq(Today, Today.AddDays(1), Guest(null), [new RoomWant(t.Id, p.Id)]));
            return (r.Id, r.Stays[0].Id);
        });
        Task In() => app.Do("letan", 1, async (o, _) => await o.CheckIn(await o.Load(res), stay));
        await Refused(In, "Xếp phòng");
        await app.Do("letan", 1, async (o, db) => { var s = await db.Stays.Include(x => x.Room).FirstAsync(x => x.Id == stay); var room = await db.Rooms.FirstAsync(r => r.RoomTypeId == s.RoomTypeId && !db.Stays.Any(x => x.RoomId == r.Id && (x.Status == StayStatus.InHouse || x.Status == StayStatus.Booked && x.Arrival == Today))); room.Hk = HkStatus.Dirty; await o.Assign(s, room.Id); });
        await Refused(In, "chưa dọn xong");
        await app.Do("letan", 1, async (_, db) => { (await db.Stays.Include(x => x.Room).FirstAsync(x => x.Id == stay)).Room!.Hk = HkStatus.Clean; });
        await Refused(In, "giấy tờ");
        await app.Do("letan", 1, async (o, db) => { var g = await db.Reservations.Where(r => r.Id == res).Select(r => r.Guest!).FirstAsync(); g.IdNumber = "079000000001"; });
        await In();
        await Refused(In, "không ở trạng thái chờ nhận");
    }

    [Fact]
    public async Task Tra_phong_phai_het_no_va_ghi_tien_dung_mot_lan()
    {
        var id = await CheckedIn(nights: 1);
        var price = await app.Do("quanly", 1, async (o, _) => (await o.Load(id)).Stays[0].Nights[0].Price);
        // Chưa thu tiền: bị chặn, không ghi gì dở dang.
        await Refused(() => app.Do("quanly", 1, async (o, _) => { var r = await o.Load(id); await o.CheckOut(r, r.Stays[0].Id); }), "chưa thu");
        Assert.Equal(0, await app.Do("quanly", 1, async (o, _) => (await o.Load(id)).Folios[0].Charged()));
        await Refused(() => app.Do("quanly", 1, async (o, _) => await o.Pay((await o.Load(id)).Folios[0], new(PayMethod.Cash, 1000))), "chưa mở ca");
        await app.Do("quanly", 1, async (o, _) =>
        {
            var r = await o.Load(id);
            await o.Pay(r.Folios[0], new(PayMethod.Card, price));
            await o.CheckOut(r, r.Stays[0].Id);
            Assert.Equal((price, 0m), (r.Folios[0].Charged(), r.Folios[0].Balance()));
            Assert.NotNull(r.Folios[0].ClosedAt);
            Assert.Equal((ResStatus.CheckedOut, HkStatus.Dirty), (r.Status, r.Stays[0].Room!.Hk));
            Assert.Equal((int)(price / 100_000), r.Guest!.Points);
        });
        await Refused(() => app.Do("quanly", 1, async (o, _) => await o.Charge((await o.Load(id)).Folios[0], LineKind.Other, "x", 1000)), "đã đóng");
    }

    [Fact]
    public async Task Huy_dung_phi_theo_goi_gia()
    {
        async Task<(decimal Fee, decimal Balance)> Cancel(string plan, int inDays, decimal paid) => await app.Do("letan", 3, async (o, db) =>
        {
            var (t, p) = await Pick(db, plan);
            var r = await o.Load((await o.Book(new BookReq(Today.AddDays(inDays), Today.AddDays(inDays + 2), Guest(), [new RoomWant(t.Id, p.Id, Price: 1_000_000)]))).Id);
            if (paid > 0) await o.Pay(r.Folios[0], new(PayMethod.Transfer, paid, Kind: PayKind.Deposit));
            await o.Cancel(r, "Đổi kế hoạch");
            return (r.Folios[0].Charged(), r.Folios[0].Balance());
        });
        Assert.Equal((0m, -600_000m), await Cancel("BB", 50, 600_000)); // trong hạn miễn phí: hoàn đủ
        Assert.Equal((1_000_000m, -500_000m), await Cancel("BB", 1, 1_500_000)); // quá hạn: mất đêm đầu
        Assert.Equal((600_000m, 0m), await Cancel("BB", 1, 600_000)); // không thu quá số đã trả
        Assert.Equal((2_000_000m, 0m), await Cancel("RO", 50, 2_000_000)); // gói không hoàn
    }

    [Fact]
    public async Task Chot_ngay_ghi_tien_phong_va_danh_dau_khong_den()
    {
        const int p = 3;
        var night = Today.At(new(23, 0));
        await Refused(() => app.Do("letan3", p, (o, _) => o.CloseDay(), Today.At(new(10, 0))), "20 giờ");
        // Khách quá ngày đi thì chưa chốt được; gia hạn rồi mới chốt.
        await app.Do("letan3", p, async (o, db) => { foreach (var s in await db.Stays.Include(x => x.Nights).Where(s => s.Status == StayStatus.InHouse && s.Departure <= Today).ToListAsync()) { var r = await o.Load(s.ReservationId); foreach (var f in r.Folios) if (f.Balance() is > 0 and var due) await o.Pay(f, new(PayMethod.Card, due)); else if (f.Balance() < 0) await o.Pay(f, new(PayMethod.Transfer, -f.Balance(), Kind: PayKind.Refund)); await o.CheckOut(r, s.Id); } }, Today.At(new(11, 0)));
        var late = await app.Do("letan3", p, async (o, db) => { var free = await o.Free(Today, Today.AddDays(1)); var (t, pl) = await Pick(db, skip: free.OrderByDescending(f => f.Value).First().Key.Type == (await db.RoomTypes.OrderBy(x => x.SortOrder).FirstAsync()).Id ? 0 : 1); return (await o.Book(new BookReq(Today, Today.AddDays(1), Guest(), [new RoomWant(t.Id, pl.Id)]))).Id; });
        var stat = await app.Do("letan3", p, (o, _) => o.CloseDay(), night);
        await app.Do("letan3", p, async (o, db) =>
        {
            Assert.Equal(Today.AddDays(1), await o.Today());
            Assert.Equal(stat.Sold, await db.FolioLines.CountAsync(l => l.Night == Today && l.Folio!.PropertyId == p));
            Assert.Equal(ResStatus.NoShow, (await o.Load(late)).Status);
            Assert.True(await db.HkTasks.AnyAsync(t => t.Kind == HkKind.Stayover && t.Date == Today.AddDays(1)));
        });
        await Refused(() => app.Do("letan3", p, (o, _) => o.CloseDay(), night), "chưa tới");
    }

    [Fact]
    public async Task Goi_mon_tru_kho_huy_tra_lai_ghi_vao_phong()
    {
        var res = await CheckedIn();
        var (order, before) = await app.Do("phucvu", 1, async (o, db) =>
        {
            var outlet = await db.Outlets.FirstAsync(x => x.Code == "SONG");
            var ca = await db.StockItems.FirstAsync(x => x.Code == "CA");
            var qty = (await db.Balances.FirstAsync(b => b.WarehouseId == outlet.WarehouseId && b.ItemId == ca.Id)).Qty;
            var ids = await db.MenuItems.Where(m => m.Name == "Cá mú hấp gừng" || m.Name == "Bia lon").OrderBy(m => m.Id).Select(m => m.Id).ToListAsync();
            var x = await o.OpenOrder(new OrderReq(outlet.Id, TableId: (await db.Tables.FirstAsync(t => t.OutletId == outlet.Id)).Id, Covers: 2, Dishes: [new(ids[0], 2), new(ids[1], 3)], Send: true));
            await db.SaveChangesAsync();
            return (x.Id, qty);
        });
        async Task<decimal> Fish() => await app.Do("kho", 1, async (_, db) => await db.Balances.Where(b => b.Warehouse!.Code == "BEP" && b.Warehouse.PropertyId == 1 && b.Item!.Code == "CA").Select(b => b.Qty).FirstAsync());
        Assert.Equal(before - 2 * 0.6m * 1.05m, await Fish());
        // Phục vụ không tự hủy món đã gửi bếp; thu ngân hủy thì cá về kho.
        await Refused(() => app.Do("phucvu", 1, async (o, _) => { var x = await o.LoadOrder(order); await o.VoidDish(x, x.Lines[0].Id, "Khách đổi ý"); }), "thu ngân");
        await app.Do("thungan", 1, async (o, db) => { var x = await o.LoadOrder(order); await o.VoidDish(x, x.Lines.First(l => l.Station == Station.Kitchen).Id, "Khách đổi ý"); });
        Assert.Equal(before, await Fish());
        await app.Do("phucvu", 1, async (o, _) =>
        {
            var x = await o.LoadOrder(order);
            var r = await o.Load(res);
            var f = await o.CloseOrder(x, new SettleReq(r.Stays[0].Id));
            var line = f!.Lines.Single(l => l.OrderId == order);
            Assert.Equal((LineKind.Beverage, 180_000m, 10m), (line.Kind, line.Amount, line.TaxPercent)); // bia chịu thuế 10%
            Assert.Equal(res, f.ReservationId);
        });
    }

    [Fact]
    public async Task Giam_gia_va_tach_phieu_khop_tong()
    {
        await app.Do("thungan", 1, async (o, db) =>
        {
            var outlet = await db.Outlets.Include(x => x.Tables).FirstAsync(x => x.Code == "SONG");
            var menu = await db.MenuItems.Where(m => m.Station == Station.Kitchen).Take(2).Select(m => m.Id).ToListAsync(); var beer = await db.MenuItems.FirstAsync(m => m.Name == "Bia lon");
            var x = await o.OpenOrder(new OrderReq(outlet.Id, TableId: outlet.Tables[1].Id, Dishes: [new(menu[0], 3), new(menu[1], 1), new(beer.Id, 5)], Send: true));
            await db.SaveChangesAsync();
            var (total, cost) = (Ops.Total(x), x.Lines.Sum(l => l.Cost));
            await Refused(() => { o.DiscountOrder(x, 15, "Khách quen"); return Task.CompletedTask; }, "quản lý");
            var part = await o.SplitOrder(x, [new(x.Lines[0].Id, 1), new(x.Lines[1].Id, 1)]);
            await db.SaveChangesAsync();
            Assert.Equal((total, cost), (Ops.Total(x) + Ops.Total(part), x.Lines.Concat(part.Lines).Sum(l => l.Cost)));
            o.DiscountOrder(x, 7, "Khách quen");
            x.Outlet = outlet;
            var f = await o.CloseOrder(x, new SettleReq(Method: PayMethod.Card));
            Assert.Equal((Ops.Total(x), 0m), (f!.Charged(), f.Balance()));
        });
    }

    [Fact]
    public async Task Kho_khong_xuat_am_gia_von_binh_quan()
    {
        await app.Do("kho", 1, async (o, db) =>
        {
            var w = await db.Warehouses.FirstAsync(x => x.Code == "CHINH");
            var i = db.StockItems.Add(new StockItem { Code = "THU" + Guid.NewGuid().ToString("N")[..6], Name = "Hàng thử", Unit = "kg" }).Entity;
            await db.SaveChangesAsync();
            await o.Move(w.Id, i.Id, 10, MoveKind.Receive, 100);
            await o.Move(w.Id, i.Id, 30, MoveKind.Receive, 200);
            var b = db.Balances.Local.First(x => x.ItemId == i.Id);
            Assert.Equal((40m, 175m), (b.Qty, b.AvgCost));
            await Refused(() => o.Take(w.Id, MoveKind.Issue, [new(i.Id, 41)], "Dùng"), "chỉ còn 40");
            Assert.Equal(1, await o.CountStock(w.Id, [new(i.Id, 38)], "Kiểm"));
            Assert.Equal(38, b.Qty);
        });
    }

    [Fact]
    public async Task Dich_vu_khong_trung_ky_thuat_vien()
    {
        await app.Do("spa", 1, async (o, db) =>
        {
            var s = await db.Services.FirstAsync(x => x.Name == "Massage toàn thân");
            var day = Today.AddDays(30);
            var ten = day.At(new(10, 0));
            async Task<int> Left() => (await o.Slots(s, day)).First(x => x.Start == ten).Left;
            Assert.Equal(3, await Left());
            var b = await o.BookService(new ServiceReq(s.Id, ten, 2, Name: "A", Phone: "0911111111"));
            await db.SaveChangesAsync();
            Assert.Equal(1, await Left());
            await Refused(() => o.BookService(new ServiceReq(s.Id, day.At(new(10, 30)), 2, Name: "B", Phone: "0911111112")), "chỉ còn 1");
            await o.StepService(b.Id, ServiceStatus.Cancelled);
            await db.SaveChangesAsync();
            Assert.Equal(3, await Left());
        });
    }

    [Fact]
    public async Task Hai_su_kien_khong_chung_sanh()
    {
        var sale = await app.As("sale", 1);
        var venue = (await sale.Get("/venues"))[0].Id();
        object E(int h) => new { name = "Tiệc " + h, kind = "Gala", venueId = venue, start = Today.AddDays(60).At(new(h, 0)), end = Today.AddDays(60).At(new(h + 4, 0)), guests = 100, customer = "Khách", lines = new[] { new { group = "Sảnh", text = "Thuê sảnh", qty = 1, price = 1000 } } };
        var (a, b, c) = ((await sale.Post("/events", E(8))).Id(), (await sale.Post("/events", E(10))).Id(), (await sale.Post("/events", E(12))).Id());
        await sale.Post($"/events/{a}/status?status=Tentative");
        await sale.Fail($"/events/{b}/status?status=Confirmed", null, HttpStatusCode.Conflict, "Sảnh đã được giữ");
        await sale.Post($"/events/{c}/status?status=Confirmed"); // nối giờ thì được
    }

    [Fact]
    public async Task Website_giu_cho_dat_coc_khach_dang_nhap_app()
    {
        var web = app.CreateClient();
        var (from, to) = (Today.AddDays(100), Today.AddDays(102));
        var offers = await web.Get($"/public/properties/PQ/offers?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&adults=2&promo=bienxanh");
        var t = offers.GetProperty("offers")[0]; var plan = t.GetProperty("plans").EnumerateArray().First(p => p.Str("code") == "BB");
        var made = await web.Post("/public/properties/PQ/book", new { arrival = from, departure = to, fullName = "Nguyễn Thử Web", phone = "0988 000 111", email = "web@example.com", promoCode = "BIENXANH", rooms = new[] { new { roomTypeId = t.Id(), ratePlanId = plan.Id(), adults = 2, price = 1 } } });
        var url = $"/public/bookings/{made.Str("code")}?key={made.Str("key")}";
        var page = await web.Get(url);
        Assert.Equal(plan.Num("total"), page.Num("total")); // giá gửi lên bị bỏ qua
        Assert.Equal("Hold", page.GetProperty("r").Str("status"));
        Assert.StartsWith("000201", page.GetProperty("deposit").Str("qr"));
        Assert.Equal(HttpStatusCode.NotFound, (await web.GetAsync($"/api/public/bookings/{made.Str("code")}?key={Guid.NewGuid():N}")).StatusCode);
        await web.Post($"/public/bookings/{made.Str("code")}/claim?key={made.Str("key")}");
        var desk = await app.As("letan");
        await desk.Post($"/reservations/{page.GetProperty("r").Id()}/deposit", new { method = "Transfer", amount = page.GetProperty("deposit").Num("amount") });
        Assert.Equal("Confirmed", (await web.Get(url)).GetProperty("r").Str("status"));

        await web.Fail("/public/guest-login", new { code = made.Str("code"), phone = "0988000112" }, HttpStatusCode.NotFound);
        var guest = app.CreateClient();
        guest.DefaultRequestHeaders.Authorization = new("Bearer", (await web.Post("/public/guest-login", new { code = made.Str("code"), phone = "+84988000111" })).Str("token"));
        Assert.Equal(made.Str("code"), (await guest.Get("/guest/me")).GetProperty("r").Str("code"));
        await guest.Fail("/guest/requests", new { kind = "Khăn" }, HttpStatusCode.BadRequest, "khi đang ở"); // chưa nhận phòng
        foreach (var url2 in new[] { "/api/reservations", "/api/dashboard", "/api/guests" }) Assert.Equal(HttpStatusCode.Forbidden, (await guest.GetAsync(url2)).StatusCode);
    }

    [Fact]
    public async Task Don_giu_cho_qua_han_tu_nha_phong()
    {
        await app.Do("letan2", 2, async (o, db) =>
        {
            var (t, p) = await Pick(db);
            var day = Today.AddDays(150);
            var full = (await o.Free(day, day.AddDays(1)))[(t.Id, day)];
            var a = await o.Book(new BookReq(day, day.AddDays(1), Guest(), [new RoomWant(t.Id, p.Id)], Hold: true)); var b = await o.Book(new BookReq(day, day.AddDays(1), Guest(), [new RoomWant(t.Id, p.Id)], Hold: true));
            (b.ClaimedAt, b.HoldUntil) = (Clock.UtcNow, null); // khách đã báo chuyển khoản thì không tự nhả
            a.HoldUntil = Clock.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
            await o.ExpireHolds(); await db.SaveChangesAsync();
            Assert.Equal((ResStatus.Cancelled, ResStatus.Hold), (a.Status, b.Status));
            Assert.Equal(full - 1, (await o.Free(day, day.AddDays(1)))[(t.Id, day)]);
        });
    }

    [Fact]
    public async Task Kenh_ota_gui_lai_khong_trung_don()
    {
        var boss = await app.As("quanly", 1);
        var ch = (await boss.Get("/channels")).EnumerateArray().First(c => c.Str("name") == "OTA A").Id();
        var ota = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await ota.GetAsync($"/api/ota/availability?from={Today:yyyy-MM-dd}&to={Today.AddDays(3):yyyy-MM-dd}")).StatusCode);
        ota.DefaultRequestHeaders.Add("X-Channel-Key", (await boss.Post($"/channels/{ch}/key")).Str("key"));
        Assert.Equal(3, (await ota.Get($"/ota/availability?from={Today:yyyy-MM-dd}&to={Today.AddDays(3):yyyy-MM-dd}")).GetArrayLength());
        var body = new { @ref = "BK-778", arrival = Today.AddDays(70), departure = Today.AddDays(72), guestName = "Jane Doe", rooms = new[] { new { roomType = "SEA", ratePlan = "BB", adults = 2, nightPrice = 3_100_000 } } };
        var (a, b) = (await ota.Post("/ota/reservations", body), await ota.Post("/ota/reservations", body));
        Assert.Equal(a.Str("code"), b.Str("code"));
        Assert.True(b.GetProperty("existed").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await ota.DeleteAsync("/api/ota/reservations/BK-778")).StatusCode);
    }

    [Fact]
    public async Task Moi_co_so_chi_thay_du_lieu_cua_minh()
    {
        var desk2 = await app.As("letan2");
        var theirs = await app.Do("quanly", 1, async (_, db) => await db.Reservations.Select(r => r.Id).FirstAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await desk2.GetAsync($"/api/reservations/{theirs}")).StatusCode);
        // Xin sang cơ sở không được giao thì vẫn ở cơ sở của mình.
        var sneaky = await app.As("letan2", 1);
        Assert.Equal(2, (await sneaky.Get("/auth/me")).GetProperty("propertyId").GetInt32());
        var folio = await app.Do("quanly", 1, async (_, db) => await db.FolioLines.Where(l => l.Folio!.ClosedAt == null).Select(l => l.Id).FirstAsync());
        await sneaky.Fail($"/folio-lines/{folio}/void", new { reason = "x" }, HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("buong1", "/reservations"), InlineData("phucvu", "/purchases"), InlineData("letan", "/users"), InlineData("bep", "/folios/1/pay"), InlineData("kho", "/rate-calendar"), InlineData("spa", "/properties")]
    public async Task Vai_tro_khong_du_quyen_bi_chan(string user, string url) => await (await app.As(user)).Fail(url, new { }, HttpStatusCode.Forbidden);

    [Fact]
    public async Task Cong_no_trong_han_muc_va_thu_no()
    {
        var res = await CheckedIn(nights: 1);
        await app.Do("quanly", 1, async (o, db) =>
        {
            var c = db.Partners.Add(new Partner { Kind = PartnerKind.Company, Code = "T" + Guid.NewGuid().ToString("N")[..6], Name = "Công ty thử", CreditLimit = 500_000 }).Entity;
            await db.SaveChangesAsync();
            var f = (await o.Load(res)).Folios[0];
            await o.Charge(f, LineKind.Laundry, "Giặt", 800_000);
            await Refused(() => o.Pay(f, new(PayMethod.CityLedger, 600_000, PartnerId: c.Id)), "hạn mức");
            await o.Pay(f, new(PayMethod.CityLedger, 500_000, PartnerId: c.Id));
            await db.SaveChangesAsync();
            Assert.Equal(500_000, await o.PartnerDebt(c.Id));
            db.PartnerReceipts.Add(new PartnerReceipt { PartnerId = c.Id, Amount = 200_000, Date = Today, At = Clock.UtcNow, Method = PayMethod.Transfer });
            await db.SaveChangesAsync();
            Assert.Equal(300_000, await o.PartnerDebt(c.Id));
        });
    }

    [Fact]
    public async Task Minibar_chi_ghi_cho_phong_co_khach()
    {
        var res = await CheckedIn();
        var hk = await app.As("buong1", 1);
        var item = (await hk.Get("/hk/minibar"))[0];
        var room = await app.Do("quanly", 1, async (o, _) => (await o.Load(res)).Stays[0].RoomId!.Value);
        Assert.Equal(2 * item.Num("price"), (await hk.Post($"/hk/minibar/{room}", new[] { new { itemId = item.Id(), qty = 2 } })).Num("total"));
        var empty = await app.Do("quanly", 1, async (_, db) => await db.Rooms.Where(r => !db.Stays.Any(s => s.RoomId == r.Id && s.Status == StayStatus.InHouse)).Select(r => r.Id).FirstAsync());
        await hk.Fail($"/hk/minibar/{empty}", new[] { new { itemId = item.Id(), qty = 1 } }, HttpStatusCode.BadRequest, "không có khách");
    }
}
