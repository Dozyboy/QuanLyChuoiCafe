# Phân công code - Nhóm 73

Đề tài: Quản lý chuỗi quán cà phê / trà sữa và định lượng nguyên liệu pha chế.
TV1: Minh (Bán hàng, Quản trị). TV2: Hiền (Kho, Công thức).
Mốc nộp báo cáo PDF và mã nguồn: **30/12/2026**. Ngưỡng số lượng lấy từ checklist "Nhóm 02 người".

## 1. Hiện trạng (25/12/2026)

| Phần | Trạng thái |
|---|---|
| Khung solution 4 project, cấu hình ngoài, script CSDL tự chạy | Xong |
| TV1: đăng nhập, phân quyền, bán hàng, ca làm, món, khuyến mãi, người dùng, báo cáo bán hàng | Xong |
| TV1: hủy đơn | Xong (frm_nv_hoa_don) |
| Strategy, Observer (cả bên phát và bên nhận), Factory Method | Xong |
| 52 ca test: 25 Bán hàng, 25 Kho, 2 dữ liệu mẫu | Đạt |
| TV2: toàn bộ phân hệ Kho | Đã cài đặt (7 form, 7 bảng, 25 test) |

Việc dùng công cụ AI được khai báo trong báo cáo. Bảng dưới là phần mỗi người phụ trách đọc hiểu, kiểm tra và phát triển tiếp.

## 2. Việc cụ thể từng người

| Hạng mục | TV1 - Minh | TV2 - Hiền |
|---|---|---|
| Nhánh BFD | F1 Quản trị, phân quyền; F2 Bán hàng; F3 Khuyến mãi, ca làm | F4 Nguyên liệu, công thức; F5 Nhập, xuất hủy, kiểm kê, cảnh báo; F6 Báo cáo kho và tổng hợp |
| Use case | Bán và thanh toán; hủy đơn; mở/đóng ca; khuyến mãi | Lập phiếu nhập; khai báo công thức; kiểm kê điều chỉnh; xuất hủy |
| Form nghiệp vụ | frm_nv_ban_hang, frm_nv_ca_lam, frm_nv_hoa_don, frm_bc_ban_hang | frm_nv_nhap_kho, frm_nv_xuat_huy, frm_nv_kiem_ke, frm_nv_canh_bao_ton, frm_bc_kho |
| Form danh mục | frm_dm_san_pham, frm_dm_nguoi_dung, frm_dm_khuyen_mai | frm_dm_nguyen_lieu, frm_dm_cong_thuc |
| Master-detail (từ 2 trở lên) | san_pham, hoa_don, nguoi_dung | cong_thuc, nhap_kho, nguyen_lieu |
| Lớp | Role, User, Branch, Shift, Category, Product, ProductSize, Order, OrderLine, Payment, Promotion | Ingredient, Supplier, Recipe, RecipeLine, StockLevel, PurchaseReceipt, PurchaseLine, StockMovement |
| Bảng | 11 bảng trong `Database/schema_banhang.sql` | 7 bảng trong `Database/schema_kho.sql` |
| Quan hệ n-n có thuộc tính | order_lines | recipe_lines, stock_levels, purchase_lines |
| Quy tắc nghiệp vụ | QT1-QT6, QT7 phía Bán hàng | QT7 phía Kho, QT8-QT13 |
| Báo cáo | Doanh thu theo chi nhánh/ngày; món bán chạy | Tồn kho và cảnh báo; tiêu hao thực tế so định mức; lãi gộp (tổng hợp) |
| Design pattern | Strategy; Observer - bên phát | Observer - bên nhận (trừ kho); Factory Method (xuất Excel/PDF) |
| Test (từ 9 mỗi người) | 25: 20 unit test (có giả lập Kho), 5 test tích hợp | 25: 18 unit test (có giả lập Bán hàng), 7 test tích hợp (trừ kho, rollback) |
| Sơ đồ sequence/state (từ 2) | Sequence thanh toán, sequence hủy đơn; state đơn hàng | Sequence duyệt phiếu nhập; state phiếu nhập |
| Dữ liệu mẫu (cộng lại từ 120 dòng, 2-3 tháng) | `seed_banhang.sql`: danh mục nền; `DemoDataSeeder`: đơn hàng 3 tháng | `seed_kho.sql`: nguyên liệu, nhà cung cấp, công thức; `DemoDataSeeder`: phiếu nhập, kiểm kê |

## 3. Quy tắc nghiệp vụ

