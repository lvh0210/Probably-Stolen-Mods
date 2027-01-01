using System;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using HarmonyLib;

// =========================================================================
// SMART INVENTORY SORT & MULTI-TAG CATEGORY STORAGE MOD (v1.7.6)
// Tác giả: Antigravity AI (VibeCode)
// Tính năng nâng cấp cốt lõi v1.7.6:
// 1. Sửa triệt để lỗi đè đồ lên nhau khi bấm F3 (vẫn giữ tốc độ nhanh v1.7.5):
//    - Dùng SlotMarker slot = targetInv.TryFindOneValidInventorySlot(item, false) để tìm đúng ô trống
//      thật theo hình dạng (kể cả xoay 90°), đặt trực tiếp qua slot.AcceptUnchecked().
//    - Tuyệt đối KHÔNG còn UncheckedAccept() mù tại tọa độ cũ của kho nguồn!
//    - Nếu hết ô trống thì chỉ nén thử tối đa 1 lần (compactedWhenFull) rồi cache minFailedArea.
// 2. Kế thừa đầy đủ tính năng v1.7.5:
// 1. Tối ưu tốc độ F3 vượt trội (loại bỏ giật/đứng game):
//    - Sắp xếp danh sách hòm đích 1 lần duy nhất trước vòng lặp (O(1) tra thứ tự ưu tiên).
//    - Bộ nhớ đệm full/diện tích thất bại (minFailedArea + compactedInvs) + HasFreeCell() +
//      MayHaveValidInventorySlot(item) để KHÔNG gọi lại InventorySortHelper.Sort() trên từng món.
//    - Chỉ nén lại (Sort + Validate) các kho thực sự thay đổi (dirtyInvs).
// 2. Kế thừa đầy đủ tính năng v1.7.4:
// 1. Bỏ qua toàn bộ máy móc / thiết bị chế biến (IS_PROCESSING_TYPE_MACHINE, IS_DRAW_TYPE_MACHINE,
//    MACHINE, MACHINERY_TAG trừ các Storage Bay thuần túy) để F3 không bao giờ đụng vào đồ trong máy.
// 2. Kế thừa đầy đủ tính năng v1.7.3:
// 1. Sửa lỗi hòm con đang đóng không được F3 nhận diện & sắp xếp cho tới khi mở bằng tay:
//    - Bổ sung gọi trực tiếp MachineryContainerUtils.Collect(item), duyệt item.child & item.children.
//    - Bổ sung fallback an toàn tìm GameGridInventory thực tế từ các nhánh con trực thuộc hòm
//      khi contentWindow chưa từng được tạo.
// 2. Kế thừa đầy đủ tính năng v1.7.2:
// 1. Sửa triệt để lỗi F3 khi để hòm bên trong hòm/thùng chứa máy:
//    - Mỗi sourceNI chỉ xử lý trực tiếp childItems của chính nó (không duyệt xuyên vào hòm con).
//    - Hòm con nằm trong thùng chứa máy đã là một entry riêng trong inventories -> tôn trọng 100%
//      cờ Khóa (IsLocked), Thứ tự ưu tiên (Priority) và Tag riêng của hòm con.
//    - Chặn hoàn toàn việc Expel & UncheckedAccept lại vào chính kho nguồn (targetNI.Inventory == sourceInv).
// 2. Kế thừa đầy đủ tính năng v1.7.1:
//    - Chặn rút vật phẩm từ gói/lọ/két chuyên dụng (viên lọc nước, thùng bia, hộp đạn, gói hạt giống...).
// 1. ĐẠI TU TOÀN DIỆN GIAO DIỆN F2: TRỰC QUAN HÓA ĐA SẮC & PHÂN CẤP THUỘC TÍNH:
//    - Tích hợp Rich Text toàn diện: Màu sắc phân biệt rõ ràng cho từng thuộc tính (Tên hòm, Vị trí kho, Mức ưu tiên, Dung lượng, ID, Chế độ nhận đồ).
//    - Hòm ĐANG MỞ tự động ưu tiên xếp lên ĐẦU TIÊN với nhãn [🔓 ĐANG MỞ] màu Neon Green/Emerald phát sáng, đổi màu nền card xanh ngọc nổi bật.
//    - Sắp xếp thứ tự hòm khoa học: Đang mở (IsOpen) -> Mức ưu tiên (Priority 1..99) -> Vị trí kho (LocationName: Kho Chính, Hòm Sau, Quầy Thu Ngân...) -> Tên hòm.
//    - Nhãn Vị Trí Kho [📍 Kho: ...] màu Cyan ngọc bích giúp nhận biết ngay hòm đang nằm trong khu vực nào của tiệm.
//    - Bảng chọn Tag (Trang 2) rực rỡ với màu sắc chủ đạo riêng biệt cho từng nhóm vật phẩm (Súng: Cam, Y tế: Hồng, Hóa chất: Tím, Hàng cấm: Đỏ tươi, Nông sản: Xanh lá...).
// 2. KẾ THỪA TOÀN BỘ NỀN TẢNG ỔN ĐỊNH V1.6.4:
//    - Tách biệt hoàn toàn hạng cấm RESTRICTED khỏi tag CONTRABAND, bảo vệ vật phẩm đã có giấy phép.
//    - Bảo toàn ID bền vững cho hòm đang mở, loại bỏ hoàn toàn STORABLE_PACKAGE_TAG khỏi CONTAINER.
//    - Master Isolation Shield cho SEED/FOOD/MEDICAL/DRINK, quét đệ quy hòm lồng hòm (FindAllChildItems).
// =========================================================================

public class SmartInventorySortMod : IMod
{
    private static Harmony harmony;
    private static GameObject uiObject;

    public void Init(ModManifest manifest)
    {
    }

    public void OnEnable()
    {
        try
        {
            if (harmony == null)
            {
                harmony = new Harmony("com.antigravity.smartinventorysort");
                harmony.PatchAll(Assembly.GetExecutingAssembly());
                Debug.Log("[SmartInventorySort] Đã kích hoạt v1.7.6 (Nhanh + chống đè đồ 100% bằng SlotMarker).");
            }

            if (uiObject == null)
            {
                uiObject = new GameObject("SmartCategorySortUI");
                uiObject.AddComponent<SmartCategorySortController>();
                UnityEngine.Object.DontDestroyOnLoad(uiObject);
                Debug.Log("[SmartInventorySort] Đã khởi tạo Controller Giao Diện Menu F2 v1.7.6.");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[SmartInventorySort] Lỗi khi nạp mod: " + ex);
        }
    }

    public void OnDisable()
    {
        try
        {
            if (harmony != null)
            {
                harmony.UnpatchAll("com.antigravity.smartinventorysort");
                harmony = null;
            }
            if (uiObject != null)
            {
                UnityEngine.Object.Destroy(uiObject);
                uiObject = null;
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[SmartInventorySort] Lỗi khi dỡ mod: " + ex);
        }
    }
}

// =========================================================================
// 1. HARMONY PATCHES: Nén khít chặt & Tự động xoay 90 độ
// =========================================================================
[HarmonyPatch(typeof(InventorySortHelper), "PackShelves")]
public static class DisablePackShelvesPatch
{
    public static bool Prefix(ref List<ValueTuple<GameItem, GridShape>> __result)
    {
        __result = null; // Ép game dùng thuật toán PackFirstFit chuẩn
        return false;
    }
}

[HarmonyPatch(typeof(EmporiumOption), "get_SortAutoRotate")]
public static class ForceSortAutoRotatePatch
{
    public static bool Prefix(ref bool __result)
    {
        __result = true; // Luôn cho phép xoay 90 độ để lấp đầy khít chặt tối đa
        return false;
    }
}

// =========================================================================
// HARMONY PATCHES: CHỐNG CLICK XUYÊN CHUỘT QUA MENU VÀO BÀN CHƠI GAME (11 CỔNG)
// =========================================================================
[HarmonyPatch(typeof(CustomEventHandler), "UpdateRayCast")]
public static class BlockCustomEventHandlerRaycastPatch
{
    public static bool Prefix(ref bool ___hasRayCast, ref TreeNodeRender ___rayCastResult)
    {
        if (SmartCategorySortController.IsPointerOverUI())
        {
            ___hasRayCast = false;
            ___rayCastResult = null;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(StoreUIManager), "CheckRaycast")]
public static class BlockStoreUIRaycastPatch
{
    public static bool Prefix()
    {
        if (SmartCategorySortController.IsPointerOverUI()) return false;
        return true;
    }
}

[HarmonyPatch(typeof(ItemMouseDragHandler), "StartDrag")]
public static class BlockItemMouseDragHandlerStartDragPatch
{
    public static bool Prefix()
    {
        if (SmartCategorySortController.IsPointerOverUI()) return false;
        return true;
    }
}

[HarmonyPatch(typeof(InputActionHandler), "UpdatePress")]
public static class BlockInputActionHandlerUpdatePressPatch
{
    public static bool Prefix()
    {
        if (SmartCategorySortController.IsPointerOverUI()) return false;
        return true;
    }
}

[HarmonyPatch(typeof(InputActionHandler), "UpdateRelease")]
public static class BlockInputActionHandlerUpdateReleasePatch
{
    public static bool Prefix()
    {
        if (SmartCategorySortController.IsPointerOverUI()) return false;
        return true;
    }
}

[HarmonyPatch(typeof(ItemMouseHandler), "OnEventPress")]
public static class BlockItemMouseHandlerOnEventPressPatch
{
    public static bool Prefix()
    {
        if (SmartCategorySortController.IsPointerOverUI()) return false;
        return true;
    }
}

[HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "OnEventPress")]
public static class BlockItemMouseDoubleClickHandlerOnEventPressPatch
{
    public static bool Prefix()
    {
        if (SmartCategorySortController.IsPointerOverUI()) return false;
        return true;
    }
}

[HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "ClickAction")]
public static class BlockItemMouseDoubleClickHandlerClickActionPatch
{
    public static bool Prefix()
    {
        if (SmartCategorySortController.IsPointerOverUI()) return false;
        return true;
    }
}

[HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "DoubleClickAction")]
public static class BlockItemMouseDoubleClickHandlerDoubleClickActionPatch
{
    public static bool Prefix()
    {
        if (SmartCategorySortController.IsPointerOverUI()) return false;
        return true;
    }
}

[HarmonyPatch(typeof(UIDragHandler), "OnPointerDown")]
public static class BlockUIDragHandlerOnPointerDownPatch
{
    public static bool Prefix()
    {
        if (SmartCategorySortController.IsPointerOverUI()) return false;
        return true;
    }
}

[HarmonyPatch(typeof(UIDragHandler), "OnBeginDrag")]
public static class BlockUIDragHandlerOnBeginDragPatch
{
    public static bool Prefix()
    {
        if (SmartCategorySortController.IsPointerOverUI()) return false;
        return true;
    }
}

// =========================================================================
// 2. ĐỊNH NGHĨA 26 TAG ĐƠN LẺ & CẤU HÌNH HÒM CHỨA ĐA NĂNG
// =========================================================================
public class ItemTagDef
{
    public string TagId;
    public string DisplayName;
    public string ShortName;

    public ItemTagDef(string id, string name, string shortName)
    {
        TagId = id;
        DisplayName = name;
        ShortName = shortName;
    }
}

public class ContainerConfig
{
    public bool IsLocked = false;
    public bool IsAuto = false;
    public int Priority = 1; // 1 = Ưu tiên cao nhất, 2, 3, 4, 5...
    public HashSet<string> SelectedTags = new HashSet<string>();

    public string Serialize()
    {
        string tagsStr = string.Join(",", SelectedTags.ToArray());
        return $"{(IsLocked ? 1 : 0)}|{(IsAuto ? 1 : 0)}|{Priority}|{tagsStr}";
    }

    public static ContainerConfig Deserialize(string str)
    {
        var cfg = new ContainerConfig();
        if (string.IsNullOrEmpty(str)) return cfg;
        string[] parts = str.Split('|');
        if (parts.Length >= 1) cfg.IsLocked = (parts[0] == "1");
        if (parts.Length >= 2) cfg.IsAuto = (parts[1] == "1");
        if (parts.Length >= 3) int.TryParse(parts[2], out cfg.Priority);
        if (cfg.Priority <= 0) cfg.Priority = 1;
        if (parts.Length >= 4 && !string.IsNullOrEmpty(parts[3]))
        {
            string[] tags = parts[3].Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var rawT in tags)
            {
                string t = rawT.Trim();
                // Tương thích ngược: tự động gom các tag cũ vào tag gộp mới
                if (t == "ATTACHMENT") cfg.SelectedTags.Add("GUN");
                else if (t == "EXPLOSIVE") cfg.SelectedTags.Add("AMMO");
                else if (t == "WATER_FILTER") cfg.SelectedTags.Add("DRINK");
                else if (t == "TOBACCO") cfg.SelectedTags.Add("ALCOHOL");
                else if (t == "LOTTERY") cfg.SelectedTags.Add("DOCUMENT");
                else if (t == "ENERGY") cfg.SelectedTags.Add("MODULE");
                else if (t == "ART") cfg.SelectedTags.Add("HOUSEHOLD");
                else cfg.SelectedTags.Add(t);
            }
        }
        return cfg;
    }
}

public class NamedInventory
{
    public string Id;
    public string DisplayName;
    public string RawName;
    public string LocationName;
    public bool IsOpen;
    public int ShortUid;
    public int TabIndex;
    public int TotalTabs;
    public GameGridInventory Inventory;
    public string DefaultTagId;
    public bool HasId;
    public ContainerConfig Config;
}

// =========================================================================
// 3. CONTROLLER & GIAO DIỆN MENU F2 (CARD UI + MULTI-TAG + PRIORITY)
// =========================================================================
public class SmartCategorySortController : MonoBehaviour
{
    public static SmartCategorySortController Instance;

