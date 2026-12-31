# Kịch bản nghiệp vụ

Các tình huống dưới đây đi trọn một vòng nghiệp vụ, làm được ngay trên dữ liệu mẫu. Mỗi kịch bản ghi rõ tài khoản nên dùng, các bước và điều cần kiểm tra sau khi làm. Mật khẩu các tài khoản mẫu là `DEMO_PASSWORD` trong tệp `.env`.

| Tài khoản | Vai trò | Cơ sở |
|---|---|---|
| admin | Quản trị chuỗi | tất cả |
| quanly | Quản lý | cả ba |
| sale | Kinh doanh (có thêm quyền xem báo cáo) | cả ba |
| ketoan | Kế toán, thêm nhóm Kiểm soát nội bộ | cả ba |
| kho | Thủ kho | cả ba |
| letan | Lễ tân, nhóm Trưởng ca lễ tân | Vịnh Lam |
| letan2 | Lễ tân | Đồi Sương |
| letan3 | Lễ tân, bị cấm hủy dòng hóa đơn | Cồn Gió |
| tobuong, buong1, buong2 | Tổ trưởng buồng, buồng phòng | cả ba |
| kythuat | Kỹ thuật | cả ba |
| phucvu, thungan, bep | Phục vụ, thu ngân, bếp | cả ba |
| spa | Dịch vụ | cả ba |

Dữ liệu mẫu đã diễn lại khoảng ba tuần kinh doanh của ba cơ sở: đơn đặt từ nhiều kênh, khách đang ở, bàn đang ăn, việc dọn đang làm, phiếu sửa, đơn mua chờ duyệt, sự kiện sắp tới, đơn hủy, khách không đến, công nợ đã thu một phần, nhật ký đăng nhập.

## 1. Khách đặt phòng trên website, chuyển khoản cọc

**Mục tiêu**: đơn từ website được giữ chỗ có hạn, lễ tân đối chiếu tiền rồi xác nhận.

1. Mở website khách, chọn **Vịnh Lam**, ngày đến sau hôm nay 10 ngày, 2 đêm, 2 khách. Chọn phòng và gói **Phòng kèm bữa sáng**, điền thông tin, đặt.
2. Trang đơn hiện mã đặt phòng và mã QR chuyển khoản cọc 30%. Bấm báo đã chuyển khoản.
3. Đăng nhập `letan`. Mục **Đặt phòng** có số chờ màu vàng. Mở đơn, đối chiếu tiền, bấm **Thu cọc** với hình thức chuyển khoản.

**Kiểm tra**: đơn chuyển sang Đã xác nhận; hóa đơn có phiếu cọc; nếu không báo chuyển khoản, sau thời gian giữ chỗ đơn tự hết hạn và trả phòng về để bán.

## 2. Đặt phòng đoàn qua đại lý, ghi nợ

1. `sale`: mục **Đặt phòng**, **Đặt phòng**, chọn 5 phòng cùng loại, kênh **Du lịch Sao Biển**, đặt tên đoàn.
2. Giá áp chênh lệch của kênh; tiền phòng sẽ ghi nợ đối tác.
3. Khi đoàn trả phòng, lễ tân thu bằng **Ghi nợ đối tác**.
4. `ketoan`: mục **Đối tác, công nợ**, **Sổ nợ** của đại lý, **Ghi tiền đối tác trả** khi nhận chuyển khoản.

**Kiểm tra**: sổ nợ giảm đúng số tiền; ghi nợ vượt hạn mức bị chặn.

## 3. Nhận phòng, khách đi cùng, khai báo tạm trú

1. `letan`: **Hôm nay**, danh sách khách đến. Mở một đơn, **Xếp phòng** nếu chưa có phòng (chỉ phòng sạch mới nhận được).
2. **Khách và giấy tờ**: thêm người đi cùng với giấy tờ tùy thân.
3. **Nhận phòng**.
4. Mục **Khách hàng**, tab **Khai báo tạm trú**, chọn ngày, xuất Excel.

**Kiểm tra**: phòng chuyển Đang ở trên sơ đồ; danh sách tạm trú có cả khách đi cùng.

## 4. Trong thời gian ở: ăn uống, spa, minibar, yêu cầu

1. `phucvu`: **Bàn và gọi món**, mở phiếu bàn, gọi món, gửi bếp. `bep`: **Màn hình bếp**, chuyển món sang Đang làm, Sẵn sàng.
2. `thungan`: **Tính tiền**, chọn **Ghi vào phòng**, tìm số phòng khách.
3. `spa`: **Lịch dịch vụ**, **Đặt dịch vụ** massage cho khách, khung giờ trống; làm xong **Xong, tính tiền** ghi vào phòng.
4. `buong1`: **Dọn phòng**, ghi **Minibar** cho phòng đó.
5. Khách gửi yêu cầu từ app (hoặc lễ tân **Ghi yêu cầu**); buồng phòng nhận và báo xong.

