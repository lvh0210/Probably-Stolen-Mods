# Bàn Giao Tiến Độ Kỹ Thuật (Checkpoint) - Hoàn Tất 100%

- **Dự án**: Bộ Mod & Phân Loại Kho game Probably Stolen (Bản IMod Native)
- **Thư mục lưu trữ**: `D:\VibeCode\Probably Stolen`
- **Kho lưu trữ GitHub**: [https://github.com/lvh0210/Probably-Stolen-Mods](https://github.com/lvh0210/Probably-Stolen-Mods)
- **Trạng thái**: Hoàn tất 100% việc đại tu giao diện F2 đa sắc, ưu tiên hòm đang mở, trực quan hóa vị trí kho và phân cấp thuộc tính (`SmartInventorySort` v1.7.0).

## Các Tối Ưu Hóa & Cải Tiến Cốt Lõi (`SmartInventorySort` v1.7.0):
1. **Đại Tu Toàn Diện Giao Diện F2 (Trực Quan Hóa Đa Sắc & Phân Cấp Thuộc Tính)**:
   - **Tự động ưu tiên xếp hòm ĐANG MỞ lên đỉnh đầu tiên**:
     - Thuật toán sắp xếp danh sách hòm (`displayInventories.Sort`) tự động đưa các hòm đang mở cửa sổ trên màn hình (`IsOpen == true`) lên trên cùng.
     - Nhãn trạng thái `[🔓 ĐANG MỞ]` được thiết kế nổi bật với màu Neon Lime/Emerald phát sáng (`#00FFA3`), kết hợp đổi màu nền khung card riêng (`new Color(0.10f, 0.42f, 0.32f, 0.95f)`), giúp người chơi nhận biết ngay hòm đang thao tác mà không cần cuộn tìm kiếm.
   - **Phân cấp thứ tự hòm khoa học**:
     - Hòm đang mở (`IsOpen`) -> Mức ưu tiên (`Priority 1..99`, số nhỏ hơn đứng trước) -> Phân biệt hòm riêng vs kho nền tiệm -> Vị trí trong kho (`LocationName`) -> Tên hòm.
   - **Trực quan hóa đa sắc cho từng thuộc tính (Rich Text)**:
     - **Tên hòm**: Trắng sáng đậm nét (`#FFFFFF`).
     - **Vị trí kho**: Nhãn `[📍 Kho: ...]` màu Cyan ngọc bích (`#4DD0E1`) thể hiện chính xác hòm đang đặt tại khu vực nào (Kho Chính, Hòm Sau, Quầy Thu Ngân, Kệ Kính...).
     - **Mức ưu tiên**: Phân bậc màu trực quan (Ưu tiên 1 màu Vàng Gold `#FFD700`, Ưu tiên 2-3 màu Cam hổ phách `#FFB74D`, Ưu tiên thấp màu Xám bạc).
     - **Dung lượng & Số món**: Màu Xanh Biển (`#81D4FA`).
     - **Mã UID**: Màu Tím Lavender (`#CE93D8`).
     - **Chế độ nhận đồ**: Màu sắc phân biệt rõ ràng (⛔ Đã Khóa: Đỏ cảnh báo, 🤖 Tự Động: Lam điện, 🎯 Đa Tag: Xanh lá cây).
   - **Bảng Chọn Tag (Trang 2) Đa Sắc Rực Rỡ**:
     - Ánh xạ bảng màu riêng biệt cho từng nhóm vật phẩm (Súng: Cam, Cận chiến: Hổ phách, Đạn: Đỏ lửa, Giáp: Xanh thép, Y tế: Hồng sen, Hóa chất: Tím, Thực phẩm: Vàng mật, Nước: Cyan, Hàng cấm: Đỏ tươi, Nông sản: Xanh lá, Kho chung: Bạc hà...).

2. **Kế Thừa Toàn Bộ Tính Năng Ổn Định v1.6.4**:
   - Tách biệt hạng cấm RESTRICTED khỏi tag CONTRABAND, bảo vệ vũ khí đã hợp pháp hóa.
   - Khắc phục lỗi gói hạt giống nhảy nhầm vào hòm đang mở qua việc loại bỏ `STORABLE_PACKAGE_TAG` khỏi `CONTAINER`.
   - Bảo toàn ID bền vững (`box_..._uniqueId`) cho hòm đang mở, quét container kho tiệm trước tiên.
   - Master Isolation Shield ngăn ngừa chéo hóa chất với thực phẩm/y tế/nước uống.
   - Nhận diện 100% Tab nâng cấp của game (`MachineryTabs`), quét đệ quy hòm lồng trong hòm (`FindAllChildItems`).

3. **Đóng Gói & Triển Khai Thực Tế**:
   - Nâng cấp phiên bản lên `v1.7.0` trong `SmartInventorySortMod.cs` và `manifest.xml`.
   - Biên dịch thành công thư viện `SmartInventorySort.dll` (v1.7.0) với `ExitCode: 0`.
   - Triển khai tệp thư viện và manifest trực tiếp vào thư mục mod của game.

## Mod Mới (`LocGapCatcher` v1.0.0):
- Đã phát triển và triển khai mod `LocGapCatcher` (chạy song song với `thuyetpd.dat` mà không can thiệp file đóng của bên thứ ba).
- Hook Harmony trên `LocHelper.Get`, `LocHelper.GetLocalized`, `LocHelper.GetLocalizedOrDefault`.
- Tự động ghi nhận các chuỗi tiếng Anh còn sót vào `%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\LocGapCatcher\untranslated.tsv` (tự lưu mỗi 5s, bấm **F9** để lưu ngay).
- Nạp đè bản dịch bổ sung từ `overlay.tsv` (bấm **F10** để tải lại nóng trong game).
- Biên dịch sạch với Mono `csc.exe` (`ExitCode: 0`), đã triển khai `LocGapCatcher.dll` (15,360 bytes) và `manifest.xml` (khai báo `<Capability>files</Capability>`) vào `D:\GameCrack\Probably Stolen\Mods\LocGapCatcher\`.

## Bản Sửa Lỗi (`SmartInventorySort` v1.7.1):
- **Nguyên nhân**: `ExecuteCategorySort` gọi `rootItem.FindAllChildItems()` (làm phẳng mọi cấp con), khiến vật phẩm bên trong các gói/lọ/két chuyên dụng (viên lọc nước trong lọ, bia trong thùng/két bia, đạn trong hộp đạn...) cũng bị lấy ra phân loại riêng khi bấm F3.
- **Cách sửa**: Thay bằng `CollectSortableItems()` và `CollectNestedContainers()` chỉ đệ quy vào các container thỏa mãn `IsGeneralStorageContainer(...) && !LOCKED_CONTAINER_TAG` (dùng `GetInventoriesFromItem` để vẫn quét đầy đủ các tab nâng cấp `MachineryTabs`). Bổ sung thêm `thùng bia`, `lọ đựng`, `beer_pack`, `beer_crate`, `six_pack`, `sixpack` vào bộ lọc loại trừ của `IsGeneralStorageContainer`.

## Bản Sửa Lỗi (`SmartInventorySort` v1.7.2):
- **Nguyên nhân**: Khi đặt hòm con bên trong hòm/thùng chứa máy, `CollectSortableItems()` vẫn chọc xuyên vào hòm con dù hòm con đã là một `sourceNI` riêng trong `inventories`, dẫn đến bỏ qua cờ `IsLocked` của hòm con, tính sai `currentRank` (dùng `sourceNI` cha thay vì kho thực tế), và thiếu chặn `targetNI.Inventory == sourceInv` (tự `Expel` rồi `UncheckedAccept` lại vào chính nó).
- **Cách sửa**: Bỏ `CollectSortableItems()`, để mỗi `sourceNI` chỉ xử lý trực tiếp `sourceInv.childItems` của chính nó (không chạm vào hòm con hay gói/lọ/két chuyên dụng). Thêm guard `item.parentInventory == sourceInv`, `targetNI.Inventory != sourceInv` và bọc `try/catch` kèm rollback cho từng món đồ.

## Bản Sửa Lỗi (`SmartInventorySort` v1.7.3 — đã deploy):
- **Nguyên nhân**: `GetInventoriesFromItem()` trước đây chỉ đọc `FindContentTabs`, `item.contentWindow` và `item.children` nông (bỏ qua `item.child` và các nút `GraphNodeWindow`/`GraphNodeStorage` trung gian), nên hòm con chưa từng mở cửa sổ không trả về `GameGridInventory` và bị `F3` bỏ sót.
- **Cách sửa**: Bổ sung `CollectInventoriesFromNode()` duyệt đệ quy `GraphNodeWindow` → `GraphNodeStorage` → `GameGridInventory` (và `MachineryTabs`), dừng ngay khi gặp `GameItem` khác. Đã biên dịch sạch (`ExitCode: 0`) và triển khai vào `D:\GameCrack\Probably Stolen\Mods\SmartInventorySort\` (`60,416` bytes).

## Mod Mới (`SmartItemFinder` v1.0.0 — đã deploy):
- Mod độc lập tìm kiếm vật phẩm toàn kho bằng phím **`F4`** tại `D:\GameCrack\Probably Stolen\Mods\SmartItemFinder\`.
- Hỗ trợ gõ tìm không dấu tiếng Việt, lọc nhanh 12 nhóm Tag, tùy chọn quét sâu bên trong gói/lọ/két, hiển thị đường dẫn hòm + trạng thái `[Đang mở]`/`[Khóa]` + `[Tab x/y]`.
- Có 2 nút trực tiếp: **`[Mở hòm]`** (mở thẳng cửa sổ hòm) và **`[Lấy ra]`** (chuyển món về Kho Chính và tự xếp gọn).
- Chỉ khai báo `<Capability>reflection-external</Capability>` (không dùng `System.IO`).

## Cập Nhật Mới (`SmartItemFinder` v1.0.1 + `SmartInventorySort` v1.7.4 — đã deploy):
- **`SmartItemFinder` v1.0.1**: Gỡ bỏ hoàn toàn `System.Reflection` (`GetContentTabs` → chỉ dùng API công khai `pw.childElement is MachineryTabs` + `CollectInventoriesFromNode`), chuyển `manifest.xml` sang `<Capabilities />` để vượt trình quét mod v5. Vẫn quét đầy đủ đồ trong kho, hòm con, gói/lọ/két và **máy móc**. Đã triển khai (`23,552` bytes).
- **`SmartInventorySort` v1.7.4**: Cập nhật `IsGeneralStorageContainer()` loại trừ `IS_PROCESSING_TYPE_MACHINE`, `IS_DRAW_TYPE_MACHINE`, `MACHINE`, `MACHINERY_TAG` (giữ lại Storage Bay thuần túy `storage_bay` / `kho chứa` / `thùng chứa`). Khi bấm `F3` không động vào đồ bên trong máy móc. Đã triển khai (`60,928` bytes).

## Cập Nhật (`SmartItemFinder` v1.0.2 + `SmartInventorySort` fix `LockHelper` — đã build, chờ tắt game để deploy):
- **Nguyên nhân báo `[Khóa]` giả**: Game giữ lại tag `LOCKED_CONTAINER_TAG` trên các `Thùng Tiếp Tế` kể cả sau khi đã mở khóa. Đổi sang kiểm tra đúng hàm **`LockHelper.IsCurrentlyLocked(item)`** cho cả `SmartItemFinder` và `SmartInventorySort`.
- **Sửa lỗi `&gt;`**: Unity IMGUI Rich Text không giải mã `&gt;` — đổi dấu phân cách đường dẫn sang `›` và bỏ HTML-escape trong `EscapeRich()`.
- **Thêm giá tiền**: Hiển thị giá vật phẩm màu vàng (`GetCurrentValue()` / fallback `GetBaseValue()`, kiểu `long`) ngay cạnh tên món đồ trong bảng tìm kiếm `F4`.
- **Đường dẫn game mới**: Đã cập nhật `build_*.ps1` & `deploy_*.ps1` sang `D:\GameCrack\Probably.Stolen.Cyberpunk.Shopkeeper.Sim.v2026.12.26\`. Cả hai DLL đã biên dịch sạch (`ExitCode: 0`).

- **`SmartItemFinder` v1.0.3 (đã deploy)**: Gộp 12 tag lẻ thành 9 tag lớn dễ nhìn trên 1 hàng (`Tất cả`, `Vũ khí`, `Thực phẩm`, `Y tế & Hóa`, `Hàng cấm`, `Gia dụng`, `Công cụ`, `Tài liệu`, `Hòm/Khác`), kèm giá tiền `₡`, sửa nhãn `[Khóa]` giả (`LockHelper.IsCurrentlyLocked`) và sửa `&gt;` → `›`.
- **`SmartInventorySort` v1.7.4 + fix `LockHelper` (đã deploy)**: Dùng `LockHelper.IsCurrentlyLocked(item)` để không bỏ sót các `Thùng Tiếp Tế` đã mở khóa.

- **`SmartInventorySort` v1.7.5 (đã deploy)**: Tối ưu lớn hàm `ExecuteCategorySort()` để hết đứng game khi bấm `F3` (sắp xếp `sortedActiveDests` 1 lần, cache `destRank`/`remainingArea`/`minFailedArea`/`compactedWhenFull`, kiểm tra `HasFreeCell()` + `MayHaveValidInventorySlot()`, chỉ nén lại `dirtyInvs` và đo thời gian thực bằng `Stopwatch`). Đã cài (`61,952` bytes).

- **`SmartInventorySort` v1.7.6 (đã deploy)**: Khắc phục triệt để lỗi đè đồ (vẫn giữ tốc độ nhanh v1.7.5) bằng `SlotMarker slot = targetInv.TryFindOneValidInventorySlot(item, false)` + `slot.AcceptUnchecked()` thay cho `UncheckedAccept()` mù tại tọa độ cũ. Đã cài (`61,952` bytes).

*Cập nhật tự động: SmartInventorySort v1.7.6 (deployed) + SmartItemFinder v1.0.3 (deployed) | 2026-12-26*

*Cập nhật mốc tự động: Step 5396 | 2027-01-01 20:25:52*
