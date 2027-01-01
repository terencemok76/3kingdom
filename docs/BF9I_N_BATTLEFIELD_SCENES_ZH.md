# BF9I–BF9N　戰役方向與戰場場景整合

已完成 BF9J 至 BF9K1 的 48 城野戰整合及 BF9L 洛陽攻城示範。BF9I 為後續戰役規則，演練保留方向選單。BF9M–BF9N 待後續分階段推進。

## BF9I　戰役地理方向及戰場自動選擇

- 以主攻軍出發城和目標城的大地圖座標，換算進攻向量，依地圖投影選擇最接近的 NE／NW 作戰軸。定義平手、缺座標、同城、護送及舊戰役的回退規則，列出各相鄰城市雙向測例。
- 玩家和 AI 共用方向。首次開戰時確定，野戰轉攻城、次月續戰、援軍及讀檔沿用。沿用舊檔已有方向或原始選圖方式，避免換圖後戰術格錯位。
- 驗證雙方出生點、撤退、援軍、AI 尋路和高亮。地理選圖啟用前，正式野戰仍預設東北，攻城沿用城市編號奇偶規則。

## BF9J　洛陽野戰 NE／NW 合併示範

- 每方向一個可開啟、可執行的主要場景。東北繼承共用 BattleScene，內含洛陽美術與戰術格。西北繼承東北並覆寫方位、戰術格、工程座標及配置。保留共用 UI、鏡頭、部隊、AI 和 .tres。
- 編輯器預設顯示重製地表、洛水、淺灘、村莊、田野和山林。隱藏戰術用的舊 TileMap，保留編輯能力。載入時直接綁定場景內的節點，不再另外載入洛陽野戰美術場景。
- 保留可編輯節點、材質、陰影、遮擋、工兵架橋和存讀檔。對照兩方向各 625 格及同鏡頭畫面。測試編輯後的節點會保留，檢查重複物件、部署、出口和橋面座標。

### BF9J 實作與驗收

在 Godot 開啟 [東北](../scenes/battle/maps/cities/09_Luoyang/field/01_Default/NE.tscn) 或 [西北](../scenes/battle/maps/cities/09_Luoyang/field/01_Default/NW.tscn)，展開 `MapRoot/LuoyangPlain` 檢視美術。F6 執行目前場景。兩方向使用重製版地表、聚落、山林、地標和新版工兵橋、木柵。舊的兩份控制場景與兩份獨立美術場景已由這兩個檔案取代。西北版繼承東北版，搬移或重新命名時要維護繼承關係。

- 核對合併前最後一版東北、西北各 625 格的存檔資料，兩份 SHA-256 皆與各自基準相同。保留東北西南至東北的進退路線，以及西北南北角出入口和原有分散部署。
- 在 1600 × 900 遊戲視窗各取全圖、淺灘、山林和聚落四張 PNG。全畫面每隔 9 像素抽樣，八組前後對照的 RGB 平均絕對差介乎 0.072 至 1.748／255，包含動態水面、部隊和介面。此測試不涵蓋新建造工事的外觀。
- `CheckStaticMaps.gd` 驗證 568 個版本。另以 `LuoyangWindow`、`FieldAtlasWindow` 和 `DebugOfficerClick.gd` 驗證場景節點保留、架橋、木柵裝拆、存讀檔、八城東北、48 城西北、偵錯選將及返回。預覽透過場景實例驗證，未手動操作 Godot 編輯器。
- 離線工具 `tools/RemakeFieldBattleLuoyang.mjs` 僅重寫兩方向的地面及物件戰術格。部署、出入口、地表遮罩及裝飾仍需同步核對。舊美術烘焙工具跳過這兩張合併場景。

## BF9J1　洛陽野戰西北版逆時針 90° 重製

BF9J 的雜湊及畫面比對記錄屬於合併當時的鏡像版。現在洛陽西北版將東北版的格子 (x, y) 對應到 (y, 24−x)。洛水淺灘中心 (12,14) 變為 (14,12)，南岸村屋 (17,20) 變為 (20,7)。