**Kiểm tra**: hóa đơn phòng có đủ dòng ăn uống, spa, minibar; món có định lượng đã trừ kho bếp; khung giờ spa đã đặt không đặt trùng được.

## 5. Trả phòng, phụ thu, nhiều hình thức thanh toán, tách hóa đơn

1. `letan`: mở đơn khách đi hôm nay. Hóa đơn hiện số còn nợ.
2. Khách công ty muốn hóa đơn riêng tiền phòng: chọn các dòng tiền phòng, chuyển sang hóa đơn mới, sửa thông tin xuất hóa đơn công ty.
3. Thu một phần thẻ, một phần chuyển khoản bằng **Thu, hoàn tiền**.
4. **Trả phòng**; nếu quá giờ, hệ thống gợi ý phụ thu trả muộn.

**Kiểm tra**: chỉ trả phòng được khi hóa đơn hết nợ; phòng chuyển Bẩn và sinh việc dọn.

## 6. Hủy phòng có phí, khách không đến

1. `letan`: mở một đơn sắp đến, **Hủy đơn**. Hệ thống tính phí theo gói giá (gói không hoàn mất cọc, gói có hoàn miễn phí trước số ngày quy định).
2. Thử tích miễn phí hủy: lễ tân thường bị chặn. Tài khoản `letan` thuộc nhóm Trưởng ca nên được phép.
3. Đơn đã qua ngày đến mà khách không tới: **Không đến**.

**Kiểm tra**: báo cáo **Hủy và không đến** và báo cáo động **Đơn hủy và không đến** có đơn vừa hủy.

## 7. Chốt ngày

1. `letan` cuối ngày: **Chốt ngày**, xem việc còn treo.
2. Đóng ca thu ngân, xử lý khách quá giờ, rồi chốt.

**Kiểm tra**: ngày kinh doanh tăng một ngày; tiền phòng đêm vừa qua ghi vào hóa đơn mọi phòng đang ở; bấm chốt lại không ghi trùng; báo cáo công suất có thêm ngày mới.

## 8. Buồng phòng: phân việc, dọn, kiểm

1. `tobuong`: **Dọn phòng**, chọn các việc, phân cho `buong1`, `buong2`.
2. `buong1` (trên app hoặc web): **Bắt đầu**, **Dọn xong**.
3. `tobuong`: kiểm, **Đạt** hoặc **Dọn lại**.

**Kiểm tra**: phòng chuyển Đã kiểm, lễ tân nhận phòng được; báo cáo **Năng suất buồng phòng** tính số phòng và phút mỗi phòng.

## 9. Báo hỏng, khóa phòng để sửa

1. `buong2`: **Sửa chữa**, **Báo hỏng** máy lạnh phòng 1xx, mức Gấp, kèm ảnh.
2. `kythuat`: **Nhận sửa**, **Khóa phòng** đến ngày dự kiến xong; sửa xong ghi kết quả, chi phí, **Sửa xong**, mở khóa phòng.

**Kiểm tra**: phòng khóa không bán được trên website và sơ đồ; báo cáo động **Phiếu sửa chữa và chi phí** có phiếu và chi phí.

## 10. Nhà hàng: giảm giá, hủy món, tách phiếu

1. `phucvu` mở phiếu, gọi món, gửi bếp. Muốn hủy một món đã gửi: phục vụ bị chặn, `thungan` hủy được kèm lý do; kho được trả lại nguyên liệu.
2. `thungan` giảm giá 10% được; giảm 15% bị chặn, cần `quanly`.
3. Tách phiếu cho hai nhóm khách trả riêng.

**Kiểm tra**: nhật ký thao tác có dòng giảm giá, hủy món với người làm; báo cáo **Món ăn** tính giá vốn theo định lượng.

## 11. Kho: đơn mua cần duyệt, nhập kho, kiểm kê

1. `kho`: **Mua hàng**, **Lập đơn mua** 80 kg cá mú (vượt hạn mức 20 triệu): đơn chờ duyệt.
2. `quanly`: **Duyệt đơn**.
3. `kho`: hàng về, **Nhập kho** theo số thực nhận. Cuối tháng **Kiểm kê** kho minibar.

**Kiểm tra**: giá vốn bình quân cập nhật; báo cáo **Nhập xuất tồn** khớp; báo cáo động **Hàng dưới mức tồn tối thiểu** bớt mặt hàng vừa nhập.

## 12. Sự kiện: báo giá, giữ sảnh, cọc, lệnh phục vụ

1. `sale`: **Sự kiện**, **Tạo sự kiện** tiệc cưới 150 khách ở Sảnh Hải Đăng; lập báo giá theo dòng (sảnh, thực đơn, đồ uống, trang trí).
2. **Giữ sảnh**: thử tạo sự kiện khác trùng giờ, cùng sảnh: bị chặn.
3. `ketoan`: thu cọc. `sale`: **Chốt sự kiện**, **In lệnh phục vụ**.

