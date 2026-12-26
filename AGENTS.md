# Hướng dẫn cho agent

QuickTool là app khay hệ thống cho Windows 11: đổi các cài đặt nằm sâu (HDR, đầu ra âm thanh, tần số quét...) bằng 1-2 lần bấm. App dùng cho một người, không cần quyền quản trị, không gửi dữ liệu đi đâu.

Ưu tiên số một của chủ dự án: **người dùng phải thao tác ít nhất có thể**. Khi thêm tính năng, hãy đếm số lần bấm.

Tới hết bản 0.3.0, app có tên DTool. `src/QuickTool.App/OldName.cs` nhận lại cấu hình của tên cũ, và là chỗ duy nhất trong app còn giữ tên đó.

## Lệnh

Cần .NET SDK 10. Trên Ubuntu: `apt-get install -y dotnet-sdk-10.0`. Linux build được mọi project nhưng chỉ chạy được `QuickTool.Tests`, các test còn lại tự bỏ qua.

```sh
dotnet build QuickTool.slnx -c Release
dotnet test QuickTool.slnx -c Release
dotnet publish src/QuickTool.App -c Release -o out     # ra out/QuickTool.exe

# CI kiểm tra format, nên chạy ba lệnh này trước khi commit
dotnet format QuickTool.slnx
dotnet tool restore
dotnet xstyler --recursive --directory src --config Settings.XamlStyler
```

`QuickTool.exe --demo` mở app với một máy giả có đủ thiết bị và không đổi gì trên máy thật. Dùng nó để xem giao diện.

## Cấu trúc

| Thư mục | Việc |
| --- | --- |
| `src/QuickTool.Core` | Kiểu `Setting`, chạy và hoàn tác logic, đọc ghi cấu hình. Không gọi Windows, nên test được ở mọi nơi. |
| `src/QuickTool.Windows` | Mỗi file đọc và đổi một nhóm cài đặt qua API của Windows. |
| `src/QuickTool.App` | Giao diện WPF: biểu tượng taskbar, bảng nút, menu, phím tắt, các cửa sổ. |
| `tests/QuickTool.Tests` | Test phần lõi. |
| `tests/QuickTool.Windows.Tests` | Đổi thử từng cài đặt trên máy thật rồi trả lại. |
| `tests/QuickTool.E2E` | Bấm chuột và gõ phím vào `QuickTool.exe` đã đóng gói. |

Mọi thứ người dùng đổi được đều là một `Setting`. Bảng nút, menu, phím tắt, logic và cửa sổ Cài đặt chỉ biết tới kiểu này, nên không cần sửa chúng khi thêm cài đặt.

## Thêm một cài đặt

1. Kiểm tra trong [docs/cai-dat-windows.md](docs/cai-dat-windows.md) xem đã có ai xét chưa.
2. Viết hàm `Read()` trong `src/QuickTool.Windows`, trả về `Setting` với giá trị đang có. Máy không có thiết bị thì không trả về gì.
3. Thêm hàm đó vào `WindowsSettings.Sources`. Thứ tự ở đây là thứ tự nút trong bảng.
4. Đặt `Extra = true` nếu ít người cần, để bảng nút không bị dài.
5. Thêm một dòng vào `docs/cai-dat-windows.md`, và vào bảng trong `README.md` nếu nó hiện sẵn.

`WindowsSettingsTests` tự đổi thử cài đặt mới, không cần viết thêm test. `Id` được ghi vào cấu hình của người dùng, nên không đổi sau khi đã phát hành.

## Quy ước

- Chữ trên giao diện, chú thích, tài liệu và mô tả commit viết bằng tiếng Việt. Tên trong mã nguồn viết bằng tiếng Anh.
- Chú thích nói vì sao, không nói lại mã nguồn làm gì.
- Không thêm thư viện ngoài vào app khi .NET hoặc Windows đã có sẵn.
- Sau khi gửi lệnh phải đọc lại từ Windows để biết đã đổi thật chưa. `SettingsHub.Change` làm sẵn việc này.
- API không có tài liệu chỉ dùng khi không còn cách nào khác, và phải ghi rõ trong `docs/cai-dat-windows.md`.
- Báo lỗi phải nói người dùng làm gì tiếp theo, không chỉ đưa mã lỗi.

## Những chỗ dễ sai

- Không đặt `InvariantGlobalization`: WPF cần thông tin ngôn ngữ, thiếu nó thì app báo lỗi liên tục và không gõ được chữ. Bản 0.2.0 đã hỏng vì vậy.
- `bool` trong interface COM phải có `[MarshalAs(UnmanagedType.Bool)]`. Mặc định .NET chỉ dùng 2 byte, nên tắt tiếng sẽ sai.
- Hàm trong interface COM phải khai báo đủ và đúng thứ tự, kể cả hàm không dùng.
- Theme Fluent của WPF đặt lại nền cửa sổ mỗi khi Windows đổi màu, nên `NativeWindow.UseAcrylic` được gọi mỗi lần mở bảng.
- Trình đọc màn hình bật công tắc mà không tạo sự kiện `Click`. Công tắc cần làm việc ngay thì dùng `StateButton`.
- Độ phân giải kéo theo tần số quét. `DependsOn` và `ApplyOrder` giữ đúng thứ tự khi chạy và khi hoàn tác logic.
- Smart App Control chặn file chưa ký, và không có cách cho phép riêng một app. Đây không phải lỗi của app.

## CI và phát hành

- Làm trên nhánh riêng rồi mở PR vào `main`. Chủ dự án cho phép agent tự squash-merge khi CI đã xanh.
- Không bỏ qua, tắt hay nới lỏng test để CI xanh.
- Máy của GitHub không có âm thanh, HDR, Bluetooth, Wi-Fi và chỉnh độ sáng. Khi sửa các phần này, hãy nói rõ là chưa thử trên máy thật và nhờ chủ dự án thử.
- CI chụp màn hình từng bước. Sửa giao diện thì tải mục `anh-giao-dien` trong lần chạy CI về xem.
- Bản phát hành chỉ được tạo bằng tay, từ nhánh `main`: **Actions > Release > Run workflow**. Số phiên bản tính từ thẻ gần nhất, không cần sửa file nào.