- 以原解析度重製版貼圖繪製。地表著色器按西北版座標反查東北遮罩，河道、道路、耕地和淺灘一起轉向。220 個美術節點按落腳點重排，保留原本的立面、大小和陰影方向。村屋和碼頭直接記錄西北版戰術格。
- 12 支部隊中有 11 支位於對應格。曹純騎兵的對應格 (20,10) 有樹木，改用鄰格 (20,9)。南北角各有 8 格供增援及撤退，守軍沿北角山林外緣進退。兩軍各有 12 格分散部署區。
- 編譯 Debug 後可用 Godot `--headless --path . --script res://tools/BakeLuoyangQuarterTurn.gd -- --write-luoyang-nw` 從東北版重建西北場景及其部署資源。此指令會覆蓋西北版手動覆寫的內容。戰鬥時直接讀取完成的場景。
- 驗收通過 625 格地形、結構、移動成本與阻塞比對、220 個美術定位、48 城西北演練、援軍、AI 撤退、撤退高亮、架橋及當版讀檔。舊鏡像版進行中的西北戰鬥快照沒有做座標遷移。正式野戰預設仍為東北。

## BF9J2　洛陽野戰西北版物件朝向及光影優化

- 在 BF9J1 的逆時針戰術格上，依東北版每件物件原有的 Flip H 設定反轉 134 個圖像。包含 82 個植被及石景、4 座村屋、33 個山峰、13 組樹叢及 2 處船埠。兩處船埠移近上側河岸，仍綁定 (14,18) 和 (14,6)。地形、文字、部隊及工兵建造方向不受影響。
- 保留重製版原解析度圖集與去底設定。西北版專用 `northwest.gdshader` 在物件左側增加暖光，右側略為降亮，86 個陰影保留朝右的偏移並加強底部接觸陰影。這是對既有手繪光影的調整，沒有重繪貼圖內的高光。
- 朝向和材質直接存入西北版場景。重建沿用 BF9J1 工具。驗收時比對遊戲視窗的全圖、村屋、山林、船埠及淺灘。六個戰術圖層、部署資源及 625 格存檔資料與 BF9J1 一致。48 城西北演練及 568 版場景檢查通過。

## BF9J3　洛陽野戰西北版瞭望塔、民居及附屬物件遮擋修正

BF9J2 與 BF9J3 使用相同鏡頭，比較 (11,15) 及 (11,9) 旁的瞭望塔遮擋情況。

- 兩座瞭望塔及兩組曬穀場以所屬民居為基準，和各自陰影一起定位。依旋轉後的方位預留屋簷和塔身空間，保持重製版圖集的比例、朝向及光照。
- 西北版場景儲存附屬物件的落腳點及預覽層級。遊戲沿用這四個節點，按落腳格與民居、部隊及器械排序。附屬物件維持裝飾用途，不額外佔用戰術格。
- 編譯無警告或錯誤。遊戲視窗比對四組近景。568 版場景檢查及 48 城西北演練通過，含洛陽讀檔後的物件數目、順序及間距。625 格資料及部署資源與 BF9J2 一致。

## BF9K　其餘 47 城野戰

[48 城雙向場景索引](static-maps/README.md)　主選單 → 獨立戰鬥 · AI 演練 → 野戰 → 選城市及方向 → 進入所選野戰。

漢中、下邳及建業各以東北和西北兩個方向比對地形。

- 其餘 47 城原有 188 份控制及美術場景合為 94 份，連同洛陽共 96 份。NE 直接包含地域美術、戰術格和共用戰鬥控制，NW 繼承同城 NE，以 (y,24−x) 旋轉地形、橋面和部署。保留各自的劇本資源、八地域地表與動態水面。
- 47 城共 4,620 組山林、124 棟建物、103 個據點、11 處船埠、4 塊漢中山石及 29 段固定橋。沿用重製貼圖和光影。物件反轉朝向，屋舍與據點按落腳格排序。據點旗幟保留動態控制，橋面反向時改用另一端定位，橋樁保持正立。
- 西北版 564 支開局部隊中，453 支直接採用旋轉格，108 支移至相距一步的可用格，3 支相距兩步。每方 12 格部署、8 格出入口。下邳旋轉後北角能經原有橋樑通行，新局不再增加鏡像版額外北橋。
- 本批西北戰鬥快照新增 `FieldQuarterTurn`。載入本批舊鏡像快照時轉換格子、單位及火勢座標，套用新版部署區。保留舊下邳北橋的狀態，使用工程橋圖示顯示。洛陽維持 BF9J1 的存檔規則。此階段沒有啟用 BF9I 地理選圖。
- 驗收涵蓋 48 城東北版 30,000 格前後比較、48 城西北版逐格旋轉、分散部署、援軍阻塞、撤退高亮及 AI 路徑、工程、讀檔、演練返回和 568 版場景檢查。舊鏡像座標使用合成快照測試。編輯器預覽透過直接實例化檢查，未逐城手動操作編輯器。