**Kiểm tra**: bảng điều khiển ô **Sự kiện 7 ngày tới** có sự kiện; hóa đơn sự kiện có cọc.

## 13. Giá theo mùa và kênh OTA

1. `sale`: **Giá và kênh bán**, lịch giá. Đặt giá ngày 31/12 cao hơn, số đêm tối thiểu 2.
2. Xem mùa **Tết Dương lịch** đã có giá riêng.
3. Kênh **OTA A**: hoa hồng 17%, chênh lệch giá 10%. `quanly` cấp khóa API cho phần mềm quản lý kênh.

**Kiểm tra**: tìm phòng ngày 31/12 một đêm báo cần tối thiểu 2 đêm; giá trên kênh OTA cao hơn giá trực tiếp đúng tỷ lệ.

## 14. Phân quyền: nhóm Trưởng ca lễ tân

1. `admin`: **Phân quyền**, tab **Nhóm quyền**. Xem nhóm **Trưởng ca lễ tân** (dữ liệu mẫu): lễ tân cộng quyền miễn phí hủy, hủy phiếu thu, xem báo cáo, nhật ký.
2. Tab **Kiểm tra quyền**, chọn `letan`: thấy từng quyền đến từ nhóm nào. Chọn quyền **Hóa đơn: hủy dòng trong ngày**: `letan3` không có vì bị cấm riêng.
3. Tab **Người dùng**, **Giao quyền** cho `letan2`: thêm nhóm Trưởng ca. Đăng nhập `letan2`: menu có thêm **Báo cáo chuẩn**, **Nhật ký thao tác**.
4. Thử với `phucvu`: mở một địa chỉ báo cáo bằng tay: bị đưa về trang chủ; gọi thẳng API bị máy chủ từ chối và ghi nhật ký.

**Kiểm tra**: đổi quyền có hiệu lực ngay; `letan2` vẫn chỉ thấy dữ liệu Đồi Sương (vùng dữ liệu không đổi).

## 15. Nhật ký thao tác

1. `quanly`: **Nhật ký thao tác**, khoảng 7 ngày. Thống kê đầu trang cho biết ai thao tác nhiều, phân hệ nào.
2. Lọc loại **Từ chối** để xem các lần thiếu quyền; lọc **Đăng nhập** xem giờ, máy đăng nhập.
3. Lọc người dùng `thungan`, phân hệ **Bàn và gọi món**: thấy dòng giảm giá ở kịch bản 10.

## 16. Báo cáo động và bảng điều khiển

1. `admin`: **Báo cáo động**, **Tạo báo cáo**. Ví dụ đếm khách theo kênh:

```
SELECT c."Name" AS "Kênh", COUNT(*) AS "Số đơn", SUM(r."Departure" - r."Arrival") AS "Đêm phòng"
FROM "Reservations" r JOIN "Channels" c ON c."Id" = r."ChannelId"
WHERE r."PropertyId" = @property AND r."Arrival" BETWEEN @from AND @to
GROUP BY c."Name" ORDER BY 2 DESC
```

2. Thêm tham số `from` (ngày, mặc định `today-30`) và `to` (ngày, mặc định `today`). Biểu đồ **Thanh ngang**, nhãn **Kênh**, giá trị **Số đơn**. **Chạy thử**, **Lưu báo cáo**.
3. Thử câu `DELETE FROM "Guests"`: bị từ chối, dữ liệu không đổi.
4. `quanly`: mở báo cáo, **Thêm vào bảng điều khiển**. Mở **Bảng điều khiển**, **Sắp xếp**, kéo ô báo cáo lên đầu, làm rộng 4 cột.
5. `admin` đặt bảng của mình làm mặc định cho mọi người: tài khoản chưa tự sắp xếp thấy bảng đó.

## 17. Giao diện và ngôn ngữ

1. Bất kỳ tài khoản: **Giao diện**, đặt menu bên phải, chế độ tối, màu men ngọc, cỡ chữ lớn.
2. Bấm **EN**: toàn bộ trang chuyển tiếng Anh; dữ liệu nhập (tên khách, ghi chú) giữ nguyên.
3. Ctrl + B thu nhỏ menu, Alt + − thu gọn các nhóm, Ctrl + K gõ "chot ngay" để mở Chốt ngày.
4. Mở **Báo cáo chuẩn**, tab **Hủy và không đến**, bấm ngôi sao cạnh tiêu đề: trang vào nhóm **Yêu thích** đầu menu. Ghim thêm **Chốt ngày**, kéo lên đầu nhóm, rồi bấm Alt + 1 ở trang bất kỳ để mở Chốt ngày.
5. Đăng nhập trên máy khác: giao diện, menu, cấu hình cột, trang yêu thích vẫn như đã chỉnh.
