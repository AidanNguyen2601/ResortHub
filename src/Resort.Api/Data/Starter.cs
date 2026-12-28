using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;

namespace Resort.Api.Data;

/// <summary>Dữ liệu nền chạy ở mỗi lần khởi động, kể cả với CSDL đã có: nhóm quyền hệ thống, báo cáo động mẫu. Không tạo trùng, không ghi đè bản người dùng đã sửa.</summary>
public static class Starter
{
    private record R(string Code, string Name, string Group, string Description, string Sql, string Params, string Chart = "{}", string Columns = "[]");
    private const string Period = """[{"name":"from","label":"Từ ngày","type":"date","value":"today-30"},{"name":"to","label":"Đến ngày","type":"date","value":"today"}]""";

    private static readonly R[] Reports =
    [
        new("DT_NGAY", "Doanh thu theo ngày", "Doanh thu", "Tiền phòng, ăn uống và dịch vụ khác theo ngày kinh doanh, đã gồm phí phục vụ và thuế. Không tính bồi thường.", """
            SELECT l."Date" AS "Ngày",
              SUM(l."Amount") FILTER (WHERE COALESCE(l."Against", l."Kind") = 'Room') AS "Tiền phòng",
              SUM(l."Amount") FILTER (WHERE COALESCE(l."Against", l."Kind") IN ('Food', 'Beverage', 'Minibar')) AS "Ăn uống",
              SUM(l."Amount") FILTER (WHERE COALESCE(l."Against", l."Kind") NOT IN ('Room', 'Food', 'Beverage', 'Minibar')) AS "Dịch vụ khác",
              SUM(l."Amount") AS "Tổng"
            FROM "FolioLines" l
            JOIN "Folios" f ON f."Id" = l."FolioId"
            WHERE f."PropertyId" = @property AND l."VoidedAt" IS NULL AND l."Kind" <> 'Damage'
              AND l."Date" BETWEEN @from AND @to
            GROUP BY l."Date"
            ORDER BY l."Date"
            """, Period, """{"kind":"column","label":"Ngày","value":"Tổng"}""", """[{"name":"Tiền phòng","money":true},{"name":"Ăn uống","money":true},{"name":"Dịch vụ khác","money":true},{"name":"Tổng","money":true}]"""),
        new("KHACH_QT", "Khách theo quốc tịch", "Khách hàng", "Số khách, lượt phòng và đêm phòng đã ở trong khoảng ngày, chia theo quốc tịch của khách đặt.", """
            SELECT g."Nationality" AS "Quốc tịch", COUNT(DISTINCT g."Id") AS "Số khách", COUNT(s."Id") AS "Lượt phòng",
              SUM(LEAST(s."Departure", @to + 1) - GREATEST(s."Arrival", @from)) AS "Đêm phòng"
            FROM "Stays" s
            JOIN "Reservations" r ON r."Id" = s."ReservationId"
            JOIN "Guests" g ON g."Id" = r."GuestId"
            WHERE s."PropertyId" = @property AND s."Status" IN ('InHouse', 'Out')
              AND s."Arrival" <= @to AND s."Departure" > @from
            GROUP BY g."Nationality"
            ORDER BY 2 DESC
            """, Period, """{"kind":"bar","label":"Quốc tịch","value":"Số khách"}"""),
        new("TOP_KHACH", "Khách chi tiêu nhiều nhất", "Khách hàng", "Khách của cả chuỗi xếp theo tổng tiền đã chi, kèm số lần ở và điểm thưởng.", """
            SELECT g."FullName" AS "Khách", g."Phone" AS "Điện thoại", g."Nationality" AS "Quốc tịch",
              g."StayCount" AS "Số lần ở", g."Spent" AS "Đã chi", g."Points" AS "Điểm thưởng",
              CASE WHEN g."Vip" THEN 'VIP' ELSE '' END AS "Hạng"
            FROM "Guests" g
            WHERE g."StayCount" >= @min
            ORDER BY g."Spent" DESC
            LIMIT @top::int
            """, """[{"name":"min","label":"Ở ít nhất (lần)","type":"number","value":1},{"name":"top","label":"Số khách","type":"number","value":50}]""", "{}", """[{"name":"Đã chi","money":true}]"""),
        new("THU_NV", "Tiền thu theo nhân viên và hình thức", "Doanh thu", "Phiếu thu, chi còn hiệu lực theo người thu và hình thức thanh toán. Số âm là hoàn tiền.", """
            SELECT COALESCE(u."FullName", 'Khách tự trả') AS "Nhân viên",
              CASE p."Method" WHEN 'Cash' THEN 'Tiền mặt' WHEN 'Transfer' THEN 'Chuyển khoản' WHEN 'Card' THEN 'Thẻ' WHEN 'Wallet' THEN 'Ví điện tử' WHEN 'CityLedger' THEN 'Ghi nợ đối tác' ELSE 'Điểm thưởng' END AS "Hình thức",
              COUNT(*) AS "Số phiếu", SUM(p."Amount") AS "Số tiền"
            FROM "Payments" p
            JOIN "Folios" f ON f."Id" = p."FolioId"
            LEFT JOIN "Users" u ON u."Id" = p."UserId"
            WHERE f."PropertyId" = @property AND p."VoidedAt" IS NULL AND p."Date" BETWEEN @from AND @to
            GROUP BY 1, 2
            ORDER BY 4 DESC
            """, Period, """{"kind":"bar","label":"Nhân viên","value":"Số tiền"}""", """[{"name":"Số tiền","money":true}]"""),
        new("TON_THAP", "Hàng dưới mức tồn tối thiểu", "Kho", "Mặt hàng có tồn thấp hơn mức tối thiểu ở từng kho, cần đặt mua.", """
            SELECT w."Name" AS "Kho", i."Code" AS "Mã hàng", i."Name" AS "Mặt hàng", i."Unit" AS "Đơn vị",
              b."Qty" AS "Tồn", i."MinQty" AS "Tối thiểu", i."MinQty" - b."Qty" AS "Thiếu", ROUND(b."Qty" * b."AvgCost") AS "Giá trị tồn"
            FROM "Balances" b
            JOIN "Warehouses" w ON w."Id" = b."WarehouseId"
            JOIN "StockItems" i ON i."Id" = b."ItemId"
            WHERE w."PropertyId" = @property AND b."Qty" < i."MinQty"
            ORDER BY w."Name", i."Name"
            """, "[]", "{}", """[{"name":"Giá trị tồn","money":true}]"""),
        new("SUA_CHUA", "Phiếu sửa chữa và chi phí", "Vận hành", "Phiếu báo hỏng trong khoảng ngày, người xử lý và chi phí sửa.", """
            SELECT t."Code" AS "Mã phiếu", t."Title" AS "Việc", COALESCE(r."Number", t."Place") AS "Nơi",
              CASE t."Priority" WHEN 'High' THEN 'Gấp' WHEN 'Low' THEN 'Khi rảnh' ELSE 'Thường' END AS "Ưu tiên",
              CASE t."Status" WHEN 'Open' THEN 'Chờ nhận' WHEN 'Doing' THEN 'Đang sửa' WHEN 'Done' THEN 'Đã xong' ELSE 'Đã hủy' END AS "Trạng thái",
              t."At" AS "Báo lúc", u."FullName" AS "Người sửa", t."Cost" AS "Chi phí"
            FROM "Tickets" t
            LEFT JOIN "Rooms" r ON r."Id" = t."RoomId"
            LEFT JOIN "Users" u ON u."Id" = t."UserId"
            WHERE t."PropertyId" = @property AND t."At" >= @from AND t."At" < @to + 1
            ORDER BY t."At" DESC
            """, Period, "{}", """[{"name":"Chi phí","money":true}]"""),
        new("CONG_SUAT_CHUOI", "Công suất các cơ sở", "Chuỗi", "So sánh đêm phòng đã bán và công suất giữa các cơ sở bạn được vào, theo các ngày đã chốt.", """
            SELECT p."Name" AS "Cơ sở", SUM(d."Sold") AS "Đêm đã bán", SUM(d."Rooms" - d."Blocked") AS "Đêm có sẵn",
              ROUND(100.0 * SUM(d."Sold") / NULLIF(SUM(d."Rooms" - d."Blocked"), 0), 1) AS "Công suất %",
              SUM(d."RoomRevenue") AS "Tiền phòng"
            FROM "DailyStats" d
            JOIN "Properties" p ON p."Id" = d."PropertyId"
            WHERE d."PropertyId" = ANY(@properties) AND d."Date" BETWEEN @from AND @to
            GROUP BY p."Name"
            ORDER BY 4 DESC
            """, Period, """{"kind":"bar","label":"Cơ sở","value":"Công suất %"}""", """[{"name":"Tiền phòng","money":true}]"""),
        new("NHA_HANG_GIO", "Nhà hàng theo khung giờ", "Nhà hàng", "Số phiếu và tiền món đã phục vụ theo giờ mở phiếu, để xếp ca phục vụ và bếp.", """
            SELECT EXTRACT(HOUR FROM o."OpenedAt" AT TIME ZONE 'Asia/Ho_Chi_Minh')::int AS "Giờ",
              COUNT(DISTINCT o."Id") AS "Số phiếu", SUM(l."Qty") AS "Số phần", SUM(l."Qty" * l."Price") AS "Tiền món"
            FROM "Orders" o
            JOIN "OrderLines" l ON l."OrderId" = o."Id"
            WHERE o."PropertyId" = @property AND o."Status" = 'Closed' AND l."Status" = 'Served'
              AND o."OpenedAt" >= @from AND o."OpenedAt" < @to + 1
            GROUP BY 1
            ORDER BY 1
            """, Period, """{"kind":"column","label":"Giờ","value":"Tiền món"}""", """[{"name":"Tiền món","money":true}]"""),
        new("HUY_PHONG", "Đơn hủy và không đến", "Đặt phòng", "Đơn bị hủy hoặc khách không đến trong khoảng ngày đến, kèm kênh bán và lý do.", """
            SELECT r."Code" AS "Mã đơn", g."FullName" AS "Khách", c."Name" AS "Kênh",
              CASE r."Status" WHEN 'NoShow' THEN 'Không đến' ELSE 'Đã hủy' END AS "Tình trạng",
              r."Arrival" AS "Ngày đến", r."Departure" - r."Arrival" AS "Số đêm", r."CancelReason" AS "Lý do", r."CancelledAt" AS "Hủy lúc"
            FROM "Reservations" r
            JOIN "Guests" g ON g."Id" = r."GuestId"
            JOIN "Channels" c ON c."Id" = r."ChannelId"
            WHERE r."PropertyId" = @property AND r."Status" IN ('Cancelled', 'NoShow') AND r."Arrival" BETWEEN @from AND @to
            ORDER BY r."Arrival" DESC
            """, """[{"name":"from","label":"Đến từ ngày","type":"date","value":"today-30"},{"name":"to","label":"Đến ngày","type":"date","value":"today+30"}]"""),
    ];

    public static async Task Run(ResortDb db)
    {
        await Perms.Ensure(db);
        // Mỗi báo cáo mẫu chỉ tạo một lần: người dùng đã xóa thì không tạo lại.
        var done = await db.Settings.FindAsync("ReportsSeeded") ?? db.Settings.Add(new Setting { Key = "ReportsSeeded" }).Entity;
        var seeded = done.Value.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var have = await db.ReportDefs.Select(r => r.Code).ToListAsync();
        foreach (var r in Reports.Where(r => !seeded.Contains(r.Code)))
        {
            if (!have.Contains(r.Code)) db.ReportDefs.Add(new ReportDef { Code = r.Code, Name = r.Name, Group = r.Group, Description = r.Description, Sql = r.Sql, Params = r.Params, Chart = r.Chart, Columns = r.Columns, UpdatedAt = Clock.UtcNow, UpdatedBy = "Hệ thống" });
            seeded.Add(r.Code);
        }
        done.Value = string.Join(',', seeded.Order());
        await db.SaveChangesAsync();
    }
}
