using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;

namespace Resort.Api.Data;

/// <summary>Dữ liệu mẫu: ba cơ sở với các ngày kinh doanh gần nhất, tạo bằng đúng nghiệp vụ thật.</summary>
public class Demo(ResortDb db, ILogger log)
{
    private readonly Random _r = new(20261);
    private readonly Me _me = new();
    private Ops _ops = null!;
    private Dictionary<string, User> _u = [];
    private T One<T>(IReadOnlyList<T> l) => l[_r.Next(l.Count)];
    private bool Chance(double p) => _r.NextDouble() < p;
    private void As(string user) { _me.User = _u[user]; _me.Grants = [.. Perms.DefaultFor(_me.User.Role)]; }

    private static readonly string[] Ho = ["Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Vũ", "Đặng", "Bùi", "Đỗ", "Ngô", "Dương", "Lý"], Dem = ["Thị", "Văn", "Minh", "Thu", "Đức", "Ngọc", "Quang", "Hoài", "Thanh", "Khánh"], Ten = ["Hà", "An", "Bình", "Linh", "Nam", "Phương", "Tuấn", "Trang", "Hải", "Mai", "Long", "Yến", "Sơn", "Vy", "Khoa", "Thảo"];
    private static readonly (string Name, string Country)[] Foreign = [("Emma Clarke", "Anh"), ("Lukas Weber", "Đức"), ("Kim Min-jun", "Hàn Quốc"), ("Park Seo-yeon", "Hàn Quốc"), ("Olivia Martin", "Pháp"), ("Yuki Tanaka", "Nhật Bản"), ("Daniel Smith", "Úc"), ("Chen Wei", "Trung Quốc"), ("Sofia Rossi", "Ý"), ("Noah Johnson", "Hoa Kỳ")];
    private int _phone = 1000;
    private GuestReq Someone()
    {
        var phone = $"0900{++_phone:000000}";
        if (Chance(0.3)) { var f = One(Foreign); return new(f.Name, phone, $"khach{_phone}@example.com", f.Country, "Hộ chiếu", $"P{_r.Next(1000000, 9999999)}", new DateOnly(_r.Next(1960, 2002), _r.Next(1, 13), _r.Next(1, 28)), One(new[] { "Nam", "Nữ" })); }
        return new($"{One(Ho)} {One(Dem)} {One(Ten)}", phone, $"khach{_phone}@example.com", "Việt Nam", "CCCD", $"0{_r.Next(10, 96)}{_r.NextInt64(100000000, 999999999)}", new DateOnly(_r.Next(1960, 2004), _r.Next(1, 13), _r.Next(1, 28)), One(new[] { "Nam", "Nữ" }), One(new[] { "Hà Nội", "TP. Hồ Chí Minh", "Đà Nẵng", "Cần Thơ", "Hải Phòng" }));
    }

    public async Task Run(string password, int days)
    {
        var start = Clock.Today.AddDays(-days);
        var props = new[]
        {
            new Property { Code = "PQ", Name = "Vịnh Lam Resort", Kind = PropertyKind.Resort, City = "Phú Quốc", Address = "Bãi Trường, Phú Quốc, An Giang", Phone = "0297 3000 000", Email = "vinhlam@resorthub.example", Scene = "bay", LegalName = "Công ty TNHH Vịnh Lam (mẫu)", TaxCode = "0000000001",
                Intro = "Ba mươi phòng và biệt thự nằm dọc một vịnh nhỏ nước lặng, cách sân bay mười lăm phút. Buổi sáng chèo thuyền ra rạn san hô, chiều về ăn cá người làng vừa kéo lưới.", IntroEn = "Thirty rooms and villas along a small, calm bay, fifteen minutes from the airport. Paddle out to the reef in the morning and come back to fish the village has just landed." },
            new Property { Code = "DL", Name = "Đồi Sương Hotel", Kind = PropertyKind.Hotel, City = "Đà Lạt", Address = "Đường Trần Hưng Đạo, Đà Lạt, Lâm Đồng", Phone = "0263 3000 000", Email = "doisuong@resorthub.example", Scene = "pine", LegalName = "Công ty TNHH Đồi Sương (mẫu)", TaxCode = "0000000002",
                Intro = "Khách sạn hai mươi phòng trên sườn đồi thông, phòng nào cũng có lò sưởi và cửa sổ quay về thung lũng. Đi bộ mười phút là tới ga xe lửa cũ.", IntroEn = "A twenty-room hotel on a pine slope. Every room has a fireplace and a window over the valley, and the old railway station is a ten-minute walk away." },
            new Property { Code = "MN", Name = "Cồn Gió Resort", Kind = PropertyKind.Resort, City = "Mũi Né", Address = "Đường Nguyễn Đình Chiểu, Mũi Né, Lâm Đồng", Phone = "0252 3000 000", Email = "congio@resorthub.example", Scene = "dune", LegalName = "Công ty TNHH Cồn Gió (mẫu)", TaxCode = "0000000003",
                Intro = "Nhà tường đất giữa cồn cát và biển, gió đều quanh năm nên hợp người chơi diều. Hồ bơi dài ba mươi mét, bếp nướng mở đến khuya.", IntroEn = "Earth-walled houses between the dunes and the sea, with steady wind all year for kite surfers. There is a thirty-metre pool and a grill that stays open late." }
        };
        foreach (var p in props)
        {
            (p.BusinessDate, p.DepositPercent, p.HoldMinutes, p.PurchaseLimit, p.BankBin, p.BankAccount, p.BankHolder) = (start, 30, 30, 20_000_000, "970436", "0000000000", "TAI KHOAN MAU");
            p.Policy = "Mang theo giấy tờ tùy thân của mọi khách khi nhận phòng. Trẻ dưới 6 tuổi ngủ chung giường với bố mẹ được miễn phí. Không hút thuốc trong phòng.";
            p.PolicyEn = "Please bring identification for every guest. Children under 6 sharing a bed with parents stay free. Rooms are non-smoking.";
            db.Properties.Add(p);
        }
        var partners = new[]
        {
            new Partner { Kind = PartnerKind.Ota, Code = "OTA1", Name = "Kênh OTA A (mẫu)", CreditLimit = 2_000_000_000 }, new Partner { Kind = PartnerKind.Ota, Code = "OTA2", Name = "Kênh OTA B (mẫu)", CreditLimit = 2_000_000_000 },
            new Partner { Kind = PartnerKind.Agent, Code = "DLY1", Name = "Du lịch Sao Biển (mẫu)", CreditLimit = 500_000_000, Phone = "0900000010" }, new Partner { Kind = PartnerKind.Company, Code = "CTY1", Name = "Công ty Phần mềm Bình Minh (mẫu)", TaxCode = "0000000011", CreditLimit = 300_000_000, Phone = "0900000011" },
            new Partner { Kind = PartnerKind.Supplier, Code = "NCC1", Name = "Hải sản Bến Cá (mẫu)", Phone = "0900000012" }, new Partner { Kind = PartnerKind.Supplier, Code = "NCC2", Name = "Rau quả Cao Nguyên (mẫu)", Phone = "0900000013" }, new Partner { Kind = PartnerKind.Supplier, Code = "NCC3", Name = "Đồ uống Miền Nam (mẫu)", Phone = "0900000014" }
        };
        db.Partners.AddRange(partners);
        var items = Items();
        db.StockItems.AddRange(items.Select(x => x.Item));
        await db.SaveChangesAsync();
        var all = props.Select(p => p.Id).ToList();
        void User(string n, string f, Role r, params int[] at) => _u[n] = Seed.AddUser(db, n, f, r, password, at.Length == 0 ? all : at.Select(i => props[i].Id).ToList());
        User("quanly", "Trần Thu Hà", Role.Manager); User("sale", "Lê Quang Nam", Role.Sales); User("ketoan", "Phạm Ngọc Mai", Role.Accountant); User("kho", "Vũ Đức Bình", Role.Storekeeper);
        User("letan", "Đặng Khánh Vy", Role.FrontDesk, 0); User("letan2", "Bùi Minh An", Role.FrontDesk, 1); User("letan3", "Ngô Hoài Trang", Role.FrontDesk, 2);
        User("tobuong", "Đỗ Thị Yến", Role.HkLead); User("buong1", "Lý Thị Hải", Role.Housekeeper); User("buong2", "Dương Thị Linh", Role.Housekeeper); User("kythuat", "Hoàng Văn Sơn", Role.Technician);
        User("phucvu", "Nguyễn Thanh Thảo", Role.Waiter); User("thungan", "Trần Ngọc Phương", Role.Cashier); User("bep", "Lê Văn Khoa", Role.Kitchen); User("spa", "Phạm Thu Linh", Role.Spa);
        await db.SaveChangesAsync();
        string[] desks = ["letan", "letan2", "letan3"];
        for (var i = 0; i < props.Length; i++)
        {
            db.ChangeTracker.Clear();
            db.Prop = props[i].Id;
            _ops = new Ops(db, _me);
            await Build(i, props[i], partners, items);
            await Live(i, desks[i], start, days);
            log.LogInformation("Đã tạo dữ liệu mẫu cho {Name}", props[i].Name);
        }
    }

