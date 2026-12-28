# ResortHub: kế hoạch xây dựng

Hệ thống quản lý chuỗi resort, khách sạn, nhà hàng. Web và app di động dùng chung một máy chủ.

## 1. Phạm vi đã chốt

| Câu hỏi | Quyết định |
|---|---|
| Quy mô | Chuỗi nhiều cơ sở. Mỗi cơ sở có phòng, nhà hàng, giá, kho, quỹ riêng; danh mục hàng kho, khách, đối tác dùng chung toàn chuỗi |
| App di động | Khách lưu trú; buồng phòng, kỹ thuật; phục vụ, bếp; quản lý. Một app, đăng nhập bằng tài khoản nào thì ra màn hình của vai trò đó |
| Làm kỹ | Spa, hồ bơi, tour, sự kiện; kho và định lượng món; website đặt phòng; giá theo mùa và kênh OTA |
| Công nghệ | ASP.NET Core 10, PostgreSQL 18, React 19, Flutter, Docker. Cùng nền với SchoolHub, KeToan, SanXuat |

## 2. Các giai đoạn

1. Kế hoạch: tài liệu này.
2. UI/UX: `UI-UX.md`.
3. Dữ liệu và backend, có kiểm thử tự động trên PostgreSQL thật.
4. Web: trang quản lý và website khách.
5. App Flutter.
6. Đóng gói Docker, dữ liệu mẫu, kiểm tra toàn hệ thống.

## 3. Phân hệ

| Phân hệ | Chức năng |
|---|---|
| Đặt phòng | Tìm phòng trống theo loại, đặt lẻ và đoàn, giữ chỗ có hạn, cọc, danh sách chờ xác nhận tiền, đổi ngày, hủy có phí, không đến |
| Lễ tân | Sơ đồ phòng theo ngày, xếp phòng, nhận phòng, chuyển phòng, gia hạn, trả phòng, phụ thu trả muộn, khách đi cùng, danh sách khai báo tạm trú |
| Hóa đơn | Hóa đơn chung cho phòng, ăn uống, dịch vụ, minibar; tách hóa đơn, chuyển dòng, giảm trừ, hủy dòng có lý do, nhiều hình thức thanh toán, ghi nợ công ty |
| Chốt ngày | Tiền phòng tự ghi theo đêm, kiểm việc còn treo, chuyển ngày kinh doanh, lưu số liệu ngày |
| Giá | Giá theo loại phòng, ngày thường và cuối tuần, theo mùa, theo từng ngày; gói giá kèm bữa ăn; ngừng bán, số đêm tối thiểu; mã khuyến mại |
| Kênh bán | Website, OTA, đại lý, công ty; hoa hồng, chênh lệch giá, hạn mức phòng; API nhận đơn, trả phòng trống cho phần mềm quản lý kênh |
| Buồng phòng | Việc dọn tự sinh, phân công, bắt đầu, xong, kiểm phòng; minibar; đồ thất lạc |
| Kỹ thuật | Báo hỏng kèm ảnh, ưu tiên, khóa phòng, chi phí sửa |
| Nhà hàng | Nhiều điểm bán, sơ đồ bàn, đặt bàn, gọi món, màn hình bếp và bar, tách, chuyển bàn, trả ngay hoặc ghi vào phòng, kiểm khách ăn sáng |
| Kho | Kho theo điểm bán, giá vốn bình quân, đơn mua, nhận hàng, chuyển kho, hủy, kiểm kê, định lượng món tự trừ kho |
| Dịch vụ | Spa, hồ bơi, tour, xe đưa đón, giặt ủi: khung giờ, sức chứa, tự gán kỹ thuật viên và phòng, không trùng giờ |
| Sự kiện | Tiệc cưới, hội nghị: báo giá, giữ sảnh, cọc, lệnh phục vụ cho từng bộ phận |
| Khách hàng | Hồ sơ, lịch sử ở, điểm thưởng, yêu cầu riêng, đánh giá |
| Báo cáo | Công suất, giá bán bình quân, doanh thu mỗi phòng, doanh thu theo bộ phận và kênh, món bán chạy và giá vốn, kho, ca thu ngân, công nợ, so sánh các cơ sở |

