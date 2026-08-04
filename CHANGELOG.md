# Changelog

## [1.0.0]

Republish. Package được review lại toàn bộ, bỏ config asset, và tổ chức lại theo layout UPM chuẩn.

### Breaking
- Bỏ `SOCTConfig`. Các giá trị giờ là hằng số trong `SOCTWindow`. Nếu project đã có
  `Assets/Editor Default Resources/SOCTConfig.asset` thì xoá đi được.
- `SOCTEditor` → `SOCTWindow`; `SOCTMenuItemExecutor` → `SOCTMenuItem`.
- `MultiSelectPopup.ShowPopup()` → `Show(Rect activatorRect)`.
- Bỏ `IState` / `NormalState` / `DraggingValidAssetState`.
- Toàn bộ source chuyển vào `Editor/`.

### Fixed
- `SOCTConfig` tự ghi một asset vào `Assets/Editor Default Resources/` của project người
  dùng ngay lần mở đầu tiên, và ném exception nếu thư mục đó không tồn tại.
- Output folder mặc định `"Assets/"` (có dấu `/` cuối) luôn bị `AssetDatabase.IsValidFolder`
  từ chối, nên Create luôn báo "Invalid Folder".
- `Path.Combine` sinh `\` trên Windows làm hỏng đường dẫn AssetDatabase.
- Menu item: chọn folder cùng với script/SO thì output folder bị ghi đè bằng path của file
  (`IsFolder` ghi ra `out` cả khi trả về false), khiến Create thất bại.
- Kéo-thả: state machine chạy trên `EditorApplication.update` có thể bỏ lỡ `DragPerform`.
  Giờ xử lý trực tiếp bằng drag event của IMGUI.
- `SOCTWindow.OpenWindow()` không tham số (gọi từ inspector field) xoá sạch danh sách type
  người dùng đang chọn dở.
- `MultiSelectPopup` giữ nguyên LINQ query nên quét lại toàn bộ assembly mỗi lần repaint.
- Popup mở ở vị trí con trỏ chuột thay vì dưới nút bấm.
- Chọn nhiều object với `append: false` khiến mỗi object xoá kết quả của object trước.
- `quantity` nhận giá trị 0 / âm và tạo ra 0 asset mà không báo gì.
- Tên trống trong Create types tạo ra asset tên `.asset`.

### Changed
- Batch create chạy trong `StartAssetEditing`/`StopAssetEditing`, log một dòng tổng kết và
  select các asset vừa tạo thay vì log mỗi asset một dòng.
- 12 file `.cs` → 5.
