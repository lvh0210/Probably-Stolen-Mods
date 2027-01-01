using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HarmonyLib;
using UnityEngine;

// =========================================================================
// SMART ITEM FINDER (v1.0.2)
// Mod độc lập tìm kiếm vật phẩm trên toàn bộ kho, hòm đồ & máy móc trong cửa hàng.
// Phím tắt: F4 (Mở / Đóng cửa sổ tìm kiếm)
// Không dùng reflection / không dùng System.IO (tương thích 100% trình quét mod v5).
// =========================================================================
public class SmartItemFinderMod : IMod
{
    public void Init(ModManifest manifest)
    {
        ItemFinderController.EnsureExists();
        Debug.Log("[SmartItemFinder] Da khoi tao v1.0.2 (Bam F4 de mo bang tim kiem toan kho).");
    }

    public void OnEnable()
    {
        ItemFinderController.EnsureExists();
    }

    public void OnDisable()
    {
        if (ItemFinderController.Instance != null)
        {
            ItemFinderController.Instance.showWindow = false;
        }
    }
}

public class ItemFinderEntry
{
    public GameItem Item;
    public GameItem ContainerItem;
    public GameGridInventory Inventory;
    public string ItemName;
    public long ItemValue;
    public string NormalizedName;
    public string NormalizedId;
    public string LocationPath;
    public bool IsContainerOpen;
    public bool IsContainerLocked;
    public bool IsInsidePackage;
    public int TabIndex;
    public int TotalTabs;
}

public class ItemFinderController : MonoBehaviour
{
    public static ItemFinderController Instance;
    public static bool IsMouseOverWindow = false;

    public bool showWindow = false;
    private Rect windowRect = new Rect(140f, 80f, 900f, 640f);
    private string searchQuery = "";
    private string selectedCategory = "ALL";
    private bool includePackages = true;
    private bool focusSearchNext = false;
    private Vector2 scrollPos = Vector2.zero;
    private string statusMessage = "";

    private readonly List<ItemFinderEntry> allEntries = new List<ItemFinderEntry>();
    private readonly List<ItemFinderEntry> filteredEntries = new List<ItemFinderEntry>();

    private static readonly (string id, string label)[] Categories = new (string, string)[]
    {
        ("ALL", "Tất cả"),
        ("WEAPON", "Vũ khí"),
        ("FOOD", "Thực phẩm"),
        ("MED_CHEM", "Y tế & Hóa"),
        ("CONTRABAND", "Hàng cấm"),
        ("HOUSEHOLD", "Gia dụng"),
        ("TOOL", "Công cụ"),
        ("DOCUMENT", "Tài liệu"),
        ("OTHER", "Hòm/Khác")
    };

    private GUIStyle headerStyle;
    private GUIStyle rowBoxStyle;
    private GUIStyle openRowBoxStyle;
    private GUIStyle richLabelStyle;
    private GUIStyle buttonSmallStyle;
    private GUIStyle activeCatStyle;
    private Texture2D darkTex;
    private Texture2D rowTex;
    private Texture2D openRowTex;
    private bool stylesReady = false;

