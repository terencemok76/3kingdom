# Earthwork 土壘元件

在 Godot 開啟 [雙向範例](../../../../../tests/EarthworkPreview.tscn)，可同時檢視兩個獨立實例。元件使用專案內的北方地表材質與 Shader，無須掛載腳本。

## 放置直壘

1. 從 FileSystem 將 [Earthwork.tscn](Earthwork.tscn) 拖到 NE 戰場的 `MapRoot/RegionalField`，置於 `Land` 後、`Relief` 前。原點位於壘段中心。請使用預設旋轉與縮放。
2. 選取實例，在 Inspector 展開 **Instance Shader Parameters**。每個實例可單獨設定下列選項。

| 參數 | 預設 | 用法 |
|---|---|---|
| Length Cells | 5 | 長度 1 至 9 格 |
| Width Cells | 2 | 寬度 1 至 3 格 |
| Quarter Turn | 關 | 關閉沿 NE 軸，開啟沿 NW 軸 |

3. 每格為 128 × 64 像素菱形。以兩端格心的中點放置，偶數格寬度會落在兩列格心之間。若要讓部隊無法穿越，請同步設定 `ObjectLayer` 的阻擋格。元件只繪製土壘，不寫入戰鬥資料。
4. 使用 `tools/BakeWestFields.gd` 產生 NW 時，工具會旋轉位置並切換 Quarter Turn。保留實例根節點的 `earthwork` metadata，並直接放在 RegionalField 下。重新執行 NE 地圖生成器會重建場景，長期保留的配置需寫入對應生成器。

## 不規則壘線

[04-2 大陵圍野](../../cities/04_Jinyang/field/02_Daling/NE.tscn) 使用單一實例。複製到其他同尺寸地圖時，先將 Material 設為 Make Unique，再更換 Layout Mask。Use Mask 開啟時，以遮罩取代長寬參數。紅色通道 255 表示土壘，0 表示空白，每像素對應 NE 一格，採無損格式。NW 共用 NE 遮罩。

25 × 25 全圖遮罩的中心在 (64, 800)，Polygon 繪製範圍為中心左右各 1664、上下各 864 像素。預設直壘的 Polygon 較小，直接改用全圖遮罩時也需擴大範圍。大陵的遮罩由 `tools/BuildNorthernFields.mjs --daling` 依 BF13B 的 77 格 M 產生。靜態測試會核對兩方向遮罩與實際阻擋格。