    private static List<(StockItem Item, decimal Cost)> Items()
    {
        StockItem I(string code, string name, string cat, string unit, decimal min = 0, decimal mini = 0, TaxKind tax = TaxKind.Standard) => new() { Code = code, Name = name, Category = cat, Unit = unit, MinQty = min, MinibarPrice = mini, Tax = tax };
        return [
            (I("CA", "Cá mú tươi", "Hải sản", "kg", 5), 320_000), (I("TOM", "Tôm sú", "Hải sản", "kg", 5), 280_000), (I("MUC", "Mực ống", "Hải sản", "kg", 4), 240_000), (I("BO", "Thăn bò", "Thịt", "kg", 5), 310_000), (I("GA", "Gà ta", "Thịt", "kg", 6), 130_000), (I("HEO", "Ba chỉ heo", "Thịt", "kg", 5), 150_000),
            (I("GAO", "Gạo thơm", "Khô", "kg", 20), 24_000), (I("MI", "Mì Ý", "Khô", "kg", 5), 55_000), (I("BANHMI", "Bột bánh pizza", "Khô", "kg", 5), 38_000), (I("PHOMAI", "Phô mai mozzarella", "Sữa", "kg", 3), 210_000), (I("RAU", "Rau xanh các loại", "Rau quả", "kg", 8), 28_000), (I("CACHUA", "Cà chua", "Rau quả", "kg", 5), 22_000), (I("TRAICAY", "Trái cây theo mùa", "Rau quả", "kg", 8), 40_000), (I("DAU", "Dầu ăn", "Khô", "lít", 10), 45_000), (I("GIAVI", "Gia vị tổng hợp", "Khô", "kg", 3), 80_000),
            (I("CAPHE", "Cà phê hạt", "Đồ uống", "kg", 3), 260_000), (I("SUA", "Sữa tươi", "Sữa", "lít", 10), 32_000), (I("DUA", "Dừa tươi", "Đồ uống", "quả", 20), 12_000),
            (I("NUOC", "Nước suối 500 ml", "Đồ uống", "chai", 60, 25_000), 4_500), (I("NGOT", "Nước ngọt lon", "Đồ uống", "lon", 48, 35_000), 8_500), (I("BIA", "Bia lon", "Đồ uống", "lon", 72, 50_000, TaxKind.Alcohol), 15_000), (I("VANG", "Rượu vang đỏ 750 ml", "Đồ uống", "chai", 6, 0, TaxKind.Alcohol), 260_000), (I("SNACK", "Hạt điều gói", "Minibar", "gói", 24, 60_000), 28_000), (I("SOCOLA", "Sô cô la thanh", "Minibar", "thanh", 24, 45_000), 19_000)];
    }

    private List<RoomType> _types = []; private List<RatePlan> _plans = []; private List<Channel> _channels = []; private List<Outlet> _outlets = []; private List<MenuItem> _menu = []; private List<ServiceItem> _services = []; private List<Partner> _partners = [];

