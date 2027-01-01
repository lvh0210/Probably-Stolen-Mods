# Graph Report - Probably Stolen  (2026-12-26)

## Corpus Check
- 35 files · ~23,405 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 11 file(s) not represented in the graph (top: .xml 7, .bak 3, (none) 1)

## Summary
- 286 nodes · 507 edges · 28 communities (7 shown, 21 thin omitted)
- Extraction: 99% EXTRACTED · 1% INFERRED · 0% AMBIGUOUS · INFERRED: 6 edges (avg confidence: 0.95)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `67fb8d5e`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- SmartInventorySortMod.cs
- CustomerDemandHighlightMod
- SmartCategorySortController
- LocGapCatcherMod.cs
- ItemFinderController
- LocGapStore
- json
- Probably Stolen - Native IMod Collection (Bộ Mod Tối Ưu & Tiện Ích Thuần Việt)
- GameGridInventory

## God Nodes (most connected - your core abstractions)
1. `SmartCategorySortController` - 46 edges
2. `ItemFinderController` - 28 edges
3. `LocGapStore` - 19 edges
4. `Bàn Giao Tiến Độ Kỹ Thuật (Checkpoint) - Hoàn Tất 100%` - 9 edges
5. `CustomerDemandHighlightMod` - 9 edges
6. `LotteryForesightMod` - 9 edges
7. `ContainerConfig` - 8 edges
8. `SmartInventorySortMod` - 7 edges
9. `NamedInventory` - 7 edges
10. `LocGapRunner` - 7 edges

## Surprising Connections (you probably didn't know these)
- `Kế Hoạch Triển Khai Việt Hóa & Cài Đặt Mod Probably Stolen` --references--> `NamedInventory`  [INFERRED]
  PLAN.md → custom_mods/SmartInventorySort/SmartInventorySortMod.cs

## Import Cycles
- None detected.

## Communities (28 total, 21 thin omitted)

### Community 0 - "SmartInventorySortMod.cs"
Cohesion: 0.09
Nodes (12): BlockCustomEventHandlerRaycastPatch, BlockInputActionHandlerUpdatePressPatch, BlockInputActionHandlerUpdateReleasePatch, BlockItemMouseDoubleClickHandlerClickActionPatch, BlockItemMouseDoubleClickHandlerDoubleClickActionPatch, BlockItemMouseDoubleClickHandlerOnEventPressPatch, BlockItemMouseDragHandlerStartDragPatch, BlockItemMouseHandlerOnEventPressPatch (+4 more)

### Community 1 - "CustomerDemandHighlightMod"
Cohesion: 0.07
Nodes (7): CustomerDemandHighlightMod, AugmentedDetectorMod, LotteryForesightMod, PreciseTemperatureControlMod, SmartInventorySortMod, SmartItemFinderMod, TestMod

### Community 2 - "SmartCategorySortController"
Cohesion: 0.11
Nodes (5): ContainerConfig, ItemTagDef, NamedInventory, SmartCategorySortController, Kế Hoạch Triển Khai Việt Hóa & Cài Đặt Mod Probably Stolen

### Community 3 - "LocGapCatcherMod.cs"
Cohesion: 0.06
Nodes (10): DialogBubbleColorAugPatch, DialogClientTextAugPatch, StoreClientIdleAugPatch, StoreClientOnLeftPatch, ScratcherQuickScratchPatch, HeatingPlateButtonsAlwaysShowPatch, HeatingPlateMinusPatch, HeatingPlatePlusPatch (+2 more)

### Community 4 - "ItemFinderController"
Cohesion: 0.11
Nodes (11): Bàn Giao Tiến Độ Kỹ Thuật (Checkpoint) - Hoàn Tất 100%, Bản Sửa Lỗi (`SmartInventorySort` v1.7.1):, Bản Sửa Lỗi (`SmartInventorySort` v1.7.2):, Bản Sửa Lỗi (`SmartInventorySort` v1.7.3 — đã deploy):, Các Tối Ưu Hóa & Cải Tiến Cốt Lõi (`SmartInventorySort` v1.7.0):, Cập Nhật Mới (`SmartItemFinder` v1.0.1 + `SmartInventorySort` v1.7.4 — đã deploy):, Cập Nhật (`SmartItemFinder` v1.0.2 + `SmartInventorySort` fix `LockHelper` — đã build, chờ tắt game để deploy):, Mod Mới (`LocGapCatcher` v1.0.0): (+3 more)

### Community 5 - "LocGapStore"
Cohesion: 0.09
Nodes (11): LocGapCatcherMod, LocGapRunner, LocGapStore, CapturedCount, DataDir, OverlayCount, OverlayPath, UntranslatedPath (+3 more)

### Community 7 - "Probably Stolen - Native IMod Collection (Bộ Mod Tối Ưu & Tiện Ích Thuần Việt)"
Cohesion: 0.18
Nodes (10): 1. 📦 Sắp Xếp & Phân Loại Kho Đa Hòm Thông Minh (`SmartInventorySort` v1.2.0), 2. 👁️ Máy Dò Dị Nhân & Ngụy Nhân (`AugmentedDetector`), 💡 Các cơ chế hiển thị trực quan 3 tầng:, 🛠️ Các Mod Bổ Trợ Khác Trong Bộ Sưu Tập, 💡 Các tính năng nổi bật:, 🌟 Danh Sách Các Mod Chính, 📜 Giấy Phép & Tuyên Bố Miễn Trừ Trách Nhiệm, 🔨 Hướng Dẫn Biên Dịch Mã Nguồn (Build from Source) (+2 more)

## Knowledge Gaps
- **5 isolated node(s):** `CapturedCount`, `DataDir`, `OverlayCount`, `OverlayPath`, `UntranslatedPath`
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 80 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **21 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `SmartCategorySortController` connect `SmartCategorySortController` to `SmartInventorySortMod.cs`, `CustomerDemandHighlightMod`, `ItemFinderController`, `LocGapStore`, `GameGridInventory`?**
  _High betweenness centrality (0.244) - this node is a cross-community bridge._
- **What connects `CapturedCount`, `DataDir`, `OverlayCount` to the rest of the system?**
  _5 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `SmartInventorySortMod.cs` be split into smaller, more focused modules?**
  _Cohesion score 0.0896551724137931 - nodes in this community are weakly interconnected._
- **Why does `ItemFinderController` connect `ItemFinderController` to `CustomerDemandHighlightMod`, `SmartCategorySortController`, `LocGapCatcherMod.cs`, `LocGapStore`, `GameGridInventory`?**
  _High betweenness centrality (0.110) - this node is a cross-community bridge._
- **Should `CustomerDemandHighlightMod` be split into smaller, more focused modules?**
  _Cohesion score 0.07057057057057058 - nodes in this community are weakly interconnected._
- **Why does `LocGapStore` connect `LocGapStore` to `LocGapCatcherMod.cs`?**
  _High betweenness centrality (0.098) - this node is a cross-community bridge._
- **Should `SmartCategorySortController` be split into smaller, more focused modules?**
  _Cohesion score 0.11184939091915837 - nodes in this community are weakly interconnected._