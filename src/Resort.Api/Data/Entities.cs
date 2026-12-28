using System.Text.Json.Serialization;

namespace Resort.Api.Data;

public enum Role { Admin, Manager, FrontDesk, Sales, HkLead, Housekeeper, Technician, Waiter, Cashier, Kitchen, Spa, Storekeeper, Accountant }
public enum PropertyKind { Resort, Hotel }
public enum TaxKind { Standard, Alcohol }

/// <summary>Bản ghi thuộc một cơ sở; mọi truy vấn tự lọc theo cơ sở đang làm việc.</summary>
public interface IOwned { int PropertyId { get; set; } }
public abstract class Entity { public int Id { get; set; } }
public abstract class Owned : Entity, IOwned { public int PropertyId { get; set; } [JsonIgnore] public Property? Property { get; set; } }

// ---------- Chuỗi ----------
public class Property : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public PropertyKind Kind { get; set; }
    public string City { get; set; } = "";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string TaxCode { get; set; } = "";
    public string LegalName { get; set; } = "";
    /// <summary>Kiểu tranh phong cảnh trên website: bay, pine, dune.</summary>
    public string Scene { get; set; } = "bay";
    public string Intro { get; set; } = "";
    public string IntroEn { get; set; } = "";
    public string Policy { get; set; } = "";
    public string PolicyEn { get; set; } = "";
    public TimeOnly CheckIn { get; set; } = new(14, 0);
    public TimeOnly CheckOut { get; set; } = new(12, 0);
    /// <summary>Ngày kinh doanh, chỉ tăng khi chốt ngày.</summary>
    public DateOnly BusinessDate { get; set; }
    public decimal ServicePercent { get; set; } = 5;
    public decimal DepositPercent { get; set; } = 30;
    /// <summary>Số phút giữ chỗ cho đơn website chưa cọc.</summary>
    public int HoldMinutes { get; set; } = 30;
    public string BankBin { get; set; } = "";
    public string BankAccount { get; set; } = "";
    public string BankHolder { get; set; } = "";
    /// <summary>Đơn mua từ mức này cần quản lý duyệt.</summary>
    public decimal PurchaseLimit { get; set; }
    public bool IsActive { get; set; } = true;
}
public class TaxRate : Entity { public TaxKind Kind { get; set; } public DateOnly From { get; set; } public decimal Percent { get; set; } public string Note { get; set; } = ""; }
public class Setting { public string Key { get; set; } = ""; public string Value { get; set; } = ""; }
public class User : Entity
{
    public string UserName { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    [JsonIgnore] public string PasswordHash { get; set; } = "";
    [JsonIgnore] public Guid Stamp { get; set; }
    public Role Role { get; set; }
    /// <summary>Các cơ sở được vào; Admin vào mọi cơ sở.</summary>
    public List<int> PropertyIds { get; set; } = [];
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; }
    [JsonIgnore] public int FailedLogins { get; set; }
    [JsonIgnore] public DateTimeOffset? LockedUntil { get; set; }
    /// <summary>Nhóm quyền của người dùng; quyền thực tế là hợp của các nhóm, cộng quyền riêng, trừ quyền bị cấm.</summary>
    public List<int> GroupIds { get; set; } = [];
    public List<string> Grants { get; set; } = [];
    public List<string> Denies { get; set; } = [];
}
/// <summary>Nhóm quyền: tập các quyền theo tính năng. Nhóm hệ thống ứng với một vai trò, tạo sẵn với quyền mặc định của vai trò đó.</summary>
public class PermGroup : Entity
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Vai trò gốc của nhóm hệ thống; trống với nhóm tự tạo.</summary>
    public Role? Role { get; set; }
    public List<string> Grants { get; set; } = [];
    /// <summary>Các quyền đã từng được xét cho nhóm hệ thống; quyền mới thêm vào phần mềm được cấp theo mặc định đúng một lần.</summary>
    [JsonIgnore] public List<string> Seen { get; set; } = [];
    public bool IsActive { get; set; } = true;
}
/// <summary>Thiết lập riêng của người dùng: giao diện, cột bảng, bảng điều khiển.</summary>
public class UserPref { public int UserId { get; set; } public string Key { get; set; } = ""; public string Value { get; set; } = ""; public DateTimeOffset At { get; set; } }
/// <summary>Báo cáo động: câu truy vấn SQL chỉ đọc trên dữ liệu, có tham số, cấu hình cột và biểu đồ.</summary>
public class ReportDef : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Group { get; set; } = "";
    public string Description { get; set; } = "";
    public string Sql { get; set; } = "";
    /// <summary>JSON: [{ name, label, type: date|number|text|select, value, options }].</summary>
    public string Params { get; set; } = "[]";
    /// <summary>JSON: { kind: none|column|bar|line, label, value }.</summary>
    public string Chart { get; set; } = "{}";
    /// <summary>JSON: [{ name, title, money, hidden }] đặt tên, định dạng cột kết quả.</summary>
    public string Columns { get; set; } = "[]";
    /// <summary>Nhóm quyền được xem; trống là ai có quyền xem báo cáo động cũng xem được.</summary>
    public List<int> GroupIds { get; set; } = [];
    public bool IsActive { get; set; } = true;
    public DateTimeOffset UpdatedAt { get; set; }
    public string UpdatedBy { get; set; } = "";
}
public class AuditLog : Owned
{
    public int? UserId { get; set; } public User? User { get; set; } public DateTimeOffset At { get; set; } public string Action { get; set; } = ""; public string Detail { get; set; } = "";
    /// <summary>Phân hệ theo danh mục quyền, ví dụ booking, billing.</summary>
    public string Module { get; set; } = "";
    /// <summary>Thêm, Sửa, Xóa, Thao tác, Đăng nhập, Từ chối.</summary>
    public string Kind { get; set; } = "";
    public string Path { get; set; } = "";
    public string Ip { get; set; } = "";
}
public class Sequence { public string Key { get; set; } = ""; public int Value { get; set; } }
public class StoredFile { public Guid Id { get; set; } public string Owner { get; set; } = ""; public string Name { get; set; } = ""; public string ContentType { get; set; } = ""; public long Size { get; set; } public bool IsPublic { get; set; } public DateTimeOffset At { get; set; } public int? UserId { get; set; } }