    public static void EnsureExists()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("SmartItemFinderController");
        UnityEngine.Object.DontDestroyOnLoad(go);
        Instance = go.AddComponent<ItemFinderController>();
    }

    public static bool IsPointerOverUI()
    {
        if (Instance == null || !Instance.showWindow) return false;
        Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
        return Instance.windowRect.Contains(guiMouse);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F4))
        {
            showWindow = !showWindow;
            if (showWindow)
            {
                focusSearchNext = true;
                RefreshIndex();
            }
            else
            {
                IsMouseOverWindow = false;
            }
        }
        else if (showWindow && Input.GetKeyDown(KeyCode.Escape))
        {
            showWindow = false;
            IsMouseOverWindow = false;
        }

        IsMouseOverWindow = IsPointerOverUI();
    }

    private void InitStyles()
    {
        if (stylesReady) return;
        stylesReady = true;

        darkTex = MakeTex(2, 2, new Color(0.11f, 0.13f, 0.17f, 0.96f));
        rowTex = MakeTex(2, 2, new Color(0.16f, 0.19f, 0.25f, 0.92f));
        openRowTex = MakeTex(2, 2, new Color(0.10f, 0.34f, 0.26f, 0.94f));

        headerStyle = new GUIStyle(GUI.skin.label);
        headerStyle.richText = true;
        headerStyle.fontSize = 14;
        headerStyle.fontStyle = FontStyle.Bold;
        headerStyle.normal.textColor = new Color(0.85f, 0.93f, 1f, 1f);

        rowBoxStyle = new GUIStyle(GUI.skin.box);
        rowBoxStyle.normal.background = rowTex;
        rowBoxStyle.padding = new RectOffset(8, 8, 6, 6);
        rowBoxStyle.margin = new RectOffset(2, 2, 3, 3);

        openRowBoxStyle = new GUIStyle(GUI.skin.box);
        openRowBoxStyle.normal.background = openRowTex;
        openRowBoxStyle.padding = new RectOffset(8, 8, 6, 6);
        openRowBoxStyle.margin = new RectOffset(2, 2, 3, 3);

        richLabelStyle = new GUIStyle(GUI.skin.label);
        richLabelStyle.richText = true;
        richLabelStyle.fontSize = 13;
        richLabelStyle.wordWrap = true;
        richLabelStyle.normal.textColor = Color.white;

        buttonSmallStyle = new GUIStyle(GUI.skin.button);
        buttonSmallStyle.fontSize = 12;
        buttonSmallStyle.padding = new RectOffset(8, 8, 4, 4);

        activeCatStyle = new GUIStyle(GUI.skin.button);
        activeCatStyle.fontSize = 12;
        activeCatStyle.fontStyle = FontStyle.Bold;
        activeCatStyle.normal.textColor = new Color(0.2f, 1f, 0.72f, 1f);
        activeCatStyle.padding = new RectOffset(7, 7, 3, 3);
    }

    private static Texture2D MakeTex(int w, int h, Color col)
    {
        Color[] pix = new Color[w * h];
        for (int i = 0; i < pix.Length; i++) pix[i] = col;
        Texture2D tex = new Texture2D(w, h);
        tex.SetPixels(pix);
        tex.Apply();
        return tex;
    }

    private void OnGUI()
    {
        if (!showWindow) return;
        InitStyles();

        GUI.backgroundColor = new Color(0.12f, 0.14f, 0.19f, 0.98f);
        windowRect = GUI.Window(994411, windowRect, DrawWindow, "🔎 TÌM KIẾM VẬT PHẨM TOÀN KHO (SMART ITEM FINDER v1.0.3 - F4)");
        GUI.backgroundColor = Color.white;
    }

    private void DrawWindow(int id)
    {
        // Thanh tìm kiếm
        GUILayout.BeginHorizontal();
        GUILayout.Label("<color=#81D4FA><b>Từ khóa:</b></color>", richLabelStyle, GUILayout.Width(68));
        GUI.SetNextControlName("ItemFinderSearchBox");
        string nextQuery = GUILayout.TextField(searchQuery, GUILayout.Height(26));
        if (focusSearchNext)
        {
            GUI.FocusControl("ItemFinderSearchBox");
            focusSearchNext = false;
        }

        if (GUILayout.Button("✖ Xóa", buttonSmallStyle, GUILayout.Width(60), GUILayout.Height(26)))
        {
            nextQuery = "";
            selectedCategory = "ALL";
        }
        if (GUILayout.Button("🔄 Quét lại", buttonSmallStyle, GUILayout.Width(86), GUILayout.Height(26)))
        {
            searchQuery = nextQuery;
            RefreshIndex();
        }
        bool nextInclude = GUILayout.Toggle(includePackages, " Quét gói/lọ/két", GUILayout.Width(120), GUILayout.Height(26));
        if (GUILayout.Button("Đóng (F4)", buttonSmallStyle, GUILayout.Width(82), GUILayout.Height(26)))
        {
            showWindow = false;
            IsMouseOverWindow = false;
            return;
        }
        GUILayout.EndHorizontal();

        bool needFilter = false;
        if (nextQuery != searchQuery)
        {
            searchQuery = nextQuery;
            needFilter = true;
        }
        if (nextInclude != includePackages)
        {
            includePackages = nextInclude;
            RefreshIndex();
            needFilter = false;
        }

        // Hàng nút lọc nhanh theo Tag
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        for (int i = 0; i < Categories.Length; i++)
        {
            var cat = Categories[i];
            GUIStyle st = (selectedCategory == cat.id) ? activeCatStyle : buttonSmallStyle;
            if (GUILayout.Button(cat.label, st, GUILayout.Height(24)))
            {
                selectedCategory = cat.id;
                needFilter = true;
            }
        }
        GUILayout.EndHorizontal();

        if (needFilter) ApplyFilter();

        // Thanh trạng thái
        GUILayout.Space(4);
        string summary = "<color=#B0BEC5>Tìm thấy </color><color=#00FFA3><b>" + filteredEntries.Count +
                         "</b></color><color=#B0BEC5> / " + allEntries.Count + " vật phẩm</color>";
        if (!string.IsNullOrEmpty(statusMessage))
        {
            summary += "   |   " + statusMessage;
        }
        GUILayout.Label(summary, richLabelStyle);

        // Danh sách kết quả
        GUILayout.Space(4);
        scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.ExpandHeight(true));

        int maxShown = Math.Min(filteredEntries.Count, 200);
        if (maxShown == 0)
        {
            GUILayout.Space(24);
            GUILayout.Label("<color=#90A4AE>Không tìm thấy vật phẩm phù hợp. Thử đổi từ khóa hoặc bấm \"Quét lại\".</color>", richLabelStyle);
        }
        else
        {
            for (int i = 0; i < maxShown; i++)
            {
                ItemFinderEntry e = filteredEntries[i];
                GUILayout.BeginHorizontal(e.IsContainerOpen ? openRowBoxStyle : rowBoxStyle);

                GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
                string titleLine = "<b>" + EscapeRich(e.ItemName) + "</b>  <color=#FFD54F><b>" + e.ItemValue.ToString("N0") + "₡</b></color>";
                if (e.IsInsidePackage) titleLine += "  <color=#FFB74D>[Trong gói/lọ]</color>";
                if (e.IsContainerOpen) titleLine += "  <color=#00FFA3>[Đang mở]</color>";
                if (e.IsContainerLocked) titleLine += "  <color=#FF6E6E>[Khóa]</color>";

                string tabInfo = e.TotalTabs > 1 ? (" <color=#CE93D8>[Tab " + e.TabIndex + "/" + e.TotalTabs + "]</color>") : "";
                string locLine = "<color=#4DD0E1>📍 " + EscapeRich(e.LocationPath) + "</color>" + tabInfo;
                GUILayout.Label(titleLine, richLabelStyle);
                GUILayout.Label(locLine, richLabelStyle);
                GUILayout.EndVertical();

                GUILayout.BeginVertical(GUILayout.Width(176));
                GUILayout.BeginHorizontal();
                if (e.ContainerItem != null)
                {
                    if (GUILayout.Button("Mở hòm", buttonSmallStyle, GUILayout.Width(82), GUILayout.Height(28)))
                    {
                        OpenContainer(e.ContainerItem);
                    }
                }
                else
                {
                    GUILayout.Space(86);
                }

                if (GUILayout.Button("Lấy ra", buttonSmallStyle, GUILayout.Width(82), GUILayout.Height(28)))
                {
                    TakeOutItem(e);
                }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();

                GUILayout.EndHorizontal();
            }

            if (filteredEntries.Count > maxShown)
            {
                GUILayout.Label("<color=#FFB74D>... và " + (filteredEntries.Count - maxShown) + " kết quả nữa. Hãy gõ thêm từ khóa để thu hẹp.</color>", richLabelStyle);
            }
        }

        GUILayout.EndScrollView();
        GUI.DragWindow(new Rect(0, 0, windowRect.width, 26));
    }

    private void RefreshIndex()
    {
        allEntries.Clear();
        HashSet<GameGridInventory> visitedInvs = new HashSet<GameGridInventory>();
        HashSet<GameItem> visitedContainers = new HashSet<GameItem>();

        try
        {
            EmporiumEntry emporium = EmporiumEntry.Instance;
            if (emporium != null)
            {
                var sources = new (GameGridInventory inv, string label)[]
                {
                    (emporium.invElement, "Kho Chính"),
                    (emporium.showcaseElement, "Kệ Kính"),
                    (emporium.frontInvinvElement, "Hòm Trước"),
                    (emporium.backInvinvElement, "Hòm Sau"),
                    (emporium.backInvinvElementCounter, "Quầy Thu Ngân"),
                    (emporium.bazarLeftinvElement, "Chợ Trái"),
                    (emporium.afterhourInventory, "Ngoài Giờ"),
                    (emporium.hiddenElement, "Kho Lậu")
                };

                for (int i = 0; i < sources.Length; i++)
                {
                    if (sources[i].inv != null)
                    {
                        ScanInventory(sources[i].inv, null, sources[i].label, false, false, 1, 1, visitedInvs, visitedContainers);
                    }
                }
            }

            // Quét thêm các cửa sổ hòm đang mở từ nguồn ngoài
            if (WindowsHandler.current != null && WindowsHandler.current.visibleWindows != null)
            {
                foreach (PixelWindow pw in WindowsHandler.current.visibleWindows)
                {
                    if (pw == null || !pw.IsVisible()) continue;
                    string winName = !string.IsNullOrEmpty(pw.titleString) ? pw.titleString : "Cửa Sổ Đang Mở";
                    var winInvs = GetInventoriesFromWindow(pw);
                    for (int i = 0; i < winInvs.Count; i++)
                    {
                        ScanInventory(winInvs[i], null, winName + " (Đang Mở)", true, false, i + 1, winInvs.Count, visitedInvs, visitedContainers);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            statusMessage = "<color=#FF6E6E>Lỗi quét: " + EscapeRich(ex.Message) + "</color>";
        }

        allEntries.Sort((a, b) =>
        {
            if (a.IsContainerOpen != b.IsContainerOpen) return a.IsContainerOpen ? -1 : 1;
            int cmp = string.Compare(a.ItemName, b.ItemName, StringComparison.CurrentCultureIgnoreCase);
            if (cmp != 0) return cmp;
            return string.Compare(a.LocationPath, b.LocationPath, StringComparison.CurrentCultureIgnoreCase);
        });

        ApplyFilter();
    }

    private void ScanInventory(
        GameGridInventory inv,
        GameItem containerItem,
        string path,
        bool isOpen,
        bool insidePackage,
        int tabIdx,
        int totalTabs,
        HashSet<GameGridInventory> visitedInvs,
        HashSet<GameItem> visitedContainers)
    {
        if (inv == null || visitedInvs.Contains(inv)) return;
        visitedInvs.Add(inv);

        if (inv.childItems == null) return;

        bool isLocked = IsItemCurrentlyLocked(containerItem);

        foreach (GameItem item in inv.childItems)
        {
            if (item == null) continue;

            string name = !string.IsNullOrEmpty(item.name) ? item.name : (item.identifier ?? "Vật phẩm");
            long val = 0;
            try
            {
                val = item.GetCurrentValue();
                if (val <= 0) val = item.GetBaseValue();
            }
            catch {}

            ItemFinderEntry entry = new ItemFinderEntry();
            entry.Item = item;
            entry.ContainerItem = containerItem;
            entry.Inventory = inv;
            entry.ItemName = name;
            entry.ItemValue = val;
            entry.NormalizedName = NormalizeSearchText(name);
            entry.NormalizedId = NormalizeSearchText(item.identifier ?? "");
            entry.LocationPath = path;
            entry.IsContainerOpen = isOpen;
            entry.IsContainerLocked = isLocked;
            entry.IsInsidePackage = insidePackage;
            entry.TabIndex = tabIdx;
            entry.TotalTabs = totalTabs;
            allEntries.Add(entry);

            if (visitedContainers.Contains(item)) continue;
            bool isPkg = IsPackageItem(item);
            if (isPkg && !includePackages) continue;

            List<GameGridInventory> subInvs = GetInventoriesFromItem(item);
            if (subInvs.Count > 0)
            {
                visitedContainers.Add(item);
                bool childOpen = false;
                try { childOpen = (item.contentWindow != null && item.contentWindow.IsVisible()); } catch {}
                string childPath = path + " › " + name;
                for (int s = 0; s < subInvs.Count; s++)
                {
                    ScanInventory(subInvs[s], item, childPath, childOpen, insidePackage || isPkg, s + 1, subInvs.Count, visitedInvs, visitedContainers);
                }
            }
        }
    }

    private void ApplyFilter()
    {
        filteredEntries.Clear();
        string q = NormalizeSearchText(searchQuery).Trim();
        string[] tokens = string.IsNullOrEmpty(q) ? new string[0] : q.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        for (int i = 0; i < allEntries.Count; i++)
        {
            ItemFinderEntry e = allEntries[i];

            if (selectedCategory != "ALL" && !MatchesCategory(e.Item, selectedCategory))
            {
                continue;
            }

            if (tokens.Length > 0)
            {
                string normPath = NormalizeSearchText(e.LocationPath);
                bool ok = true;
                for (int t = 0; t < tokens.Length; t++)
                {
                    string tok = tokens[t];
                    if (!e.NormalizedName.Contains(tok) && !e.NormalizedId.Contains(tok) && !normPath.Contains(tok))
                    {
                        ok = false;
                        break;
                    }
                }
                if (!ok) continue;
            }

            filteredEntries.Add(e);
        }
    }

    private void OpenContainer(GameItem container)
    {
        if (container == null) return;
        try
        {
            if (container.contentWindow != null)
            {
                container.contentWindow.Show();
                statusMessage = "<color=#00FFA3>Đã mở: " + EscapeRich(container.name) + "</color>";
                RefreshIndex();
                return;
            }

            var handler = UnityEngine.Object.FindObjectOfType<ItemMouseDoubleClickHandler>();
            if (handler != null)
            {
                handler.OpenContentAction(container, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                statusMessage = "<color=#00FFA3>Đã mở: " + EscapeRich(container.name) + "</color>";
                RefreshIndex();
                return;
            }

            statusMessage = "<color=#FFB74D>Không mở được trực tiếp hòm này (hãy mở hòm cha trước).</color>";
        }
        catch (Exception ex)
        {
            statusMessage = "<color=#FF6E6E>Lỗi mở hòm: " + EscapeRich(ex.Message) + "</color>";
        }
    }

    private void TakeOutItem(ItemFinderEntry entry)
    {
        if (entry == null || entry.Item == null) return;
        EmporiumEntry emp = EmporiumEntry.Instance;
        if (emp == null || emp.invElement == null)
        {
            statusMessage = "<color=#FF6E6E>Không tìm thấy Kho Chính để nhận đồ.</color>";
            return;
        }

        GameGridInventory dest = emp.invElement;
        GameGridInventory src = (entry.Item.parentInventory as GameGridInventory) ?? entry.Inventory;
        if (src == null) return;

        if (src == dest)
        {
            statusMessage = "<color=#FFB74D>Món này đã nằm sẵn trong Kho Chính!</color>";
            return;
        }

        if (entry.IsContainerLocked)
        {
            statusMessage = "<color=#FF6E6E>Không thể rút đồ từ hòm đang khóa!</color>";
            return;
        }

        if (dest.IsInsertLocked())
        {
            statusMessage = "<color=#FF6E6E>Kho Chính đang khóa nhận đồ.</color>";
            return;
        }

        try
        {
            src.Expel(entry.Item);
            dest.UncheckedAccept(entry.Item);
            if (InventorySortHelper.Sort(dest, true, false))
            {
                dest.Validate();
                statusMessage = "<color=#00FFA3>Đã lấy \"" + EscapeRich(entry.ItemName) + "\" về Kho Chính!</color>";
                RefreshIndex();
            }
            else
            {
                dest.Expel(entry.Item);
                src.UncheckedAccept(entry.Item);
                statusMessage = "<color=#FF6E6E>Kho Chính đã đầy, không thể lấy ra!</color>";
            }
        }
        catch (Exception ex)
        {
            statusMessage = "<color=#FF6E6E>Lỗi lấy đồ: " + EscapeRich(ex.Message) + "</color>";
        }
    }

    private static bool IsPackageItem(GameItem item)
    {
        if (item == null) return false;
        if (item.IsTag("PRE_CONTAINER_TAG") || item.IsTag("STORABLE_PACKAGE_TAG") ||
            item.IsTag("AMMO_BOX_TAG") || item.IsTag("WINE_CONTAINER_TAG") ||
            item.IsTag("CASSETTE_PLAYER"))
        {
            return true;
        }
        string n = (item.name ?? "").ToLowerInvariant();
        return n.Contains("gói hạt giống") || n.Contains("lọ đựng") || n.Contains("hộp viên") ||
               n.Contains("hộp đạn") || n.Contains("két bia") || n.Contains("thùng bia");
    }

    private static bool MatchesCategory(GameItem item, string cat)
    {
        if (item == null) return false;
        string id = (item.identifier ?? "").ToLowerInvariant();
        switch (cat)
        {
            case "WEAPON":
                return item.IsTag("WEAPON") || item.IsTag("GUN") || item.IsTag("FIREARM") ||
                       item.IsTag("MELEE") || item.IsTag("KNIFE") || item.IsTag("BLADE") ||
                       item.IsTag("AMMUNITION") || item.IsTag("MUNITION") || item.IsTag("AMMO_BOX_TAG") ||
                       item.IsTag("NORMAL_AMMO") || item.IsTag("ARMOR_PIERCING_AMMO") || item.IsTag("NON_LETHAL_AMMO") ||
                       item.IsTag("EXPLOSIVE") || item.IsTag("GRENADE") ||
                       item.IsTag("ATTACHMENT") || item.IsTag("WEAPON_MOD") || item.IsTag("OPTIC") ||
                       item.IsTag("ARMOR") || item.IsTag("VEST") || item.IsTag("HELMET");
            case "FOOD":
                return item.IsTag("FOOD") || item.IsTag("EDIBLE") || item.IsTag("MEAT") || item.IsTag("NUTRITION") ||
                       item.IsTag("WATER") || item.IsTag("DRINK") || item.IsTag("BEVERAGE") || item.IsTag("WATER_FILTER") ||
                       item.IsTag("ALCOHOL") || item.IsTag("WINE_CONTAINER_TAG") || item.IsTag("RED_IMP_BEER_TAG") ||
                       item.IsTag("WINEMAKER") || item.IsTag("CIGARETTE_TAG") || item.IsTag("ZHONGHUA") ||
                       item.IsTag("SEED") || item.IsTag("SEEDS") || id.Contains("seed");
            case "MED_CHEM":
                return item.IsTag("MEDICAL") || item.IsTag("FIRST_AID") || item.IsTag("MEDICINE") || item.IsTag("BANDAGE") ||
                       item.IsTag("CHEMICAL_SUPPLIES") || item.IsTag("CHEM_ITEM_TAG") || item.IsTag("CHEMICAL_PRODUCT_TAG") ||
                       item.IsTag("LIQUID_ACID") || item.IsTag("LIQUID_CHLORINE") || item.IsTag("REAGENT") ||
                       item.IsTag("ORGAN") || item.IsTag("ORGAN_ITEM_TAG") || item.IsTag("ORGANIC_ORGAN_TAG") || item.IsTag("HUMAN_ORGAN_TAG");
            case "CONTRABAND":
                return item.IsTag("CONTRABAND_ITEM_TAG") || item.IsTag("CONTRABAND") ||
                       item.IsTag("ADDICTIVE") || item.IsTag("NARCOTIC") || item.IsTag("ILLEGAL");
            case "HOUSEHOLD":
                return item.IsTag("HOUSEHOLD") || item.IsTag("LUXURY") || item.IsTag("ART") ||
                       item.IsTag("DECOR") || item.IsTag("COLLECTIBLE") || item.IsTag("UTILITY") ||
                       item.IsTag("TOY") || item.IsTag("MUSIC") || item.IsTag("CASSETTE") || item.IsTag("CASSETTE_PLAYER") ||
                       id.Contains("watch") || id.Contains("jewelry") || id.Contains("ring") || id.Contains("lamp") || id.Contains("plush");
            case "TOOL":
                return item.IsTag("TOOL") || item.IsTag("EQUIPMENT") || item.IsTag("MATERIAL") || item.IsTag("METAL") ||
                       item.IsTag("MODULE") || item.IsTag("MACHINE") || item.IsTag("MACHINERY_TAG") ||
                       item.IsTag("SHIP_MODULE_TAG") || item.IsTag("BATTERY") || item.IsTag("POWER") || item.IsTag("ENERGY");
            case "DOCUMENT":
                return item.IsTag("DOCUMENT") || item.IsTag("PAPER") || item.IsTag("BOOK") ||
                       item.IsTag("CARD") || item.IsTag("KEYCARD") || item.IsTag("PERMIT") ||
                       item.IsTag("LOTTERY") || item.IsTag("SCRATCHER") ||
                       id.Contains("card") || id.Contains("document") || id.Contains("permit") || id.Contains("book") || id.Contains("note") || id.Contains("ticket");
            case "OTHER":
                return item.IsTag("CONTAINER_TAG") || item.IsTag("BACKPACK_TAG") || item.IsTag("POUCH_TAG") ||
                       item.IsTag("SUPPLY_CRATE") || item.IsTag("STORAGE") || item.IsTag("SAFE_TAG") ||
                       item.IsTag("JUNK") || item.IsTag("TRASH") || item.IsTag("DEBRIS");
            default:
                return true;
        }
    }

    private static List<GameGridInventory> GetInventoriesFromWindow(PixelWindow pw)
    {
        List<GameGridInventory> result = new List<GameGridInventory>();
        if (pw == null) return result;
        try
        {
            if (pw.childElement is MachineryTabs mtDirect)
            {
                List<GraphNodeStorage> tabStorages = new List<GraphNodeStorage>();
                mtDirect.CollectStorage(tabStorages);
                foreach (var st in tabStorages)
                {
                    if (st is GameGridInventory stGgi && !result.Contains(stGgi)) result.Add(stGgi);
                }
                for (int i = 0; i < mtDirect.count; i++)
                {
                    var page = mtDirect.GetPage(i);
                    if (page is GameGridInventory pGgi && !result.Contains(pGgi)) result.Add(pGgi);
                }
            }
        }
        catch {}
        try
        {
            var collected = MachineryContainerUtils.Collect(pw);
            if (collected != null)
            {
                foreach (var c in collected)
                {
                    if (c is GameGridInventory ggi && !result.Contains(ggi)) result.Add(ggi);
                }
            }
        }
        catch {}
        if (pw.children != null)
        {
            foreach (var ch in pw.children)
            {
                if (ch is GameGridInventory ggi && !result.Contains(ggi)) result.Add(ggi);
            }
        }
        if (pw.child is GameGridInventory cg && !result.Contains(cg)) result.Add(cg);
        return result;
    }

    private static List<GameGridInventory> GetInventoriesFromItem(GameItem item)
    {
        List<GameGridInventory> result = new List<GameGridInventory>();
        if (item == null) return result;

        if (item.contentWindow != null)
        {
            var winInvs = GetInventoriesFromWindow(item.contentWindow);
            foreach (var inv in winInvs)
            {
                if (!result.Contains(inv)) result.Add(inv);
            }
        }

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
        if (node is GameItem) return;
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

    private static string NormalizeSearchText(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        string formD = input.Normalize(NormalizationForm.FormD);
        StringBuilder sb = new StringBuilder(formD.Length);
        for (int i = 0; i < formD.Length; i++)
        {
            char c = formD[i];
            if (c == 'đ' || c == 'Đ') { sb.Append('d'); continue; }
            UnicodeCategory uc = CharUnicodeInfo.GetUnicodeCategory(c);
            if (uc != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static bool IsItemCurrentlyLocked(GameItem item)
    {
        if (item == null) return false;
        try
        {
            return LockHelper.IsCurrentlyLocked(item);
        }
        catch
        {
            return false;
        }
    }

    private static string EscapeRich(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace("<", "(").Replace(">", ")");
    }
}

[HarmonyPatch(typeof(CustomEventHandler), "UpdateRayCast")]
public static class ItemFinderBlockCustomRayCastPatch
{
    [HarmonyPrefix]
    public static bool Prefix()
    {
        return !ItemFinderController.IsMouseOverWindow;
    }
}

[HarmonyPatch(typeof(StoreUIManager), "CheckRaycast")]
public static class ItemFinderBlockStoreRayCastPatch
{
    [HarmonyPrefix]
    public static bool Prefix()
    {
        return !ItemFinderController.IsMouseOverWindow;
    }
}
