# Quản lý chuỗi quán cà phê / trà sữa

Bài tập lớn môn Lập trình hướng đối tượng (MI4090) - Nhóm 73.
C# .NET 8, Windows Forms, SQLite. Hai phân hệ Bán hàng và Kho đã cài đặt, 52 ca kiểm thử đạt (`dotnet test`). Phân công: [PHANCONG.md](PHANCONG.md).

## Chạy thử

Yêu cầu: Windows và .NET 8 SDK.

```
dotnet build
dotnet test
dotnet run --project src/App
```

Cơ sở dữ liệu `cafe.db` được tạo tự động ở lần chạy đầu. Đường dẫn đổi trong `src/App/appsettings.json`. Nếu còn `cafe.db` của phiên bản cũ thì xóa đi vì cấu trúc bảng đã đổi.

Nạp dữ liệu mẫu ba tháng (01/09-30/11/2026) vào CSDL chưa có đơn hàng: `dotnet run --project src/App -- --seed-demo`.

Tài khoản demo (chỉ để chạy thử trên máy cá nhân), mật khẩu chung `Demo@123`:

| Tài khoản | Vai trò |
|---|---|
| `quanly` | Quản lý chuỗi |
| `thungan` | Thu ngân |
| `thukho` | Thủ kho |
| `thungan2`, `thukho2` | Thu ngân, thủ kho của chi nhánh 2 |

Thứ tự dùng: đăng nhập, mở ca, bán hàng, đóng ca.

## Cấu trúc

| Thư mục | Nội dung |
|---|---|
| `src/Domain` | Lớp nghiệp vụ, dịch vụ, giao diện; không phụ thuộc UI hay SQL |
| `src/Data` | Truy cập SQLite bằng truy vấn tham số, giao dịch |
| `src/App` | Windows Forms |
| `tests/Tests` | Unit test và test tích hợp (xUnit) |
| `Database` | Script tạo bảng và dữ liệu nền |

Mỗi project chia ba thư mục: `BanHang` (Minh), `Kho` (Hiền), `Chung`.

## Design pattern đã cài

- **Strategy**: `src/Domain/BanHang/DiscountStrategies.cs` - các cách tính khuyến mãi.
- **Observer**: `src/Domain/Chung/OrderEvents.cs`, `src/Domain/Kho/StockLedgerHandler.cs` - thanh toán đơn phát sự kiện để phân hệ Kho trừ nguyên liệu trong cùng giao dịch.
- **Factory Method**: `src/Domain/Chung/Reporting.cs` - chọn bộ xuất báo cáo Excel, PDF.
