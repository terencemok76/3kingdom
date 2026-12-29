# Story 01–07 美術計劃

七個獨立劇本共 59 章。共用背景提供地點，武將立繪承載對話，重大轉折才使用專屬 CG。共用背景已完成 24 張，專屬 CG 已完成 74 / 74 張。七個劇本共 98 張美術素材，原定數量已全部完成。

## CG 分配及選題

| 劇本 | 章數 | 已有 CG | 目標 | 待製作 | 優先場面 |
|---|---:|---:|---:|---:|---|
| 01 黃巾之亂 | 10 | 10 | 10 | 0 | 沿用起義、長社、廣宗等插畫，核對分歧 |
| 02 董卓亂政 | 8 | 10 | 10 | 0 | [八章及兩個歷史事件](STORY02_CG_ZH.md) |
| 03 群雄併吞 | 9 | 10 | 10 | 0 | [九章及陶謙讓徐州](STORY03_CG_ZH.md) |
| 04 官渡之戰 | 8 | 10 | 10 | 0 | [八章、白馬斬將及倉亭之戰](STORY04_CG_ZH.md) |
| 05 三顧茅廬與隆中對 | 4 | 6 | 6 | 0 | [四章、雪前之約及赴吳分支](STORY05_CG_ZH.md) |
| 06 赤壁之戰 | 10 | 14 | 14 | 0 | [十章、草船借箭及水淹七軍](STORY06_CG_ZH.md) |
| 07 三國鼎立 | 10 | 14 | 14 | 0 | [十章、蜀吳建號及三種結局](STORY07_CG_ZH.md) |
| 合計 | 59 | 74 | 74 | 0 | 含重要史事及分支，按局勢選用 |

## 使用原則

- 重要主章及歷史事件可用 CG。一般簡報、武將事件和決策用場景及人物。任務和使命沿用現有介面。
- 演出按當局結果選圖。赤壁未點火便不顯示焚船，夷陵未火攻便不顯示焚營。人物存亡、所屬及城池控制權不符時改用中性背景。
- 新增共用背景以 1920 × 1080 PNG 交付，劇本 02–07 的 64 張 CG 保留 1672 × 941 PNG 原圖，劇本 01 沿用原有寬幅插畫。保留中央景物與下方對話空間，共用背景避免文字、特定人物及勢力標記。檢查寬幅裁切、雙語編輯器、存讀及圖鑑。
- 共用圖存於 [backgrounds](../assets/story/backgrounds/)，保留原背景代號及排序。CG 另存於 [cg](../assets/story/cg/)，日後擴充時同步更新編輯器、驗證與重播。

## 第一批共用背景

![背景 13–24，從左至右、由上至下排列](story-backgrounds-13-24.jpg)

12 張原圖均為 1672 × 941，已統一輸出為 1920 × 1080 PNG。七個劇本的 JSON 分別更新了 4、6、9、10、9、19、24 個章節或事件的背景，共 81 處。另有夷陵分支在演出時選圖，只有火攻成功的 `tk_camps/fire` 使用焚營圖，分營及停戰沿用原背景。讀檔時按已記錄的分支顯示。赤壁水戰使用戰船圖，焚船分支使用[劇本 06 專屬 CG](STORY06_CG_ZH.md)。

背景代號 13–24 按下表檔名排列。編輯器內章節與事件共用同一份選單。

| 檔案 | 場景 | 劇本鍵 |
|---|---|---|
| [bg13_warships.png](../assets/story/backgrounds/bg13_warships.png) | 水軍戰船 | `Warships` |
| [bg14_yangtze.png](../assets/story/backgrounds/bg14_yangtze.png) | 長江江面 | `Yangtze` |
| [bg15_harbor.png](../assets/story/backgrounds/bg15_harbor.png) | 港口碼頭 | `Harbor` |
| [bg16_thatched_cottage.png](../assets/story/backgrounds/bg16_thatched_cottage.png) | 山中草廬 | `ThatchedCottage` |
| [bg17_snow_pass.png](../assets/story/backgrounds/bg17_snow_pass.png) | 雪地山路 | `SnowPass` |
| [bg18_forest_ambush.png](../assets/story/backgrounds/bg18_forest_ambush.png) | 森林伏擊 | `ForestAmbush` |
| [bg19_siege_wall.png](../assets/story/backgrounds/bg19_siege_wall.png) | 城牆攻防 | `SiegeWall` |
| [bg20_granary.png](../assets/story/backgrounds/bg20_granary.png) | 糧倉 | `Granary` |
| [bg21_burning_camp.png](../assets/story/backgrounds/bg21_burning_camp.png) | 火燒軍營 | `BurningCamp` |
| [bg22_southern_stockade.png](../assets/story/backgrounds/bg22_southern_stockade.png) | 南中山寨 | `SouthernStockade` |
| [bg23_throne_hall.png](../assets/story/backgrounds/bg23_throne_hall.png) | 皇帝登基大殿 | `ThroneHall` |
| [bg24_mausoleum.png](../assets/story/backgrounds/bg24_mausoleum.png) | 祭壇及陵墓 | `Mausoleum` |