| Mã | Nội dung | Chủ trì |
|---|---|---|
| QT1 | Chỉ bán khi đang mở ca; mỗi thu ngân tối đa một ca mở | TV1 |
| QT2 | Đơn có ít nhất một món; số lượng mỗi dòng 1-100 | TV1 |
| QT3 | Đơn giá chốt tại thời điểm bán | TV1 |
| QT4 | Khuyến mãi đúng hạn, đủ đơn tối thiểu; tiền giảm không vượt tạm tính | TV1 |
| QT5 | Tiền mặt không thiếu; chuyển khoản đúng số tiền | TV1 |
| QT6 | Đơn đã trả không sửa; hủy cần quyền, lý do, trong ca đang mở | TV1 |
| QT7 | Thanh toán và trừ kho cùng một giao dịch; lỗi thì hoàn tác cả hai | Chung |
| QT8 | Món chưa có công thức thì không bán được | TV2 |
| QT9 | Tồn kho không được âm | TV2 |
| QT10 | Tồn dưới mức tối thiểu thì cảnh báo | TV2 |
| QT11 | Phiếu nhập đã duyệt không được sửa | TV2 |
| QT12 | Chỉ quản lý ghi kiểm kê; chênh lệch phải có lý do; một dòng sai thì không ghi dòng nào | TV2 |
| QT13 | Hủy đơn đã pha chế thì không hoàn kho; nguyên liệu đã dùng vẫn tính vào giá vốn | Chung |

## 4. Hợp đồng ghép nối

- Bán hàng phát `OrderPaidEvent` (`src/Domain/Chung/OrderEvents.cs`). Mỗi dòng gồm `ProductSizeId`, tên món để báo lỗi, và `Quantity`.
- Kho cài `IOrderPaidHandler` bằng `StockLedgerHandler` (`src/Domain/Kho`), đăng ký tại `src/Data/Chung/ServiceGraph.cs`: `publisher.Subscribe(...)`.
- Hủy đơn không phát sự kiện: nguyên liệu đã pha nên kho không thay đổi.
- Handler chạy **trong giao dịch thanh toán**. Thiếu nguyên liệu thì ném `InsufficientStockException`, thiếu công thức thì ném `MissingRecipeException`; đơn tự hoàn tác.
- Để ghi cùng giao dịch: handler nhận chính giao dịch của đơn qua kiểu `IInventoryUnitOfWork` (`IUnitOfWork` kế thừa interface này), nên chỉ thấy repository của Kho và không biết SQLite.
- Kho không đọc hay ghi bảng của Bán hàng; Bán hàng không đụng bảng của Kho.
- Script mới đặt tên `schema_kho.sql`, `seed_kho.sql`: chương trình tự chạy.
- Menu: thêm một dòng `AddMenu(...)` với `Permission.ManageStock` trong `frm001_main`.
- Giao diện dùng lớp `Ui` để đồng nhất; tên form `frm_dm_*`, `frm_nv_*`.
- Test của Kho đặt trong `tests/Tests/Kho/`.

## 5. Phần chung

| Việc | Chủ trì | Người kia |
|---|---|---|
| ERD, biểu đồ lớp tổng, package diagram | Minh | Hiền bổ sung và kiểm tra phần Kho |
| README, đóng gói, chạy thử trên máy sạch | Minh | Hiền chạy thử |
| Video demo 3-5 phút | Hiền | Minh quay phần Bán hàng |
| Ghép báo cáo PDF | Hiền | Mỗi người viết phần của mình |
| Tự đánh giá checklist lần 2 | Cả hai | |

## 6. Lịch

| Tuần | TV1 - Minh | TV2 - Hiền |
|---|---|---|
| 26/11-02/12 | Nộp slide; form hóa đơn, hủy đơn | Cài môi trường, đọc hợp đồng, `schema_kho.sql`, lớp Kho |
| 03/12-09/12 | Khách hàng, tích điểm | Nguyên liệu, nhà cung cấp, công thức, handler trừ kho |
| 10/12-16/12 | Người dùng, khuyến mãi | Nhập kho, kiểm kê, xuất hủy/chuyển |
| 17/12-23/12 | Báo cáo doanh thu, test, sơ đồ | Báo cáo kho, Factory Method, test, sơ đồ |
| 24/12-29/12 | Dữ liệu mẫu, README | Dữ liệu mẫu, video, ghép báo cáo |
| 30/12 | Nộp | Nộp |

Ngày 25/12 nhóm rút gọn phạm vi: bỏ khách hàng và tích điểm, form nhà cung cấp, chuyển kho, khuyến mãi "mua X tặng 1", xuất CSV; kiểm kê và hủy đơn làm lại đơn giản hơn.

## 7. Quy trình Git

1. Mỗi người dùng tài khoản và email Git của chính mình.
2. Mỗi việc một nhánh: `feature/banhang-...` hoặc `feature/kho-...`.
3. Mở Pull Request, người kia xem rồi mới merge vào `main`.
4. Commit nhỏ, đều. Checklist yêu cầu từ 24 commit rải ít nhất 3 tuần, mỗi người 40-60% mã theo `git blame`. Không lùi ngày commit.
5. Trước khi push: `dotnet build` không cảnh báo, `dotnet test` đạt.
6. Khi vấn đáp, mỗi người phải tự giải thích được code và tự thêm một lớp mới vào pattern.
