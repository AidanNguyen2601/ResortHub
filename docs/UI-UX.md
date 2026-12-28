# ResortHub: thiết kế giao diện

## Ý tưởng

Khách nhìn thấy **đường chân trời của từng nơi**; nhân viên nhìn thấy **thời gian**. Website mở bằng tranh phong cảnh vẽ bằng mã, mỗi cơ sở một địa hình (vịnh, đồi thông, cồn cát) và đổi màu theo giờ trong ngày. Trang quản lý mở bằng sơ đồ phòng trải theo ngày. Loại phòng được giới thiệu bằng **mặt bằng** vẽ đúng diện tích, giường, ban công; khi cơ sở tải ảnh thật lên thì ảnh thay chỗ.

## Màu

| Tên | Mã | Dùng cho |
|---|---|---|
| Xanh đêm biển | `#12344D` | Chữ tiêu đề, thanh menu, nút chính trang quản lý |
| Men ngọc | `#2F8F83` | Liên kết, phòng đang ở, trạng thái tốt |
| Men nhạt | `#E3EFEC` | Nền phụ, ô đang chọn |
| Xoài | `#F5B82E` | Nút đặt phòng, việc cần làm hôm nay |
| Dâm bụt | `#C93A5B` | Lỗi, quá hạn, nợ |
| Nền | `#F6F9F9` | Nền trang |

Trạng thái luôn có chữ đi kèm màu.

## Chữ

Bricolage Grotesque cho tiêu đề và con số lớn; Be Vietnam Pro cho nội dung (dấu tiếng Việt đặt đúng, số thẳng cột). Chỉ viết hoa đầu câu.

## Website khách (song ngữ Việt, Anh)

```
+-------------------------------------------------+
| ResortHub        Cơ sở  Nhà hàng  Đơn của tôi EN |
|            (chân trời của cơ sở)                |
|  Vịnh Lam, Phú Quốc                             |
| [Cơ sở][Ngày đến][Ngày đi][Khách][Tìm phòng]    |
+-------------------------------------------------+
| Mặt bằng phòng | Tên, m2, giường, hướng         |
|                | Gói giá A   2.4tr   [Chọn]     |
|                | Gói giá B   2.9tr   [Chọn]     |
+-------------------------------------------------+
```

Luồng: tìm, chọn phòng và gói, điền thông tin, nhận mã đặt phòng kèm QR đặt cọc, theo dõi ở "Đơn của tôi".

## Trang quản lý

Menu trái theo bộ phận, chỉ hiện mục người dùng có quyền; góc trên là cơ sở đang làm và ngày kinh doanh.

- **Hôm nay**: khách đến, khách đi, đang ở, việc treo, công suất 14 ngày tới.
- **Sơ đồ phòng**: hàng là phòng, cột là ngày, thanh là lượt ở. Bấm ô trống để đặt, bấm thanh để mở đơn, kéo thanh sang hàng khác để đổi phòng.
- **Đơn đặt phòng**: một trang có đủ khách, phòng, giá từng đêm, hóa đơn, yêu cầu.
- **Nhà hàng**: sơ đồ bàn, bên trái món, bên phải phiếu.
- **Bếp**: thẻ phiếu theo giờ chờ, chữ to, một chạm chuyển trạng thái.
- **Lịch dịch vụ**, **Sự kiện**, **Giá**: lịch theo ngày.

## App

Thanh dưới tối đa năm mục. Nút chính cao 52 px trở lên, đặt trong tầm ngón cái.

| Vai trò | Các mục |
|---|---|
| Khách | Kỳ nghỉ, Gọi món, Dịch vụ, Hóa đơn |
| Buồng phòng | Dọn phòng, Phòng (ghi minibar), Khách cần, Báo hỏng, Thất lạc |
| Kỹ thuật | Cần sửa, Tất cả phiếu |
| Phục vụ, thu ngân | Bàn, Mang ra, Khách cần, Báo hỏng |
| Bếp bar | Bếp và quầy bar, Hết món, Báo hỏng |
| Lễ tân | Hôm nay (nhận phòng), Phòng, Khách cần, Chờ cọc, Báo hỏng |
| Quản lý | Hôm nay, Phòng, Doanh thu, Chờ duyệt, Khách cần |

## Chất lượng

Dùng được bằng bàn phím, thấy rõ ô đang chọn, chữ tương phản từ 4.5:1, tôn trọng thiết lập giảm chuyển động, website dùng tốt từ màn hình 360 px.

## Cấu hình giao diện, menu, bảng

- Mỗi người chọn: vị trí menu (trái, phải, trên, dưới), kiểu menu (nền màu chủ đạo hoặc sáng), chế độ sáng, tối, theo máy, màu chủ đạo, phông, cỡ chữ, bo góc, thu gọn khoảng cách. Lưu theo tài khoản; quản trị đặt được mặc định chung. Màu trong `admin.css` đều là biến CSS để chế độ tối và màu chủ đạo áp được cho mọi trang.
- Menu thu nhỏ còn biểu tượng (Ctrl+B), gập từng nhóm, gập hoặc mở tất cả (Alt+−, Alt+=), tìm nhanh chức năng (Ctrl+K), bảng phím tắt (Shift+?), hướng dẫn của trang đang xem (Alt+H).
- Mọi bảng: 20, 50, 100 dòng mỗi trang; ẩn hiện, kéo đổi thứ tự, kéo đổi độ rộng từng cột; xuất Excel theo đúng cột đang hiện.
- Bảng điều khiển theo ô: chỉ số, biểu đồ, danh sách, báo cáo động, ghi chú; kéo đổi chỗ, đổi cỡ.
- Hướng dẫn sử dụng và kịch bản nghiệp vụ nằm trong `web/src/admin/help/`, hiện ở mục Trợ giúp.