## BF9K1　西北版地表紋理方向修正

沿用重製版原解析度地表素材。47 城共用著色器在西北版將農田紋理水平翻轉（Flip X），車轍、淺灘砂紋與河岸細節跟隨地圖逆時針轉向。洛陽的田壟、道路與岸線已按轉向後的格子取樣，保留原方向，避免重複翻轉。

區域野戰的 NE、NW 共用細波速度，NW 依附近河道走向混合左右波紋。洛陽南郊的主波沿河道轉向，細紋在畫面座標中維持相同速度。水流供視覺表現使用，未模擬歷史水系的上下游。

漢中、下邳及建業用於比較修正前後的西北版農田方向。

驗證通過 568 個靜態場景及 48 城西北版演練。48 份地圖資料與 BF9K 一致。固定時間抽查的 18 張東北版野戰及 2 張攻城地表畫面與修正前逐檔相同。

## BF9L　洛陽攻城 NE／NW 合併示範

[東北攻城場景](../scenes/battle/maps/cities/09_Luoyang/siege/05_Capital/NE.tscn) · [西北攻城場景](../scenes/battle/maps/cities/09_Luoyang/siege/05_Capital/NW.tscn)

東北版檢查門樓與工兵架橋，西北版檢查門樓與吊橋升起。

在 Godot 開啟任一方向，展開 `MapRoot/LuoyangPlain` 編輯地表、聚落、城濠遮罩與城防。兩向各自繼承原方向的戰鬥場景，保留各自的城門位置、戰術格和部署。西北版在本場景覆寫 GroundLayer，排除共用底圖界外的 (8, −1)。編輯器隱藏舊圖層和 UI，按 F6 可執行。門樓沿用共用的 capitalEast4／capitalWest4 元件，匾額、軍旗、門扇破損、吊橋和工事在執行時依戰況顯示。舊烘焙工具跳過合併場景。

地表沿用重製版原解析度圖集。兩張都城場景啟用 `capital_detail` 程序紋理，以戰術格定位錯縫石板與濕岸護石，橋頭留給吊橋。工兵木橋另加投影、木紋和固定釘。正式戰役仍採原有方向規則，洛陽預設東北。演練可選兩方向，獨立護城河演練維持原場景。

驗收使用 Debug 組建及 Godot 1600 × 900 視窗。兩方向各 625 格的序列化資料與合併前逐向比對，SHA-256 一致。`tests/LuoyangSiegeWindow.tscn` 分別使用預設參數與 `-- --west`，檢查門樓遮擋、匾額、城門破損及修復、吊橋升降與圖層順序、填壕、架橋、器械通行和存讀檔後城樓節點保留。`tools/CheckStaticMaps.gd` 通過 568 版場景檢查。編輯器預覽以場景實例驗證，未手動操作編輯器或跑完整正式戰役。

## BF9L1　洛陽城牆定位修正

雙扇城門的原點位於兩格之間。舊牆段以第一格門扇的起點作為原點，導致首格露地、末端越界一格。東北、西北都城元件已修正牆段編號、陰影及末端側牆。城門、吊橋、登城格與戰術資料維持原位。破損、煙塵與突出平台按校正後的牆段索引定位。

| 方向 | 起點 | 末端 |
|---|---|---|
| 東北 | (0, 7) | (24, 7) |
| 西北 | (7, 0) | (7, 24) |

兩方向的 625 格快照各與 BF9L 一致。LuoyangSiegeWindow 逐格核對 23 段牆、兩格門扇與末端側牆，讀檔後再次核對。其他 47 城既有靜態元件保留舊索引，BF9M 整合時需同步檢查兩端定位。

## BF9L2　L2 城牆站位修正

選格與移動高亮測試使用東北向 (12, 7, L2) 的郭汜及西北向 (7, 12, L2) 的李傕。

取消東北 +60 px、西北 −60 px 的水平偏移。L2 的中心在同格 L0 正上方 128 px，武將沿用地面角色的腳底定位。選框、移動高亮、登城圖示和路徑共用格子中心。滑鼠以同一高度反推牆頂格，格子資訊依所選樓層顯示「城牆上」。城內被遮擋部隊的半透明影像會避開牆頂，連線指回原位。匾額與提示範圍移到門楣下緣。

