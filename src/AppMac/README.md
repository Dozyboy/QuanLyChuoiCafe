# Bản giao diện cho macOS

Giao diện phụ viết bằng Avalonia (C#) để chạy trên máy Mac. Dùng lại nguyên vẹn `src/Domain` và `src/Data`; bản chính vẫn là Windows Forms ở `src/App`. Project này không nằm trong `QuanLyChuoiCafe.sln` nên không ảnh hưởng bản Windows.

Có: đăng nhập, ca làm, bán hàng, hóa đơn, cảnh báo tồn, nhập kho, xuất hủy, kiểm kê, 5 báo cáo và xuất Excel.
Chưa có: các form danh mục (món, khuyến mãi, người dùng, nguyên liệu, công thức), thêm nhà cung cấp, xuất PDF.

- Chạy từ mã nguồn (cần .NET 8 SDK): `dotnet run --project src/AppMac`
- Đóng gói thành `QuanLyChuoiCafe.app` (máy chip Apple): `src/AppMac/dong_goi.sh`
- Dữ liệu nằm ở `~/Library/Application Support/QuanLyChuoiCafe/cafe.db`, lần chạy đầu tự nạp dữ liệu mẫu ba tháng bằng `DemoDataSeeder`.
- Trả về dữ liệu mẫu ban đầu: thoát chương trình, chạy `rm ~/Library/Application\ Support/QuanLyChuoiCafe/cafe.db`, rồi mở lại.
