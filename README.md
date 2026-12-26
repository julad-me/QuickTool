# QuickTool

App nhỏ cho Windows 11, đưa những cài đặt nằm sâu (HDR, đầu ra âm thanh, tần số quét...) ra cạnh đồng hồ. Đổi bằng 1-2 lần bấm, không cần quyền quản trị, không gửi dữ liệu đi đâu.

<p>
  <img src="docs/anh/taskbar.png" alt="Nút đổi đầu ra âm thanh, nút HDR và biểu tượng QuickTool nằm cạnh đồng hồ">
</p>
<p>
  <img src="docs/anh/bang-nut.png" width="340" alt="Bảng nút trên nền sáng">
  <img src="docs/anh/bang-nut-toi.png" width="340" alt="Bảng nút trên nền tối">
</p>

## Cài đặt

1. Tải `QuickTool.exe` ở trang [Releases](https://github.com/julad-me/QuickTool/releases/latest) và đặt vào một thư mục cố định, ví dụ `Documents\QuickTool`.
2. Mở file. Nếu Windows chặn, xem [mục Smart App Control](#windows-chặn-quicktoolexe).
3. Bấm **Áp dụng** ở thẻ **Thiết lập nhanh**. QuickTool sẽ tự khởi động cùng Windows và đặt sẵn nút HDR, nút đổi đầu ra âm thanh cạnh đồng hồ.

Muốn nâng cấp: chuột phải vào biểu tượng QuickTool, chọn **Thoát QuickTool**, chép file mới đè lên file cũ rồi mở. Cấu hình được giữ nguyên.

## Cách dùng

| Muốn | Làm | Số lần bấm |
| --- | --- | --- |
| Bật tắt HDR, đổi loa và tai nghe | Bấm nút riêng cạnh đồng hồ | 1 |
| Chạy một logic | Bấm nút riêng cạnh đồng hồ, hoặc nhấn phím tắt | 1 |
| Đổi cài đặt khác | Bấm biểu tượng QuickTool rồi bấm nút trong bảng | 2 |
| Đưa một nút ra cạnh đồng hồ, đặt phím tắt, tạo lối tắt ngoài desktop | Chuột phải vào nút trong bảng | 2 |
| Tạo logic | Bấm **Tạo logic từ trạng thái hiện tại**, gõ tên, nhấn Enter | 2 |

Lăn chuột trên thanh âm lượng hoặc độ sáng cũng đổi được, không cần kéo.

**Logic** đổi nhiều cài đặt trong một lần bấm, ví dụ "Xem phim" bật HDR và chuyển sang tai nghe. Bấm lần nữa thì mọi thứ trở lại như trước khi chạy.

<img src="docs/anh/tao-logic.png" width="440" alt="Cửa sổ tạo logic">

## Đổi được những gì

| Nhóm | Có sẵn trong bảng | Bật thêm trong **Cài đặt QuickTool** |
| --- | --- | --- |
| Âm thanh | Âm lượng, tắt tiếng, đầu ra âm thanh, tắt mic | Mic đang dùng, âm lượng mic |
| Màn hình | HDR, độ sáng, tần số quét, tắt màn hình | Độ phân giải |
| Kết nối | Bluetooth, Wi-Fi, proxy | |
| Nguồn điện | Giữ máy luôn thức, chế độ nguồn | Tắt màn hình sau, máy ngủ sau |
| Giao diện | Nền tối, tự ẩn taskbar | Nền trong suốt, hiệu ứng động |
| Chuột và phím | Gia tốc chuột | Tốc độ chuột, bấm Shift 5 lần để bật Sticky Keys |
| File và desktop | Hiện file ẩn, hiện đuôi file, biểu tượng desktop | |

QuickTool chỉ hiện những gì máy có. Độ sáng cần màn hình rời có hỗ trợ DDC/CI. Khi chọn một tần số quét hoặc độ phân giải lần đầu, QuickTool hỏi lại và tự trở về như cũ sau 15 giây nếu không ai trả lời.

Lý do chưa có ánh sáng ban đêm, chế độ không làm phiền và vài cài đặt khác nằm trong [docs/cai-dat-windows.md](docs/cai-dat-windows.md).

## Windows chặn QuickTool.exe

`QuickTool.exe` chưa có chữ ký số, nên Smart App Control chặn nó và không có nút cho phép riêng một app. Kiểm tra ở **Bảo mật Windows > Kiểm soát ứng dụng và trình duyệt > Smart App Control**. Muốn chạy QuickTool thì phải tắt mục này. Theo [Microsoft](https://support.microsoft.com/windows/smart-app-control-faq-285ea03d-fa88-4d56-882e-6698afdb7003), các bản Windows mới cho bật lại mà không cần cài lại máy.

Nếu máy đã tắt Smart App Control mà vẫn hiện bảng xanh SmartScreen, chọn **Thông tin thêm > Vẫn chạy**.

## Dữ liệu và gỡ app

Cấu hình nằm ở `%APPDATA%\QuickTool\config.json`. Lỗi ngoài dự kiến được ghi vào `loi.txt` cùng thư mục.

Gỡ app: tắt **Khởi động cùng Windows** trong **Cài đặt QuickTool**, chọn **Thoát QuickTool**, rồi xóa `QuickTool.exe` và thư mục trên.

## Phát triển

Cần .NET SDK 10. Build được trên Windows và Linux:

```sh
dotnet test QuickTool.slnx
dotnet publish src/QuickTool.App -c Release -o out
```

`QuickTool.exe --demo` mở app với một máy giả, không đổi gì trên máy thật. Cấu trúc mã nguồn, cách thêm một cài đặt và những chỗ dễ sai nằm trong [AGENTS.md](AGENTS.md).

- **Mỗi PR** chạy [CI](.github/workflows/ci.yml): kiểm tra format, build, test, rồi bấm chuột thử vào `QuickTool.exe` trên một máy Windows thật.
- **Phát hành** bằng tay: vào [Actions > Release](https://github.com/julad-me/QuickTool/actions/workflows/release.yml), bấm **Run workflow** trên nhánh `main`. Quy trình chạy lại CI, tính số phiên bản mới và tạo bản phát hành có kèm `QuickTool.exe`.
