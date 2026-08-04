# SOCT — ScriptableObject Creation Tool

Editor-only Unity tool để tạo và quản lý ScriptableObject assets mà không cần `[CreateAssetMenu]`.

---

## Cài đặt

Package editor-only, không cần setup gì thêm. Không có config asset — mọi giá trị là hằng số
trong `Editor/SOCTWindow.cs`.

---

## Tính năng

### SOCT Window

Batch-create nhiều SO cùng lúc với type picker và output folder selector.

**Mở:** `Assets > Create Scriptable Object`

**Workflow:**
1. Chọn trước trong Project window (SO script, SO asset, hoặc folder) — tool tự điền input.
2. Tìm thêm type và chọn output folder nếu cần.
3. Click **Create**.

> Nếu selection có đúng **một** folder và ít nhất một type, tool tạo asset luôn mà không mở window.

**Drag & drop vào window:**

| Object kéo vào | Kết quả |
|---|---|
| MonoScript (SO subclass) | Thêm vào danh sách type |
| SO asset | Thêm type tương ứng |
| Folder | Set làm output folder |

---

### SOFieldDrawer — inline actions trên Inspector field

Mỗi `ScriptableObject` field trong Inspector có thêm các nút inline:

**Khi field trống (null):**

| Nút | Điều kiện hiện | Hành động |
|---|---|---|
| 📄 | Type (hoặc subclass của nó) tạo được | Tạo file `.asset` trong folder đang active ở Project window |
| 🔗 | Host object là persisted asset | Embed SO trực tiếp vào host asset (sub-asset) |

- Nếu field type là abstract/base class, hiện **searchable dropdown** liệt kê tất cả concrete subclass.
- Nếu chỉ có 1 type, tạo trực tiếp (không qua dropdown).

**Khi field có value:**

| Nút | Điều kiện hiện | Hành động |
|---|---|---|
| 🗑️ | Value là **sub-asset** | `RemoveObjectFromAsset` + clear field. Có confirm dialog. |

> Standalone asset không có nút xoá — xoá từ Project window để tránh xoá nhầm asset đang được
> nhiều nơi tham chiếu.
>
> Các nút ẩn khi đang multi-edit (chọn nhiều object cùng lúc).

---

## Cấu trúc

```
Editor/
  SOCTWindow.cs       — EditorWindow + drag & drop + ScriptableObjectCreateRequest
  SOCTMenuItem.cs     — Assets > Create Scriptable Object
  SOCTHelper.cs       — type reflection + asset creation
  SOFieldDrawer.cs    — property drawer + type dropdown
  MultiSelectPopup.cs — searchable checkbox popup
```

---

## Lưu ý kỹ thuật

- Editor-only — không ảnh hưởng runtime build.
- `SOCTHelper.GetConcreteSubtypes()` cache theo base type; static nên tự clear khi domain reload.
- Tất cả asset operation (`SaveAssets`, `Refresh`, `ApplyModifiedProperties`) trong drawer được
  defer qua `EditorApplication.delayCall` để tránh invalidate SerializedObject của Odin Inspector
  giữa frame.
- Tạo/xoá asset **không** undo được — cả hai đều có confirm dialog.
