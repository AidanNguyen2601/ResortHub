using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public record HkAssignReq(List<int> TaskIds, int? UserId);
public record HkAddReq(int RoomId, HkKind Kind, int? UserId, string? Note, bool Urgent = false);
public record LostReq(string Name, string Place, string? Storage);
public record TicketReq(string Title, string? Text, int? RoomId, string? Place, TicketPriority Priority = TicketPriority.Normal);
public record TicketStepReq(TicketStatus Status, string? Result = null, decimal? Cost = null, int? UserId = null);

/// <summary>Buồng phòng, minibar, đồ thất lạc, kỹ thuật.</summary>
public static class Care
{
    public static void Map(RouteGroupBuilder api)
    {
        var g = api.MapGroup("/hk").Needs("hk.view");
        g.MapGet("/tasks", async (ResortDb db, Me me, bool? mine, bool? all) =>
        {
            var today = await db.Properties.Where(p => p.Id == db.Prop).Select(p => p.BusinessDate).FirstAsync();
            return await db.HkTasks.Where(t => (t.Status == HkTaskStatus.Open || t.Status == HkTaskStatus.Doing || t.Date >= today || all == true && t.Date > today.AddDays(-7)) && (mine != true || t.UserId == me.Id || t.UserId == null)).OrderByDescending(t => t.Urgent).ThenBy(t => t.Room!.Number).Select(t => new
            {
                t.Id, t.RoomId, Room = t.Room!.Number, t.Room.Zone, Type = t.Room.RoomType!.Name, t.Room.Hk, t.Date, t.Kind, t.Status, t.Urgent, t.UserId, User = t.User!.FullName, t.StartedAt, t.DoneAt, t.InspectedBy, t.Note,
                Arrival = db.Stays.Any(s => s.RoomId == t.RoomId && s.Status == StayStatus.Booked && s.Arrival == today), Occupied = db.Stays.Any(s => s.RoomId == t.RoomId && s.Status == StayStatus.InHouse)
            }).ToListAsync();
        });
        g.MapPost("/tasks", (HkAddReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(!await ops.Db.Rooms.AnyAsync(x => x.Id == r.RoomId), "Phòng không tồn tại.");
            await ops.AddHk(r.RoomId, r.Kind, r.UserId, r.Note.Cut(300), r.Urgent);
        })).Needs("hk.add");
        g.MapPost("/assign", (HkAssignReq r, Ops ops) => ops.Run(async () => { foreach (var t in await ops.Db.HkTasks.Where(t => r.TaskIds.Contains(t.Id) && t.Status == HkTaskStatus.Open).ToListAsync()) t.UserId = r.UserId; })).Needs("hk.assign");
        g.MapPost("/tasks/{id:int}/{step}", (int id, string step, string? note, Ops ops) => ops.Run(async () => { await ops.StepHk(id, step, note); }));
        g.MapGet("/minibar", async (ResortDb db) => await db.StockItems.Where(i => i.MinibarPrice > 0 && i.IsActive).OrderBy(i => i.Name).Select(i => new { i.Id, i.Name, i.Unit, Price = i.MinibarPrice }).ToListAsync());
        g.MapPost("/minibar/{roomId:int}", (int roomId, List<QtyReq> lines, Ops ops) => ops.Run(async () => new { total = await ops.Minibar(roomId, lines) }));