    private async Task Build(int i, Property p, Partner[] partners, List<(StockItem Item, decimal Cost)> items)
    {
        _partners = [.. partners];
        await Seed.Basics(db);
        await db.SaveChangesAsync();
        db.RatePlans.Add(new RatePlan { Code = "HB", Name = "Phòng, bữa sáng và bữa tối", NameEn = "Half board", Meal = MealPlan.HalfBoard, PerAdult = 550_000, PerChild = 280_000, FreeCancelDays = 5, SortOrder = 3 });
        db.Channels.AddRange(new Channel { Name = "OTA A", Kind = ChannelKind.Ota, Commission = 17, Markup = 10, PartnerId = partners[0].Id }, new Channel { Name = "OTA B", Kind = ChannelKind.Ota, Commission = 15, Markup = 8, PartnerId = partners[1].Id }, new Channel { Name = "Du lịch Sao Biển", Kind = ChannelKind.Agent, Commission = 10, Markup = -5, PartnerId = partners[2].Id }, new Channel { Name = "Khách công ty", Kind = ChannelKind.Corporate, Markup = -10, PartnerId = partners[3].Id });
        RoomType T(string code, string name, string en, int area, string bed, string view, string viewEn, decimal price, int max, int kids, bool balcony, bool pool, string d, string dEn, params string[] a) => new() { Code = code, Name = name, NameEn = en, Area = area, Bed = bed, View = view, ViewEn = viewEn, Weekday = price, Weekend = (price * 1.2m).Thousand(), BaseAdults = 2, MaxAdults = max, MaxChildren = kids, ExtraAdult = 450_000, ExtraChild = 200_000, Balcony = balcony, PrivatePool = pool, Description = d, DescriptionEn = dEn, Amenities = [.. a, "Wifi", "Máy lạnh", "Két sắt"] };
        static (List<RoomType>, int[], string[]) X(List<RoomType> t, int[] c, string[] z) => (t, c, z);
        var (types, counts, zones) = i switch
        {
            0 => X([
                T("GAR", "Phòng Vườn", "Garden Room", 32, "Twin", "Vườn dừa", "Coconut garden", 1_900_000, 2, 1, true, false, "Tầng trệt, bước ra là vườn dừa. Hai giường đơn ghép được thành một.", "Ground floor, opening onto the coconut garden. The twin beds can be joined.", "Bàn trà ngoài hiên"),
                T("SEA", "Phòng Biển", "Sea Room", 38, "King", "Biển", "Sea", 2_800_000, 3, 1, true, false, "Tầng hai, ban công nhìn thẳng ra vịnh và hướng mặt trời lặn.", "Second floor with a balcony over the bay, facing the sunset.", "Bồn tắm", "Máy pha cà phê"),
                T("VIL", "Biệt thự Hồ Bơi", "Pool Villa", 110, "King", "Biển", "Sea", 7_500_000, 4, 2, true, true, "Hồ bơi riêng sáu mét, phòng khách tách phòng ngủ, có người phục vụ riêng khi cần.", "A private six-metre pool, a separate living room and on-call service.", "Bếp nhỏ", "Bồn tắm ngoài trời")], [12, 12, 6], ["Dãy Vườn", "Dãy Biển", "Khu biệt thự"]),
            1 => X([
                T("STD", "Phòng Thung Lũng", "Valley Room", 26, "King", "Thung lũng", "Valley", 1_200_000, 2, 1, false, false, "Cửa sổ lớn nhìn xuống thung lũng, có lò sưởi điện.", "A large window over the valley and an electric fireplace.", "Lò sưởi"),
                T("FAM", "Phòng Gia Đình", "Family Room", 42, "Family", "Đồi thông", "Pine hill", 2_100_000, 4, 2, true, false, "Một giường lớn và hai giường đơn, hiên gỗ hướng rừng thông.", "One double and two single beds, with a wooden porch facing the pines.", "Lò sưởi", "Bồn tắm")], [13, 7], ["Tầng 1 và 2", "Nhà gỗ"]),
            _ => X([
                T("BUN", "Nhà Đất", "Earth Bungalow", 35, "King", "Cồn cát", "Dunes", 1_600_000, 3, 1, true, false, "Tường đất dày giữ mát cả ngày, võng ngoài hiên.", "Thick earth walls that stay cool all day and a hammock on the porch.", "Võng"),
                T("BEA", "Nhà Mặt Biển", "Beachfront Bungalow", 45, "King", "Biển", "Sea", 2_600_000, 3, 2, true, false, "Cách mép nước ba mươi bước, có chỗ rửa và phơi diều.", "Thirty steps from the water, with space to rinse and dry a kite.", "Vòi tắm ngoài trời")], [14, 8], ["Khu Cồn", "Khu Biển"])
        };
        for (var k = 0; k < types.Count; k++) types[k].SortOrder = k + 1;
        db.RoomTypes.AddRange(types);
        for (var k = 0; k < types.Count; k++) for (var n = 1; n <= counts[k]; n++) db.Rooms.Add(new Room { Number = k == 2 ? $"V{n}" : $"{k + 1}{n:00}", Zone = zones[k], RoomType = types[k], Hk = HkStatus.Inspected });
        var y = Clock.Today.Year;
        await db.SaveChangesAsync();
        foreach (var (name, f, t, pr, rate) in new[] { ("Tết Dương lịch", new DateOnly(y, 12, 28), new DateOnly(y + 1, 1, 3), 10, 1.5m), ("Tết Nguyên đán 2027", new DateOnly(2027, 2, 4), new DateOnly(2027, 2, 12), 10, 1.7m), ("Hè", new DateOnly(y + 1, 6, 1), new DateOnly(y + 1, 8, 15), 5, 1.25m) })
            db.Seasons.Add(new Season { Name = name, From = f, To = t, Priority = pr, Prices = types.Select(x => new SeasonPrice { RoomTypeId = x.Id, Weekday = (x.Weekday * rate).Thousand(), Weekend = (x.Weekend * rate).Thousand() }).ToList() });
        db.DayRates.AddRange(types.Select(t => new DayRate { RoomTypeId = t.Id, Date = new DateOnly(y, 12, 31), MinStay = 2 }));
        db.Promos.Add(new Promo { Code = "BIENXANH", Name = "Đặt sớm qua website", Percent = 10, From = Clock.Today.AddDays(-30), To = Clock.Today.AddDays(180), MinNights = 2 });

        // ---------- Kho ----------
        var wh = await db.Warehouses.ToDictionaryAsync(w => w.Code);
        foreach (var (it, cost) in items)
        {
            var bar = it.Category is "Đồ uống" or "Minibar";
            foreach (var (code, qty) in bar ? new[] { ("CHINH", 400m), ("BAR", it.Unit == "chai" && it.Code == "VANG" ? 60m : 300m), ("MINI", it.MinibarPrice > 0 ? 200m : 0) } : [("CHINH", 60m), ("BEP", 90m), ("BAR", it.Code is "SUA" or "TRAICAY" ? 60m : 0)])
                if (qty > 0) { db.Balances.Add(new StockBalance { WarehouseId = wh[code].Id, ItemId = it.Id, Qty = qty, AvgCost = cost }); db.Moves.Add(new StockMove { WarehouseId = wh[code].Id, ItemId = it.Id, Qty = qty, UnitCost = cost, Kind = MoveKind.Count, At = Clock.Today.AddDays(-22).Start(), Note = "Tồn đầu" }); }
        }

        // ---------- Nhà hàng ----------
        Outlet O(string code, string name, string en, OutletKind kind, string w, int open, int close, string intro, string introEn, int tables, string zone) => new() { Code = code, Name = name, NameEn = en, Kind = kind, WarehouseId = wh[w].Id, Open = new(open, 0), Close = new(close, 0), Intro = intro, IntroEn = introEn, TakesBookings = kind == OutletKind.Restaurant, Tables = Enumerable.Range(1, tables).Select(n => new DiningTable { Name = $"{(kind == OutletKind.Bar ? "Q" : "B")}{n:00}", Zone = n <= tables / 2 ? zone : "Trong nhà", Seats = n % 4 == 0 ? 8 : 4 }).ToList() };
        List<Outlet> outlets = i switch
        {
            0 => [O("SONG", "Nhà hàng Sóng", "Song Restaurant", OutletKind.Restaurant, "BEP", 6, 22, "Hải sản trong ngày, nướng than hoặc hấp gừng.", "The day's catch, charcoal-grilled or steamed with ginger.", 14, "Sân biển"), O("THUYEN", "Quầy bar Thuyền Thúng", "Basket Boat Bar", OutletKind.Bar, "BAR", 10, 23, "Cocktail dừa và nhạc sống tối thứ bảy.", "Coconut cocktails, with live music on Saturday nights.", 8, "Quanh hồ bơi")],
            1 => [O("THONG", "Nhà hàng Thông", "Pine Restaurant", OutletKind.Restaurant, "BEP", 6, 22, "Rau vườn nhà và lẩu gà lá é.", "Vegetables from our own garden and chicken hotpot with basil leaf.", 10, "Hiên kính"), O("LO", "Cà phê Lò Sưởi", "Fireside Café", OutletKind.Cafe, "BAR", 7, 22, "Cà phê rang tại chỗ, bánh nướng mỗi sáng.", "Coffee roasted on site and pastries baked every morning.", 6, "Quanh lò sưởi")],
            _ => [O("NUONG", "Bếp Nướng Cồn Gió", "Dune Grill", OutletKind.Restaurant, "BEP", 6, 23, "Bếp nướng mở, khách chọn cá tại quầy.", "An open grill where you pick your own fish.", 12, "Sân cát"), O("DIEU", "Quầy bar Cánh Diều", "Kite Bar", OutletKind.Bar, "BAR", 9, 23, "Nước ép, bia lạnh và chỗ ngồi nhìn ra bãi diều.", "Juices, cold beer and seats facing the kite beach.", 6, "Mặt biển")]
        };
        db.Outlets.AddRange(outlets);
        var cats = new[] { ("Khai vị", "Starters"), ("Món chính", "Mains"), ("Pizza và mì", "Pizza and pasta"), ("Tráng miệng", "Desserts"), ("Đồ uống", "Drinks"), ("Rượu bia", "Beer and wine") }.Select((c, n) => new MenuCategory { Name = c.Item1, NameEn = c.Item2, SortOrder = n }).ToList();
        db.MenuCategories.AddRange(cats);
        await db.SaveChangesAsync();
        var item = items.ToDictionary(x => x.Item.Code, x => x.Item.Id);
        void M(int cat, string name, string en, decimal price, string d, string dEn, params (string Code, decimal Qty)[] recipe) => db.MenuItems.Add(new MenuItem { CategoryId = cats[cat].Id, Name = name, NameEn = en, Price = price, Description = d, DescriptionEn = dEn, Station = cat >= 4 ? Station.Bar : Station.Kitchen, Tax = cat == 5 ? TaxKind.Alcohol : TaxKind.Standard, Recipe = recipe.Select(r => new RecipeLine { StockItemId = item[r.Code], Qty = r.Qty, WastePercent = cat < 4 ? 5 : 0 }).ToList() });
        M(0, "Gỏi cuốn tôm thịt", "Fresh spring rolls", 95_000, "Bốn cuốn, chấm tương đậu", "Four rolls with peanut sauce", ("TOM", .08m), ("HEO", .06m), ("RAU", .1m)); M(0, "Salad trái cây tươi", "Fresh fruit salad", 110_000, "Trái cây theo mùa, sốt chanh dây", "Seasonal fruit with passion fruit dressing", ("TRAICAY", .3m), ("RAU", .1m)); M(0, "Mực chiên giòn", "Crispy squid", 165_000, "Kèm sốt tiêu chanh", "With lime and pepper dip", ("MUC", .2m), ("DAU", .1m));
        M(1, "Cá mú hấp gừng", "Steamed grouper with ginger", 420_000, "Phần hai người", "Serves two", ("CA", .6m), ("GIAVI", .03m), ("RAU", .1m)); M(1, "Tôm nướng muối ớt", "Grilled prawns with chilli salt", 320_000, "Tám con", "Eight prawns", ("TOM", .4m), ("GIAVI", .03m)); M(1, "Bò lúc lắc", "Shaking beef", 285_000, "Kèm khoai tây và salad", "With potatoes and salad", ("BO", .25m), ("RAU", .15m), ("DAU", .05m)); M(1, "Cơm gà lá chanh", "Chicken rice with lime leaf", 165_000, "Gà ta nướng, cơm nấu nước dùng", "Grilled free-range chicken, rice cooked in broth", ("GA", .25m), ("GAO", .15m)); M(1, "Cơm chiên hải sản", "Seafood fried rice", 175_000, "Tôm, mực, trứng", "Prawn, squid and egg", ("GAO", .18m), ("TOM", .08m), ("MUC", .08m));
        M(2, "Pizza phô mai cà chua", "Margherita pizza", 220_000, "Đế mỏng, nướng củi", "Thin crust, wood-fired", ("BANHMI", .22m), ("PHOMAI", .15m), ("CACHUA", .12m)); M(2, "Mì Ý hải sản", "Seafood spaghetti", 235_000, "Sốt cà chua tươi", "Fresh tomato sauce", ("MI", .14m), ("TOM", .08m), ("MUC", .08m), ("CACHUA", .15m));
        M(3, "Đĩa trái cây", "Fruit platter", 120_000, "Bốn loại theo mùa", "Four seasonal fruits", ("TRAICAY", .5m)); M(3, "Kem dừa", "Coconut ice cream", 85_000, "Trong trái dừa", "Served in the shell", ("DUA", 1), ("SUA", .1m));
        M(4, "Cà phê sữa đá", "Iced milk coffee", 65_000, "", "", ("CAPHE", .02m), ("SUA", .05m)); M(4, "Dừa tươi", "Fresh coconut", 70_000, "", "", ("DUA", 1)); M(4, "Nước ép theo mùa", "Seasonal juice", 80_000, "", "", ("TRAICAY", .35m)); M(4, "Nước suối", "Still water", 30_000, "", "", ("NUOC", 1)); M(4, "Nước ngọt", "Soft drink", 40_000, "", "", ("NGOT", 1));
        M(5, "Bia lon", "Canned beer", 60_000, "", "", ("BIA", 1)); M(5, "Rượu vang đỏ, chai", "Red wine, bottle", 890_000, "", "", ("VANG", 1));

        // ---------- Dịch vụ, sự kiện ----------
        foreach (var n in new[] { "Hoa", "Nga", "Tâm" }) db.Resources.Add(new ServiceResource { Kind = "Kỹ thuật viên", Name = n });
        for (var n = 1; n <= 3; n++) db.Resources.Add(new ServiceResource { Kind = "Giường spa", Name = $"Giường {n}" });
        db.Resources.Add(new ServiceResource { Kind = "Xe 7 chỗ", Name = "Xe 01" });
        void S(ServiceKind k, string name, string en, decimal price, decimal child, int min, int cap, int step, int open, int close, string d, string dEn, params string[] needs) => db.Services.Add(new ServiceItem { Kind = k, Name = name, NameEn = en, Price = price, ChildPrice = child, Minutes = min, Capacity = cap, Step = step, Open = new(open, 0), Close = new(close, 0), Description = d, DescriptionEn = dEn, Needs = [.. needs] });
        S(ServiceKind.Spa, "Massage toàn thân", "Full body massage", 750_000, 750_000, 60, 0, 30, 9, 21, "Dầu dừa ép lạnh, lực vừa", "Cold-pressed coconut oil, medium pressure", "Kỹ thuật viên", "Giường spa"); S(ServiceKind.Spa, "Ngâm chân thảo dược", "Herbal foot bath", 350_000, 350_000, 45, 0, 30, 9, 21, "Gừng, sả, muối hầm", "Ginger, lemongrass and salt", "Kỹ thuật viên"); S(ServiceKind.Pool, "Vé hồ bơi trong ngày", "Pool day pass", 200_000, 100_000, 600, 40, 0, 7, 19, "Dành cho khách không lưu trú, kèm khăn", "For non-resident guests, towel included");
        if (i == 0) { S(ServiceKind.Tour, "Câu cá và lặn ngắm san hô", "Fishing and snorkelling", 650_000, 400_000, 240, 16, 0, 8, 13, "Bốn giờ, kèm bữa trưa trên tàu", "Four hours, lunch on board"); }
        if (i == 1) { S(ServiceKind.Tour, "Đi bộ rừng thông lúc bình minh", "Sunrise pine forest walk", 280_000, 150_000, 150, 12, 0, 5, 8, "Có người dẫn đường và cà phê nóng", "With a guide and hot coffee"); }
        if (i == 2) { S(ServiceKind.Tour, "Học lướt ván diều", "Kite surfing lesson", 1_800_000, 1_800_000, 120, 4, 150, 8, 17, "Hai giờ, thầy kèm nhóm nhỏ", "Two hours in a small group"); }
        S(ServiceKind.Transport, "Xe đón sân bay", "Airport transfer", 180_000, 0, 60, 7, 60, 5, 23, "Tính theo người", "Price per person", "Xe 7 chỗ");
        S(ServiceKind.Laundry, "Giặt ủi theo túi", "Laundry, per bag", 150_000, 0, 30, 0, 60, 8, 18, "Trả trong ngày nếu gửi trước 10 giờ", "Same day if sent before 10 am");
        db.Venues.AddRange(i == 1 ? [new Venue { Name = "Phòng họp Thông", NameEn = "Pine Meeting Room", Area = 90, Theatre = 80, Classroom = 45, Banquet = 50, HalfDay = 6_000_000, FullDay = 10_000_000 }] : [new Venue { Name = "Sảnh Hải Đăng", NameEn = "Lighthouse Hall", Area = 320, Theatre = 300, Classroom = 160, Banquet = 220, HalfDay = 18_000_000, FullDay = 30_000_000 }, new Venue { Name = "Bãi cỏ ven biển", NameEn = "Seaside Lawn", Area = 600, Theatre = 200, Banquet = 180, HalfDay = 15_000_000, FullDay = 25_000_000 }]);
        await db.SaveChangesAsync();
        _types = await db.RoomTypes.AsNoTracking().OrderBy(t => t.SortOrder).ToListAsync(); _plans = await db.RatePlans.AsNoTracking().OrderBy(x => x.SortOrder).ToListAsync(); _channels = await db.Channels.AsNoTracking().ToListAsync(); _outlets = await db.Outlets.AsNoTracking().Include(o => o.Tables).ToListAsync(); _menu = await db.MenuItems.AsNoTracking().ToListAsync(); _services = await db.Services.AsNoTracking().ToListAsync();
    }