// ---------- Phòng và giá ----------
public enum HkStatus { Dirty, Cleaning, Clean, Inspected }
public class RoomType : Owned
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Description { get; set; } = "";
    public string DescriptionEn { get; set; } = "";
    public int Area { get; set; }
    /// <summary>Kiểu giường: King, Twin, Family.</summary>
    public string Bed { get; set; } = "King";
    public string View { get; set; } = "";
    public string ViewEn { get; set; } = "";
    public bool Balcony { get; set; }
    public bool PrivatePool { get; set; }
    public List<string> Amenities { get; set; } = [];
    public int BaseAdults { get; set; } = 2;
    public int MaxAdults { get; set; } = 2;
    public int MaxChildren { get; set; } = 1;
    public decimal Weekday { get; set; }
    public decimal Weekend { get; set; }
    /// <summary>Phụ thu mỗi đêm cho người lớn vượt số chuẩn, và cho trẻ em.</summary>
    public decimal ExtraAdult { get; set; }
    public decimal ExtraChild { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
public class Room : Owned
{
    public string Number { get; set; } = "";
    public string Zone { get; set; } = "";
    public int RoomTypeId { get; set; }
    public RoomType? RoomType { get; set; }
    public HkStatus Hk { get; set; } = HkStatus.Clean;
    public string Note { get; set; } = "";
    public bool IsActive { get; set; } = true;
}
/// <summary>Khóa phòng để sửa hoặc giữ nội bộ, từ đêm From đến trước ngày To.</summary>
public class RoomBlock : Owned { public int RoomId { get; set; } public Room? Room { get; set; } public DateOnly From { get; set; } public DateOnly To { get; set; } public string Reason { get; set; } = ""; public int? TicketId { get; set; } public DateTimeOffset? ReleasedAt { get; set; } }
public class Season : Owned { public string Name { get; set; } = ""; public DateOnly From { get; set; } public DateOnly To { get; set; } public int Priority { get; set; } public List<SeasonPrice> Prices { get; set; } = []; }
public class SeasonPrice : Entity { public int SeasonId { get; set; } public int RoomTypeId { get; set; } public decimal Weekday { get; set; } public decimal Weekend { get; set; } }
/// <summary>Chỉnh riêng cho một loại phòng trong một ngày.</summary>
public class DayRate : Owned { public int RoomTypeId { get; set; } public DateOnly Date { get; set; } public decimal? Price { get; set; } public bool StopSell { get; set; } public int MinStay { get; set; } = 1; }
public enum MealPlan { RoomOnly, Breakfast, HalfBoard, FullBoard }
public class RatePlan : Owned
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string NameEn { get; set; } = "";
    public MealPlan Meal { get; set; }
    /// <summary>Tăng giảm so với giá phòng, tính theo phần trăm; cộng thêm mỗi người lớn, mỗi trẻ em mỗi đêm.</summary>
    public decimal Percent { get; set; }
    public decimal PerAdult { get; set; }
    public decimal PerChild { get; set; }
    public bool Refundable { get; set; } = true;
    /// <summary>Hủy miễn phí đến trước ngày đến số ngày này; sau đó mất đêm đầu.</summary>
    public int FreeCancelDays { get; set; } = 3;
    public bool IsPublic { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}
public class Promo : Owned { public string Code { get; set; } = ""; public string Name { get; set; } = ""; public decimal Percent { get; set; } public DateOnly From { get; set; } public DateOnly To { get; set; } public int MinNights { get; set; } = 1; public int MaxUses { get; set; } public int Uses { get; set; } public bool IsActive { get; set; } = true; }
public enum ChannelKind { Direct, Website, Ota, Agent, Corporate }
public class Channel : Owned
{
    public string Name { get; set; } = "";
    public ChannelKind Kind { get; set; }
    public decimal Commission { get; set; }
    /// <summary>Chênh lệch giá bán trên kênh so với giá gốc, phần trăm.</summary>
    public decimal Markup { get; set; }
    /// <summary>Khách trả tiền cho kênh, kênh trả lại khách sạn: tiền phòng ghi nợ đối tác.</summary>
    public int? PartnerId { get; set; }
    public Partner? Partner { get; set; }
    [JsonIgnore] public string KeyHash { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public List<ChannelAllot> Allots { get; set; } = [];
}
public class ChannelAllot : Entity { public int ChannelId { get; set; } public int RoomTypeId { get; set; } public int MaxRooms { get; set; } }

// ---------- Khách, đối tác ----------
public class Guest : Entity
{
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Nationality { get; set; } = "Việt Nam";
    public string IdType { get; set; } = "CCCD";
    public string IdNumber { get; set; } = "";
    public DateOnly? BirthDate { get; set; }
    public string Gender { get; set; } = "";
    public string Address { get; set; } = "";
    public bool Vip { get; set; }
    public string Preferences { get; set; } = "";
    public int Points { get; set; }
    public decimal Spent { get; set; }
    public int StayCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
public enum PartnerKind { Company, Agent, Ota, Supplier }
public class Partner : Entity { public PartnerKind Kind { get; set; } public string Code { get; set; } = ""; public string Name { get; set; } = ""; public string TaxCode { get; set; } = ""; public string Address { get; set; } = ""; public string Phone { get; set; } = ""; public string Email { get; set; } = ""; public decimal CreditLimit { get; set; } public int TermDays { get; set; } = 30; public bool IsActive { get; set; } = true; }

// ---------- Lưu trú ----------
public enum ResStatus { Hold, Confirmed, InHouse, CheckedOut, Cancelled, NoShow }
public class Reservation : Owned
{
    public string Code { get; set; } = "";
    public ResStatus Status { get; set; }
    public int GuestId { get; set; }
    public Guest? Guest { get; set; }
    public int ChannelId { get; set; }
    public Channel? Channel { get; set; }
    public string? ExternalRef { get; set; }
    public int? PartnerId { get; set; }
    public Partner? Partner { get; set; }
    public string GroupName { get; set; } = "";
    public DateOnly Arrival { get; set; }
    public DateOnly Departure { get; set; }
    public string? PromoCode { get; set; }
    public decimal PromoPercent { get; set; }
    public decimal DepositDue { get; set; }
    public DateTimeOffset? HoldUntil { get; set; }
    /// <summary>Khách báo đã chuyển khoản, chờ lễ tân đối chiếu.</summary>
    public DateTimeOffset? ClaimedAt { get; set; }
    public string Note { get; set; } = "";
    public string GuestNote { get; set; } = "";
    public string ArrivalTime { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public int? CreatedById { get; set; }
    public User? CreatedBy { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string CancelReason { get; set; } = "";
    /// <summary>Khóa bí mật của trang đơn trên website.</summary>
    [JsonIgnore] public Guid Secret { get; set; }
    public List<Stay> Stays { get; set; } = [];
    public List<Folio> Folios { get; set; } = [];
}
public enum StayStatus { Booked, InHouse, Out, Cancelled, NoShow }
/// <summary>Một phòng trong đơn.</summary>
public class Stay : Owned
{
    public int ReservationId { get; set; }
    public Reservation? Reservation { get; set; }
    public int RoomTypeId { get; set; }
    public RoomType? RoomType { get; set; }
    public int? RoomId { get; set; }
    public Room? Room { get; set; }
    public int RatePlanId { get; set; }
    public RatePlan? RatePlan { get; set; }
    public StayStatus Status { get; set; }
    public DateOnly Arrival { get; set; }
    public DateOnly Departure { get; set; }
    public int Adults { get; set; } = 1;
    public int Children { get; set; }
    public DateTimeOffset? CheckedInAt { get; set; }
    public DateTimeOffset? CheckedOutAt { get; set; }
    public List<StayNight> Nights { get; set; } = [];
    public List<StayGuest> Guests { get; set; } = [];
}
public class StayNight : Entity { public int StayId { get; set; } public DateOnly Date { get; set; } public decimal Price { get; set; } public bool Posted { get; set; } }
public class StayGuest : Entity { public int StayId { get; set; } public int GuestId { get; set; } public Guest? Guest { get; set; } public bool Primary { get; set; } }
public enum RequestStatus { Open, Doing, Done, Cancelled }
public class GuestRequest : Owned { public int StayId { get; set; } public Stay? Stay { get; set; } public string Kind { get; set; } = ""; public string Text { get; set; } = ""; public RequestStatus Status { get; set; } public DateTimeOffset At { get; set; } public DateTimeOffset? DoneAt { get; set; } public int? UserId { get; set; } public User? User { get; set; } }
public class Feedback : Owned { public int StayId { get; set; } public Stay? Stay { get; set; } public int Room { get; set; } public int Service { get; set; } public int Food { get; set; } public string Comment { get; set; } = ""; public string Reply { get; set; } = ""; public DateTimeOffset At { get; set; } }

// ---------- Tiền ----------
public enum FolioKind { Reservation, Outlet, Service, Event }
/// <summary>Hóa đơn. Mọi doanh thu của cơ sở đều là dòng trên hóa đơn.</summary>
public class Folio : Owned
{
    public string Code { get; set; } = "";
    public FolioKind Kind { get; set; }
    public string Name { get; set; } = "";
    public int? ReservationId { get; set; }
    public Reservation? Reservation { get; set; }
    public int? EventId { get; set; }
    public Event? Event { get; set; }
    public DateTimeOffset OpenedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    /// <summary>Thông tin xuất hóa đơn công ty.</summary>
    public string BillTo { get; set; } = "";
    public string BillTaxCode { get; set; } = "";
    public string BillAddress { get; set; } = "";
    public List<FolioLine> Lines { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];
}
public enum LineKind { Room, Food, Beverage, Minibar, Spa, Pool, Tour, Transport, Laundry, Event, Fee, Damage, Other, Discount }
public class FolioLine : Entity
{
    public int FolioId { get; set; }
    public Folio? Folio { get; set; }
    public DateOnly Date { get; set; }
    public DateTimeOffset At { get; set; }
    public LineKind Kind { get; set; }
    public string Text { get; set; } = "";
    public decimal Qty { get; set; } = 1;
    /// <summary>Thành tiền đã gồm phí phục vụ và thuế.</summary>
    public decimal Amount { get; set; }
    public decimal ServicePercent { get; set; }
    public decimal TaxPercent { get; set; }
    /// <summary>Giảm giá thuộc bộ phận nào, để trừ đúng doanh thu.</summary>
    public LineKind? Against { get; set; }
    public int? StayId { get; set; }
    public Stay? Stay { get; set; }
    public int? OrderId { get; set; }
    public int? OutletId { get; set; }
    public int? BookingId { get; set; }
    /// <summary>Đêm đã ghi tiền phòng; mỗi lượt ở mỗi đêm chỉ một dòng.</summary>
    public DateOnly? Night { get; set; }
    public int? UserId { get; set; }
    public User? User { get; set; }
    public DateTimeOffset? VoidedAt { get; set; }
    public string VoidReason { get; set; } = "";
    public string VoidedBy { get; set; } = "";
}
public enum PayMethod { Cash, Transfer, Card, Wallet, CityLedger, Points }
public enum PayKind { Deposit, Payment, Refund }
public class Payment : Entity
{
    public string Code { get; set; } = "";
    public int FolioId { get; set; }
    public Folio? Folio { get; set; }
    public DateOnly Date { get; set; }
    public DateTimeOffset At { get; set; }
    public PayKind Kind { get; set; }
    public PayMethod Method { get; set; }
    /// <summary>Dương là thu, âm là hoàn.</summary>
    public decimal Amount { get; set; }
    public string Ref { get; set; } = "";
    public int? PartnerId { get; set; }
    public Partner? Partner { get; set; }
    public int? ShiftId { get; set; }
    public int? UserId { get; set; }
    public User? User { get; set; }
    public DateTimeOffset? VoidedAt { get; set; }
    public string VoidReason { get; set; } = "";
    public string VoidedBy { get; set; } = "";
}
public class CashShift : Owned { public string Code { get; set; } = ""; public int UserId { get; set; } public User? User { get; set; } public DateTimeOffset OpenedAt { get; set; } public decimal Opening { get; set; } public DateTimeOffset? ClosedAt { get; set; } public decimal? Expected { get; set; } public decimal? Counted { get; set; } public string Note { get; set; } = ""; }
/// <summary>Đối tác trả tiền các hóa đơn đã ghi nợ.</summary>
public class PartnerReceipt : Owned { public int PartnerId { get; set; } public Partner? Partner { get; set; } public DateOnly Date { get; set; } public decimal Amount { get; set; } public PayMethod Method { get; set; } public string Note { get; set; } = ""; public int? UserId { get; set; } public DateTimeOffset At { get; set; } public DateTimeOffset? VoidedAt { get; set; } public string VoidReason { get; set; } = ""; }
/// <summary>Số liệu chụp lại lúc chốt ngày.</summary>
public class DailyStat : Owned { public DateOnly Date { get; set; } public int Rooms { get; set; } public int Blocked { get; set; } public int Sold { get; set; } public int Guests { get; set; } public decimal RoomRevenue { get; set; } public decimal TotalRevenue { get; set; } public DateTimeOffset ClosedAt { get; set; } public string ClosedBy { get; set; } = ""; }

// ---------- Buồng phòng, kỹ thuật ----------
public enum HkKind { Checkout, Stayover, Deep, Turndown }
public enum HkTaskStatus { Open, Doing, Done, Passed }
public class HkTask : Owned { public int RoomId { get; set; } public Room? Room { get; set; } public DateOnly Date { get; set; } public HkKind Kind { get; set; } public HkTaskStatus Status { get; set; } public bool Urgent { get; set; } public int? UserId { get; set; } public User? User { get; set; } public DateTimeOffset? StartedAt { get; set; } public DateTimeOffset? DoneAt { get; set; } public string InspectedBy { get; set; } = ""; public string Note { get; set; } = ""; }
public class LostItem : Owned { public string Code { get; set; } = ""; public string Name { get; set; } = ""; public string Place { get; set; } = ""; public DateTimeOffset FoundAt { get; set; } public string FoundBy { get; set; } = ""; public string Storage { get; set; } = ""; public DateTimeOffset? ReturnedAt { get; set; } public string ReturnedTo { get; set; } = ""; }
public enum TicketStatus { Open, Doing, Done, Cancelled }
public enum TicketPriority { Low, Normal, High }
public class Ticket : Owned { public string Code { get; set; } = ""; public int? RoomId { get; set; } public Room? Room { get; set; } public string Place { get; set; } = ""; public string Title { get; set; } = ""; public string Text { get; set; } = ""; public TicketPriority Priority { get; set; } = TicketPriority.Normal; public TicketStatus Status { get; set; } public int? ReporterId { get; set; } public User? Reporter { get; set; } public int? UserId { get; set; } public User? User { get; set; } public DateTimeOffset At { get; set; } public DateTimeOffset? StartedAt { get; set; } public DateTimeOffset? DoneAt { get; set; } public string Result { get; set; } = ""; public decimal Cost { get; set; } }

// ---------- Nhà hàng ----------
public enum OutletKind { Restaurant, Bar, RoomService, Cafe }
public class Outlet : Owned { public string Code { get; set; } = ""; public string Name { get; set; } = ""; public string NameEn { get; set; } = ""; public OutletKind Kind { get; set; } public TimeOnly Open { get; set; } = new(6, 0); public TimeOnly Close { get; set; } = new(22, 0); public string Intro { get; set; } = ""; public string IntroEn { get; set; } = ""; public int WarehouseId { get; set; } public Warehouse? Warehouse { get; set; } public bool TakesBookings { get; set; } public bool IsActive { get; set; } = true; public List<DiningTable> Tables { get; set; } = []; }
public class DiningTable : Entity { public int OutletId { get; set; } public Outlet? Outlet { get; set; } public string Name { get; set; } = ""; public string Zone { get; set; } = ""; public int Seats { get; set; } = 4; public bool IsActive { get; set; } = true; }
public enum TableBookingStatus { Booked, Seated, Cancelled, NoShow }
public class TableBooking : Owned { public string Code { get; set; } = ""; public int OutletId { get; set; } public Outlet? Outlet { get; set; } public int? TableId { get; set; } public DiningTable? Table { get; set; } public string Name { get; set; } = ""; public string Phone { get; set; } = ""; public DateTimeOffset At { get; set; } public int Covers { get; set; } public string Note { get; set; } = ""; public TableBookingStatus Status { get; set; } public int? StayId { get; set; } }
public enum Station { Kitchen, Bar }
public class MenuCategory : Owned { public string Name { get; set; } = ""; public string NameEn { get; set; } = ""; public int SortOrder { get; set; } }
public class MenuItem : Owned
{
    public int CategoryId { get; set; }
    public MenuCategory? Category { get; set; }
    public string Name { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Description { get; set; } = "";
    public string DescriptionEn { get; set; } = "";
    public decimal Price { get; set; }
    public Station Station { get; set; }
    public TaxKind Tax { get; set; }
    /// <summary>Điểm bán có món này; trống là mọi điểm bán.</summary>
    public List<int> OutletIds { get; set; } = [];
    public bool Available { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public List<RecipeLine> Recipe { get; set; } = [];
}
public class RecipeLine : Entity { public int MenuItemId { get; set; } public int StockItemId { get; set; } public StockItem? StockItem { get; set; } public decimal Qty { get; set; } public decimal WastePercent { get; set; } }
public enum OrderKind { DineIn, RoomService, Takeaway }
public enum OrderStatus { Open, Closed, Cancelled }
public class Order : Owned
{
    public string Code { get; set; } = "";
    public int OutletId { get; set; }
    public Outlet? Outlet { get; set; }
    public int? TableId { get; set; }
    public DiningTable? Table { get; set; }
    public int? StayId { get; set; }
    public Stay? Stay { get; set; }
    public OrderKind Kind { get; set; }
    public OrderStatus Status { get; set; }
    public int Covers { get; set; } = 1;
    public string Note { get; set; } = "";
    public decimal DiscountPercent { get; set; }
    public string DiscountReason { get; set; } = "";
    public bool ByGuest { get; set; }
    public int? UserId { get; set; }
    public User? User { get; set; }
    public DateTimeOffset OpenedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public int? FolioId { get; set; }
    public List<OrderLine> Lines { get; set; } = [];
}
public enum DishStatus { Draft, Sent, Cooking, Ready, Served, Voided }
public class OrderLine : Entity { public int OrderId { get; set; } [JsonIgnore] public Order? Order { get; set; } public int MenuItemId { get; set; } [JsonIgnore] public MenuItem? MenuItem { get; set; } public string Name { get; set; } = ""; public decimal Qty { get; set; } public decimal Price { get; set; } public string Note { get; set; } = ""; public Station Station { get; set; } public TaxKind Tax { get; set; } public DishStatus Status { get; set; } public DateTimeOffset? SentAt { get; set; } public DateTimeOffset? ReadyAt { get; set; } public decimal Cost { get; set; } public string VoidReason { get; set; } = ""; }
public class BreakfastLog : Owned { public int StayId { get; set; } public Stay? Stay { get; set; } public DateOnly Date { get; set; } public int Pax { get; set; } public DateTimeOffset At { get; set; } }

// ---------- Kho ----------
public class Warehouse : Owned { public string Code { get; set; } = ""; public string Name { get; set; } = ""; public bool IsMinibar { get; set; } public bool IsActive { get; set; } = true; }
public class StockItem : Entity { public string Code { get; set; } = ""; public string Name { get; set; } = ""; public string Category { get; set; } = ""; public string Unit { get; set; } = ""; public decimal MinQty { get; set; } /// <summary>Giá bán minibar; 0 là không bán.</summary>
    public decimal MinibarPrice { get; set; } public TaxKind Tax { get; set; } public bool IsActive { get; set; } = true; }
public class StockBalance : Entity { public int WarehouseId { get; set; } public Warehouse? Warehouse { get; set; } public int ItemId { get; set; } public StockItem? Item { get; set; } public decimal Qty { get; set; } public decimal AvgCost { get; set; } }
public enum MoveKind { Receive, Sale, SaleVoid, Minibar, TransferOut, TransferIn, Issue, Waste, Count, SupplierReturn }
public class StockMove : Entity { public int WarehouseId { get; set; } public Warehouse? Warehouse { get; set; } public int ItemId { get; set; } public StockItem? Item { get; set; } public decimal Qty { get; set; } public decimal UnitCost { get; set; } public MoveKind Kind { get; set; } public DateTimeOffset At { get; set; } public string Note { get; set; } = ""; public int? UserId { get; set; } public User? User { get; set; } public int? PurchaseId { get; set; } public int? OrderLineId { get; set; } }
public enum PurchaseStatus { Pending, Approved, Received, Closed, Cancelled }
public class Purchase : Owned { public string Code { get; set; } = ""; public int SupplierId { get; set; } public Partner? Supplier { get; set; } public int WarehouseId { get; set; } public Warehouse? Warehouse { get; set; } public DateOnly Date { get; set; } public DateOnly? Expected { get; set; } public PurchaseStatus Status { get; set; } public string Note { get; set; } = ""; public int? UserId { get; set; } public User? User { get; set; } public string ApprovedBy { get; set; } = ""; public List<PurchaseLine> Lines { get; set; } = []; }
public class PurchaseLine : Entity { public int PurchaseId { get; set; } public int ItemId { get; set; } public StockItem? Item { get; set; } public decimal Qty { get; set; } public decimal Price { get; set; } public decimal Received { get; set; } }

// ---------- Dịch vụ ----------
public enum ServiceKind { Spa, Pool, Tour, Transport, Laundry, Other }
public class ServiceItem : Owned
{
    public ServiceKind Kind { get; set; }
    public string Name { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Description { get; set; } = "";
    public string DescriptionEn { get; set; } = "";
    public decimal Price { get; set; }
    public decimal ChildPrice { get; set; }
    public int Minutes { get; set; } = 60;
    /// <summary>Số khách tối đa cùng một giờ bắt đầu; 0 là không giới hạn.</summary>
    public int Capacity { get; set; }
    /// <summary>Loại nguồn lực mỗi lượt cần, ví dụ "Kỹ thuật viên", "Phòng spa".</summary>
    public List<string> Needs { get; set; } = [];
    public TimeOnly Open { get; set; } = new(8, 0);
    public TimeOnly Close { get; set; } = new(20, 0);
    /// <summary>Khoảng cách giữa các giờ bắt đầu, phút; 0 là chỉ một giờ duy nhất lúc mở cửa.</summary>
    public int Step { get; set; } = 30;
    public bool IsPublic { get; set; } = true;
    public bool IsActive { get; set; } = true;
}
public class ServiceResource : Owned { public string Kind { get; set; } = ""; public string Name { get; set; } = ""; public bool IsActive { get; set; } = true; }
public enum ServiceStatus { Booked, Doing, Done, Cancelled, NoShow }
public class ServiceBooking : Owned { public string Code { get; set; } = ""; public int ServiceId { get; set; } public ServiceItem? Service { get; set; } public int? StayId { get; set; } public Stay? Stay { get; set; } public string Name { get; set; } = ""; public string Phone { get; set; } = ""; public DateTimeOffset Start { get; set; } public DateTimeOffset End { get; set; } public int Adults { get; set; } = 1; public int Children { get; set; } public decimal Amount { get; set; } public ServiceStatus Status { get; set; } public string Note { get; set; } = ""; public bool ByGuest { get; set; } public int? FolioId { get; set; } public List<ServiceUse> Uses { get; set; } = []; }
/// <summary>Nguồn lực được giữ cho một lượt; cơ sở dữ liệu chặn trùng giờ.</summary>
public class ServiceUse : Entity { public int BookingId { get; set; } [JsonIgnore] public ServiceBooking? Booking { get; set; } public int ResourceId { get; set; } public ServiceResource? Resource { get; set; } public DateTimeOffset Start { get; set; } public DateTimeOffset End { get; set; } }

// ---------- Sự kiện ----------
public class Venue : Owned { public string Name { get; set; } = ""; public string NameEn { get; set; } = ""; public int Area { get; set; } public int Theatre { get; set; } public int Classroom { get; set; } public int Banquet { get; set; } public decimal HalfDay { get; set; } public decimal FullDay { get; set; } public bool IsActive { get; set; } = true; }
public enum EventKind { Wedding, Conference, Gala, Birthday, Other }
public enum EventStatus { Inquiry, Tentative, Confirmed, Done, Cancelled }
public class Event : Owned
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public EventKind Kind { get; set; }
    public EventStatus Status { get; set; }
    public int? VenueId { get; set; }
    public Venue? Venue { get; set; }
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset End { get; set; }
    public int Guests { get; set; }
    public string Setup { get; set; } = "";
    public string Customer { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public int? PartnerId { get; set; }
    public Partner? Partner { get; set; }
    public string Note { get; set; } = "";
    /// <summary>Lệnh phục vụ cho từng bộ phận.</summary>
    public string KitchenNote { get; set; } = "";
    public string BanquetNote { get; set; } = "";
    public string TechNote { get; set; } = "";
    public string Timeline { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public bool Billed { get; set; }
    public List<EventLine> Lines { get; set; } = [];
    public List<Folio> Folios { get; set; } = [];
}
public class EventLine : Entity { public int EventId { get; set; } public string Group { get; set; } = ""; public string Text { get; set; } = ""; public decimal Qty { get; set; } = 1; public decimal Price { get; set; } public TaxKind Tax { get; set; } }