## 4. Quy tắc nghiệp vụ

- **Không trùng phòng**: ràng buộc loại trừ của PostgreSQL trên (phòng, khoảng ngày). Ở mức loại phòng, số đã đặt không vượt số phòng còn dùng được trong từng đêm. Sảnh sự kiện và người, phòng của dịch vụ cũng được chặn trùng.
- **Ngày kinh doanh** riêng từng cơ sở, chỉ tăng khi chốt ngày. Doanh thu ghi vào ngày kinh doanh, không theo đồng hồ.
- **Giá niêm yết đã gồm phí phục vụ và thuế GTGT**. Hóa đơn tách ngược: giá trước phí = giá / (1 + phí) / (1 + thuế).
- **Thuế GTGT theo ngày hiệu lực**: 8% đến hết 31/12/2026, 10% từ 01/01/2027; rượu bia 10%. Sửa được ở mục Cơ sở, để cập nhật khi có văn bản mới.
- **Tiền phòng** ghi mỗi đêm đúng một lần, kể cả khi chốt ngày bị bấm lại. Trả phòng thì ghi nốt những đêm đã ở mà chưa ghi.
- **Không xóa chứng từ**: chỉ hủy, có lý do và người hủy.
- **Tiền mặt** chỉ thu, chi khi đã mở ca.
- **Trả phòng** chỉ khi hóa đơn hết nợ. Ghi nợ công ty phải trong hạn mức.
- **Món có định lượng** trừ kho lúc gửi bếp, theo giá vốn bình quân. Kho thiếu vẫn bán được nhưng tồn âm hiện trong cảnh báo; mọi phiếu nhập tay thì không được làm tồn âm.
- **Khách trên app** đăng nhập bằng mã đặt phòng và số điện thoại, chỉ thấy đơn của mình. Gọi món, đặt dịch vụ được ghi vào phòng khi đang ở.

## 5. Vai trò

| Vai trò | Việc chính |
|---|---|
| Quản trị chuỗi (Admin) | Mọi quyền, mọi cơ sở, tài khoản, cơ sở mới |
| Quản lý (Manager) | Mọi nghiệp vụ trong các cơ sở được giao, giá, duyệt mua hàng, hủy dòng tiền |
| Lễ tân (FrontDesk) | Đặt phòng, nhận trả phòng, hóa đơn, chốt ngày |
| Kinh doanh (Sales) | Đặt phòng, giá, kênh, sự kiện, đối tác |
| Tổ trưởng buồng (HkLead), Buồng phòng (Housekeeper) | Phân việc và kiểm phòng; dọn phòng, minibar, đồ thất lạc |
| Kỹ thuật (Technician) | Phiếu sửa chữa |
| Phục vụ (Waiter), Thu ngân (Cashier), Bếp bar (Kitchen) | Gọi món; tính tiền; chế biến |
| Dịch vụ (Spa) | Lịch spa, hồ bơi, tour |
| Thủ kho (Storekeeper) | Nhập, xuất, kiểm kê, đơn mua |
| Kế toán (Accountant) | Hóa đơn, công nợ, báo cáo |
| Khách (Guest) | Đơn của mình |

## 6. Dữ liệu

- Chuỗi: Property, User, TaxRate, AuditLog, Sequence, StoredFile, PermGroup, UserPref, ReportDef
- Phòng: RoomType, Room, RoomBlock, Season, SeasonPrice, DayRate, RatePlan, Promo, Channel, ChannelAllot
- Lưu trú: Guest, Partner, Reservation, Stay, StayNight, StayGuest, GuestRequest, Feedback
- Tiền: Folio, FolioLine, Payment, CashShift, PartnerReceipt, DailyStat
- Buồng, kỹ thuật: HkTask, LostItem, Ticket
- Nhà hàng: Outlet, DiningTable, TableBooking, MenuCategory, MenuItem, RecipeLine, Order, OrderLine, BreakfastLog
- Kho: Warehouse, StockItem, StockBalance, StockMove, Purchase, PurchaseLine
- Dịch vụ, sự kiện: ServiceItem, ServiceResource, ServiceBooking, Venue, Event, EventLine