    // ---------- Diễn lại từng ngày ----------
    private static void At(DateOnly d, int h, int m = 0) => Clock.Freeze(d.At(new(h, m)));
    private async Task Try(Func<Task> act) { try { await _ops.Run(act); } catch (AppError) { /* hết phòng, kín giờ: bỏ qua như ngoài đời */ } db.ChangeTracker.Clear(); }
    /// <summary>Như Try nhưng bỏ qua mọi lỗi, ghi cảnh báo: phần dữ liệu thêm không được làm hỏng phần chính.</summary>
    private async Task Safe(Func<Task> act) { try { await _ops.Run(act); } catch (Exception ex) { log.LogWarning("Bỏ qua một phần dữ liệu mẫu: {Message}", ex.InnerException?.Message ?? ex.Message); } db.ChangeTracker.Clear(); }

    private async Task Reserve(DateOnly arrival, DateOnly booked)
    {
        var pick = _r.NextDouble();
        var channel = _channels.First(c => pick < .30 ? c.Name == "OTA A" : pick < .45 ? c.Name == "OTA B" : pick < .55 ? c.Kind == ChannelKind.Agent : pick < .62 ? c.Kind == ChannelKind.Corporate : c.Kind == ChannelKind.Direct);
        var type = _r.NextDouble() is var x && x < .5 ? _types[0] : x < .85 || _types.Count == 2 ? _types[1] : _types[2];
        await Try(async () =>
        {
            var res = await _ops.Book(new BookReq(arrival, arrival.AddDays(One([1, 2, 2, 2, 3, 3, 4])), Someone(), [new RoomWant(type.Id, One(_plans).Id, _r.Next(1, 3), Chance(.2) ? 1 : 0)], channel.Id, ArrivalTime: One(["", "14:00", "15:30", "18:00"])));
            if (channel.Kind == ChannelKind.Direct && res.DepositDue > 0) { var folio = res.Folios[0]; await _ops.Pay(folio, new(PayMethod.Transfer, res.DepositDue, "CK cọc", null, PayKind.Deposit)); }
        });
    }
    private async Task Arrive(DateOnly d, int? most = null)
    {
        var list = await db.Stays.AsNoTracking().Where(s => s.Status == StayStatus.Booked && s.Arrival <= d && s.Reservation!.Status != ResStatus.Hold).OrderBy(s => s.Id).Select(s => new { s.Id, s.ReservationId, s.RoomTypeId }).ToListAsync();
        foreach (var s in list.Take(most ?? 999))
            await Try(async () =>
            {
                var r = await _ops.Load(s.ReservationId);
                var stay = r.Stays.First(x => x.Id == s.Id);
                if (stay.RoomId is null)
                {
                    var room = await db.Rooms.Where(x => x.RoomTypeId == s.RoomTypeId && (x.Hk == HkStatus.Clean || x.Hk == HkStatus.Inspected) && !db.Blocks.Any(b => b.RoomId == x.Id && b.ReleasedAt == null && b.From < stay.Departure && b.To > stay.Arrival) && !db.Stays.Any(o => o.RoomId == x.Id && (o.Status == StayStatus.Booked || o.Status == StayStatus.InHouse) && o.Arrival < stay.Departure && o.Departure > stay.Arrival)).OrderBy(x => x.Number).FirstOrDefaultAsync();
                    if (room is null) return;
                    await _ops.Assign(stay, room.Id);
                    await db.SaveChangesAsync();
                }
                await _ops.CheckIn(r, s.Id);
            });
    }
    private async Task Clean()
    {
        foreach (var id in await db.HkTasks.AsNoTracking().Where(t => t.Status == HkTaskStatus.Open).Select(t => t.Id).ToListAsync())
        {
            As(One(["buong1", "buong2"]));
            await Try(async () => { var t = await _ops.StepHk(id, "start", null); t.UserId = _me.Id; });
            Clock.Freeze(Clock.UtcNow.AddMinutes(_r.Next(18, 40)));
            await Try(async () => { await _ops.StepHk(id, "done", null); });
            As("tobuong");
            await Try(async () => { await _ops.StepHk(id, "pass", null); });
            Clock.Freeze(Clock.UtcNow.AddMinutes(-20));
        }
    }
    private async Task Eat(DateOnly d, int count, bool leaveOpen = false)
    {
        var guests = await db.Stays.AsNoTracking().Where(s => s.Status == StayStatus.InHouse).Select(s => s.Id).ToListAsync();
        for (var n = 0; n < count; n++)
        {
            var outlet = _outlets[Chance(.7) ? 0 : 1];
            As("phucvu");
            var id = 0;
            await Try(async () =>
            {
                var food = _menu.Where(m => m.Station == Station.Kitchen).ToList(); var drink = _menu.Where(m => m.Station == Station.Bar).ToList();
                var pax = _r.Next(1, 5);
                var dishes = Enumerable.Range(0, outlet.Kind == OutletKind.Restaurant ? pax : 0).Select(_ => new DishReq(One(food).Id)).Concat(Enumerable.Range(0, pax).Select(_ => new DishReq(One(drink).Id))).ToList();
                var tables = outlet.Tables.Skip(leaveOpen ? n * 2 : 0).ToList();
                var o = await _ops.OpenOrder(new OrderReq(outlet.Id, OrderKind.DineIn, tables[n % tables.Count].Id, null, pax, null, dishes, true));
                await db.SaveChangesAsync();
                id = o.Id;
                if (leaveOpen) foreach (var l in o.Lines.Take(n)) l.Status = One([DishStatus.Cooking, DishStatus.Ready, DishStatus.Served]);
            });
            if (leaveOpen || id == 0) continue;
            As("thungan");
            await Try(async () => { await _ops.CloseOrder(await _ops.LoadOrder(id), guests.Count > 0 && Chance(.55) ? new SettleReq(One(guests)) : new SettleReq(Method: One([PayMethod.Cash, PayMethod.Card, PayMethod.Transfer]))); });
        }
    }
    private async Task Treat(DateOnly d, int count, bool finish)
    {
        var guests = await db.Stays.AsNoTracking().Where(s => s.Status == StayStatus.InHouse && s.Departure > d).Select(s => s.Id).ToListAsync();
        for (var n = 0; n < count && guests.Count > 0; n++)
        {
            As("spa");
            var s = One(_services.Where(x => x.Kind is not (ServiceKind.Pool or ServiceKind.Transport)).ToList()); var stay = One(guests); var id = 0;
            var time = s.Step == 0 ? s.Open : s.Open.AddMinutes(s.Step * _r.Next(0, 8));
            await Try(async () => { var b = await _ops.BookService(new ServiceReq(s.Id, d.At(time), 1, 0, stay)); await db.SaveChangesAsync(); id = b.Id; });
            if (finish && id != 0) await Try(async () => { await _ops.FinishService(id, new SettleReq(stay)); });
        }
    }

