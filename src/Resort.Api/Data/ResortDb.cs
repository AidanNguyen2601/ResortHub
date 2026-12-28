using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Resort.Api.Core;

namespace Resort.Api.Data;

public class ResortDb(DbContextOptions<ResortDb> options) : DbContext(options)
{
    /// <summary>Cơ sở đang làm việc. Bản ghi của cơ sở khác không đọc được qua truy vấn thường.</summary>
    public int Prop { get; set; }

    public DbSet<Property> Properties => Set<Property>();
    public DbSet<TaxRate> TaxRates => Set<TaxRate>();
    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AuditLog> Audit => Set<AuditLog>();
    public DbSet<PermGroup> PermGroups => Set<PermGroup>();
    public DbSet<UserPref> Prefs => Set<UserPref>();
    public DbSet<ReportDef> ReportDefs => Set<ReportDef>();
    public DbSet<Sequence> Sequences => Set<Sequence>();
    public DbSet<StoredFile> Files => Set<StoredFile>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<RoomBlock> Blocks => Set<RoomBlock>();
    public DbSet<Season> Seasons => Set<Season>();
    public DbSet<DayRate> DayRates => Set<DayRate>();
    public DbSet<RatePlan> RatePlans => Set<RatePlan>();
    public DbSet<Promo> Promos => Set<Promo>();
    public DbSet<Channel> Channels => Set<Channel>();
    public DbSet<Guest> Guests => Set<Guest>();
    public DbSet<Partner> Partners => Set<Partner>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Stay> Stays => Set<Stay>();
    public DbSet<StayNight> Nights => Set<StayNight>();
    public DbSet<StayGuest> StayGuests => Set<StayGuest>();
    public DbSet<GuestRequest> Requests => Set<GuestRequest>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<Folio> Folios => Set<Folio>();
    public DbSet<FolioLine> FolioLines => Set<FolioLine>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<CashShift> Shifts => Set<CashShift>();
    public DbSet<PartnerReceipt> PartnerReceipts => Set<PartnerReceipt>();
    public DbSet<DailyStat> DailyStats => Set<DailyStat>();
    public DbSet<HkTask> HkTasks => Set<HkTask>();
    public DbSet<LostItem> LostItems => Set<LostItem>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Outlet> Outlets => Set<Outlet>();
    public DbSet<DiningTable> Tables => Set<DiningTable>();
    public DbSet<TableBooking> TableBookings => Set<TableBooking>();
    public DbSet<MenuCategory> MenuCategories => Set<MenuCategory>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();
    public DbSet<BreakfastLog> Breakfasts => Set<BreakfastLog>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<StockItem> StockItems => Set<StockItem>();
    public DbSet<StockBalance> Balances => Set<StockBalance>();
    public DbSet<StockMove> Moves => Set<StockMove>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<ServiceItem> Services => Set<ServiceItem>();
    public DbSet<ServiceResource> Resources => Set<ServiceResource>();
    public DbSet<ServiceBooking> ServiceBookings => Set<ServiceBooking>();
    public DbSet<ServiceUse> ServiceUses => Set<ServiceUse>();
    public DbSet<Venue> Venues => Set<Venue>();
    public DbSet<Event> Events => Set<Event>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        c.Properties<decimal>().HavePrecision(18, 4);
        c.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
        c.Properties<string>().HaveMaxLength(300);
        c.Properties<DateTimeOffset>().HaveConversion<UtcConverter>();
    }
    private class UtcConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, DateTimeOffset>(v => v.ToUniversalTime(), v => v);

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasPostgresExtension("btree_gist");
        foreach (var t in b.Model.GetEntityTypes().ToList())
        {
            foreach (var fk in t.GetForeignKeys()) fk.DeleteBehavior = DeleteBehavior.Restrict;
            if (typeof(IOwned).IsAssignableFrom(t.ClrType)) typeof(ResortDb).GetMethod(nameof(Filter), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.MakeGenericMethod(t.ClrType).Invoke(this, [b]);
        }
        b.Entity<Setting>().HasKey(x => x.Key);
        b.Entity<Sequence>().HasKey(x => x.Key);
        b.Entity<Property>(e => { e.HasIndex(x => x.Code).IsUnique(); foreach (var p in new[] { "Intro", "IntroEn", "Policy", "PolicyEn" }) e.Property(p).HasMaxLength(3000); });
        b.Entity<TaxRate>().HasIndex(x => new { x.Kind, x.From }).IsUnique();
        b.Entity<User>().HasIndex(x => x.UserName).IsUnique();
        b.Entity<AuditLog>(e => { e.HasIndex(x => new { x.PropertyId, x.At }); e.HasIndex(x => new { x.PropertyId, x.UserId, x.At }); e.Property(x => x.Detail).HasMaxLength(1000); e.Property(x => x.Module).HasMaxLength(40); e.Property(x => x.Kind).HasMaxLength(20); e.Property(x => x.Path).HasMaxLength(200); e.Property(x => x.Ip).HasMaxLength(60); });
        b.Entity<PermGroup>(e => { e.HasIndex(x => x.Name).IsUnique(); e.Property(x => x.Description).HasMaxLength(500); });
        b.Entity<UserPref>(e => { e.HasKey(x => new { x.UserId, x.Key }); e.Property(x => x.Key).HasMaxLength(120); e.Property(x => x.Value).HasMaxLength(200_000); });
        b.Entity<ReportDef>(e => { e.HasIndex(x => x.Code).IsUnique(); e.Property(x => x.Sql).HasMaxLength(20_000); e.Property(x => x.Params).HasMaxLength(5000); e.Property(x => x.Chart).HasMaxLength(1000); e.Property(x => x.Columns).HasMaxLength(5000); e.Property(x => x.Description).HasMaxLength(1000); });
        b.Entity<StoredFile>().HasIndex(x => x.Owner);
        b.Entity<RoomType>(e => { e.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique(); e.Property(x => x.Description).HasMaxLength(2000); e.Property(x => x.DescriptionEn).HasMaxLength(2000); });
        b.Entity<Room>().HasIndex(x => new { x.PropertyId, x.Number }).IsUnique();
        b.Entity<RoomBlock>().HasIndex(x => new { x.RoomId, x.From });
        b.Entity<Season>().HasMany(x => x.Prices).WithOne().HasForeignKey(x => x.SeasonId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<SeasonPrice>().HasIndex(x => new { x.SeasonId, x.RoomTypeId }).IsUnique();
        b.Entity<DayRate>().HasIndex(x => new { x.RoomTypeId, x.Date }).IsUnique();
        b.Entity<RatePlan>().HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();
        b.Entity<Promo>().HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();
        b.Entity<Channel>().HasMany(x => x.Allots).WithOne().HasForeignKey(x => x.ChannelId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Guest>(e => { e.HasIndex(x => x.Phone); e.HasIndex(x => x.IdNumber); e.Property(x => x.Preferences).HasMaxLength(1000); });
        b.Entity<Partner>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Reservation>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => new { x.ChannelId, x.ExternalRef }).IsUnique().HasFilter("\"ExternalRef\" IS NOT NULL");
            e.HasIndex(x => new { x.PropertyId, x.Arrival });
            e.Property(x => x.Note).HasMaxLength(2000); e.Property(x => x.GuestNote).HasMaxLength(2000);
        });
        b.Entity<Stay>(e =>
        {
            e.HasIndex(x => new { x.PropertyId, x.Arrival, x.Departure });
            e.HasMany(x => x.Nights).WithOne().HasForeignKey(x => x.StayId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Guests).WithOne().HasForeignKey(x => x.StayId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CK_Stay_Dates", "\"Departure\" > \"Arrival\" OR \"Status\" <> 'Booked'"));
        });
        b.Entity<StayNight>().HasIndex(x => new { x.StayId, x.Date }).IsUnique();
        b.Entity<StayGuest>().HasIndex(x => new { x.StayId, x.GuestId }).IsUnique();
        b.Entity<GuestRequest>().Property(x => x.Text).HasMaxLength(1000);
        b.Entity<Feedback>(e => { e.HasIndex(x => x.StayId).IsUnique(); e.Property(x => x.Comment).HasMaxLength(2000); e.Property(x => x.Reply).HasMaxLength(2000); });
        b.Entity<Folio>().HasIndex(x => x.Code).IsUnique();
        b.Entity<FolioLine>(e =>
        {
            e.HasIndex(x => new { x.StayId, x.Night }).IsUnique().HasFilter("\"Night\" IS NOT NULL AND \"VoidedAt\" IS NULL");
            e.HasIndex(x => x.Date);
        });
        b.Entity<Payment>(e => { e.HasIndex(x => x.Code).IsUnique(); e.HasIndex(x => x.Date); });
        b.Entity<CashShift>().HasIndex(x => new { x.PropertyId, x.UserId }).IsUnique().HasFilter("\"ClosedAt\" IS NULL");
        b.Entity<DailyStat>().HasIndex(x => new { x.PropertyId, x.Date }).IsUnique();
        b.Entity<HkTask>().HasIndex(x => new { x.PropertyId, x.Date });
        b.Entity<Ticket>(e => { e.HasIndex(x => x.Code).IsUnique(); e.Property(x => x.Text).HasMaxLength(2000); e.Property(x => x.Result).HasMaxLength(2000); });
        b.Entity<Outlet>(e => { e.Property(x => x.Intro).HasMaxLength(1000); e.Property(x => x.IntroEn).HasMaxLength(1000); });
        b.Entity<DiningTable>().HasIndex(x => new { x.OutletId, x.Name }).IsUnique();
        b.Entity<MenuItem>(e => { e.HasMany(x => x.Recipe).WithOne().HasForeignKey(x => x.MenuItemId).OnDelete(DeleteBehavior.Cascade); e.Property(x => x.Description).HasMaxLength(1000); e.Property(x => x.DescriptionEn).HasMaxLength(1000); });
        b.Entity<Order>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => new { x.PropertyId, x.OpenedAt });
            e.HasMany(x => x.Lines).WithOne(x => x.Order).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<OrderLine>().HasIndex(x => x.Status);
        b.Entity<BreakfastLog>().HasIndex(x => new { x.StayId, x.Date });
        b.Entity<Warehouse>().HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();
        b.Entity<StockItem>().HasIndex(x => x.Code).IsUnique();
        b.Entity<StockBalance>().HasIndex(x => new { x.WarehouseId, x.ItemId }).IsUnique();
        b.Entity<StockMove>().HasIndex(x => new { x.WarehouseId, x.At });
        b.Entity<Purchase>(e => { e.HasIndex(x => x.Code).IsUnique(); e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.PurchaseId).OnDelete(DeleteBehavior.Cascade); });
        b.Entity<ServiceItem>(e => { e.Property(x => x.Description).HasMaxLength(1000); e.Property(x => x.DescriptionEn).HasMaxLength(1000); });
        b.Entity<ServiceBooking>(e => { e.HasIndex(x => x.Code).IsUnique(); e.HasIndex(x => new { x.PropertyId, x.Start }); e.HasMany(x => x.Uses).WithOne(x => x.Booking).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade); });
        b.Entity<Event>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
            foreach (var p in new[] { "Note", "KitchenNote", "BanquetNote", "TechNote", "Timeline" }) e.Property(p).HasMaxLength(3000);
        });
    }
    private void Filter<T>(ModelBuilder b) where T : class, IOwned => b.Entity<T>().HasQueryFilter((Expression<Func<T, bool>>)(x => x.PropertyId == Prop));

    public override Task<int> SaveChangesAsync(bool all, CancellationToken ct = default)
    {
        foreach (var e in ChangeTracker.Entries<IOwned>())
            if (e.State == EntityState.Added && e.Entity.PropertyId == 0)
            {
                if (Prop == 0) throw new AppError("Chưa chọn cơ sở làm việc.");
                e.Entity.PropertyId = Prop;
            }
        return base.SaveChangesAsync(all, ct);
    }
}

public class DesignTime : IDesignTimeDbContextFactory<ResortDb>
{
    public ResortDb CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<ResortDb>().UseNpgsql("Host=localhost;Database=design").Options);
}