`LuoyangSiegeWindow` 以預設方向及 `-- --west` 執行。測試包括兩向各 25 格的中央與偏右取點、守軍站位、門下和側梯選取、遮擋影像、讀檔後定位。選框與相鄰移動目標由測試設定，用於檢查顯示及選格，未改動部署或通行規則。

## BF9L3　持續樓層選取模式（L0／L2）

攻城與護城河戰開局預設地面 L0。下方按鈕顯示目前樓層和可切換的樓層。切換後，後續點選都沿用新樓層。連點同一格和 Shift 均不再切層。城牆 L2 模式下點選沒有牆頂的空白位置會清除選取。

直接點選可見武將或被遮擋部隊的半透明影像，會顯示該部隊和所在樓層的格子資訊，保留原本的選格模式。移動、一般攻擊依可用目標暫時篩選樓層。兩層都有目標時可以切換，只有一層時顯示該層並停用切換。完成或取消後恢復原模式。

洛陽兩方向以 Godot 視窗測試左鍵事件及按鈕訊號，涵蓋重疊格連續選取、跨層選將、L2 空白位置、移動與攻擊目標篩選。目標重疊測試使用指定格子集合，另以升橋後實際移動驗證指令結束時的選層。

| 方向 | 牆頂 | 城內地面 | 地面模式點選牆上武將 |
|---|---|---|---|
| 東北 | (19, 7, L2) | (17, 5, L0) | 郭汜 |
| 西北 | (7, 19, L2) | (5, 17, L0) | 李傕 |

## BF9M　洛陽城牆與城門視覺精修

洛陽 NE／NW 共用 [fortress-m.png](../assets/battle/shared/walls/fortress-m.png)。左上為夯土，右上為石材，左下為朱漆門板，右下為吊橋橫板。[城牆著色器](../assets/battle/shared/walls/fortress.gdshader) 沿城牆本地座標取樣。保留既有城樓和城道貼圖、場景節點及格位，執行遊戲時套用表面細節。西北向突出牆台加上包角石。門環與門柱隨城門開啟、破壞狀態切換。

用 Godot 執行 `res://tests/LuoyangSiegeWindow.tscn`，東北向加 `-- --skip-opening`，西北向加 `-- --west --skip-opening`。檢查閉門、開門、破城、修復與吊橋升降畫面。

<details>
<summary>新圖集生成記錄（內建 image_gen）</summary>

Create ONE square full bleed PBR albedo texture atlas for premium historical Chinese Han dynasty RTS game, split precisely into FOUR EQUAL SQUARE QUADRANTS edge to edge. Each quadrant is its own flat frontal seamless repeating material at orthographic 90 degrees, even diffuse daylight, sharp artisan hand-painted realistic microdetail, slightly painterly aged natural pigments, absolutely no margins, gutters, labels, perspective or objects. TOP LEFT: pale golden ochre ancient rammed earth fortification face, densely compacted loess in subtle irregular horizontal striated lifts, varied soft tawny amber ochres, flecks of grit and tiny hairline cracks, soft staining, no bricks or structural elements. TOP RIGHT: worn warm grey limestone ashlar masonry, six horizontal staggered courses of rectangular dressed blocks, narrow dark recessed seams, chipped bevels, mottled weather patina. BOTTOM LEFT: rich deep cinnabar red lacquered timber, eight VERTICAL heavy planks with fine dark joints, tactile vertical wood grain with slight weathering, rubbed red pigment, no metal, no crossbars. BOTTOM RIGHT: medium honey chestnut brown aged oak planks running HORIZONTALLY across entire width, 10 planks, worn edges dark narrow joints knots and prominent flowing wood grain for a medieval drawbridge, no fittings. Each quadrant completely filled by material. No shadows cast across surfaces.

</details>

## BF9N　洛陽城內街道、民居及裝飾

兩個洛陽攻城場景直接引用 [街道材質](../assets/battle/shared/terrain/streets-n.png) 及 [街坊圖集](../assets/battle/shared/buildings/wards-n.png)。沿城門中線鋪設石板主街，兩旁是排水溝、磚巷與夯土空地。街道著色只對開啟 `capital_detail` 的攻城地表生效。每個方向有十個前排街坊節點，庭院、市集、客棧與井邊民居都在可玩區邊界外，沒有新增可互動建物。 後排的八組[遠景建築](../assets/battle/shared/buildings/district-n.png) 展示糧倉、宅院、望樓和陶坊。