    private async Task Live(int i, string desk, DateOnly start, int days)
    {
        var rooms = await db.Rooms.CountAsync();
        var perDay = Math.Max(2, (int)(rooms * .26));
        var today = Clock.Today;
        At(start.AddDays(-1), 9); As("sale");
        for (var k = 0; k < 6; k++) for (var n = 0; n < perDay; n++) await Reserve(start.AddDays(k), start);
        for (var d = start; d < today; d = d.AddDays(1))
        {
            At(d, 7, 30); As(desk);
            await Try(async () => { db.Shifts.Add(new CashShift { Code = await _ops.Number("CA"), UserId = _me.Id!.Value, OpenedAt = Clock.UtcNow, Opening = 3_000_000 }); });
            As("thungan");
            await Try(async () => { db.Shifts.Add(new CashShift { Code = await _ops.Number("CA"), UserId = _me.Id!.Value, OpenedAt = Clock.UtcNow, Opening = 2_000_000 }); });
            At(d, 9); As("buong1");
            var bar = await db.StockItems.AsNoTracking().Where(x => x.MinibarPrice > 0).Select(x => x.Id).ToListAsync();
            foreach (var room in await db.Stays.AsNoTracking().Where(s => s.Status == StayStatus.InHouse).Select(s => s.RoomId!.Value).ToListAsync())
                if (Chance(.2)) await Try(async () => { await _ops.Minibar(room, [new(One(bar), _r.Next(1, 3))]); });
            At(d, 11); As(desk);
            foreach (var s in await db.Stays.AsNoTracking().Where(s => s.Status == StayStatus.InHouse && s.Departure <= d).Select(s => new { s.Id, s.ReservationId, s.Reservation!.PartnerId }).ToListAsync())
                await Try(async () =>
                {
                    var r = await _ops.Load(s.ReservationId);
                    foreach (var f in r.Folios) if (f.Balance() is > 0 and var due) await _ops.Pay(f, s.PartnerId is { } partner ? new(PayMethod.CityLedger, due, null, partner) : new(One([PayMethod.Card, PayMethod.Card, PayMethod.Transfer, PayMethod.Cash]), due)); else if (f.Balance() < 0) await _ops.Pay(f, new(PayMethod.Transfer, -f.Balance(), "Hoàn cọc thừa", null, PayKind.Refund));
                    await _ops.CheckOut(r, s.Id);
                    if (Chance(.5)) db.Feedbacks.Add(new Feedback { StayId = s.Id, Room = _r.Next(3, 6), Service = _r.Next(4, 6), Food = _r.Next(3, 6), At = Clock.UtcNow, Comment = One(["Phòng sạch, nhân viên nhớ tên từng khách.", "Bữa sáng nhiều món, cà phê ngon.", "Yên tĩnh, ngủ rất ngon. Sẽ quay lại.", "Nhận phòng nhanh, xe đón đúng giờ.", "Nước nóng hơi yếu vào buổi tối.", ""]) });
                });
            At(d, 11, 40); await Clean();
            At(d, 12, 30); await Eat(d, _r.Next(2, 5));
            At(d, 15); As(desk); await Arrive(d);
            At(d, 16); await Treat(d, _r.Next(1, 3), true);
            At(d, 19); await Eat(d, _r.Next(3, 7));
            As("sale");
            for (var n = 0; n < perDay; n++) await Reserve(d.AddDays(Chance(.75) ? 6 : _r.Next(7, 40)), d);
            At(d, 22);
            foreach (var who in new[] { desk, "thungan" })
            {
                As(who);
                await Try(async () => { var x = await db.Shifts.FirstAsync(s => s.UserId == _me.Id && s.ClosedAt == null); x.Expected = x.Opening + await db.Payments.Where(p => p.ShiftId == x.Id && p.VoidedAt == null).SumAsync(p => p.Amount); (x.Counted, x.ClosedAt) = (x.Expected, Clock.UtcNow); });
            }
            As(desk);
            if ((d.DayNumber - start.DayNumber) % 6 == 5) await Restock(d);
            At(d, 23, 30); As(desk);
            await _ops.Run(async () => { await _ops.CloseDay(); });
            db.ChangeTracker.Clear();
        }
        Clock.Freeze(null);
        await Now(i, desk, today);
    }
    private async Task Restock(DateOnly d)
    {
        As("quanly");
        var wh = await db.Warehouses.AsNoTracking().ToDictionaryAsync(w => w.Code, w => w.Id);
        var fresh = await db.Balances.AsNoTracking().Where(b => b.WarehouseId == wh["BEP"]).Select(b => new { b.ItemId, b.AvgCost }).ToListAsync();
        await Try(async () =>
        {
            var p = new Purchase { Code = await _ops.Number("DM"), SupplierId = _partners.First(x => x.Kind == PartnerKind.Supplier).Id, WarehouseId = wh["BEP"], Date = d, UserId = _u["kho"].Id, Status = PurchaseStatus.Approved, ApprovedBy = _me.Name, Lines = fresh.Select(f => new PurchaseLine { ItemId = f.ItemId, Qty = 15, Price = (f.AvgCost * (decimal)(.95 + _r.NextDouble() * .1)).Whole() }).ToList() };
            db.Purchases.Add(p);
            await db.SaveChangesAsync();
            await _ops.Receive(p.Id, p.Lines.Select(l => new QtyReq(l.ItemId, l.Qty)).ToList());
        });
    }

