# DTool

App khay hệ thống cho Windows 11: đổi HDR và đầu ra âm thanh bằng 1-2 lần bấm. Không cần quyền quản trị.

- **Chuột phải** vào biểu tượng: chọn logic trong menu.
- **Chuột trái**: mở bảng nút, có hiện trạng thái.
- Mở `DTool.exe` lần nữa, hoặc chọn **Cài đặt**, để thêm và sửa logic.

Logic được lưu ở `%APPDATA%\DTool\logics.json`. Lỗi ngoài dự kiến được ghi vào `loi.txt` cùng thư mục.

Gỡ app: bỏ chọn "Khởi động cùng Windows", chọn **Thoát DTool**, rồi xóa `DTool.exe` và thư mục trên.

## Mã nguồn

Cần .NET SDK 10. Build được trên Windows và Linux:

    dotnet publish src/DTool.App -c Release -o out
    dotnet test DTool.slnx

- `src/DTool.Core`: đọc và đổi HDR, âm thanh; lưu và chạy logic. Phần đổi âm thanh dùng `IPolicyConfig`, không có tài liệu chính thức.
- `src/DTool.App`: khay, bảng nút, cửa sổ cài đặt.
- `src/DTool.Probe`: công cụ dòng lệnh để thử HDR và âm thanh.

Sửa format trước khi mở PR:

    dotnet format DTool.slnx
    dotnet tool restore
    dotnet xstyler --recursive --directory src --config Settings.XamlStyler

## CI và phát hành

- Mỗi PR chạy **CI**: kiểm tra format C# và XAML, build, test, đóng gói `DTool.exe`.
- Phát hành: vào tab **Actions > Release > Run workflow**, chọn nhánh `main` và phần cần tăng của số phiên bản. Quy trình này chỉ chạy tay và từ chối mọi nhánh khác.