    private bool showMenu = false;
    private bool showAllStorages = false;
    public Rect windowRect = new Rect(50, 30, 920, 670);
    private Vector2 scrollPos;
    private Vector2 selectorScrollPos;
    private string statusMessage = "Bấm F2 để ẩn/hiện menu. Bấm F3 để gom và phân loại toàn bộ kho.";

    // Trạng thái chuyển trang nội bộ:
    // null = Trang danh sách hòm đồ chính
    // khác null = Đang ở trang chọn nhiều Tag cho hòm có Id này
    private string activeContainerIdForSelection = null;
    private string activeContainerNameForSelection = "";

    // 21 Danh mục Tag tinh gọn, chuẩn mực bao quát 100% item và tag game
    public static readonly ItemTagDef[] AllTags = new ItemTagDef[]
    {
        new ItemTagDef("GUN", "🔫 Súng & Phụ Kiện Súng", "Súng & PK"),
        new ItemTagDef("MELEE", "🗡️ Vũ Khí Cận Chiến (Dao/Kiếm)", "Cận Chiến"),
        new ItemTagDef("AMMO", "💣 Đạn Dược & Thuốc Nổ", "Đạn & Nổ"),
        new ItemTagDef("ARMOR", "🛡️ Giáp, Mũ & Đồ Bảo Hộ", "Giáp & Mũ"),
        new ItemTagDef("MEDICAL", "💊 Y Tế & Thuốc Men", "Y Tế"),
        new ItemTagDef("CHEMICAL", "🧪 Hóa Chất & Điều Chế", "Hóa Chất"),
        new ItemTagDef("FOOD", "🍞 Thực Phẩm & Đồ Ăn", "Thực Phẩm"),
        new ItemTagDef("DRINK", "💧 Nước Uống & Bộ Lọc Nước", "Nước & Lọc"),
        new ItemTagDef("ALCOHOL", "🍾 Rượu Bia & Thuốc Lá", "Rượu & Thuốc"),
        new ItemTagDef("ADDICTIVE", "💉 Chất Gây Nghiện (Ma Túy)", "Gây Nghiện"),
        new ItemTagDef("CONTRABAND", "☠️ Hàng Cấm & Độc Dược", "Hàng Cấm"),
        new ItemTagDef("MATERIAL", "🔩 Vật Liệu & Kim Loại Chế Tạo", "Vật Liệu"),
        new ItemTagDef("TOOL", "🛠️ Dụng Cụ & Sửa Chữa Kỹ Thuật", "Dụng Cụ"),
        new ItemTagDef("MODULE", "⚡ Mô-Đun Máy Móc & Pin Năng Lượng", "Mô-Đun & Pin"),
        new ItemTagDef("DOCUMENT", "📄 Tài Liệu, Thẻ Từ & Vé Số", "Tài Liệu & Vé"),
        new ItemTagDef("ORGAN", "🧬 Nội Tạng & Mẫu Sinh Học", "Nội Tạng"),
        new ItemTagDef("SEED", "🌱 Hạt Giống & Nông Sản", "Hạt Giống"),
        new ItemTagDef("HOUSEHOLD", "🎨 Đồ Gia Dụng & Nghệ Thuật Xa Xỉ", "Gia Dụng & NT"),
        new ItemTagDef("CONTAINER", "💼 Hòm, Két & Hộp Chứa Đồ", "Hòm Chứa"),
        new ItemTagDef("JUNK", "🗑️ Phế Liệu & Rác Thải", "Phế Liệu"),
        new ItemTagDef("GENERAL", "📦 Kho Chung (Mọi Đồ Khác)", "Kho Chung")
    };

    // Bảng màu phân biệt trực quan cho 21 danh mục Tag
    public static Color GetTagColor(string tagId)
    {
        switch (tagId)
        {
            case "GUN": return new Color(0.95f, 0.60f, 0.20f);       // Cam rực rỡ
            case "MELEE": return new Color(0.95f, 0.75f, 0.35f);     // Vàng hổ phách
            case "AMMO": return new Color(0.92f, 0.30f, 0.25f);      // Đỏ đạn lửa
            case "ARMOR": return new Color(0.30f, 0.65f, 0.90f);     // Xanh thép
            case "MEDICAL": return new Color(0.92f, 0.35f, 0.60f);   // Hồng cánh sen
            case "CHEMICAL": return new Color(0.70f, 0.40f, 0.90f);  // Tím hóa học
            case "FOOD": return new Color(0.95f, 0.70f, 0.30f);      // Vàng mật ong
            case "DRINK": return new Color(0.20f, 0.75f, 0.85f);     // Xanh ngọc biển
            case "ALCOHOL": return new Color(0.65f, 0.45f, 0.40f);   // Nâu gỗ / Vang đỏ
            case "ADDICTIVE": return new Color(0.85f, 0.30f, 0.90f); // Tím neon
            case "CONTRABAND": return new Color(0.95f, 0.15f, 0.25f);// Đỏ tươi nguy hiểm
            case "MATERIAL": return new Color(0.60f, 0.70f, 0.75f);  // Xám kim loại
            case "TOOL": return new Color(0.95f, 0.85f, 0.30f);      // Vàng thợ sửa
            case "MODULE": return new Color(0.20f, 0.75f, 0.65f);    // Xanh lục điện
            case "DOCUMENT": return new Color(0.85f, 0.90f, 0.50f);  // Vàng giấy chanh
            case "ORGAN": return new Color(0.95f, 0.45f, 0.35f);     // Đỏ cam sinh học
            case "SEED": return new Color(0.35f, 0.80f, 0.40f);      // Xanh mầm lá
            case "HOUSEHOLD": return new Color(0.75f, 0.60f, 0.85f); // Tím oải hương
            case "CONTAINER": return new Color(0.35f, 0.75f, 0.95f); // Lam da trời
            case "JUNK": return new Color(0.50f, 0.55f, 0.60f);      // Xám phế liệu
            case "GENERAL": return new Color(0.15f, 0.85f, 0.55f);   // Xanh bạc hà
            default: return new Color(0.70f, 0.70f, 0.70f);
        }
    }

    private Dictionary<string, ContainerConfig> containerConfigs = new Dictionary<string, ContainerConfig>();

    private void Awake()
    {
        Instance = this;
        LoadSavedAssignments();
    }

    // Kiểm tra con trỏ chuột có đang nằm trên Menu F2 không
    public static bool IsPointerOverUI()
    {
        if (Instance == null || !Instance.showMenu) return false;
        Vector2 mousePos = Input.mousePosition;
        Vector2 mouseGui = new Vector2(mousePos.x, Screen.height - mousePos.y);
        Rect hitBox = new Rect(Instance.windowRect.x - 5, Instance.windowRect.y - 5, Instance.windowRect.width + 10, Instance.windowRect.height + 10);
        return hitBox.Contains(mouseGui);
    }

    private void Update()
    {
        // F2: Bật/Tắt Menu Giao Diện Cấu Hình
        if (Input.GetKeyDown(KeyCode.F2))
        {
            showMenu = !showMenu;
            if (showMenu)
            {
                // Canh giữa màn hình tự động khi mở
                float winW = 920f;
                float winH = 670f;
                windowRect = new Rect(Mathf.Max(10f, (Screen.width - winW) / 2f), Mathf.Max(10f, (Screen.height - winH) / 2f), winW, winH);
            }
            else
            {
                activeContainerIdForSelection = null;
            }
        }

        // F3: Phím Tắt Nhanh - Gom & Phân Loại Tất Cả Theo Ưu Tiên
        if (Input.GetKeyDown(KeyCode.F3))
        {
            ExecuteCategorySort();
        }
    }

    private void OnGUI()
    {
        if (!showMenu) return;

        GUI.skin.window.fontSize = 14;
        GUI.skin.label.richText = true;
        GUI.skin.box.richText = true;
        GUI.skin.button.richText = true;

        // VẼ 1 CỬA SỔ DUY NHẤT (Chống đè cửa sổ, chống kéo ra kéo vào)
        windowRect = GUI.Window(889911, windowRect, DrawMainWindow, "📦 BẢNG ĐIỀU KHIỂN & PHÂN LOẠI HÒM ĐỒ (SMART INVENTORY v1.7.6)");
    }

    private void DrawMainWindow(int windowId)
    {
        // Nuốt sự kiện chuột IMGUI để không lọt xuống game
        if (Event.current.isMouse && new Rect(0, 0, windowRect.width, windowRect.height).Contains(Event.current.mousePosition))
        {
            // Event handled by GUI window
        }

        if (!string.IsNullOrEmpty(activeContainerIdForSelection))
        {
            // TRANG 2: TRANG CHỌN NHIỀU TAG CHO HÒM
            DrawTagSelectorPage();
        }
        else
        {
            // TRANG 1: TRANG DANH SÁCH HÒM ĐỒ CHÍNH
            DrawMainContainerListPage();
        }

        GUI.DragWindow(new Rect(0, 0, windowRect.width, 28));
    }

    // =========================================================================
    // TRANG 1: DANH SÁCH CÁC HÒM ĐỒ (CARD UI + PRIORITY + MULTI-TAG SUMMARY)
    // =========================================================================
    private void DrawMainContainerListPage()
    {
        GUILayout.Space(6);

        List<NamedInventory> allInventories = GetAvailableInventories();
        List<NamedInventory> displayInventories = new List<NamedInventory>();

        int openCount = 0;
        foreach (var ni in allInventories)
        {
            if (ni.HasId || showAllStorages)
            {
                ni.Config = GetConfig(ni.Id, ni.DefaultTagId, ni.HasId);
                if (ni.IsOpen) openCount++;
                displayInventories.Add(ni);
            }
        }

        // SẮP XẾP DANH SÁCH HÒM HIỂN THỊ THEO YÊU CẦU:
        // 1. Hòm ĐANG MỞ (IsOpen == true) xếp lên ĐẦU TIÊN
        // 2. Mức độ ưu tiên (Priority 1..99, 1 là cao nhất)
        // 3. Có đang ở trong kho nào không: Hòm riêng (HasId) xếp trước Kho nền tiệm, sắp xếp theo Vị trí kho (LocationName)
        // 4. Sắp xếp theo tên hòm
        // 5. Id ổn định
        displayInventories.Sort((a, b) =>
        {
            // 1. Đang mở lên đầu tiên
            if (a.IsOpen != b.IsOpen) return a.IsOpen ? -1 : 1;

            // 2. Mức ưu tiên (1 cao nhất)
            int cmpP = a.Config.Priority.CompareTo(b.Config.Priority);
            if (cmpP != 0) return cmpP;

            // 3. Hòm riêng xếp trước kho nền tiệm
            if (a.HasId != b.HasId) return a.HasId ? -1 : 1;

            // 4. Vị trí trong kho (LocationName)
            int cmpLoc = string.Compare(a.LocationName ?? "", b.LocationName ?? "", StringComparison.OrdinalIgnoreCase);
            if (cmpLoc != 0) return cmpLoc;

            // 5. Tên hòm
            int cmpName = string.Compare(a.RawName ?? a.DisplayName ?? "", b.RawName ?? b.DisplayName ?? "", StringComparison.OrdinalIgnoreCase);
            if (cmpName != 0) return cmpName;

            return string.Compare(a.Id, b.Id, StringComparison.Ordinal);
        });

        // Thanh trạng thái & hướng dẫn nhanh
        GUILayout.BeginHorizontal("box");
        GUI.color = new Color(1.0f, 0.95f, 0.4f);
        string openBadgeText = openCount > 0 ? $"<color=#00FFA3><b>🔓 {openCount} Hòm Đang Mở (Trên Cùng)</b></color>  |  " : "";
        GUILayout.Label($"💡 {openBadgeText}Tổng cộng <b>{displayInventories.Count}</b> hòm khả dụng  |  F3 để gom phân loại toàn bộ", EditorStyles_BoldLabel(), GUILayout.Height(24));
        GUI.color = Color.white;
        GUILayout.FlexibleSpace();
        showAllStorages = GUILayout.Toggle(showAllStorages, " Hiện cả kho nền tiệm");
        GUILayout.EndHorizontal();

        GUILayout.Space(4);

        // Header ghi chú
        GUILayout.BeginHorizontal();
        GUI.color = new Color(0.75f, 0.92f, 1.0f);
        GUILayout.Label("Danh Sách Hòm Chứa: Bấm [🎯 Chọn Tag ▾] để chọn vật phẩm hòm nhận. Hòm mở trên bàn sẽ luôn tự động xếp lên đầu!");
        GUI.color = Color.white;
        GUILayout.EndHorizontal();

        // Vùng cuộn danh sách hòm
        scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.Height(470));