    /// <summary>Tình trạng lúc mở phần mềm: có khách chờ nhận, bàn đang ăn, việc đang treo.</summary>
    private async Task Now(int i, string desk, DateOnly today)
    {
        As("tobuong");
        var open = await db.HkTasks.AsNoTracking().Where(t => t.Status == HkTaskStatus.Open).OrderBy(t => t.Id).Select(t => t.Id).ToListAsync();
        for (var k = 0; k < open.Count; k++) { var (id, n) = (open[k], k); await Try(async () => { var t = await db.HkTasks.Include(x => x.Room).FirstAsync(x => x.Id == id); t.UserId = _u[n % 2 == 0 ? "buong1" : "buong2"].Id; if (n % 3 == 0) { (t.Status, t.StartedAt, t.DoneAt, t.Room!.Hk) = (HkTaskStatus.Done, Clock.UtcNow.AddMinutes(-50), Clock.UtcNow.AddMinutes(-20), HkStatus.Clean); } else if (n % 3 == 1 && n < 6) (t.Status, t.StartedAt, t.Room!.Hk) = (HkTaskStatus.Doing, Clock.UtcNow.AddMinutes(-12), HkStatus.Cleaning); }); }
        As(desk); await Arrive(today, 3);
        await Eat(today, 3, true);
        await Treat(today.AddDays(1), 4, false);
        var stays = await db.Stays.AsNoTracking().Where(s => s.Status == StayStatus.InHouse && s.Departure > today).Select(s => new { s.Id, s.RoomId }).Take(6).ToListAsync();
        if (stays.Count > 3)
            await Try(() =>
            {
                db.Requests.AddRange(new GuestRequest { StayId = stays[0].Id, Kind = "Thêm khăn", Text = "Cho xin thêm hai khăn tắm.", At = Clock.UtcNow.AddMinutes(-14) }, new GuestRequest { StayId = stays[1].Id, Kind = "Báo thức", Text = "Gọi dậy lúc 5:30 sáng mai.", At = Clock.UtcNow.AddMinutes(-40) });
                return Task.CompletedTask;
            });
        As("buong1");
        await Try(async () =>
        {
            db.Tickets.AddRange(new Ticket { Code = await _ops.Number("SC"), RoomId = stays.Count > 2 ? stays[2].RoomId : null, Place = "Phòng tắm", Title = "Vòi sen rỉ nước", Text = "Nước nhỏ liên tục khi đã khóa.", ReporterId = _me.Id, At = Clock.UtcNow.AddHours(-2) }, new Ticket { Code = await _ops.Number("SC"), Place = "Hành lang", Title = "Đèn hành lang chập chờn", Priority = TicketPriority.High, ReporterId = _me.Id, At = Clock.UtcNow.AddHours(-5), Status = TicketStatus.Doing, StartedAt = Clock.UtcNow.AddHours(-1), UserId = _u["kythuat"].Id });
            db.LostItems.Add(new LostItem { Code = await _ops.Number("TL"), Name = "Kính râm gọng đen", Place = "Ghế hồ bơi", Storage = "Tủ lễ tân", FoundAt = Clock.UtcNow.AddDays(-1), FoundBy = _me.Name });
        });
        // Đơn website đang giữ chỗ, một đơn khách đã báo chuyển khoản.
        _me.User = new User();
        for (var k = 0; k < 2; k++)
        {
            var claimed = k == 0;
            await Try(async () => { var r = await _ops.Book(new BookReq(today.AddDays(9 + k), today.AddDays(11 + k), Someone(), [new RoomWant(_types[0].Id, _plans[1].Id, 2)], Hold: true), true); if (claimed) (r.ClaimedAt, r.HoldUntil) = (Clock.UtcNow.AddMinutes(-25), null); else r.HoldUntil = Clock.UtcNow.AddHours(3); });
        }
        As("sale");
        await Try(async () => { await _ops.Book(new BookReq(today.AddDays(16), today.AddDays(18), Someone(), Enumerable.Range(0, 5).Select(_ => new RoomWant(_types[0].Id, _plans[1].Id, 2)).ToList(), _channels.First(c => c.Kind == ChannelKind.Agent).Id, GroupName: "Đoàn Sao Biển 10 khách")); });
        var venue = await db.Venues.AsNoTracking().OrderBy(v => v.Id).FirstAsync();
        await Try(async () =>
        {
            var e = new Event { Code = await _ops.Number("SK"), Name = i == 1 ? "Hội thảo khách hàng Bình Minh" : "Tiệc cưới Hải và Trang", Kind = i == 1 ? EventKind.Conference : EventKind.Wedding, VenueId = venue.Id, Start = today.AddDays(5).At(new(16, 0)), End = today.AddDays(5).At(new(22, 0)), Guests = i == 1 ? 45 : 150, Setup = i == 1 ? "Lớp học" : "Bàn tròn 10 khách", Customer = "Trần Quang Hải", Phone = "0900000020", CreatedAt = Clock.UtcNow, KitchenNote = "Hai bàn ăn chay. Phục vụ món chính lúc 18:30.", BanquetNote = "Khăn trải bàn trắng, hoa tươi màu nhạt.", TechNote = "Hai micro không dây, màn chiếu, đèn sân khấu.", Timeline = "16:00 Đón khách\n17:30 Khai tiệc\n21:30 Kết thúc",
                Lines = [new EventLine { Group = "Sảnh", Text = $"{venue.Name}, nửa ngày", Qty = 1, Price = venue.HalfDay }, new EventLine { Group = "Thực đơn", Text = "Thực đơn sáu món", Qty = i == 1 ? 45 : 150, Price = 480_000 }, new EventLine { Group = "Đồ uống", Text = "Bia và nước ngọt, tính theo khách", Qty = i == 1 ? 45 : 150, Price = 90_000, Tax = TaxKind.Alcohol }, new EventLine { Group = "Trang trí", Text = "Sân khấu, hoa tươi", Qty = 1, Price = 12_000_000 }] };
            db.Events.Add(e);
            await _ops.StepEvent(e, EventStatus.Tentative);
            await db.SaveChangesAsync();
            if (i == 0) { await _ops.StepEvent(e, EventStatus.Confirmed); await _ops.Pay(e.Folios[0], new(PayMethod.Transfer, 30_000_000, "Cọc lần 1", null, PayKind.Deposit)); }
            db.TableBookings.Add(new TableBooking { Code = Ops.Code(), OutletId = _outlets[0].Id, Name = "Lê Minh Phương", Phone = "0900000021", At = today.AddDays(1).At(new(19, 0)), Covers = 6, Note = "Bàn ngoài sân" });
        });
        As("kho");
        var bep = await db.Warehouses.Where(w => w.Code == "BEP").Select(w => w.Id).FirstAsync(); var ca = await db.StockItems.Where(x => x.Code == "CA").Select(x => x.Id).FirstAsync();
        await Try(async () => { db.Purchases.Add(new Purchase { Code = await _ops.Number("DM"), SupplierId = _partners.First(x => x.Kind == PartnerKind.Supplier).Id, WarehouseId = bep, Date = today, Expected = today.AddDays(1), UserId = _me.Id, Status = PurchaseStatus.Pending, Note = "Hải sản cho tiệc cuối tuần", Lines = [new PurchaseLine { ItemId = ca, Qty = 80, Price = 325_000 }] }); });
        try { await Extras(desk, today); } catch (Exception ex) { log.LogWarning(ex, "Chưa tạo đủ phần dữ liệu mẫu bổ sung."); db.ChangeTracker.Clear(); }
    }