## 生成提示詞

使用內建 image_gen。每張使用以下共用段落再接對應場景描述。

One full-bleed landscape game background, 1920×1080, widescreen 16:9. Late Eastern Han / Three Kingdoms China circa AD 200. Cinematic historical realism in finely brush-painted digital oils, weathered natural materials, restrained mineral greens, umber, blue-grey atmospheric perspective, warm directional highlights. Strong readable silhouettes. Environment only, unoccupied, no hero, no text, no marks, no UI or borders. Compose key landmarks within the middle horizontal band so it also reads in a very wide 3:1 crop. Lower quarter quiet shadowed natural foreground for dialogue. No modern elements, firearms, fantasy or pagodas.

### 水軍戰船

From a low pier looking across the bows of a squadron of ancient Chinese wooden river warships. One imposing lou chuan amidships with two timber fighting galleries, rows of oars, single furled battened sail and small plain rust-red pennants, smaller vessels anchored in mist. Pale gold sunrise on deep teal water. No combat or fire.

### 長江江面

The immense Yangtze seen from a rocky reed bank. A sweeping silver bend between layered misty cliffs leading to two tiny tan sails in the distance, blue-green hills, luminous pearl morning sky. The broad empty river dominates. Quiet and expectant.

### 港口碼頭

Bustling trade port between shifts, deserted timber wharf receding diagonally left toward moored cargo sampans, woven baskets, mooring posts, straw bales and low grey tile roofed warehouses. Ochre late afternoon sunlight, gulls and gold ripples.

### 山中草廬

An unassuming scholar's thatched cottage at Longzhong, seen through parted bamboo from the winding stone garden path. A simple split-bamboo gate stands ajar, an old flowering plum, low thatch eaves and one glowing paper lattice in soft spring drizzle. Intimate and secluded.

### 雪地山路

A winding snow-covered mountain path ascending toward a humble wooden gate and distant thatched rooftops beneath pines. A few horse hoofprints in the snow, falling flakes against indigo mountain ridges. Cool winter twilight with a faint apricot horizon.

### 森林伏擊

View from concealment behind dark tree trunks onto a sunlit S bend of a narrow woodland road in a steep ravine. A few concealed spear tips and a bow barely visible among ferns at far left. Bamboo, dappled olive light, tense silence, no visible figures.

### 城牆攻防

On top of a battered rammed-earth city rampart looking along its crenellations toward a timber gate tower. Siege ladders rest against the outer face, stray arrows lodged in wooden shields, far-off dust on the plain. Slate storm light. No fire or outcome shown.

### 糧倉

Inside an ancient timber grain warehouse with heavy beams, stacked straw sacks, woven cylindrical grain bins and a wooden measuring scoop. Shafts of warm light through slatted high windows catch dust motes above a clear packed earth aisle. Rich brown timber, subdued shadows.

### 火燒軍營

Ancient army encampment on land at night, rows of canvas tents and timber palisades catching fire in a strong wind. A toppled wooden cart in shadow, sparks blown sideways, vermilion flames painting smoke against midnight blue hills. No casualties, no ships.

### 南中山寨

A fortified southern Yunnan highland settlement. Stilt houses with steep thatch roofs clustered behind a timber palisade and an open log gate, terraces and banana leaves below lush blue mountains. Humid sunlight after rainfall. No exotic trophies or caricature.

### 皇帝登基大殿

Grand symmetrical Han imperial audience hall prepared for enthronement. Empty raised black lacquer throne, broad shallow steps, deep vermilion timber pillars, bronze ritual vessels, suspended silk streamers and gold light through tall lattices. Quiet, majestic, no writing or heraldry.

### 祭壇及陵墓

A solemn Han royal burial mound beyond a low stone offering altar with bronze incense vessel. A pair of weathered carved stone felines, ceremonial twin que gate towers flanking a cypress avenue. Silver incense smoke and soft pale dawn through fog. Muted jade, grey and amber.