        if (displayInventories.Count == 0)
        {
            GUILayout.Space(40);
            GUI.color = Color.cyan;
            GUILayout.Label("💡 Hiện chưa có hòm đồ riêng nào (hòm có ID) trong tiệm.", EditorStyles_BoldLabel());
            GUILayout.Label("Hãy đặt trên bàn hoặc quẹt thẻ mở một hòm đồ (Hòm an ninh, Hộp sơ cứu, Hộp cơm, Két sắt...) để sử dụng!");
            GUI.color = Color.white;
        }
        else
        {
            foreach (var ni in displayInventories)
            {
                int count = (ni.Inventory.childItems != null) ? ni.Inventory.childItems.Count : 0;
                string id = ni.Id;
                var cfg = ni.Config;

                // ĐỔI MÀU NỀN CARD RIÊNG BIỆT DỰA THEO TRẠNG THÁI:
                // - Đang mở: Nền Xanh Lục Neon / Ngọc lục bảo phát sáng
                // - Đã khóa: Nền Nâu Đỏ cảnh báo
                // - Bình thường: Nền Xám Lam thanh lịch
                if (ni.IsOpen)
                {
                    GUI.backgroundColor = new Color(0.10f, 0.42f, 0.32f, 0.95f); // Neon Emerald Teal
                }
                else if (cfg.IsLocked)
                {
                    GUI.backgroundColor = new Color(0.38f, 0.18f, 0.18f, 0.85f); // Dark Wine Maroon
                }
                else
                {
                    GUI.backgroundColor = new Color(0.18f, 0.22f, 0.28f, 0.85f); // Slate Navy
                }

                GUILayout.BeginVertical("box");
                GUI.backgroundColor = Color.white; // Reset background color for children

                // ==========================================
                // DÒNG 1: THUỘC TÍNH ĐỊNH DANH & TRẠNG THÁI
                // ==========================================
                GUILayout.BeginHorizontal();

                // 1. Nhãn ĐANG MỞ nổi bật (Nếu đang mở: Neon Lime sáng chói; nếu đóng: icon màu xám)
                if (ni.IsOpen)
                {
                    GUI.backgroundColor = new Color(0.0f, 0.85f, 0.45f);
                    GUILayout.Label("<color=#00FFA3><b>🔓 ĐANG MỞ</b></color>", EditorStyles_BadgeBox(), GUILayout.Width(105), GUILayout.Height(24));
                    GUI.backgroundColor = Color.white;
                }
                else
                {
                    GUILayout.Label("<color=#90A4AE>💼 Đóng</color>", EditorStyles_Label(), GUILayout.Width(65), GUILayout.Height(24));
                }

                // 2. Tên hòm chính (Màu Trắng Sáng nổi bật)
                string cleanRawName = !string.IsNullOrEmpty(ni.RawName) ? ni.RawName : ni.DisplayName;
                GUILayout.Label($"<color=#FFFFFF><b>{cleanRawName}</b></color>", EditorStyles_BoldLabel(), GUILayout.Width(230), GUILayout.Height(24));

                // 3. Tab nếu có (Màu Vàng nghệ)
                if (ni.TotalTabs > 1)
                {
                    GUILayout.Label($"<color=#FFD54F><b>[Tab {ni.TabIndex}/{ni.TotalTabs}]</b></color>", EditorStyles_BoldLabel(), GUILayout.Width(80), GUILayout.Height(24));
                }

                // 4. Mã UID (Màu Tím Lavender)
                if (ni.ShortUid > 0)
                {
                    GUILayout.Label($"<color=#CE93D8>#{ni.ShortUid}</color>", EditorStyles_Label(), GUILayout.Width(65), GUILayout.Height(24));
                }

                // 5. Vị trí trong kho (Location - "Có đang ở trong kho nào không" - Màu Cyan Sáng / Ngọc Bích)
                if (!string.IsNullOrEmpty(ni.LocationName))
                {
                    GUI.backgroundColor = new Color(0.15f, 0.35f, 0.50f);
                    GUILayout.Label($"<color=#4DD0E1><b>📍 {ni.LocationName}</b></color>", EditorStyles_BadgeBox(), GUILayout.Width(170), GUILayout.Height(24));
                    GUI.backgroundColor = Color.white;
                }

                GUILayout.FlexibleSpace();

                // 6. Số lượng món đồ & Kích thước (Màu Xanh Biển Nhạt)
                string shapeText = $"{ni.Inventory.inventoryShape.width}x{ni.Inventory.inventoryShape.height}";
                string countColor = (count > 0) ? "#81D4FA" : "#78909C";
                GUILayout.Label($"<color={countColor}>📦 {count} món ({shapeText})</color>", EditorStyles_Label(), GUILayout.Width(130), GUILayout.Height(24));

                GUILayout.EndHorizontal();

                GUILayout.Space(2);

                // ==========================================
                // DÒNG 2: BỘ CHỌN ƯU TIÊN + BADGE TAG + NÚT THAO TÁC
                // ==========================================
                GUILayout.BeginHorizontal();

                // Bộ chỉnh Ưu Tiên (Priority Selector) - Màu sắc thay đổi theo mức độ ưu tiên
                string prioColor = (cfg.Priority == 1) ? "#FFD700" : (cfg.Priority <= 3) ? "#FFB74D" : (cfg.Priority <= 10) ? "#FFF59D" : "#B0BEC5";
                GUILayout.Label($"<color={prioColor}><b>⭐ Ưu Tiên: {cfg.Priority}</b></color>", EditorStyles_BoldLabel(), GUILayout.Width(105), GUILayout.Height(26));

                if (GUILayout.Button("▲", GUILayout.Width(26), GUILayout.Height(24)))
                {
                    if (cfg.Priority > 1) { cfg.Priority--; SaveAssignments(); }
                }
                if (GUILayout.Button("▼", GUILayout.Width(26), GUILayout.Height(24)))
                {
                    if (cfg.Priority < 99) { cfg.Priority++; SaveAssignments(); }
                }

                GUILayout.Space(6);

                // Badge trạng thái & các tag đã chọn với màu sắc riêng biệt
                if (cfg.IsLocked)
                {
                    GUI.backgroundColor = new Color(0.85f, 0.25f, 0.25f);
                    GUILayout.Label("<color=#FFFFFF><b>⛔ ĐÃ KHÓA (Không Nhận Đồ)</b></color>", EditorStyles_BadgeBox(), GUILayout.Width(350), GUILayout.Height(26));
                }
                else if (cfg.IsAuto)
                {
                    string defTagName = GetTagDisplayName(ni.DefaultTagId);
                    GUI.backgroundColor = new Color(0.18f, 0.55f, 0.90f);
                    GUILayout.Label($"<color=#FFFFFF><b>🤖 Tự Động: {defTagName}</b></color>", EditorStyles_BadgeBox(), GUILayout.Width(350), GUILayout.Height(26));
                }
                else
                {
                    GUI.backgroundColor = new Color(0.15f, 0.65f, 0.35f);
                    string summary = GetSelectedTagsSummary(cfg.SelectedTags);
                    GUILayout.Label($"<color=#FFFFFF><b>{summary}</b></color>", EditorStyles_BadgeBox(), GUILayout.Width(350), GUILayout.Height(26));
                }
                GUI.backgroundColor = Color.white;

                GUILayout.FlexibleSpace();

                // Nút mở chọn nhiều Tag
                GUI.backgroundColor = new Color(0.95f, 0.75f, 0.15f);
                if (GUILayout.Button("🎯 Chọn Tag ▾", GUILayout.Width(130), GUILayout.Height(26)))
                {
                    activeContainerIdForSelection = id;
                    activeContainerNameForSelection = cleanRawName + (ni.TotalTabs > 1 ? $" [Tab {ni.TabIndex}]" : "");
                }
                GUI.backgroundColor = Color.white;

                // Nút nhanh: Tự động
                GUI.backgroundColor = new Color(0.25f, 0.65f, 0.95f);
                if (GUILayout.Button("🤖 Auto", GUILayout.Width(62), GUILayout.Height(26)))
                {
                    cfg.IsAuto = true;
                    cfg.IsLocked = false;
                    SaveAssignments();
                }
                GUI.backgroundColor = Color.white;

                // Nút nhanh: Khóa / Mở khóa
                if (cfg.IsLocked)
                {
                    GUI.backgroundColor = new Color(0.35f, 0.85f, 0.45f);
                    if (GUILayout.Button("🔓 Mở", GUILayout.Width(62), GUILayout.Height(26)))
                    {
                        cfg.IsLocked = false;
                        SaveAssignments();
                    }
                }
                else
                {
                    GUI.backgroundColor = new Color(0.90f, 0.35f, 0.35f);
                    if (GUILayout.Button("⛔ Khóa", GUILayout.Width(62), GUILayout.Height(26)))
                    {
                        cfg.IsLocked = true;
                        SaveAssignments();
                    }
                }
                GUI.backgroundColor = Color.white;

                GUILayout.EndHorizontal();

                GUILayout.EndVertical();
                GUILayout.Space(2);
            }
        }

        GUILayout.EndScrollView();

        GUILayout.Space(6);

        // Thanh thao tác dưới cùng (Bottom Toolbar)
        GUILayout.BeginHorizontal();

        // Nút gom và phân loại tất cả
        GUI.backgroundColor = new Color(0.18f, 0.78f, 0.38f);
        if (GUILayout.Button("⚡ GOM & PHÂN LOẠI TOÀN BỘ (F3)", GUILayout.Height(36), GUILayout.Width(380)))
        {
            ExecuteCategorySort();
        }
        GUI.backgroundColor = Color.white;

        // Nút chỉ nén khít chặt
        GUI.backgroundColor = new Color(0.25f, 0.60f, 0.85f);
        if (GUILayout.Button("🔄 Nén Khít Tất Cả (Xoay 90°)", GUILayout.Height(36), GUILayout.Width(270)))
        {
            SortAllInventories();
        }
        GUI.backgroundColor = Color.white;

        GUILayout.FlexibleSpace();

        // Nút đóng menu
        GUI.backgroundColor = new Color(0.85f, 0.30f, 0.30f);
        if (GUILayout.Button("❌ Đóng (F2)", GUILayout.Height(36), GUILayout.Width(130)))
        {
            showMenu = false;
            activeContainerIdForSelection = null;
        }
        GUI.backgroundColor = Color.white;