        var l = api.MapGroup("/lost");
        l.MapGet("/", async (ResortDb db, string? q, int? page, int? size) => await db.LostItems.Where(x => q == null || EF.Functions.ILike(x.Name + " " + x.Place + " " + x.Code, $"%{q}%")).OrderBy(x => x.ReturnedAt != null).ThenByDescending(x => x.Id).Paged(page ?? 1, size));
        l.MapPost("/", (LostReq r, Ops ops) => ops.Run(async () => { ops.Db.LostItems.Add(new LostItem { Code = await ops.Number("TL"), Name = r.Name.Need("tên đồ vật"), Place = r.Place.Need("nơi nhặt được"), Storage = r.Storage.Cut(100), FoundAt = Clock.UtcNow, FoundBy = ops.Me.Name }); }));
        l.MapPost("/{id:int}/return", (int id, ReasonReq r, Ops ops) => ops.Run(async () => { var x = await ops.Db.LostItems.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Đồ thất lạc"); AppError.If(x.ReturnedAt != null, "Đã trả lại rồi."); (x.ReturnedAt, x.ReturnedTo) = (Clock.UtcNow, r.Reason.Need("tên người nhận")); })).Needs("lost.return");

        var t = api.MapGroup("/tickets");
        t.MapGet("/", async (ResortDb db, Me me, bool? open, bool? mine, int? page, int? size) => await db.Tickets.Where(x => (open != true || x.Status == TicketStatus.Open || x.Status == TicketStatus.Doing) && (mine != true || x.UserId == me.Id || x.UserId == null)).OrderBy(x => x.Status == TicketStatus.Done || x.Status == TicketStatus.Cancelled).ThenByDescending(x => x.Priority == TicketPriority.High).ThenByDescending(x => x.Id).Select(x => new { x.Id, x.Code, x.RoomId, Room = x.Room!.Number, x.Place, x.Title, x.Text, x.Priority, x.Status, Reporter = x.Reporter!.FullName, x.UserId, User = x.User!.FullName, x.At, x.StartedAt, x.DoneAt, x.Result, x.Cost, Blocked = db.Blocks.Any(b => b.TicketId == x.Id && b.ReleasedAt == null) }).Paged(page ?? 1, size));
        t.MapPost("/", (TicketReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(r.RoomId is null && string.IsNullOrWhiteSpace(r.Place), "Chọn phòng hoặc ghi khu vực.");
            var x = new Ticket { Code = await ops.Number("SC"), Title = r.Title.Need("nội dung hỏng"), Text = r.Text.Cut(2000), RoomId = r.RoomId, Place = r.Place.Cut(200), Priority = r.Priority, ReporterId = ops.Me.Id, At = Clock.UtcNow };
            ops.Db.Tickets.Add(x);
            await ops.Db.SaveChangesAsync();
            return new { x.Id, x.Code };
        }));
        t.MapPost("/{id:int}/status", (int id, TicketStepReq r, Ops ops) => ops.Run(async () =>
        {
            var x = await ops.Db.Tickets.Include(x => x.Room).FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Phiếu sửa chữa");
            AppError.If(x.Status is TicketStatus.Done or TicketStatus.Cancelled, "Phiếu đã đóng.");
            if (r.UserId is not null) { AppError.If(!ops.Me.Can("ticket.work"), "Chỉ quản lý hoặc kỹ thuật được giao việc."); x.UserId = r.UserId; }
            if (r.Status == TicketStatus.Doing && x.Status == TicketStatus.Open) (x.StartedAt, x.UserId) = (Clock.UtcNow, x.UserId ?? ops.Me.Id);
            if (r.Status == TicketStatus.Done) (x.DoneAt, x.Result) = (Clock.UtcNow, r.Result.Need("kết quả sửa", 2000));
            if (r.Cost is { } c) { AppError.If(c < 0, "Chi phí không được âm."); x.Cost = c; }
            x.Status = r.Status;
            if (r.Status is TicketStatus.Done or TicketStatus.Cancelled)
                foreach (var b in await ops.Db.Blocks.Where(b => b.TicketId == id && b.ReleasedAt == null).ToListAsync()) { b.ReleasedAt = Clock.UtcNow; if (x.Room is not null) { x.Room.Hk = HkStatus.Dirty; await ops.AddHk(x.Room.Id, HkKind.Deep, note: "Dọn sau sửa chữa " + x.Code); } }
        })).Needs("ticket.work");
        // Khóa phòng để sửa.
        t.MapPost("/{id:int}/block", (int id, DateOnly to, Ops ops) => ops.Run(async () =>
        {
            var x = await ops.Db.Tickets.Include(x => x.Room).FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Phiếu sửa chữa");
            AppError.If(x.RoomId is null || x.Status is TicketStatus.Done or TicketStatus.Cancelled, "Chỉ khóa được phòng của phiếu đang mở.");
            var from = await ops.Today();
            AppError.If(to <= from, "Ngày mở lại phải sau hôm nay.");
            AppError.If(await ops.Db.Stays.AnyAsync(s => s.RoomId == x.RoomId && (s.Status == StayStatus.Booked || s.Status == StayStatus.InHouse) && s.Arrival < to && s.Departure > from), "Phòng có khách trong khoảng ngày này. Đổi phòng cho khách trước.");
            ops.Db.Blocks.Add(new RoomBlock { RoomId = x.RoomId!.Value, From = from, To = to, Reason = $"{x.Code}: {x.Title}".Cut(300), TicketId = id });
            ops.Log("Khóa phòng để sửa", $"{x.Room!.Number} đến {to:dd/MM/yyyy}, {x.Code}");
        })).Needs("ticket.block");
    }
}
