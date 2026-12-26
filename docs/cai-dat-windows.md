# Windows cho phép app đổi những cài đặt nào

Danh sách những gì QuickTool đã làm, và những gì đã xét nhưng chưa làm. Hãy đọc trước khi thêm cài đặt mới.

## Đã có trong QuickTool

"Có tài liệu" nghĩa là Microsoft mô tả cách này chính thức, nên ít khả năng hỏng sau một bản cập nhật Windows.

| Cài đặt | Cách đổi | Có tài liệu | Đã thử trên |
| --- | --- | --- | --- |
| HDR từng màn hình | `DisplayConfigSetDeviceInfo` | Có | Máy thật |
| Đầu ra âm thanh | `IPolicyConfig` | **Không** | Máy thật |
| Mic đang dùng | `IPolicyConfig` | **Không** | Chưa |
| Âm lượng, tắt tiếng, mic | `IAudioEndpointVolume` | Có | Chưa |
| Bluetooth, Wi-Fi | `Windows.Devices.Radios` | Có | Chưa |
| Độ sáng màn hình rời | DDC/CI qua `dxva2.dll` | Có | Chưa |
| Tần số quét | `ChangeDisplaySettingsEx` | Có | Chưa |
| Độ phân giải | `ChangeDisplaySettingsEx` | Có | Windows Server 2025 |
| Tắt màn hình | `WM_SYSCOMMAND`, `SC_MONITORPOWER` | Có | Chưa |
| Chế độ nguồn | `PowerSetActiveScheme` | Có | Windows Server 2025 |
| Tắt màn hình sau, máy ngủ sau | `PowerWriteACValueIndex`, `PowerWriteDCValueIndex` | Có | Windows Server 2025 |
| Giữ máy luôn thức | `PowerSetRequest` | Có | Windows Server 2025 |
| Nền tối, nền trong suốt | Registry `Themes\Personalize` | **Không** | Windows Server 2025 |
| Hiệu ứng động | `SPI_SETCLIENTAREAANIMATION` | Có | Windows Server 2025 |
| Tự ẩn taskbar | `SHAppBarMessage` | Có | Windows Server 2025 |
| Hiện file ẩn, hiện đuôi file | `SHGetSetSettings` | Có | Windows Server 2025 |
| Biểu tượng desktop | `IFolderView2` | Có | Windows Server 2025 |
| Gia tốc chuột, tốc độ chuột | `SPI_SETMOUSE`, `SPI_SETMOUSESPEED` | Có | Windows Server 2025 |
| Bấm Shift 5 lần để bật Sticky Keys | `SPI_SETSTICKYKEYS` | Có | Windows Server 2025 |
| Proxy | `InternetSetOption` | Có | Chưa |

Biểu tượng nằm hẳn trên taskbar dùng giá trị `IsPromoted` trong registry `Control Panel\NotifyIconSettings`. Cách này cũng không có tài liệu.

## Làm được nhưng chưa làm

| Cài đặt | Cách đổi | Vì sao chưa |
| --- | --- | --- |
| Kiểu chiếu màn hình (Win + P) | `SetDisplayConfig` | Cần hai màn hình để thử. |
| Độ sáng màn hình laptop | WMI `WmiMonitorBrightnessMethods` | Cần laptop để thử. |
| Điểm phát sóng di động | `NetworkOperatorTetheringManager` | Cần máy có Wi-Fi để thử. |

## Windows không có API chính thức

Đổi được bằng cách sửa dữ liệu nội bộ của Windows, nhưng dễ hỏng sau mỗi bản cập nhật.

| Cài đặt | Vì sao |
| --- | --- |
| Ánh sáng ban đêm | Trạng thái nằm trong một khối nhị phân trong registry, không có mô tả. |
| Không làm phiền | Không có API. [Phiên tập trung](https://learn.microsoft.com/en-us/uwp/api/windows.ui.shell.focussessionmanager) có API nhưng phải xin Microsoft cấp mã. |
| Chế độ máy bay | Chỉ tắt được từng loại sóng. |
| Tỉ lệ hiển thị (100%, 125%...) | Hàm có trong Windows nhưng không có tài liệu. |
| Độ sáng nội dung SDR khi bật HDR | Hàm có trong Windows nhưng không có tài liệu. |
| Kiểu nguồn "Hiệu năng tốt nhất" | Hàm có trong Windows nhưng không có tài liệu. |
| Âm thanh không gian | [API](https://learn.microsoft.com/en-us/uwp/api/windows.media.audio.setdefaultspatialaudioformatstatus) có thể từ chối app không được cấp quyền. |