        GUILayout.EndHorizontal();
    }

    // =========================================================================
    // TRANG 2: TRANG CHỌN NHIỀU TAG (MULTI-TAG SELECTOR - TOGGLE CHECKBOXES)
    // =========================================================================
    private void DrawTagSelectorPage()
    {
        GUILayout.Space(6);

        var cfg = GetConfig(activeContainerIdForSelection, "GENERAL");

        // Khung thông tin hòm đang chọn
        GUILayout.BeginVertical("box");
        GUILayout.BeginHorizontal();
        GUI.color = new Color(1.0f, 0.9f, 0.3f);
        GUILayout.Label("🎯 CẤU HÌNH NHẬN ĐỒ: <color=#FFFFFF>" + activeContainerNameForSelection + "</color>", EditorStyles_BoldLabel(), GUILayout.Width(460));
        GUI.color = Color.white;

        // Badge đếm số tag đã chọn
        int selCount = cfg.SelectedTags.Count;
        string selBadgeColor = (selCount > 0) ? "#69F0AE" : "#B0BEC5";
        GUILayout.Label($"<color={selBadgeColor}><b>[Đã chọn: {selCount} / {AllTags.Length} Tag]</b></color>", EditorStyles_BoldLabel(), GUILayout.Width(170));

        GUILayout.FlexibleSpace();

        // Chỉnh ưu tiên trực tiếp ngay trên trang chọn Tag
        string prioColor = (cfg.Priority == 1) ? "#FFD700" : (cfg.Priority <= 3) ? "#FFB74D" : (cfg.Priority <= 10) ? "#FFF59D" : "#B0BEC5";
        GUILayout.Label($"<color={prioColor}><b>⭐ Mức Ưu Tiên: {cfg.Priority}</b></color>", EditorStyles_BoldLabel(), GUILayout.Width(120));
        if (GUILayout.Button("▲", GUILayout.Width(26), GUILayout.Height(22)))
        {
            if (cfg.Priority > 1) { cfg.Priority--; SaveAssignments(); }
        }
        if (GUILayout.Button("▼", GUILayout.Width(26), GUILayout.Height(22)))
        {
            if (cfg.Priority < 99) { cfg.Priority++; SaveAssignments(); }
        }
        GUILayout.EndHorizontal();

        GUI.color = new Color(0.85f, 0.95f, 1.0f);
        GUILayout.Label("Tích chọn 1 hoặc NHIỀU Tag dưới đây. Hòm sẽ nhận mọi vật phẩm có chứa ít nhất 1 Tag đã chọn:");
        GUI.color = Color.white;
        GUILayout.EndVertical();

        GUILayout.Space(4);

        // Các nút thao tác nhanh
        GUILayout.BeginHorizontal();

        GUI.backgroundColor = new Color(0.28f, 0.8f, 0.45f);
        if (GUILayout.Button($"✅ Chọn Tất Cả ({AllTags.Length} Tag)", GUILayout.Height(28)))
        {
            cfg.SelectedTags.Clear();
            foreach (var t in AllTags) cfg.SelectedTags.Add(t.TagId);
            cfg.IsAuto = false;
            cfg.IsLocked = false;
            SaveAssignments();
        }

        GUI.backgroundColor = new Color(0.92f, 0.4f, 0.4f);
        if (GUILayout.Button("❌ Bỏ Chọn Hết", GUILayout.Height(28)))
        {
            cfg.SelectedTags.Clear();
            cfg.IsAuto = false;
            SaveAssignments();
        }

        GUI.backgroundColor = new Color(0.35f, 0.65f, 0.95f);
        if (GUILayout.Button("🤖 Đặt Về Tự Động Theo Hòm", GUILayout.Height(28)))
        {
            cfg.IsAuto = true;
            cfg.IsLocked = false;
            SaveAssignments();
            activeContainerIdForSelection = null;
        }

        GUI.backgroundColor = new Color(0.85f, 0.3f, 0.3f);
        if (GUILayout.Button("⛔ Đặt Khóa Hòm Này", GUILayout.Height(28)))
        {
            cfg.IsLocked = true;
            SaveAssignments();
            activeContainerIdForSelection = null;
        }
        GUI.backgroundColor = Color.white;

        GUILayout.EndHorizontal();

        GUILayout.Space(6);

        // Danh sách dạng lưới 2 cột các Tag (20 Tag chuyên biệt xếp 2 cột + 1 Tag Kho Chung hàng ngang)
        selectorScrollPos = GUILayout.BeginScrollView(selectorScrollPos, GUILayout.Height(420));

        // 20 Tag đầu tiên (indexes 0..19): hiển thị 10 cặp
        for (int i = 0; i < 20; i += 2)
        {
            GUILayout.BeginHorizontal();
            DrawTagToggleButton(AllTags[i], cfg, 430f);
            if (i + 1 < 20)
            {
                DrawTagToggleButton(AllTags[i + 1], cfg, 430f);
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(2);
        }

        // Tag thứ 21 (GENERAL - Kho Chung): Hiển thị nổi bật rộng toàn hàng
        if (AllTags.Length > 20)
        {
            GUILayout.Space(2);
            GUILayout.BeginHorizontal();
            DrawTagToggleButton(AllTags[20], cfg, 865f);
            GUILayout.EndHorizontal();
        }

        GUILayout.EndScrollView();

        GUILayout.Space(8);

        // Thanh điều hướng hoàn tất & quay lại
        GUILayout.BeginHorizontal();

        GUI.backgroundColor = new Color(0.2f, 0.85f, 0.45f);
        if (GUILayout.Button("💾 XONG & LƯU CẤU HÌNH (⬅ Quay lại danh sách hòm)", GUILayout.Height(36), GUILayout.Width(560)))
        {
            SaveAssignments();
            activeContainerIdForSelection = null;
        }
        GUI.backgroundColor = Color.white;

        GUILayout.FlexibleSpace();

        GUI.backgroundColor = new Color(0.8f, 0.8f, 0.8f);
        if (GUILayout.Button("⬅ Hủy Bỏ / Quay Lại", GUILayout.Height(36), GUILayout.Width(220)))
        {
            activeContainerIdForSelection = null;
        }
        GUI.backgroundColor = Color.white;

        GUILayout.EndHorizontal();
    }

    private void DrawTagToggleButton(ItemTagDef tag, ContainerConfig cfg, float width = 430f)
    {
        bool isSelected = cfg.SelectedTags.Contains(tag.TagId);

        if (isSelected)
        {
            GUI.backgroundColor = GetTagColor(tag.TagId);
            if (GUILayout.Button("✔  " + tag.DisplayName, EditorStyles_BoldLabel(), GUILayout.Height(32), GUILayout.Width(width)))
            {
                cfg.SelectedTags.Remove(tag.TagId);
                cfg.IsAuto = false;
                cfg.IsLocked = false;
                SaveAssignments();
            }
        }
        else
        {
            GUI.backgroundColor = new Color(0.22f, 0.25f, 0.30f);
            if (GUILayout.Button("○  " + tag.DisplayName, GUILayout.Height(32), GUILayout.Width(width)))
            {
                cfg.SelectedTags.Add(tag.TagId);
                cfg.IsAuto = false;
                cfg.IsLocked = false;
                SaveAssignments();
            }
        }
        GUI.backgroundColor = Color.white;
    }

    // =========================================================================
    // 4. THUẬT TOÁN PHÂN PHỐI ĐA HÒM ỔN ĐỊNH 100% (CHỐNG NHẢY ITEM QUA LẠI)
    // =========================================================================
    public void ExecuteCategorySort()
    {
        try
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            List<NamedInventory> inventories = GetAvailableInventories();
            if (inventories == null || inventories.Count == 0)
            {
                statusMessage = "⚠️ Không tìm thấy hòm đồ nào trong cửa hàng!";
                return;
            }

            // Gán cấu hình cho tất cả hòm
            List<NamedInventory> sortedActiveDests = new List<NamedInventory>(inventories.Count);
            for (int i = 0; i < inventories.Count; i++)
            {
                var ni = inventories[i];
                ni.Config = GetConfig(ni.Id, ni.DefaultTagId, ni.HasId);
                if (!ni.Config.IsLocked && ni.Inventory != null)
                {
                    sortedActiveDests.Add(ni);
                }
            }

            // 1. SẮP XẾP DANH SÁCH HÒM ĐÍCH MỘT LẦN DUY NHẤT (không Sort lại trên từng món!)
            sortedActiveDests.Sort((a, b) =>
            {
                bool aGeneral = (a.Config.IsAuto && a.DefaultTagId == "GENERAL") || (!a.Config.IsAuto && a.Config.SelectedTags.Contains("GENERAL") && a.Config.SelectedTags.Count == 1);
                bool bGeneral = (b.Config.IsAuto && b.DefaultTagId == "GENERAL") || (!b.Config.IsAuto && b.Config.SelectedTags.Contains("GENERAL") && b.Config.SelectedTags.Count == 1);
                if (aGeneral != bGeneral) return aGeneral ? 1 : -1;

                int cmp = a.Config.Priority.CompareTo(b.Config.Priority);
                if (cmp != 0) return cmp;

                if (a.HasId != b.HasId) return a.HasId ? -1 : 1;

                return string.Compare(a.Id, b.Id, StringComparison.Ordinal);
            });

            // Cache rank O(1) cho từng hòm
            Dictionary<NamedInventory, int> destRank = new Dictionary<NamedInventory, int>(sortedActiveDests.Count);
            for (int i = 0; i < sortedActiveDests.Count; i++)
            {
                destRank[sortedActiveDests[i]] = i;
            }

            // Cache trạng thái đầy & kho đã thay đổi để tránh gọi Sort() thừa
            HashSet<GameGridInventory> compactedWhenFull = new HashSet<GameGridInventory>();
            HashSet<GameGridInventory> dirtyInvs = new HashSet<GameGridInventory>();
            Dictionary<GameGridInventory, int> minFailedArea = new Dictionary<GameGridInventory, int>();
            Dictionary<GameGridInventory, int> remainingArea = new Dictionary<GameGridInventory, int>();
            for (int i = 0; i < sortedActiveDests.Count; i++)
            {
                var inv = sortedActiveDests[i].Inventory;
                if (inv != null && !remainingArea.ContainsKey(inv))
                {
                    remainingArea[inv] = ComputeFreeArea(inv);
                }
            }

            int totalMoved = 0;

            // 2. Quét từng kho nguồn
            for (int sIdx = 0; sIdx < inventories.Count; sIdx++)
            {
                NamedInventory sourceNI = inventories[sIdx];
                GameGridInventory sourceInv = sourceNI.Inventory;
                if (sourceInv == null || sourceInv.childItems == null || sourceInv.childItems.Count == 0) continue;

                // 🛑 NẾU KHO NGUỒN BỊ KHÓA -> TUYỆT ĐỐI KHÔNG RÚT ĐỒ RA!
                if (sourceNI.Config.IsLocked) continue;

                // CHỈ duyệt trực tiếp các vật phẩm nằm ngay trong sourceInv.
                List<GameItem> itemsToProcess = new List<GameItem>(sourceInv.childItems.Count);
                foreach (var rootItem in sourceInv.childItems)
                {
                    if (rootItem == null) continue;
                    if (ItemPinHelper.IsPinned(rootItem) || DebrisHelper.IsDebris(rootItem)) continue;
                    if (IsContainerCurrentlyLocked(rootItem)) continue;
                    if (IsGeneralStorageContainer(rootItem, rootItem.name)) continue;

                    itemsToProcess.Add(rootItem);
                }

                int srcGlobalRank = destRank.ContainsKey(sourceNI) ? destRank[sourceNI] : int.MaxValue;

                for (int iIdx = 0; iIdx < itemsToProcess.Count; iIdx++)
                {
                    GameItem item = itemsToProcess[iIdx];
                    if (item == null || item.parentInventory != sourceInv) continue;

                    HashSet<string> itemTags = GetItemTagIds(item);
                    int itemArea = GetItemApproxArea(item);

                    // Chỉ xét các hòm đích có độ ưu tiên cao hơn hoặc bằng hòm nguồn
                    int limitRank = sortedActiveDests.Count;
                    if (srcGlobalRank < int.MaxValue && DoesContainerAcceptItem(sourceNI, itemTags))
                    {
                        limitRank = srcGlobalRank; // Không cần chuyển sang hòm xếp sau hòm hiện tại
                    }

                    for (int r = 0; r < limitRank; r++)
                    {
                        NamedInventory targetNI = sortedActiveDests[r];
                        if (targetNI == sourceNI || targetNI.Inventory == sourceInv) continue;
                        if (!DoesContainerAcceptItem(targetNI, itemTags)) continue;

                        GameGridInventory targetInv = targetNI.Inventory;

                        // Bỏ qua ngay O(1) nếu hòm đã đầy hoặc không đủ diện tích ô trống
                        if (minFailedArea.TryGetValue(targetInv, out int failedArea) && itemArea >= failedArea)
                        {
                            continue;
                        }
                        if (remainingArea.TryGetValue(targetInv, out int rem) && itemArea > rem)
                        {
                            continue;
                        }
                        if (!targetInv.HasFreeCell())
                        {
                            minFailedArea[targetInv] = 1;
                            remainingArea[targetInv] = 0;
                            continue;
                        }
                        if (!CanContainerAcceptItem(targetInv, item)) continue;

                        try
                        {
                            // Tìm ĐÚNG ô trống thật sự theo hình dạng (cho phép xoay 90°) — TUYỆT ĐỐI không đè đồ!
                            SlotMarker slot = targetInv.TryFindOneValidInventorySlot(item, false);

                            if (slot == null || !slot.IsValid())
                            {
                                // Nếu chưa nén lần nào trong lượt F3 này -> nén 1 lần duy nhất để gom khoảng trống
                                if (!compactedWhenFull.Contains(targetInv))
                                {
                                    compactedWhenFull.Add(targetInv);
                                    if (targetInv.childItems != null && targetInv.childItems.Count > 0)
                                    {
                                        InventorySortHelper.Sort(targetInv, true, false);
                                    }
                                    slot = targetInv.TryFindOneValidInventorySlot(item, false);
                                }
                            }

                            if (slot == null || !slot.IsValid())
                            {
                                // Đã nén mà vẫn không vừa theo hình dạng -> ghi nhớ diện tích để không thử lại item >= area
                                if (!minFailedArea.TryGetValue(targetInv, out int prev) || itemArea < prev)
                                {
                                    minFailedArea[targetInv] = itemArea;
                                }
                                continue;
                            }

                            sourceInv.Expel(item);
                            slot.AcceptUnchecked();
                            dirtyInvs.Add(sourceInv);
                            dirtyInvs.Add(targetInv);
                            if (remainingArea.ContainsKey(targetInv)) remainingArea[targetInv] = Math.Max(0, remainingArea[targetInv] - itemArea);
                            if (remainingArea.ContainsKey(sourceInv)) remainingArea[sourceInv] = remainingArea[sourceInv] + itemArea;

                            totalMoved++;
                            break;
                        }
                        catch (Exception moveEx)
                        {
                            Debug.LogWarning("[SmartCategorySort] Bo qua item loi khi chuyen (" + item.name + "): " + moveEx.Message);
                            try
                            {
                                if (item.parentInventory == targetInv)
                                {
                                    targetInv.Expel(item);
                                    sourceInv.UncheckedAccept(item);
                                }
                            }
                            catch {}
                        }
                    }
                }
            }

            // 3. CHỈ nén khít chặt & Validate các kho THỰC SỰ có thay đổi (tiết kiệm tối đa thời gian)
            foreach (var inv in dirtyInvs)
            {
                if (inv != null && inv.childItems != null && inv.childItems.Count > 0)
                {
                    InventorySortHelper.Sort(inv, true, false);
                    inv.Validate();
                }
            }

            sw.Stop();
            statusMessage = "✅ Đã phân loại xong! (Chuyển " + totalMoved + " món, " + dirtyInvs.Count + " kho thay đổi trong " + sw.ElapsedMilliseconds + " ms)";
            Debug.Log("[SmartCategorySort] " + statusMessage);
        }
        catch (Exception ex)
        {
            statusMessage = "❌ Lỗi khi phân loại: " + ex.Message;
            Debug.LogError("[SmartCategorySort] " + ex);
        }
    }

    private static int GetItemApproxArea(GameItem item)
    {
        if (item == null) return 1;
        try
        {
            int area = item.GetItemSize();
            return area > 0 ? area : 1;
        }
        catch
        {
            return 1;
        }
    }

    private static int ComputeFreeArea(GameGridInventory inv)
    {
        if (inv == null || inv.inventoryShape == null) return 0;
        int total = inv.inventoryShape.width * inv.inventoryShape.height;
        int used = 0;
        if (inv.childItems != null)
        {
            for (int i = 0; i < inv.childItems.Count; i++)
            {
                var ch = inv.childItems[i];
                if (ch != null) used += GetItemApproxArea(ch);
            }
        }
        return Math.Max(0, total - used);
    }

    public void SortAllInventories()
    {
        try
        {
            List<NamedInventory> inventories = GetAvailableInventories();
            int count = 0;
            foreach (var ni in inventories)
            {
                var cfg = GetConfig(ni.Id, ni.DefaultTagId, ni.HasId);
                if (cfg.IsLocked) continue;

                if (ni.Inventory != null && ni.Inventory.childItems != null && ni.Inventory.childItems.Count > 0)
                {
                    InventorySortHelper.Sort(ni.Inventory, true, false);
                    ni.Inventory.Validate();
                    count++;
                }
            }
            statusMessage = "✅ Đã nén khít chặt toàn bộ " + count + " kho & hòm đồ (xoay ngang/dọc tối ưu)!";
        }
        catch (Exception ex)
        {
            statusMessage = "❌ Lỗi: " + ex.Message;
        }
    }

    private static bool CanContainerAcceptItem(GameGridInventory destInv, GameItem item)
    {
        if (destInv == null || item == null) return false;
        if (destInv.IsInsertLocked()) return false;

        if (destInv.mayInventoryAddItemFunc != null)
        {
            try
            {
                if (!destInv.mayInventoryAddItemFunc(item, destInv)) return false;
            }
            catch
            {
                return false;
            }
        }
        return true;
    }

    // Kiểm tra hòm có chấp nhận ít nhất một Tag của item hay không
    public bool DoesContainerAcceptItem(NamedInventory ni, HashSet<string> itemTags)
    {
        if (ni == null) return false;
        var cfg = ni.Config ?? GetConfig(ni.Id, ni.DefaultTagId, ni.HasId);
        if (cfg.IsLocked) return false;

        // Chế độ Tự Động theo hòm
        if (cfg.IsAuto)
        {
            if (string.IsNullOrEmpty(ni.DefaultTagId)) return false;
            if (ni.DefaultTagId == "GENERAL") return true;
            return itemTags != null && itemTags.Contains(ni.DefaultTagId);
        }

        // Chế độ Chọn Nhiều Tag: Nếu có chọn Kho Chung thì nhận tất cả
        if (cfg.SelectedTags.Contains("GENERAL")) return true;

        if (itemTags != null && itemTags.Count > 0)
        {
            foreach (var t in itemTags)
            {
                if (cfg.SelectedTags.Contains(t)) return true;
            }
        }

        return false;
    }

    // =========================================================================
    // =========================================================================
    // 5. BỘ TRÍCH XUẤT TAG ĐA NĂNG TOÀN DIỆN CHO GAMEITEM (CHÍNH XÁC 100%)
    // =========================================================================
        public static HashSet<string> GetItemTagIds(GameItem item)
    {
        HashSet<string> tags = new HashSet<string>();
        if (item == null) return tags;

        // 1. Nguồn chuẩn 1: GameItemType của game ([Thực phẩm], [Y tế], [Vũ khí]...)
        List<string> types = item.GetGameItemType();
        if (types != null)
        {
            foreach (var t in types)
            {
                if (!string.IsNullOrEmpty(t)) AddMatchingTagIds(t, tags);
            }
        }

        // 2. Nguồn chuẩn 2: itemTypes của GameItem
        if (item.itemTypes != null)
        {
            foreach (var it in item.itemTypes)
            {
                if (!string.IsNullOrEmpty(it)) AddMatchingTagIds(it, tags);
            }
        }

        // 3. Nguồn chuẩn 3: Kiểm tra Tag chuẩn từ TagSystem qua item.IsTag(...)
        // Súng & Phụ kiện
        if (item.IsTag("FIREARM") || item.IsTag("ADV_GUN_TAG") || item.IsTag("GUN_FRAME_TAG") || item.IsTag("SERVICE_GUN_TAG") || item.IsTag("GUN_MOD") || item.IsTag("WEAPON_MOD_TAG") || item.IsTag("GUN_CALIBER_TAG") || item.IsTag("GUN_SUPPRESSED_TAG") || (item.IsTag("WEAPON") && !item.IsTag("MELEE_WEAPON"))) tags.Add("GUN");

        // Cận chiến
        if (item.IsTag("MELEE_WEAPON") || item.IsTag("MELEE")) tags.Add("MELEE");

        // Đạn dược & Thuốc nổ
        if (item.IsTag("AMMUNITION") || item.IsTag("MUNITION") || item.IsTag("AMMO_BOX_TAG") || item.IsTag("AMMO_TYPE_TAG") || item.IsTag("NORMAL_AMMO") || item.IsTag("ARMOR_PIERCING_AMMO") || item.IsTag("NON_LETHAL_AMMO") || item.IsTag("EXPLOSIVE")) tags.Add("AMMO");

        // Giáp & Bảo hộ
        if (item.IsTag("ARMOR") || item.IsTag("TACTICAL_EQUIPMENT_TAG") || item.IsTag("ARMORED")) tags.Add("ARMOR");

        // Y tế
        if (item.IsTag("MEDICAL") || item.IsTag("ITEM_MEDICAL_TAG") || item.IsTag("MEDICAL_ITEM_TAG") || item.IsTag("MEDICAL_SUPPLY_TAG") || item.IsTag("SUPPLIES_MEDICAL") || item.IsTag("MEDICAL_TOOL") || item.IsTag("AUTONOMOUS_MEDICAL_SYSTEM_TAG") || item.IsTag("AMENITIES_MEDICAL_TAG")) tags.Add("MEDICAL");

        // Hóa chất & Điều chế (Đã thanh lọc, loại bỏ hoàn toàn các tag dùng chung với Nước, Thực phẩm, Thuốc nhỏ mắt)
        if (item.IsTag("CHEMICAL_PRODUCT_TAG") || item.IsTag("CHEMICAL_PRODUCT_PURITY_TAG") || item.IsTag("CHEMICAL_SUPPLIES") || item.IsTag("LIQUID_ACID") || item.IsTag("LIQUID_CHLORINE") || item.IsTag("CATEGORY_CHEMICAL_PURITY") || item.IsTag("CHEMICAL_INTENT_TAG") || item.IsTag("CHEMICAL") || item.IsTag("CHEMIST") || item.IsTag("REAGENT") || item.IsTag("MODULE_TYPE_CHEM")) tags.Add("CHEMICAL");

        // Thực phẩm
        if (item.IsTag("FOOD") || item.IsTag("FOOD_ITEM_TAG") || item.IsTag("PROCESSED_FOOD") || item.IsTag("TREAT") || item.IsTag("MEAT_FOOD_TAG") || item.IsTag("FRESH_FOOD_TAG") || item.IsTag("CANNED_FOOD_TAG") || item.IsTag("XENO_MEAT_TAG") || item.IsTag("SNACK_TAG") || item.IsTag("FISH_ITEM_TAG") || item.IsTag("EDIBLE_CALORIES") || item.IsTag("FISH_FOOD")) tags.Add("FOOD");

        // Nước uống & Lọc nước
        if (item.IsTag("WATER") || item.IsTag("WATER_RATION") || item.IsTag("BREVAGE") || item.IsTag("WATER_TANK_TAG") || item.IsTag("WATER_PURIFICATION_SUPPLY") || item.IsTag("WATER_PURIFICATION_TABLET") || item.IsTag("FILTER") || item.IsTag("WATER_FILTER") || item.IsTag("WATER_TESTING_STRIP_TAG") || item.IsTag("WATER_BOTTLE_ITEM_TAG")) tags.Add("DRINK");

        // Rượu bia & Thuốc lá
        if (item.IsTag("ALCOHOL") || item.IsTag("WINE_CONTAINER_TAG") || item.IsTag("RED_IMP_BEER_TAG") || item.IsTag("WINEMAKER") || item.IsTag("CIGARETTE_TAG") || item.IsTag("ZHONGHUA")) tags.Add("ALCOHOL");

        // Hàng cấm & Độc dược (Chỉ gắn khi thực sự là hàng cấm theo quy định game, không gán theo RESTRICTED_1/2/3 để không làm sai lệch vật phẩm đã có giấy phép)
        if (item.IsTag("CONTRABAND") || item.IsTag("CONTRABAND_ITEM_TAG") || item.IsTag("TRAFFICKING") || item.IsTag("POISON")) tags.Add("CONTRABAND");

        // Chất gây nghiện (Ma túy)
        if (item.IsTag("NARCOTIC")) tags.Add("ADDICTIVE");

        // Vật liệu chế tạo
        if (item.IsTag("MATERIAL") || item.IsTag("BASIC_MATERIAL") || item.IsTag("REFINED_MATERIAL") || item.IsTag("MATERIAL_TAG") || item.IsTag("CONSTRUCTION_MATERIAL_TAG") || item.IsTag("PRINTER_MATERIAL_TAG") || item.IsTag("SCRAP_METAL") || item.IsTag("ORE_TAG") || item.IsTag("INGOT_PURITY_TAG")) tags.Add("MATERIAL");

        // Dụng cụ
        if (item.IsTag("TOOL") || item.IsTag("TOOLBOX_ITEM_TAG") || item.IsTag("TOOLBOX_TAG") || item.IsTag("SALVAGE_TOOL_TAG") || item.IsTag("TECHNICAL_EQUIPMENT_TAG") || item.IsTag("MAGNIFYING_GLASS") || item.IsTag("LABELER")) tags.Add("TOOL");

        // Mô-đun & Pin năng lượng
        if (item.IsTag("MODULE") || item.IsTag("MACHINE") || item.IsTag("SHIP_MODULE_TAG") || item.IsTag("PRINTER_MODULE") || item.IsTag("HYDROPONIC_MODULE") || item.IsTag("EVAPORATOR_MODULE") || item.IsTag("ALARM_MODULE") || item.IsTag("NODE") || item.IsTag("STANDARD_MACHINE_TAG") || item.IsTag("ENERGY_CELL") || item.IsTag("HYPERTECH_BATTERY_TAG")) tags.Add("MODULE");

        // Tài liệu, Thẻ từ & Vé số
        if (item.IsTag("DOCUMENT") || item.IsTag("ACCESS_CARD") || item.IsTag("GUIDE_PAPER_TAG") || item.IsTag("NAV_DISK_TAG") || item.IsTag("TUTORIAL_PAPER_TAG") || item.IsTag("SLIP_DATA") || item.IsTag("LOTTERY") || item.IsTag("LOTTERY_PAPER_TAG") || item.IsTag("SCRATCHER_TAG") || item.IsTag("SCRATCHER_NEW_TAG")) tags.Add("DOCUMENT");

        // Nội tạng & Mẫu sinh học
        if (item.IsTag("ORGAN") || item.IsTag("ORGAN_ITEM_TAG") || item.IsTag("ORGANIC_ORGAN_TAG") || item.IsTag("HUMAN_ORGAN_TAG") || item.IsTag("HARVESTED_ORGAN_TAG") || item.IsTag("ORGAN_TRANSPORT_CONTAINER_TAG")) tags.Add("ORGAN");

        // Hạt giống & Cây trồng
        if (item.IsTag("SEED") || item.IsTag("SEED_ITEM_TAG") || item.IsTag("SEED_TAG") || item.IsTag("MODIFIED_SEED") || item.IsTag("FARMING_SUPPLIES") || item.IsTag("CROP") || item.IsTag("PLANT") || item.IsTag("FARMING")) tags.Add("SEED");

        // Đồ gia dụng & Nghệ thuật
        if (item.IsTag("HOUSEHOLD_GOOD") || item.IsTag("LUXURY_ITEM") || item.IsTag("ART")) tags.Add("HOUSEHOLD");

        // Hòm, két chứa đồ (ĐÃ LOẠI BỎ HOÀN TOÀN STORABLE_PACKAGE_TAG ĐỂ KHÔNG NHẬN NHẦM GÓI HẠT GIỐNG)
        if (item.IsTag("CONTAINER_TAG") || item.IsTag("SUPPLY_CRATE") || item.IsTag("STORAGE") || item.IsTag("SAFE_TAG") || item.IsTag("POUCH_TAG") || item.IsTag("CAGE_TAG") || item.IsTag("BACKPACK_TAG") || item.IsTag("SMUGGLER_BAY")) tags.Add("CONTAINER");

        // Phế liệu
        if (item.IsTag("JUNK")) tags.Add("JUNK");

        // 4. Fallback chỉ kích hoạt khi item hoàn toàn không có tag hệ thống nào
        if (tags.Count == 0)
        {
            string id = (item.identifier ?? "").ToLowerInvariant();
            string n = (item.name ?? "").ToLowerInvariant();
            if (id.Contains("seed") || id.Contains("grain") || id.Contains("spore") || n.Contains("hạt giống") || n.Contains("gói hạt") || n.Contains("túi hạt")) tags.Add("SEED");
            else if (id.Contains("pill") || id.Contains("bandage") || id.Contains("firstaid") || id.Contains("injector") || id.Contains("stim") || id.Contains("medical") || id.Contains("medicine") || id.StartsWith("med_")) tags.Add("MEDICAL");
            else if (id.Contains("food") || id.Contains("bread") || id.Contains("meat") || id.Contains("cheese") || id.Contains("snack") || id.Contains("nutrifruit") || id.Contains("potato") || id.Contains("crop") || id.Contains("mushroom") || id.Contains("canned") || id.Contains("ration")) tags.Add("FOOD");
            else if (id.Contains("water") || id.Contains("drink") || id.Contains("juice") || id.Contains("water_filter") || id.Contains("purif") || id.Contains("water_tablet") || id.Contains("filter") || id.Contains("soda") || id.Contains("cola")) tags.Add("DRINK");
            else if (id.Contains("wine") || id.Contains("beer") || id.Contains("vodka") || id.Contains("alcohol") || id.Contains("cigar") || id.Contains("smoke") || id.Contains("tobacco") || id.Contains("cigarette")) tags.Add("ALCOHOL");
            else if (id.Contains("chem") || id.Contains("acid_bottle") || id.Contains("reagent") || id.Contains("chlorine") || id.Contains("solvent") || id.Contains("purity_tube") || id.Contains("chemical")) tags.Add("CHEMICAL");
            else if (id.Contains("contraband") || id.Contains("fentanyl") || id.Contains("zyanide")) tags.Add("CONTRABAND");
            else if (id.Contains("narcotic") || id.Contains("morphine")) tags.Add("ADDICTIVE");
            else if (id.Contains("ammo") || id.Contains("bullet") || id.EndsWith("_mag") || id.Contains("explosive") || id.Contains("grenade") || id.Contains("c4") || id.Contains("mine")) tags.Add("AMMO");
            else if (id.Contains("pistol") || id.Contains("rifle") || id.Contains("shotgun") || id.Contains("smg") || id.Contains("scope") || id.Contains("silencer")) tags.Add("GUN");
            else if (id.Contains("knife") || id.Contains("sword") || id.Contains("crowbar")) tags.Add("MELEE");
            else if (id.Contains("module") || id.Contains("battery") || id.Contains("energy_cell")) tags.Add("MODULE");
            else if (id.Contains("paper") || id.Contains("card") || id.Contains("document") || id.Contains("lottery") || id.Contains("ticket")) tags.Add("DOCUMENT");
            else if (id.Contains("container") || id.Contains("box") || id.Contains("crate") || id.Contains("chest") || id.Contains("safe")) tags.Add("CONTAINER");
        }

        // 5. MASTER ISOLATION SHIELD: Bảo vệ tuyệt đối Thực phẩm, Y tế, Nước uống, Hạt giống không bao giờ bị dính nhầm tag Hóa Chất hay Hòm Chứa
        if (tags.Contains("FOOD") || tags.Contains("MEDICAL") || tags.Contains("DRINK") || tags.Contains("ALCOHOL") || tags.Contains("SEED"))
        {
            tags.Remove("CHEMICAL");
            tags.Remove("CONTAINER");
        }

        // 6. PERMIT & RESTRICTED VERIFICATION: Nếu vật phẩm thuộc hạng cấm (RESTRICTED_1/2/3) nhưng đã được cấp phép hợp pháp (không còn tag CONTRABAND_ITEM_TAG hoặc CONTRABAND), loại bỏ hoàn toàn tag CONTRABAND
        if ((item.IsTag("RESTRICTED_1") || item.IsTag("RESTRICTED_2") || item.IsTag("RESTRICTED_3")) && !item.IsTag("CONTRABAND_ITEM_TAG") && !item.IsTag("CONTRABAND"))
        {
            tags.Remove("CONTRABAND");
        }

        if (tags.Count == 0) tags.Add("GENERAL");
        return tags;
    }

    private static void AddMatchingTagIds(string rawTag, HashSet<string> tags)
    {
        if (string.IsNullOrEmpty(rawTag)) return;
        string t = rawTag.Trim().ToUpperInvariant();

        // Khớp chuẩn xác 100% với danh mục hệ thống game
        if (t == "FOOD" || t == "FRESH_FOOD" || t == "PROCESSED_FOOD" || t == "TREAT" || t == "FOOD_ITEM_TAG" || t == "FRESH_FOOD_TAG" || t == "CANNED_FOOD_TAG" || t == "MEAT_FOOD_TAG" || t == "FISH_FOOD") { tags.Add("FOOD"); return; }
        if (t == "WATER" || t == "WATER_RATION" || t == "BREVAGE" || t == "FILTER" || t == "WATER_FILTER" || t == "WATER_PURIFICATION_SUPPLY" || t == "WATER_PURIFICATION_TABLET" || t == "WATER_TESTING_STRIP_TAG" || t == "WATER_BOTTLE_ITEM_TAG") { tags.Add("DRINK"); return; }
        if (t == "CHEMICAL" || t == "CHEMICAL_PRODUCT_TAG" || t == "CHEMICAL_PRODUCT_PURITY_TAG" || t == "CHEMICAL_SUPPLIES" || t == "LIQUID_ACID" || t == "LIQUID_CHLORINE" || t == "CATEGORY_CHEMICAL_PURITY" || t == "REAGENT" || t == "CHEMIST" || t == "MODULE_TYPE_CHEM" || t == "CHEMICAL_INTENT_TAG") { tags.Add("CHEMICAL"); return; }
        if (t == "ALCOHOL" || t == "CIGARETTE_TAG" || t == "TOBACCO") { tags.Add("ALCOHOL"); return; }
        if (t == "CONTRABAND" || t == "CONTRABAND_ITEM_TAG" || t == "POISON" || t == "TRAFFICKING") { tags.Add("CONTRABAND"); return; }
        if (t == "NARCOTIC" || t == "ADDICTIVE") { tags.Add("ADDICTIVE"); return; }
        if (t == "MEDICAL" || t == "MEDICAL_TOOL" || t == "ITEM_MEDICAL_TAG" || t == "MEDICAL_ITEM_TAG" || t == "MEDICAL_SUPPLY_TAG" || t == "SUPPLIES_MEDICAL" || t == "AUTONOMOUS_MEDICAL_SYSTEM_TAG" || t == "AMENITIES_MEDICAL_TAG") { tags.Add("MEDICAL"); return; }
        if (t == "FIREARM" || t == "MODDABLE" || t == "GUN_MOD" || t == "ATTACHMENT" || (t == "WEAPON" && !tags.Contains("MELEE"))) { tags.Add("GUN"); return; }
        if (t == "MELEE_WEAPON" || t == "MELEE") { tags.Add("MELEE"); return; }
        if (t == "AMMUNITION" || t == "MUNITION" || t == "AMMO" || t == "EXPLOSIVE") { tags.Add("AMMO"); return; }
        if (t == "ARMOR") { tags.Add("ARMOR"); return; }
        if (t == "MATERIAL" || t == "BASIC_MATERIAL" || t == "REFINED_MATERIAL") { tags.Add("MATERIAL"); return; }
        if (t == "TOOL") { tags.Add("TOOL"); return; }
        if (t == "DOCUMENT" || t == "LOTTERY") { tags.Add("DOCUMENT"); return; }
        if (t == "ORGAN") { tags.Add("ORGAN"); return; }
        if (t == "MACHINE" || t == "MODULE" || t == "NODE" || t == "HYDROPONIC_MODULE" || t == "ALARM_MODULE" || t == "PRINTER_MODULE" || t == "EVAPORATOR_MODULE" || t == "ENERGY_CELL" || t == "ENERGY") { tags.Add("MODULE"); return; }
        if (t == "SEED" || t == "MODIFIED_SEED" || t == "FARMING_SUPPLIES" || t == "SEED_ITEM_TAG" || t == "SEED_TAG" || t == "CROP" || t == "PLANT") { tags.Add("SEED"); return; }
        if (t == "LUXURY_ITEM" || t == "HOUSEHOLD_GOOD" || t == "ART") { tags.Add("HOUSEHOLD"); return; }
        if (t == "CONTAINER" || t == "CONTAINER_TAG" || t == "STORAGE") { tags.Add("CONTAINER"); return; }
        if (t == "JUNK") { tags.Add("JUNK"); return; }
    }

    // =========================================================================
    // 6. QUÉT TẤT CẢ KHO & HÒM ĐỒ TRONG TIỆM (ID BỀN VỮNG)
    // =========================================================================
        private static MethodInfo findContentTabsMethod = null;
    private static bool searchedFindContentTabs = false;

    private static List<MachineryTabs> GetContentTabs(GameItem item)
    {
        if (item == null) return null;
        if (!searchedFindContentTabs)
        {
            findContentTabsMethod = typeof(GameItem).GetMethod("FindContentTabs", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            searchedFindContentTabs = true;
        }
        if (findContentTabsMethod != null)
        {
            try
            {
                return findContentTabsMethod.Invoke(item, null) as List<MachineryTabs>;
            }
            catch {}
        }
        return null;
    }

    private static List<GameGridInventory> GetInventoriesFromWindow(PixelWindow pw)
    {
        List<GameGridInventory> result = new List<GameGridInventory>();
        if (pw == null) return result;

        if (pw.childElement is GameGridInventory ggiDirect)
        {
            result.Add(ggiDirect);
        }

        // Hỗ trợ trực tiếp các Tab nâng cấp của game (MachineryTabs)
        if (pw.childElement is MachineryTabs mtDirect)
        {
            try
            {
                List<GraphNodeStorage> storages = new List<GraphNodeStorage>();
                mtDirect.CollectStorage(storages);
                foreach (var st in storages)
                {
                    if (st is GameGridInventory ggi && !result.Contains(ggi)) result.Add(ggi);
                }
            }
            catch {}

            for (int i = 0; i < mtDirect.count; i++)
            {
                try
                {
                    var page = mtDirect.GetPage(i);
                    if (page is GameGridInventory pageGgi && !result.Contains(pageGgi)) result.Add(pageGgi);
                    var pageStorages = MachineryContainerUtils.Collect(page);
                    if (pageStorages != null)
                    {
                        foreach (var ps in pageStorages)
                        {
                            if (ps is GameGridInventory psGgi && !result.Contains(psGgi)) result.Add(psGgi);
                        }
                    }
                }
                catch {}
            }
        }

        try
        {
            List<GraphNodeStorage> storages = MachineryContainerUtils.Collect(pw.childElement);
            if (storages != null)
            {
                foreach (var st in storages)
                {
                    GameGridInventory ggi = st as GameGridInventory;
                    if (ggi != null && !result.Contains(ggi)) result.Add(ggi);
                }
            }
        }
        catch {}

        // Kiểm tra qua parentItems của cửa sổ nếu có
        if (pw.parentItems != null)
        {
            foreach (var pItem in pw.parentItems)
            {
                if (pItem != null)
                {
                    List<MachineryTabs> tabs = GetContentTabs(pItem);
                    if (tabs != null)
                    {
                        foreach (var mt in tabs)
                        {
                            if (mt == null) continue;
                            try
                            {
                                List<GraphNodeStorage> storages = new List<GraphNodeStorage>();
                                mt.CollectStorage(storages);
                                foreach (var st in storages)
                                {
                                    if (st is GameGridInventory ggi && !result.Contains(ggi)) result.Add(ggi);
                                }
                            }
                            catch {}
                        }
                    }
                }
            }
        }

        if (pw.children != null)
        {
            foreach (var ch in pw.children)
            {
                GameGridInventory ggi = ch as GameGridInventory;
                if (ggi != null && !result.Contains(ggi)) result.Add(ggi);
            }
        }

        if (pw.child is GameGridInventory ggiChild && !result.Contains(ggiChild))
        {
            result.Add(ggiChild);
        }

        return result;
    }

    private static List<GameGridInventory> GetInventoriesFromItem(GameItem item)
    {
        List<GameGridInventory> result = new List<GameGridInventory>();
        if (item == null) return result;

        // 1. TẬN DỤNG HÀM GỐC CỦA GAME: item.FindContentTabs() qua reflection
        List<MachineryTabs> contentTabs = GetContentTabs(item);
        if (contentTabs != null)
        {
            foreach (var mt in contentTabs)
            {
                if (mt == null) continue;
                try
                {
                    List<GraphNodeStorage> storages = new List<GraphNodeStorage>();
                    mt.CollectStorage(storages);
                    foreach (var st in storages)
                    {
                        if (st is GameGridInventory ggi && !result.Contains(ggi)) result.Add(ggi);
                    }
                }
                catch {}

                for (int i = 0; i < mt.count; i++)
                {
                    try
                    {
                        var page = mt.GetPage(i);
                        if (page is GameGridInventory pageGgi && !result.Contains(pageGgi)) result.Add(pageGgi);
                        var pageStorages = MachineryContainerUtils.Collect(page);
                        if (pageStorages != null)
                        {
                            foreach (var ps in pageStorages)
                            {
                                if (ps is GameGridInventory psGgi && !result.Contains(psGgi)) result.Add(psGgi);
                            }
                        }
                    }
                    catch {}
                }
            }
        }

        // 2. Nếu có contentWindow, lấy từ cửa sổ nội dung
        if (item.contentWindow != null)
        {
            var winInvs = GetInventoriesFromWindow(item.contentWindow);
            foreach (var inv in winInvs)
            {
                if (!result.Contains(inv)) result.Add(inv);
            }
        }

        // 3. Duyệt đệ quy đồ thị GraphNode (item.child & item.children) — hoạt động CẢ KHI HÒM CHƯA MỞ!
        HashSet<object> visitedNodes = new HashSet<object>();
        if (item.child != null)
        {
            CollectInventoriesFromNode(item.child, result, visitedNodes);
        }
        if (item.children != null)
        {
            foreach (var ch in item.children)
            {
                CollectInventoriesFromNode(ch, result, visitedNodes);
            }
        }

        return result;
    }

    private static void CollectInventoriesFromNode(object node, List<GameGridInventory> result, HashSet<object> visited)
    {
        if (node == null || visited.Contains(node)) return;
        if (node is GameItem) return; // Không đi xuyên sang hòm/vật phẩm con khác
        visited.Add(node);

        if (node is GameGridInventory ggi)
        {
            if (!result.Contains(ggi)) result.Add(ggi);
            return;
        }

        if (node is MachineryTabs mt)
        {
            try
            {
                List<GraphNodeStorage> storages = new List<GraphNodeStorage>();
                mt.CollectStorage(storages);
                foreach (var st in storages)
                {
                    if (st is GameGridInventory stGgi && !result.Contains(stGgi)) result.Add(stGgi);
                }
            }
            catch {}
            for (int i = 0; i < mt.count; i++)
            {
                try { CollectInventoriesFromNode(mt.GetPage(i), result, visited); } catch {}
            }
            return;
        }

        if (node is GraphNodeWindow gnw)
        {
            try { CollectInventoriesFromNode(gnw.child, result, visited); } catch {}
        }

        if (node is GraphNodeStorage gns)
        {
            try
            {
                if (gns.children != null)
                {
                    foreach (var ch in gns.children)
                    {
                        CollectInventoriesFromNode(ch, result, visited);
                    }
                }
            }
            catch {}
        }
    }

    private static bool IsContainerCurrentlyLocked(GameItem item)
    {
        if (item == null) return false;
        try { return LockHelper.IsCurrentlyLocked(item); }
        catch { return false; }
    }

    private static void CollectNestedContainers(GameItem parentItem, string parentLocation, List<(GameItem item, string locationName)> output, HashSet<GameItem> visited)
    {
        if (parentItem == null || visited.Contains(parentItem)) return;
        if (IsContainerCurrentlyLocked(parentItem)) return;
        if (!IsGeneralStorageContainer(parentItem, parentItem.name)) return;

        visited.Add(parentItem);

        List<GameGridInventory> subInvs = GetInventoriesFromItem(parentItem);
        if (subInvs == null || subInvs.Count == 0) return;

        foreach (var subInv in subInvs)
        {
            if (subInv == null || subInv.childItems == null) continue;
            foreach (var ch in subInv.childItems)
            {
                if (ch == null || IsContainerCurrentlyLocked(ch)) continue;
                if (IsGeneralStorageContainer(ch, ch.name))
                {
                    string childLoc = parentLocation + " > " + parentItem.name;
                    output.Add((ch, childLoc));
                    CollectNestedContainers(ch, childLoc, output, visited);
                }
            }
        }
    }

    // =========================================================================
    // KIỂM TRA MỘT VẬT PHẨM CÓ PHẢI LÀ HÒM CHỨA ĐỒ ĐA NĂNG THỰC THỤ HAY KHÔNG
    // (Loại trừ các gói/hộp chứa chuyên biệt chỉ đựng 1 món như gói hạt giống, hộp viên lọc nước...)
    // =========================================================================
    public static bool IsGeneralStorageContainer(GameItem item, string fallbackName)
    {
        string name = (item != null ? item.name : fallbackName) ?? "";
        string n = name.ToLowerInvariant();
        string id = (item != null && item.identifier != null) ? item.identifier.ToLowerInvariant() : "";

        // 1. LOẠI TRỪ CÁC GÓI / HỘP CHỨA ĐỒ CHUYÊN BIỆT (RESTRICTED DISPENSERS / PACKETS)
        // a) Dựa trên Tag hệ thống game:
        if (item != null)
        {
            // PRE_CONTAINER_TAG: Hộp viên lọc nước, hộp que thử, két bia, hộp dinh dưỡng...
            if (item.IsTag("PRE_CONTAINER_TAG")) return false;
            // STORABLE_PACKAGE_TAG: Gói hạt giống nutrifruit, bao bì hạt giống...
            if (item.IsTag("STORABLE_PACKAGE_TAG")) return false;
            // AMMO_BOX_TAG: Hộp đạn chuyên dụng chỉ chứa đạn
            if (item.IsTag("AMMO_BOX_TAG")) return false;
            // WINE_CONTAINER_TAG: Chai/thùng đựng rượu
            if (item.IsTag("WINE_CONTAINER_TAG")) return false;
            // CASSETTE_PLAYER: Máy nghe nhạc chỉ cắm băng cassette
            if (item.IsTag("CASSETTE_PLAYER")) return false;
            // CAGE_TAG nếu là bẫy chuột/lồng bắt thú
            if (item.IsTag("CAGE_TAG") && !id.Contains("storage") && !id.Contains("cage_storage")) return false;
            // Bỏ qua máy móc / thiết bị chế biến & tiêu thụ điện (giữ lại Storage Bay thuần túy)
            if (item.IsTag("IS_PROCESSING_TYPE_MACHINE") || item.IsTag("IS_DRAW_TYPE_MACHINE")) return false;
            if (item.IsTag("MACHINE") || item.IsTag("MACHINERY_TAG"))
            {
                bool isPureStorageBay = id.Contains("storage_bay") || id.Contains("storagebay") ||
                                        n.Contains("storage bay") || n.Contains("kho chứa") || n.Contains("thùng chứa");
                if (!isPureStorageBay) return false;
            }
        }

        // b) Dựa trên từ khóa Identifier & Tên vật phẩm / tiêu đề cửa sổ:
        // Hạt giống: gói/túi hạt giống (seed_packet, nutrifruit_seed_packet...)
        if (id.Contains("seed_packet") || id.Contains("seed_pack") || id.Contains("seedpacket") ||
            n.Contains("gói hạt giống") || n.Contains("túi hạt giống") || (n.Contains("hạt giống") && (n.Contains("gói") || n.Contains("túi") || n.Contains("packet"))))
        {
            return false;
        }

        // Viên lọc nước & que thử: water_tablet, tablet_container, test_kit...
        if (id.Contains("water_tablet") || id.Contains("tablet_container") || id.Contains("nutrient_tablet") || id.Contains("test_kit") ||
            n.Contains("viên lọc") || n.Contains("que thử") || n.Contains("hộp viên") || n.Contains("lọ đựng") || n.Contains("tablet box"))
        {
            return false;
        }

        // Hộp đạn các loại: ammo_box, ammo_case...
        if (id.Contains("ammo_box") || id.Contains("ammo_case") || n.Contains("hộp đạn"))
        {
            return false;
        }

        // Két bia / thùng bia / thùng nước ngọt nhỏ:
        if (id.Contains("beer_case") || id.Contains("beer_pack") || id.Contains("beer_crate") || id.Contains("six_pack") || id.Contains("sixpack") ||
            n.Contains("két bia") || n.Contains("thùng bia"))
        {
            return false;
        }

        // Bao thuốc lá / hộp xì gà nhỏ:
        if (id.Contains("cigarette_pack") || id.Contains("cigar_case") || n.Contains("bao thuốc lá") || n.Contains("gói thuốc lá"))
        {
            return false;
        }

        // Máy nghe nhạc cassette:
        if (id.Contains("cassette_player") || n.Contains("máy nghe nhạc"))
        {
            return false;
        }

        // 2. XÁC NHẬN HÒM CHỨA ĐỒ THỰC THỤ (GENERAL STORAGE CONTAINER)
        // a) Có các Tag chứa đồ chuẩn của game:
        if (item != null)
        {
            if (item.IsTag("CONTAINER_TAG") || item.IsTag("BACKPACK_TAG") || item.IsTag("POUCH_TAG") ||
                item.IsTag("STORAGE") || item.IsTag("SAFE_TAG") || item.IsTag("SUPPLY_CRATE") ||
                item.IsTag("TOOLBOX_TAG") || item.IsTag("SMUGGLER_BAY"))
            {
                return true;
            }
        }

        // b) Tên hoặc Identifier thể hiện rõ là hòm/túi/két/ba lô lưu trữ:
        if (id.Contains("backpack") || id.Contains("satchel") || id.Contains("fannypack") || id.Contains("pouch") ||
            id.Contains("safe") || id.Contains("crate") || id.Contains("chest") || id.Contains("locker") ||
            id.Contains("toolbox") || id.Contains("storage") || id.Contains("smuggler"))
        {
            return true;
        }

        if (n.Contains("ba lô") || n.Contains("balo") || n.Contains("túi đeo") || n.Contains("túi đa năng") ||
            n.Contains("hòm") || n.Contains("két") || n.Contains("rương") || n.Contains("hộp chứa") ||
            n.Contains("thùng chứa") || n.Contains("thùng tiếp tế") || n.Contains("hộp dụng cụ") ||
            n.Contains("hộp cứu thương") || n.Contains("hốc giấu") || n.Contains("kệ") || n.Contains("tủ"))
        {
            return true;
        }

        // Nếu là vật phẩm không có tag chứa đồ rõ ràng và không phải hòm chứa -> Bỏ qua
        if (item != null && !item.IsTag("CONTAINER_TAG") && !item.IsTag("BACKPACK_TAG") && !item.IsTag("POUCH_TAG"))
        {
            return false;
        }

        return true;
    }

    private static string GetContainerPersistentId(GameItem item, string fallbackName)
    {
        if (item != null)
        {
            string baseId = !string.IsNullOrEmpty(item.identifier) ? item.identifier : item.name;
            if (item.uniqueId > 0) return "box_" + baseId + "_" + item.uniqueId;
            if (!string.IsNullOrEmpty(item.identifier)) return "box_ident_" + item.identifier;
        }
        return "box_hash_" + Math.Abs((fallbackName ?? "container").GetHashCode() % 100000);
    }

    private static string DetectDefaultTagId(string name, GameItem item)
    {
        string n = (name ?? "").ToLowerInvariant();
        string id = (item != null && item.identifier != null) ? item.identifier.ToLowerInvariant() : "";

        if (n.Contains("hóa chất") || n.Contains("hoá chất") || n.Contains("chemical") || n.Contains("chemist") || n.Contains("acid") || n.Contains("reagent") || id.Contains("chem")) return "CHEMICAL";
        if (n.Contains("súng") || n.Contains("vũ khí") || n.Contains("gun") || n.Contains("weapon") || n.Contains("firearm") || n.Contains("phụ kiện") || n.Contains("gun mod") || n.Contains("scope") || n.Contains("silencer")) return "GUN";
        if (n.Contains("cận chiến") || n.Contains("dao") || n.Contains("kiếm") || n.Contains("melee") || n.Contains("knife") || n.Contains("sword")) return "MELEE";
        if (n.Contains("đạn") || n.Contains("ammo") || n.Contains("bullet") || n.Contains("thuốc nổ") || n.Contains("lựu đạn") || n.Contains("c4") || n.Contains("bomb") || n.Contains("explosive")) return "AMMO";
        if (n.Contains("y tế") || n.Contains("cứu thương") || n.Contains("med") || n.Contains("first aid") || (n.Contains("thuốc") && !n.Contains("thuốc lá") && !n.Contains("thuốc nổ"))) return "MEDICAL";
        if (n.Contains("thực phẩm") || n.Contains("đồ ăn") || n.Contains("bánh") || n.Contains("cơm") || n.Contains("food") || n.Contains("mì")) return "FOOD";
        if (n.Contains("nước") || n.Contains("đồ uống") || n.Contains("water") || n.Contains("drink") || n.Contains("juice") || n.Contains("lọc nước") || n.Contains("purif") || n.Contains("filter") || id.Contains("water_filter") || id.Contains("water_tablet")) return "DRINK";
        if (n.Contains("rượu") || n.Contains("bia") || n.Contains("alcohol") || n.Contains("wine") || n.Contains("beer") || n.Contains("vodka") || n.Contains("thuốc lá") || n.Contains("xì gà") || n.Contains("cigar") || n.Contains("tobacco") || n.Contains("cigarette")) return "ALCOHOL";
        if (n.Contains("ma túy") || n.Contains("narcotic") || n.Contains("chất gây nghiện") || n.Contains("addictive") || n.Contains("gây nghiện")) return "ADDICTIVE";
        if (n.Contains("hàng cấm") || n.Contains("giấu hàng") || n.Contains("contraband") || n.Contains("độc dược") || n.Contains("poison") || n.Contains("hàng lậu")) return "CONTRABAND";
        if (n.Contains("giáp") || n.Contains("mũ") || n.Contains("armor") || n.Contains("vest") || n.Contains("helmet")) return "ARMOR";
        if (n.Contains("vật liệu") || n.Contains("kim loại") || n.Contains("quặng") || n.Contains("material") || n.Contains("metal")) return "MATERIAL";
        if (n.Contains("công cụ") || n.Contains("dụng cụ") || n.Contains("kỹ thuật") || n.Contains("tool") || n.Contains("sửa chữa")) return "TOOL";
        if (n.Contains("tài liệu") || n.Contains("thẻ") || n.Contains("giấy") || n.Contains("document") || n.Contains("card") || n.Contains("vé số") || n.Contains("vé cào") || n.Contains("lottery") || n.Contains("scratcher")) return "DOCUMENT";
        if (n.Contains("nội tạng") || n.Contains("sinh học") || n.Contains("organ")) return "ORGAN";
        if (n.Contains("mô-đun") || n.Contains("module") || n.Contains("chip") || id.Contains("module") || n.Contains("pin") || n.Contains("năng lượng") || n.Contains("battery") || n.Contains("power")) return "MODULE";
        if (n.Contains("hạt giống") || n.Contains("nông") || n.Contains("seed") || id.Contains("seed")) return "SEED";
        if (n.Contains("gia dụng") || n.Contains("tiện ích") || n.Contains("luxury") || n.Contains("nghệ thuật") || n.Contains("art")) return "HOUSEHOLD";
        if (n.Contains("hòm") || n.Contains("thùng") || n.Contains("crate") || n.Contains("box") || n.Contains("két") || n.Contains("túi")) return "CONTAINER";
        if (n.Contains("phế liệu") || n.Contains("rác") || n.Contains("junk") || n.Contains("trash")) return "JUNK";

        return "GENERAL";
    }

    public List<NamedInventory> GetAvailableInventories()
    {
        List<NamedInventory> list = new List<NamedInventory>();
        HashSet<GameGridInventory> seenInvs = new HashSet<GameGridInventory>();

        EmporiumEntry emporium = EmporiumEntry.Instance;
        if (emporium != null)
        {
            AddIfValid(list, seenInvs, "main_inv", "🏢 Kho Tiệm Chính (Bàn Thao Tác)", emporium.invElement, "GENERAL", false, false, "Kho Chính", "Kho Tiệm Chính", 0, 1, 1);
            AddIfValid(list, seenInvs, "showcase", "✨ Kệ Kính Trưng Bày", emporium.showcaseElement, "GENERAL", false, false, "Kệ Kính", "Kệ Kính Trưng Bày", 0, 1, 1);
            AddIfValid(list, seenInvs, "front_box", "📦 Hòm Đồ Trước Quầy", emporium.frontInvinvElement, "GENERAL", false, false, "Trước Quầy", "Hòm Đồ Trước Quầy", 0, 1, 1);
            AddIfValid(list, seenInvs, "back_box", "📦 Hòm Đồ Sau Quầy", emporium.backInvinvElement, "GENERAL", false, false, "Sau Quầy", "Hòm Đồ Sau Quầy", 0, 1, 1);
            AddIfValid(list, seenInvs, "counter_box", "🗄️ Hòm Quầy Thu Ngân", emporium.backInvinvElementCounter, "GENERAL", false, false, "Quầy Thu Ngân", "Hòm Quầy Thu Ngân", 0, 1, 1);
            AddIfValid(list, seenInvs, "bazar_left", "🏪 Hòm Chợ Trái", emporium.bazarLeftinvElement, "GENERAL", false, false, "Chợ Trái", "Hòm Chợ Trái", 0, 1, 1);
            AddIfValid(list, seenInvs, "afterhour", "🌙 Kho Ngoài Giờ", emporium.afterhourInventory, "GENERAL", false, false, "Ngoài Giờ", "Kho Ngoài Giờ", 0, 1, 1);

            // Kho Lậu / Hòm Ẩn: Luôn mặc định Khóa
            AddIfValid(list, seenInvs, "hidden_stash", "🕵️ Kho Lậu / Hòm Ẩn", emporium.hiddenElement, "CONTRABAND", false, false, "Kho Lậu", "Kho Lậu / Hòm Ẩn", 0, 1, 1);
        }

        // 1. Quét sâu các món đồ là hòm/túi (containers) đặt trong TẤT CẢ các kho tiệm TRƯỚC TIÊN
        // (Đảm bảo luôn dùng GameItem thực để sinh Persistent ID bền vững, không bao giờ bị mất cấu hình khi mở hòm)
        try
        {
            if (emporium != null)
            {
                var shopInvSources = new (GameGridInventory inv, string locationName)[]
                {
                    (emporium.invElement, "Kho Chính"),
                    (emporium.backInvinvElement, "Hòm Sau"),
                    (emporium.frontInvinvElement, "Hòm Trước"),
                    (emporium.backInvinvElementCounter, "Quầy Thu Ngân"),
                    (emporium.showcaseElement, "Kệ Kính"),
                    (emporium.bazarLeftinvElement, "Chợ Trái"),
                    (emporium.afterhourInventory, "Ngoài Giờ")
                };

                // Thu thập tất cả các container trong kho tiệm (kể cả hòm lồng trong hòm mở rộng)
                List<(GameItem item, string locationName)> allCandidateContainers = new List<(GameItem, string)>();

                HashSet<GameItem> visitedContainerItems = new HashSet<GameItem>();
                foreach (var source in shopInvSources)
                {
                    if (source.inv == null || source.inv.childItems == null) continue;

                    foreach (GameItem it in source.inv.childItems)
                    {
                        if (it == null) continue;
                        allCandidateContainers.Add((it, source.locationName));

                        // Chỉ duyệt đệ quy vào bên trong hòm chứa đồ đa năng (không khóa),
                        // không chọc vào gói/lọ/két chuyên dụng.
                        CollectNestedContainers(it, source.locationName, allCandidateContainers, visitedContainerItems);
                    }
                }

                foreach (var entry in allCandidateContainers)
                {
                    GameItem it = entry.item;
                    if (it == null) continue;

                    // 🛑 BỎ QUA GÓI HẠT GIỐNG, HỘP VIÊN LỌC NƯỚC, HỘP ĐẠN, KÉT BIA...
                    if (!IsGeneralStorageContainer(it, it.name)) continue;

                    List<GameGridInventory> storages = GetInventoriesFromItem(it);
                    if (storages == null || storages.Count == 0) continue;

                    string id = GetContainerPersistentId(it, it.name);
                    string defTag = DetectDefaultTagId(it.name, it);
                    int shortUid = (it.uniqueId > 0) ? it.uniqueId : Math.Abs(it.GetHashCode() % 1000);

                    // Kiểm tra xem hòm này có đang mở cửa sổ trên màn hình không
                    bool isOpen = false;
                    try
                    {
                        if (it.contentWindow != null && it.contentWindow.IsVisible()) isOpen = true;
                    }
                    catch {}

                    string statusPrefix = isOpen ? "🔓 " : "💼 ";
                    string statusSuffix = isOpen ? " [Đang Mở]" : (" [" + entry.locationName + "]");

                    for (int sIdx = 0; sIdx < storages.Count; sIdx++)
                    {
                        var ggi = storages[sIdx];
                        if (ggi != null && !seenInvs.Contains(ggi))
                        {
                            string tabSuffix = storages.Count > 1 ? (" [Tab " + (sIdx + 1) + "/" + storages.Count + "]") : "";
                            string tabId = storages.Count > 1 ? (id + "_tab" + (sIdx + 1)) : id;
                            string displayName = statusPrefix + it.name + tabSuffix + " (#" + shortUid + ")" + statusSuffix;
                            AddIfValid(list, seenInvs, tabId, displayName, ggi, defTag, true, isOpen, entry.locationName, it.name, shortUid, sIdx + 1, storages.Count);
                        }
                    }
                }
            }
        }
        catch {}

        // 2. Quét dự phòng các cửa sổ hòm đang mở từ nguồn ngoài (WindowsHandler)
        try
        {
            if (WindowsHandler.current != null && WindowsHandler.current.visibleWindows != null)
            {
                foreach (PixelWindow pw in WindowsHandler.current.visibleWindows)
                {
                    if (pw == null || !pw.IsVisible()) continue;

                    List<GameGridInventory> storages = GetInventoriesFromWindow(pw);
                    if (storages == null || storages.Count == 0) continue;

                    // Bỏ qua nếu inventory này đã được quản lý từ danh sách kho tiệm
                    bool allSeen = true;
                    foreach (var s in storages)
                    {
                        if (s != null && !seenInvs.Contains(s)) { allSeen = false; break; }
                    }
                    if (allSeen) continue;

                    GameItem parentItem = (pw.parentItems != null && pw.parentItems.Count > 0) ? pw.parentItems[0] : null;
                    string rawName = !string.IsNullOrEmpty(pw.titleString) ? pw.titleString : (parentItem != null ? parentItem.name : "Hòm Mở");

                    // 🛑 BỎ QUA GÓI HẠT GIỐNG, HỘP VIÊN LỌC NƯỚC, HỘP ĐẠN, KÉT BIA...
                    if (!IsGeneralStorageContainer(parentItem, rawName)) continue;

                    string defTag = DetectDefaultTagId(rawName, parentItem);
                    string id = GetContainerPersistentId(parentItem, rawName);
                    int shortUid = (parentItem != null && parentItem.uniqueId > 0) ? parentItem.uniqueId : Math.Abs(pw.GetHashCode() % 1000);

                    for (int sIdx = 0; sIdx < storages.Count; sIdx++)
                    {
                        var ggi = storages[sIdx];
                        if (ggi != null && !seenInvs.Contains(ggi))
                        {
                            string tabSuffix = storages.Count > 1 ? (" [Tab " + (sIdx + 1) + "/" + storages.Count + "]") : "";
                            string tabId = storages.Count > 1 ? (id + "_tab" + (sIdx + 1)) : id;
                            string displayName = "🔓 " + rawName + tabSuffix + " (#" + shortUid + ") [Đang Mở]";
                            AddIfValid(list, seenInvs, tabId, displayName, ggi, defTag, true, true, "Đang Mở", rawName, shortUid, sIdx + 1, storages.Count);
                        }
                    }
                }
            }
        }
        catch {}

        return list;
    }

    private void AddIfValid(List<NamedInventory> list, HashSet<GameGridInventory> seen, string id, string name, GameGridInventory inv, string defTag, bool hasId, bool isOpen = false, string locationName = "", string rawName = "", int shortUid = 0, int tabIdx = 1, int totalTabs = 1)
    {
        if (inv != null && inv.inventoryShape != null && inv.inventoryShape.width > 0 && inv.inventoryShape.height > 0)
        {
            if (seen.Contains(inv)) return;
            seen.Add(inv);

            NamedInventory ni = new NamedInventory();
            ni.Id = id;
            ni.DisplayName = name;
            ni.Inventory = inv;
            ni.DefaultTagId = defTag;
            ni.HasId = hasId;
            ni.IsOpen = isOpen;
            ni.LocationName = locationName;
            ni.RawName = !string.IsNullOrEmpty(rawName) ? rawName : name;
            ni.ShortUid = shortUid;
            ni.TabIndex = tabIdx;
            ni.TotalTabs = totalTabs;
            list.Add(ni);
        }
    }

    // =========================================================================
    // 7. LƯU & TẢI CẤU HÌNH (PERSISTENCE QUA PLAYERPREFS NỘI BỘ AN TOÀN)
    // =========================================================================
    public ContainerConfig GetConfig(string containerId, string defaultTagId, bool hasId = true)
    {
        if (string.IsNullOrEmpty(containerId)) return new ContainerConfig();

        // Chuẩn hóa tag mặc định nếu rơi vào nhóm cũ đã gộp
        if (defaultTagId == "ATTACHMENT") defaultTagId = "GUN";
        else if (defaultTagId == "EXPLOSIVE") defaultTagId = "AMMO";
        else if (defaultTagId == "WATER_FILTER") defaultTagId = "DRINK";
        else if (defaultTagId == "TOBACCO") defaultTagId = "ALCOHOL";
        else if (defaultTagId == "LOTTERY") defaultTagId = "DOCUMENT";
        else if (defaultTagId == "ENERGY") defaultTagId = "MODULE";
        else if (defaultTagId == "ART") defaultTagId = "HOUSEHOLD";

        ContainerConfig cfg;
        if (!containerConfigs.TryGetValue(containerId, out cfg))
        {
            cfg = new ContainerConfig();
            if (containerId == "hidden_stash")
            {
                cfg.IsLocked = true;
                cfg.Priority = 99;
            }
            else if (!hasId)
            {
                // Kho nền tiệm (Bàn thao tác, kệ kính, quầy thu ngân...) mặc định ưu tiên 99 để nhường đồ cho hòm riêng
                cfg.IsAuto = true;
                cfg.Priority = 99;
            }
            else
            {
                // Hòm đồ riêng (Hòm an ninh, két sắt, hộp cơm...) mặc định ưu tiên 1
                cfg.IsAuto = true;
                cfg.Priority = 1;
                if (!string.IsNullOrEmpty(defaultTagId) && defaultTagId != "GENERAL")
                {
                    cfg.SelectedTags.Add(defaultTagId);
                }
            }
            containerConfigs[containerId] = cfg;
        }
        return cfg;
    }

    private void SaveAssignments()
    {
        try
        {
            List<string> entries = new List<string>();
            foreach (var kvp in containerConfigs)
            {
                entries.Add(kvp.Key + ":" + kvp.Value.Serialize());
            }
            PlayerPrefs.SetString("PS_SMART_SORT_CONTAINER_CONFIGS_V2", string.Join(";", entries.ToArray()));
            PlayerPrefs.Save();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SmartInventorySort] Không thể lưu cấu hình: " + ex.Message);
        }
    }

    private void LoadSavedAssignments()
    {
        try
        {
            containerConfigs.Clear();
            string data = PlayerPrefs.GetString("PS_SMART_SORT_CONTAINER_CONFIGS_V2", "");
            if (!string.IsNullOrEmpty(data))
            {
                string[] entries = data.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var entry in entries)
                {
                    int colonIdx = entry.IndexOf(':');
                    if (colonIdx > 0)
                    {
                        string id = entry.Substring(0, colonIdx);
                        string val = entry.Substring(colonIdx + 1);
                        containerConfigs[id] = ContainerConfig.Deserialize(val);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SmartInventorySort] Không thể nạp cấu hình: " + ex.Message);
        }
    }

    private static string GetTagDisplayName(string tagId)
    {
        if (string.IsNullOrEmpty(tagId)) return "Kho Chung";
        if (tagId == "ATTACHMENT") tagId = "GUN";
        else if (tagId == "EXPLOSIVE") tagId = "AMMO";
        else if (tagId == "WATER_FILTER") tagId = "DRINK";
        else if (tagId == "TOBACCO") tagId = "ALCOHOL";
        else if (tagId == "LOTTERY") tagId = "DOCUMENT";
        else if (tagId == "ENERGY") tagId = "MODULE";
        else if (tagId == "ART") tagId = "HOUSEHOLD";

        foreach (var t in AllTags)
        {
            if (t.TagId == tagId) return t.DisplayName;
        }
        return tagId;
    }

    private static string GetSelectedTagsSummary(HashSet<string> tags)
    {
        if (tags == null || tags.Count == 0) return "⚠️ Chưa chọn Tag nào";
        if (tags.Contains("GENERAL") && tags.Count == 1) return "📦 Kho Chung (Mọi Đồ Khác)";

        List<string> shortNames = new List<string>();
        foreach (var t in AllTags)
        {
            if (tags.Contains(t.TagId)) shortNames.Add(t.ShortName);
        }

        if (shortNames.Count == 1) return "🎯 Tag: " + shortNames[0];
        if (shortNames.Count <= 3) return "🎯 " + shortNames.Count + " Tag: " + string.Join(", ", shortNames.ToArray());
        return "🎯 " + shortNames.Count + " Tag: " + shortNames[0] + ", " + shortNames[1] + ", " + shortNames[2] + " +" + (shortNames.Count - 3);
    }

    private static GUIStyle styleLabel = null;
    private static GUIStyle styleBoldLabel = null;
    private static GUIStyle styleBadgeBox = null;

    private static GUIStyle EditorStyles_Label()
    {
        if (styleLabel == null)
        {
            styleLabel = new GUIStyle(GUI.skin.label);
            styleLabel.richText = true;
            styleLabel.alignment = TextAnchor.MiddleLeft;
        }
        return styleLabel;
    }

    private static GUIStyle EditorStyles_BoldLabel()
    {
        if (styleBoldLabel == null)
        {
            styleBoldLabel = new GUIStyle(GUI.skin.label);
            styleBoldLabel.richText = true;
            styleBoldLabel.fontStyle = FontStyle.Bold;
            styleBoldLabel.alignment = TextAnchor.MiddleLeft;
        }
        return styleBoldLabel;
    }

    private static GUIStyle EditorStyles_BadgeBox()
    {
        if (styleBadgeBox == null)
        {
            styleBadgeBox = new GUIStyle(GUI.skin.box);
            styleBadgeBox.richText = true;
            styleBadgeBox.alignment = TextAnchor.MiddleCenter;
            styleBadgeBox.fontStyle = FontStyle.Bold;
            styleBadgeBox.fontSize = 12;
        }
        return styleBadgeBox;
    }
}