沿用 BF9M 的兩組測試指令。檢查 `avenue.jpg`、`residential.jpg`、`wards.jpg` 與 `city.jpg` 的主街方向、建築邊界及縮放清晰度。

<details>
<summary>街坊與街道圖集生成提示詞（內建 image_gen）</summary>

A square transparent sprite atlas of FOUR separate highly detailed historical Han Dynasty Luoyang Chinese city residential street blocks for a premium realistic isometric strategy game. Exactly a 2x2 grid of equal-sized, centered cutouts, each fully contained inside its own square quadrant, transparent gaps between, no labels or text. Orthographic isometric view from high above, same camera and scale all four. Each block has a compact diamond-shaped square footprint viewed diagonally with visible front corner pointing straight down, ground axes at +/- 35 degrees. Each block fills 94% of its quadrant width. Beautiful richly detailed painterly realistic hand-painted miniatures, warm sunlight upper left, subdued earthy cream plaster walls, chestnut beams, charcoal grey ceramic tiled Han gabled roofs with fine ridges, red-brown wood lattice, warm dusty stone courtyards. Intricate lived-in details, clear crisp readable silhouettes. Upper left: prosperous enclosed courtyard house of three wings, gate and golden ginkgo tree. Upper right: marketplace street block with several attached shops, russet and faded indigo fabric awnings over baskets of produce, pottery and wooden handcart. Lower left: modest cluster of tiled cottages with a garden, willow, well and laundry lines. Lower right: elegant two-storey Han timber inn with grey tile roofs, gallery, vermilion pillars, hanging red lanterns, stable and an ox cart. No people, no tall pagodas, no modern elements, no writing, no scenery outside blocks, no frames, no plinths, no cropping, isolated on fully transparent background.

A square seamless game environment texture atlas of exactly FOUR equally sized SQUARE MATERIAL SWATCHES, aligned edge-to-edge in a precise 2 by 2 grid. Realistic historical Chinese Eastern Han dynasty Luoyang street ground. Beautiful restrained naturalistic weathering and tactile hand-painted detail, even diffuse warm light. Orthographic perfectly straight down view of flat ground, no perspective, no directional shadows, no objects, no borders no margins no writing. TOP LEFT square: grey beige worn imperial avenue paving of large rectangular limestone flagstones, staggered in 10 straight horizontal courses of 5 stones each, small rounded chipped edges, subtle patches pale dust, fine narrow dark joints, not too regular. TOP RIGHT square: medium cool slate blue-grey narrow fired clay brick pavers in a traditional diagonal herringbone pattern, intricate worn surface, tiny hints moss, densely set, for residential side streets. BOTTOM LEFT square: pale ochre compacted dusty dry street earth, subtle wheel scuffs, fine gravel, scattered tiny stones and weathered marks. BOTTOM RIGHT square: irregular rounded warm grey and brown river pebble paving set in earth, touches of sparse green moss, dense small stones for drainage channels and street edges. Each individual material must exactly fill its quarter of entire image, material only, no transition, no overlapping.

Square transparent 2 by 2 isometric game sprite atlas. FOUR isolated ornate dense city blocks of ancient Chinese Luoyang, Eastern Han dynasty, miniature buildings seen from high above diagonally in axonometric view. Exactly one little neighborhood per quadrant, arranged on a precise square grid, each isolated with transparent padding, no overlap. Each block consists of a dense grouping of 5 to 7 interconnected traditional Chinese houses and verdant trees with a diamond-shaped footprint, its nearest corner pointing down, ground plane axes +/- 35 degrees. Same viewing angle, scale and warm light from upper left. Exquisite realistic hand painted historical RTS art with crisp fine details: grey charcoal tiled sweeping rooftops, cream earthen walls, dark wood lattice, brick paths, terracotta accents, rich autumnal foliage and cypress trees between roofs. Upper left: tightly grouped gabled city warehouses and granaries with row of stacked sacks. Upper right: elegant red timber magistrate estate with two storey grey tile roof gallery and pine garden. Bottom left: leafy urban temple compound with timber watchtower, cypress trees and red courtyard gate. Bottom right: busy artisan street of low grey tiled residences and potters workshop with orange ceramic pots, woven screens and carts. No pagodas, no writing, no UI, no modern elements. NO plinths. Do not crop any building. Transparent negative space between all four blocks, transparent background.