## 7. Chưa nằm trong bản đầu

Kết nối trực tiếp API của Booking.com, Agoda (phải là đối tác được họ chứng nhận, nên hệ thống mở API cho phần mềm quản lý kênh); cổng thẻ, VNPay, MoMo; hóa đơn điện tử; khóa cửa từ, tổng đài; thông báo đẩy; bán phòng theo giờ; chấm công, tính lương.

## 8. Bổ sung: quản trị, báo cáo, giao diện

### Phân quyền

Bốn lớp, máy chủ kiểm ở từng API (`Core/Perms.cs`, khóa `tính năng.thao tác` gắn bằng `.Needs()`):

| Lớp | Cách làm |
|---|---|
| Nhóm quyền | `PermGroup`: tập khóa quyền. Mỗi vai trò có một nhóm hệ thống tạo sẵn với đúng quyền của vai trò trước đây; quyền mới thêm vào phần mềm được cấp cho nhóm hệ thống một lần theo cột mặc định |
| Người dùng | `User.GroupIds`, `Grants` (quyền riêng), `Denies` (cấm, thắng mọi quyền). Quyền thực tế nạp lại ở mỗi yêu cầu nên đổi quyền có hiệu lực ngay |
| Tính năng | Khoảng 90 thao tác chia theo 30 tính năng; nghiệp vụ dùng `Me.Can()` cho các ngưỡng như giảm giá trên 10%, hủy dòng ngày đã chốt |
| Vùng dữ liệu | `User.PropertyIds` và bộ lọc theo cơ sở của mọi bảng thuộc cơ sở |

Vai trò vẫn giữ để chọn trang mở đầu và lọc danh sách nhân viên. Các API chỉ đọc chưa gắn khóa riêng vẫn mở cho mọi nhân viên như trước, menu ẩn theo quyền xem.

### Nhật ký thao tác

Bộ lọc chung của `/api` ghi mọi yêu cầu ghi thành công (`AuditTrail`): phân hệ, loại (Thêm, Sửa, Xóa, Thao tác), đường dẫn, địa chỉ máy, dữ liệu gửi lên đã che mật khẩu. Nghiệp vụ tự ghi nhật ký thì chỉ bổ sung các cột đó. Ghi cả đăng nhập, đăng nhập sai, lần bị từ chối vì thiếu quyền. Không có API sửa, xóa nhật ký.

### Báo cáo

- Báo cáo chuẩn: các tab của `/bao-cao`, thêm Hủy và không đến, Nhập xuất tồn; danh mục ở `/danh-muc-bao-cao` gồm cả báo cáo nằm ở trang nghiệp vụ.
- Báo cáo động (`ReportDef`): câu SELECT hoặc WITH (cú pháp PostgreSQL), tham số, biểu đồ, cột tiền, nhóm được xem. Chạy trong giao dịch chỉ đọc, 15 giây, 5.000 dòng; chặn nhiều câu lệnh, từ khóa ghi, hàm hệ thống, cột mật khẩu. Tham số có sẵn: `@property`, `@properties`, `@user`, `@today`. Chín báo cáo mẫu tạo một lần (`Data/Starter.cs`), xóa rồi thì không tạo lại.

### Thiết lập riêng

`UserPref` (người dùng, khóa, giá trị JSON): giao diện, menu thu nhỏ, nhóm đang gập, cột bảng, số dòng mỗi trang, bảng điều khiển. Bản của người dùng có `UserId = 0` là mặc định chung do quản trị đặt.

### Ngôn ngữ

Website khách song ngữ sẵn. Trang quản lý: chữ viết bằng tiếng Việt trong mã, chọn tiếng Anh thì bộ dịch (`web/src/admin/i18n.ts`) thay chữ hiển thị theo từ điển `en.ts`, cả mẫu câu có số. Thông báo lỗi của máy chủ trả tiếng Anh khi có header `X-Lang: en` và câu đó có trong bảng dịch. Tài liệu hướng dẫn hiện chỉ có tiếng Việt.
