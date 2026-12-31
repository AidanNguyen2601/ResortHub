# ResortHub

Quản lý chuỗi resort, khách sạn, nhà hàng: website đặt phòng cho khách, trang quản lý cho nhân viên và một app di động dùng chung cho khách và nhân viên.

ASP.NET Core 10, PostgreSQL 18, React 19, Flutter, Docker.

## Chạy

1. Mở Docker Desktop.
2. Bấm đúp `ChayDocker.bat`. Lần đầu tệp này tạo `.env` với mật khẩu ngẫu nhiên, chọn cổng web còn trống từ 8210, build và tạo dữ liệu mẫu.
3. Mở `http://localhost:8210` (website khách) và `http://localhost:8210/admin` (trang quản lý). Nếu cổng khác 8210, xem `WEB_PORT` trong `.env`.

Chạy lại `ChayDocker.bat` để cập nhật sau khi sửa mã. CSDL được sao lưu vào `backups` trước mỗi lần cập nhật. Nhật ký ở `run.log`.

Container `resorthub-web`, `resorthub-postgres` và hai volume `resorthub_resorthub-db`, `resorthub_resorthub-files` là của riêng sản phẩm này. PostgreSQL không mở cổng ra ngoài.

## Tài khoản

`admin` dùng `ADMIN_PASSWORD`, các tài khoản mẫu dùng `DEMO_PASSWORD`, đều trong `.env`.

| Tài khoản | Vai trò | Cơ sở |
|---|---|---|
| admin | Quản trị chuỗi | tất cả |
| quanly | Quản lý | cả ba |
| sale | Kinh doanh: giá, kênh, sự kiện | cả ba |
| ketoan | Kế toán | cả ba |
| kho | Thủ kho | cả ba |
| letan, letan2, letan3 | Lễ tân | Vịnh Lam, Đồi Sương, Cồn Gió |
| tobuong | Tổ trưởng buồng phòng | cả ba |
| buong1, buong2 | Buồng phòng | cả ba |
| kythuat | Kỹ thuật | cả ba |
| phucvu, thungan, bep | Phục vụ, thu ngân nhà hàng, bếp | cả ba |
| spa | Dịch vụ | cả ba |

Khách vào app bằng mã đặt phòng và số điện thoại đã đặt. Lấy mã ở trang quản lý, mục Đặt phòng, tab Đang ở.

## App di động

Bấm đúp `mobile\BuildApp.bat` (cần Flutter). Tệp cài đặt: `mobile\build\app\outputs\flutter-apk\app-release.apk`. Nhật ký ở `mobile\build-log.txt`.

Để điện thoại trong cùng mạng Wi-Fi dùng được: đổi `WEB_BIND=0.0.0.0` trong `.env`, chạy lại `ChayDocker.bat`, cho phép cổng qua tường lửa Windows, rồi ở màn hình đăng nhập của app nhập `http://<IP máy tính>:8210`.

## Khi triển khai thật

- Để trống `DEMO_PASSWORD` trước lần chạy đầu tiên để không có dữ liệu mẫu.
- Đặt sau máy chủ có HTTPS, bỏ `usesCleartextTraffic` trong AndroidManifest của app.
- Nhập tài khoản ngân hàng thật ở Thiết lập. Dữ liệu mẫu dùng số tài khoản giả, không chuyển tiền vào đó.
- Kiểm tra bảng thuế suất ở Thiết lập, mục Thuế: dữ liệu ban đầu là 8% đến hết 31/12/2026 và 10% từ 01/01/2027.

## Phát triển

```
dotnet test            # cần PostgreSQL, đổi máy chủ bằng biến TEST_PG
cd web && npm run dev  # cổng 5210, gọi API ở 8210
cd web && npm test     # kiểm thử giao diện: logic và thao tác trên component (Vitest, jsdom)
```

Kế hoạch, quy tắc nghiệp vụ và phân quyền: `docs/KE-HOACH.md`. Thiết kế giao diện: `docs/UI-UX.md`. Cổng cho phần mềm quản lý kênh: `/api/ota`, khóa cấp ở mục Giá và kênh bán.

## Ví PayHub
Khách đặt cọc bằng ví PayHub ở trang đơn đặt phòng, đơn được xác nhận ngay; khi đang ở thì trả được hóa đơn phòng. App khách chưa có nút này, dùng trang web. Khoản không ghi nhận được (đơn đã hủy, đã trả đủ) được hoàn tự động về ví của khách. Nhân viên hoàn tiền hoặc hủy phiếu ở đây thì cần hoàn riêng trên cổng shop của PayHub.

Bật bằng `NoiHeThong.bat` trong thư mục PayHub. Muốn tắt: xóa các dòng `PAYHUB_` trong `.env` rồi chạy lại `ChayDocker.bat`. Tiền vào PayHub nằm ở tài khoản shop của hệ thống này tới khi quyết toán về ngân hàng.

## Quản trị, báo cáo, giao diện

- **Phân quyền** theo nhóm quyền, người dùng (quyền riêng, quyền cấm), tính năng và vùng dữ liệu (cơ sở): mục Quản lý, Phân quyền, có tab kiểm tra ai có quyền gì và vì sao. Mỗi vai trò có sẵn một nhóm hệ thống với quyền như trước.
- **Nhật ký thao tác** tự ghi mọi thao tác ghi dữ liệu, đăng nhập và lần bị từ chối.
- **Báo cáo chuẩn**, **danh mục báo cáo** và **báo cáo động** viết bằng SQL chỉ đọc, gắn được lên **bảng điều khiển** theo ô.
- **Giao diện** do từng người chọn: menu trái, phải, trên, dưới; sáng, tối; màu, phông, cỡ chữ. Menu thu nhỏ, gập nhóm, phím tắt. Bảng chọn 20, 50, 100 dòng, ẩn hiện, kéo đổi chỗ, đổi độ rộng cột.
- **Tiếng Việt, tiếng Anh** ở trang quản lý (nút EN/VI).
- **Hướng dẫn sử dụng** và **kịch bản nghiệp vụ** làm theo trên dữ liệu mẫu: mục Trợ giúp, hoặc đọc `web/src/admin/help/`.

CSDL đang có dữ liệu thì lần chạy đầu sau khi cập nhật sẽ tạo nhóm quyền hệ thống, gán cho mọi tài khoản theo vai trò và thêm báo cáo động mẫu; dữ liệu cũ giữ nguyên.