    /// <summary>Những nghiệp vụ ít gặp hơn, để mọi màn hình đều có dữ liệu xem thử: hủy, không đến, khách đi cùng, ăn sáng, khóa phòng, thu nợ, kho, đánh giá đã trả lời.</summary>
    /// <summary>
    /// Bổ sung phần dữ liệu mẫu mới cho CSDL mẫu tạo từ bản trước: chạy một lần, chỉ khi có đủ các tài khoản mẫu.
    /// Ghi dấu trong Settings để không chạy lại.
    /// </summary>
    public async Task Supplement()
    {
        if (await db.Settings.AnyAsync(s => s.Key == "DemoExtras")) return;
        string[] desks = ["letan", "letan2", "letan3"], need = [.. desks, "quanly", "ketoan", "kho", "kythuat", "buong1", "buong2"];
        _u = await db.Users.Where(u => need.Contains(u.UserName)).ToDictionaryAsync(u => u.UserName);
        if (_u.Count < need.Length) return; // không phải CSDL mẫu
        _partners = await db.Partners.AsNoTracking().ToListAsync();
        _phone = 7000; // tránh trùng số điện thoại khách mẫu cũ
        var props = await db.Properties.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Id).ToListAsync();
        for (var i = 0; i < props.Count; i++)
        {
            db.ChangeTracker.Clear();
            db.Prop = props[i].Id;
            _ops = new Ops(db, _me);
            var desk = desks.FirstOrDefault(d => _u[d].PropertyIds.Contains(props[i].Id)) ?? "quanly";
            try { await Extras(desk, Clock.Today); } catch (Exception ex) { log.LogWarning(ex, "Chưa bổ sung đủ dữ liệu mẫu cho {Name}.", props[i].Name); db.ChangeTracker.Clear(); }
            log.LogInformation("Đã bổ sung dữ liệu mẫu cho {Name}", props[i].Name);
        }
        db.ChangeTracker.Clear();
        db.Prop = 0;
        await DemoAccess.Run(db);
        db.Settings.Add(new Setting { Key = "DemoExtras", Value = "1" });
        await db.SaveChangesAsync();
    }

    private async Task Extras(string desk, DateOnly today)
    {
        // Hủy đơn có phí, khách không đến.
        As(desk);
        var future = await db.Reservations.AsNoTracking().Where(r => r.Status == ResStatus.Confirmed && r.Arrival > today.AddDays(2)).OrderBy(r => r.Id).Select(r => r.Id).Take(3).ToListAsync();
        foreach (var id in future) await Safe(async () => await _ops.Cancel(await _ops.Load(id), One(["Khách đổi lịch công tác", "Chuyến bay bị hủy", "Đặt trùng hai kênh"])));
        As("quanly");
        var late = await db.Reservations.AsNoTracking().Where(r => r.Status == ResStatus.Confirmed && r.Arrival <= today && r.Stays.All(s => s.Status == StayStatus.Booked)).OrderByDescending(r => r.Arrival).Select(r => r.Id).Take(1).ToListAsync();
        foreach (var id in late) await Safe(async () => await _ops.Cancel(await _ops.Load(id), "Khách không đến, không liên lạc được", false, true));

        // Khách đi cùng, ăn sáng của phòng đang ở.
        As(desk);
        var inHouse = await db.Stays.AsNoTracking().Where(s => s.Status == StayStatus.InHouse && s.Adults >= 2).OrderBy(s => s.Id).Select(s => new { s.Id, s.Adults }).Take(4).ToListAsync();
        foreach (var s in inHouse)
            await Safe(async () =>
            {
                var g = await _ops.SaveGuest(Someone());
                if (g.Id == 0 || !await db.StayGuests.AnyAsync(x => x.StayId == s.Id && x.GuestId == g.Id)) db.StayGuests.Add(new StayGuest { StayId = s.Id, Guest = g });
                db.Breakfasts.Add(new BreakfastLog { StayId = s.Id, Date = today, Pax = s.Adults, At = today.At(new(7, _r.Next(0, 50))) });
            });

        // Khóa một phòng để bảo trì, phiếu sửa đã xong có chi phí, đồ thất lạc đã trả.
        As("kythuat");
        var free = await db.Rooms.AsNoTracking().Where(r => r.IsActive && !db.Stays.Any(s => s.RoomId == r.Id && (s.Status == StayStatus.Booked || s.Status == StayStatus.InHouse) && s.Arrival < today.AddDays(4) && s.Departure > today)).OrderByDescending(r => r.Number).Select(r => r.Id).FirstOrDefaultAsync();
        if (free != 0) await Safe(async () =>
        {
            var t = db.Tickets.Add(new Ticket { Code = await _ops.Number("SC"), RoomId = free, Place = "Phòng ngủ", Title = "Thay máy lạnh", Text = "Máy lạnh chảy nước, cần thay dàn lạnh.", Priority = TicketPriority.High, ReporterId = _u["buong2"].Id, At = Clock.UtcNow.AddHours(-20), Status = TicketStatus.Doing, StartedAt = Clock.UtcNow.AddHours(-18), UserId = _me.Id }).Entity;
            await db.SaveChangesAsync();
            db.Blocks.Add(new RoomBlock { RoomId = free, From = today, To = today.AddDays(3), Reason = "Thay máy lạnh", TicketId = t.Id });
        });
        await Safe(async () =>
        {
            db.Tickets.Add(new Ticket { Code = await _ops.Number("SC"), Place = "Hồ bơi", Title = "Thay bóng đèn chiếu sáng hồ bơi", ReporterId = _u["buong1"].Id, At = Clock.UtcNow.AddDays(-3), Status = TicketStatus.Done, StartedAt = Clock.UtcNow.AddDays(-3).AddHours(1), DoneAt = Clock.UtcNow.AddDays(-3).AddHours(2), UserId = _me.Id, Result = "Đã thay hai bóng LED 50 W.", Cost = 640_000 });
            db.Tickets.Add(new Ticket { Code = await _ops.Number("SC"), Place = "Sảnh lễ tân", Title = "Máy in hóa đơn kẹt giấy", Priority = TicketPriority.Low, ReporterId = _u[desk].Id, At = Clock.UtcNow.AddDays(-6), Status = TicketStatus.Done, StartedAt = Clock.UtcNow.AddDays(-6).AddHours(2), DoneAt = Clock.UtcNow.AddDays(-6).AddHours(3), UserId = _me.Id, Result = "Vệ sinh đầu in, thay lô cuốn.", Cost = 250_000 });
            db.LostItems.Add(new LostItem { Code = await _ops.Number("TL"), Name = "Sạc điện thoại", Place = "Phòng đã trả", Storage = "Tủ lễ tân", FoundAt = Clock.UtcNow.AddDays(-4), FoundBy = "Lý Thị Hải", ReturnedAt = Clock.UtcNow.AddDays(-2), ReturnedTo = "Khách tự đến lấy, đã ký nhận" });
        });

        // Trả lời đánh giá, thu nợ đối tác, chuyển kho, hủy hàng, kiểm kê.
        As("quanly");
        foreach (var id in await db.Feedbacks.AsNoTracking().Where(f => f.Comment != "").OrderBy(f => f.Id).Select(f => f.Id).Take(3).ToListAsync())
            await Safe(async () => { (await db.Feedbacks.FirstAsync(f => f.Id == id)).Reply = "Cảm ơn anh chị đã góp ý. Khách sạn mong được đón anh chị lần sau."; });
        As("ketoan");
        foreach (var p in _partners.Where(p => p.Kind is PartnerKind.Ota or PartnerKind.Company))
            await Safe(async () => { var debt = await _ops.PartnerDebt(p.Id); if (debt > 1_000_000) db.PartnerReceipts.Add(new PartnerReceipt { PartnerId = p.Id, Date = today.AddDays(-1), Amount = (debt * 0.6m).Thousand(), Method = PayMethod.Transfer, Note = "Thanh toán theo bảng kê", UserId = _me.Id, At = Clock.UtcNow.AddDays(-1) }); });
        As("kho");
        var wh = await db.Warehouses.AsNoTracking().ToDictionaryAsync(w => w.Code, w => w.Id);
        var drinks = await db.Balances.AsNoTracking().Where(b => b.WarehouseId == wh["CHINH"] && b.Qty > 50 && b.Item!.Category == "Đồ uống").Select(b => b.ItemId).Take(3).ToListAsync();
        await Safe(async () => await _ops.Transfer(wh["CHINH"], wh["BAR"], drinks.Select(x => new QtyReq(x, 24)).ToList(), "Bổ sung quầy bar cuối tuần"));
        var veg = await db.Balances.AsNoTracking().Where(b => b.WarehouseId == wh["BEP"] && b.Qty > 5 && b.Item!.Category == "Rau quả").Select(b => b.ItemId).Take(2).ToListAsync();
        await Safe(async () => await _ops.Take(wh["BEP"], MoveKind.Waste, veg.Select(x => new QtyReq(x, 2)).ToList(), "Rau dập, hư sau mưa"));
        var count = await db.Balances.AsNoTracking().Where(b => b.WarehouseId == wh["MINI"]).Select(b => new { b.ItemId, b.Qty }).Take(4).ToListAsync();
        await Safe(async () => await _ops.CountStock(wh["MINI"], count.Select((x, k) => new QtyReq(x.ItemId, k == 0 ? Math.Max(0, x.Qty - 2) : x.Qty)).ToList(), "Kiểm kê minibar cuối tháng"));
    }
}