</details>

## BF9O　洛陽攻城整體美術驗收

Godot 4.8 Windows 1600 × 900。沿用 BF9M 的測試場景，在遊戲參數加上 `--art-review`，分別測試 NE、NW。八組 `art-*.jpg` 暫時隱藏 UiLayer，保留部隊和地圖標示。正常戰鬥介面另見 `wards.jpg`。本次輸出的雙向圖錄在 `tmpbuild/bf9o-review/index.html`。

- 檢視街坊、主街、牆首與牆尾、開門、損壞、修復和吊橋。兩方向的 BF9B、BF9C、BF9L 測試皆通過，625 格存檔資料與各自 BF9N 快照一致。
- 修正共用場景內未部署的守方糧車在地圖原點留下白色圓點，並在攻城測試檢查其隱藏狀態。野戰仍保留守方糧車。
- 本輪涵蓋洛陽攻城演練，未驗收其他城市或完整戰役。

## BF10　其餘 47 城攻城美術

每城 NE／NW 兩方向，小城、中城、大城、重鎮、都城五種規模，共 470 個版本。沿用現有場景路徑和地形資料。遊戲載入時套用 BF9M 城防及木板材質，並將舊牆段編號對準兩個城門格，連同端牆及陰影一起校正。編輯器中舊元件的原始位置不變。

城內按規模配置 2、4、8、12、16 組街坊。前排採用[地域民居](../assets/battle/regions/quarters.png)和洛陽的市集、民宅，第三級起增設後排。以北方院落、西部商站、江南民宅、西南木樓四款搭配八種地域色調。青磚巷、石板路、土路隨城池規模調整。旱濠以同一遮罩像素的雙通道標記辨識，避免水田交界誤畫成旱濠。

### 重跑驗收

建置 Debug 後，各批使用獨立測試目錄。執行 `res://tests/LuoyangSiegeWindow.tscn -- --bf10 --region=hebei`，地域參數依序換成 `plains`、`hebei`、`west`、`pass`、`jing`、`wu`、`shu`、`south`。各批檢查載入與存讀後的牆段、城門、街坊數、攻城路線、城濠與戰役地形。另用視窗模式 `-- --bf10 --art-review` 拍攝八個代表城市及建業五種規模。圖錄在 `tmpbuild/bf10-review/index.html`。

<details>
<summary>地域民居圖集生成提示詞（內建 image_gen）</summary>

A SQUARE TRANSPARENT game sprite atlas containing exactly FOUR distinct historical Han Chinese city neighborhood miniatures in precisely equal 2x2 grid quadrants. Orthographic isometric strategy game assets. Each compact cluster of 3-5 buildings on a diamond shaped footprint viewed from elevated diagonal angle, nearest corner pointing down, ground axes at plus and minus 35 degrees. All four same camera angle, same scale, sunlight upper left, finely hand-painted realistic miniature art, crisp ridged roofs rich timber and weathered masonry, warm muted earthy colors. Upper left: northern Hebei walled farmstead grey tile gabled roofs, grain bins, carts, bare elm and golden autumn foliage. Upper right: western Silk Road frontier trading post, golden rammed earth walls, watchtower, earthen flat roofs and small Han tiled gate, burgundy canvas awnings, bundles of merchandise, dry poplars. Lower left: lush Jiangnan whitewashed merchant houses dark blue-grey tile roofs, wooden waterside galleries, red lanterns, large graceful willow and ceramic pots, NO water. Lower right: southwestern Shu wooded mountain town, dark timber stilt houses on stone foundations with grey and thatch roofs, broad leaf trees, bamboo, timber staircases and a rustic tea stall. Keep clear transparent margins between the four, every cluster fully inside its quadrant and centered, no overlap. No bases or plinths, no labels or writing, no people, no modern items, no backdrop, fully transparent outside each cluster.

</details>

## 後續規劃　整理與驗收

- 統一索引和載入途徑，完成 96 個野戰、472 個攻城場景的引用與通行檢查。對照七劇本、演練、正式戰役及舊存檔。
- 核對仍有用途的 TileSet、工程貼圖和經典預覽。替換殘留的舊視覺素材，確認沒有場景、工具、動態路徑或存檔引用後才清理。
- 驗證編輯器與遊戲畫面、鏡頭、部隊深度、效能及記憶體，記錄未覆蓋的實機檢查項目。美術物件移動後須同步核對格子，避免視覺與通行規則分離。