/// <summary>Phân quyền mẫu, chạy sau khi đã có nhóm hệ thống: hai nhóm tự tạo, một người có quyền riêng, một người bị cấm một quyền.</summary>
public static class DemoAccess
{
    public static async Task Run(ResortDb db)
    {
        if (await db.PermGroups.AnyAsync(g => g.Role == null)) return;
        var desk = await db.PermGroups.FirstAsync(g => g.Role == Role.FrontDesk);
        var lead = db.PermGroups.Add(new PermGroup { Name = "Trưởng ca lễ tân", Description = "Lễ tân cộng thêm quyền miễn phí hủy, hủy phiếu thu, xem báo cáo và nhật ký", Grants = [.. desk.Grants.Union(["booking.waive", "billing.voidPay", "billing.voidClosed", "report.view", "audit.view", "dynreport.view"]).Order()] }).Entity;
        var audit = db.PermGroups.Add(new PermGroup { Name = "Kiểm soát nội bộ", Description = "Chỉ xem: mọi màn hình, báo cáo, nhật ký thao tác; không sửa được gì", Grants = [.. Perms.ByKey.Keys.Where(k => k.EndsWith(".view") || k is "booking.view" or "partner.ledger" or "billing.payments" or "shift.all" or "today.money").Where(k => !k.StartsWith("perm.")).Order()] }).Entity;
        await db.SaveChangesAsync();
        var users = await db.Users.ToDictionaryAsync(u => u.UserName);
        if (users.TryGetValue("letan", out var a)) a.GroupIds = [lead.Id];
        if (users.TryGetValue("ketoan", out var k)) k.GroupIds = [.. k.GroupIds, audit.Id];
        if (users.TryGetValue("sale", out var s)) s.Grants = ["report.view", "dynreport.view"];
        if (users.TryGetValue("letan3", out var c)) c.Denies = ["billing.voidLine"];
        // Lịch sử đăng nhập vài ngày gần đây.
        var r = new Random(7);
        foreach (var u in users.Values.Where(u => u.UserName != "admin"))
            for (var d = 1; d <= 3; d++)
                db.Audit.Add(new AuditLog { PropertyId = u.PropertyIds.FirstOrDefault(), UserId = u.Id, At = Clock.UtcNow.AddDays(-d).AddHours(-r.Next(0, 8)).AddMinutes(-r.Next(0, 60)), Module = "auth", Kind = "Đăng nhập", Path = "/api/auth/login", Ip = $"192.168.1.{r.Next(10, 90)}", Action = "Đăng nhập", Detail = u.UserName });
        db.Audit.Add(new AuditLog { PropertyId = users["letan2"].PropertyIds.First(), UserId = users["letan2"].Id, At = Clock.UtcNow.AddHours(-3), Module = "billing", Kind = "Từ chối", Path = "POST /api/payments/0/void", Ip = "192.168.1.23", Action = "Bị từ chối: Hóa đơn: hủy phiếu thu, chi", Detail = "" });
        await db.SaveChangesAsync();
    }
}
