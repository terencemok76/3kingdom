# 靜態戰場索引

## BF12A 第二張野戰地圖

[48 城史料考證與 NE／NW 路線規劃](BF12A_SECOND_FIELDS_ZH.md)逐城對照[首圖史事](FIELD_HISTORY_ZH.md)。48 城均已提供第二張野戰地圖。

### BF12M 建寧、山越、南夷城

建寧以官驛直街和兩列竹屋構成坡市。山越採夜景，垂布岩壁只呈現高低差，部隊在單層地格沿坡行軍。南夷城的登岸戰為虛構情境，沙脊沿用山地阻擋規則，椰林沿用森林規則。兩套圖集為 `southern_sites.png` 和 `southern_details.png`。

以 `node tools/BuildNorthernFields.mjs --southern` 重建 NE，再以 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-southern-fields` 產生 NW。視窗測試使用 `res://tests/FieldAtlasWindow.tscn -- --southern`，加上 `--west` 檢查 NW。這一批共三城。

### BF12L 梓潼、安定、永安、上庸

梓潼可經村市直進或沿坡外車道包抄，安定環營兩端分別開一格和三格，永安沿同岸追舟，上庸兩道木柵各有兩個缺口。拒馬、木柵沿用山地阻擋規則，旗座不影響陣營。新圖集為 `garrisons_sites.png`、`garrisons_details.png` 和 `garrisons_props.png`。

以 `node tools/BuildNorthernFields.mjs --garrisons` 重建 NE，再以 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-garrisons-fields` 產生 NW。視窗測試使用 `res://tests/FieldAtlasWindow.tscn -- --garrisons`，加上 `--west` 檢查 NW。

### BF12K 雲南、南海、交趾、北夷城

雲南雙道可經鞍部橫移，南海荔枝林沿用森林地形，交趾鹽灘沿用沼澤移動規則，北夷城潮池沿用深水阻擋規則。界木、荔枝林及折帆位置為地圖設計。新圖集為 `frontier_sites.png` 和 `frontier_details.png`。

以 `node tools/BuildNorthernFields.mjs --frontier` 重建 NE，再以 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-frontier-fields` 產生 NW。視窗測試使用 `res://tests/FieldAtlasWindow.tscn -- --frontier`，加上 `--west` 檢查 NW。

### BF12J 零陵、桂陽、成都、江州

零陵採夜間驛道，桂陽以空舟和糧堆標出卸糧坡，成都以夾牆分隔營署街道，江州山脊隔開兩路中段。車障、糧堆和夾牆沿用山地阻擋規則。馬鞍與驛燈只作裝飾。三套圖集為 `relay_shu_sites.png`、`relay_shu_details.png`、`relay_shu_props.png`。

以 `node tools/BuildNorthernFields.mjs --relay-shu` 重建 NE，再以 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-relay-shu-fields` 產生 NW。視窗測試使用 `res://tests/FieldAtlasWindow.tscn -- --relay-shu`，加上 `--west` 檢查 NW。

### BF12I 襄陽、江陵、武陵、長沙

襄陽的林隙近道穿過松崖，江陵可沿岸過哨或繞行貨棧，武陵敞門下保留道路格，長沙沿用沼澤格的涉水規則。益陽兩條渡線在 NE 的 x=9、20 分別穿過五格及一格淺水，NW 對應 y=15、4。新圖集為 `jingzhou_sites.png` 與 `jingzhou_details.png`。

以 `node tools/BuildNorthernFields.mjs --jingzhou` 重建 NE，再以 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-jingzhou-fields` 產生 NW。視窗測試使用 `res://tests/FieldAtlasWindow.tscn -- --jingzhou`，加上 `--west` 檢查 NW。

### BF12H 天水、西涼、武都、漢中

天水以斜向山脊分隔谷道和高岸，西涼以牧欄分流，武都的石塞保留折返缺口，漢中在夜間從正面單格或外翼進攻。牧欄與石塞沿用山地阻擋規則。石灘、木樁及火把只作裝飾。新圖集為 `western_sites.png` 與 `western_details.png`。

以 `node tools/BuildNorthernFields.mjs --western` 重建 NE，再以 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-western-fields` 產生 NW。視窗測試使用 `res://tests/FieldAtlasWindow.tscn -- --western`，加上 `--west` 檢查 NW。

### BF12G 建業、吳、會稽、柴桑

建業以儀仗車列分隔雙道，吳以乾渠和糧倉圍出曬場，會稽以石橋和外堤串聯五處聚落，柴桑在外門前設兩排木障。新圖集為 `jiangdong_sites.png` 與 `jiangdong_details.png`。會稽石橋跟隨橋格轉向和損毀狀態。

以 `node tools/BuildNorthernFields.mjs --jiangdong` 重建 NE，再以 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-jiangdong-fields` 產生 NW。視窗測試使用 `res://tests/FieldAtlasWindow.tscn -- --jiangdong`，加上 `--west` 檢查 NW。

### BF12F 徐州、江夏、壽春、廬江

四城第二圖與首圖等權抽選。兩個方向共用 `assets/battle/regions/eastern_sites.png` 和 `eastern_details.png` 的八個圖塊。史事和改編說明見[野戰選圖索引](FIELD_HISTORY_ZH.md)。

| 城市 | 地圖 ID | 行軍選擇 |
|---|---|---|
| 徐州 | `02_Yuanmen` | 史載射戟後雙方罷兵。假設調停失敗，可從營車間直進，或到外場列陣 |
| 江夏 | `02_Miankou` | 同岸兩座繫纜臺可由岸路或背坡接近。蒙衝和纜索為景物 |
| 壽春 | `02_ReliefGap` | 穿過兩營間的缺口，或沿山背繞行。東北為史文方位 |
| 廬江 | `02_WanPaddies` | 走曲折田埂，或穿越水車附近的濕田。濕田沿用沼澤規則 |

重建會覆寫 18–21 第二圖的場景和配置。先執行 `node tools/BuildNorthernFields.mjs --eastern`，再以 Debug 組件執行 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-eastern-fields`。用 `res://tests/FieldAtlasWindow.tscn -- --eastern` 驗收 NE，另加 `--west` 驗收 NW。

### BF12E 譙、汝南、宛、下邳

四城第二圖與首圖等權抽選。兩個方向共用 `assets/battle/regions/huai_sites.png` 和 `huai_details.png` 的八個圖塊。史事和改編說明見[野戰選圖索引](FIELD_HISTORY_ZH.md)。

| 城市 | 地圖 ID | 行軍選擇 |
|---|---|---|
| 譙 | `02_GuoShipyard` | 走渦水岸道，或穿過舟架間的木料場換翼。船隻為景物 |
| 汝南 | `02_Rally` | 兩處草坡營地之間有低丘，可取鞍部或繞外側 |
| 宛 | `02_Anzhong` | 輜車沿外路繞行，內路從鑿石地標旁穿過山隙。車輛為配景 |
| 下邳 | `02_SideGate` | 乾燥城郊的寬街與馬欄窄巷。側門為野戰地標 |

重建會覆寫 14–17 第二圖的場景和配置。先執行 `node tools/BuildNorthernFields.mjs --huai`，再以 Debug 組件執行 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-huai-fields`。用 `res://tests/FieldAtlasWindow.tscn -- --huai` 驗收 NE，另加 `--west` 驗收 NW。

### BF12D 長安、許昌、陳留、濮陽

四張第二圖與各城首圖等權抽選。地標和配景取自 `assets/battle/regions/central_sites.png` 和 `central_details.png`，中英文史料與設計說明見[野戰選圖索引](FIELD_HISTORY_ZH.md)。

| 城市 | 地圖 ID | 行軍選擇 |
|---|---|---|
| 長安 | `02_Changping` | 穿過觀舍旁的短巷，或繞到馬場一側 |
| 許昌 | `02_Guandu` | 兩座土山夾住近路，外翼留有繞壘路。地道入口僅作景物 |
| 陳留 | `02_Yongqiu` | 由圍柵缺口接近孤壘，或沿乾渠繞行。乾渠使用丘陵移動規則 |
| 濮陽 | `02_DawnCamp` | 黎明開局，殘營分隔中央近道與外側馬道 |

重建會覆寫 10–13 第二圖的場景和配置。先執行 `node tools/BuildNorthernFields.mjs --central`，再以 Debug 組件執行 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-central-fields`。用 `res://tests/FieldAtlasWindow.tscn -- --central` 驗收 NE，另加 `--west` 驗收 NW。

### BF12C 鄴、南皮、平原、北海

各城第二圖和首圖等權抽選。中英文史料見[野戰選圖索引](FIELD_HISTORY_ZH.md)。新圖集 `assets/battle/regions/hebei_sites.png` 依序收錄破閘、門樓、營帳和市集。

| 城市 | 地圖 ID | 地形及規則 |
|---|---|---|
| 鄴 | `02_Zhang` | 積水使用河流格，殘堤和高田各有道路通往守軍 |
| 南皮 | `02_EastGate` | 乾溝沿用丘陵移動規則，門樓為野戰建築，無攻城機制 |
| 平原 | `02_TwinCamps` | 兩處營地相隔一片草地，可由中央接應兩翼 |
| 北海 | `02_NightMarket` | 夜間開局，沿用夜間遠射規則，街巷與外場相通 |

重建本批次會覆寫 05–08 第二圖的場景和配置。先執行 `node tools/BuildNorthernFields.mjs --hebei`，再以 Debug 組件執行 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-hebei-fields`。用 `res://tests/FieldAtlasWindow.tscn -- --hebei` 驗收 NE，另加 `--west` 驗收 NW。

### BF12B 北方四城

在 AI 演練依次選城市、地圖與方向。新戰役中每城兩張圖的權重均為 1。存檔沿用地圖 ID 和方向，舊存檔缺少 ID 時沿用首圖。

| 城市 | 地圖 ID | 地標與行軍選擇 |
|---|---|---|
| 薊 | `02_Relay` | 驛舍、翻車與田間交叉車道 |
| 襄平 | `02_Altar` | 祭壇石階近路與外圍校場 |
| 北平 | `02_Lulong` | 岩松路牌、濕地直路與山腳迂迴路 |
| 晉陽 | `02_Daling` | 弧形營壘間的缺口與外線 |

四城共用 `assets/battle/regions/northern_sites.png` 的四個獨立圖塊。重建時先執行 `node tools/BuildNorthernFields.mjs` 寫入 NE，再以 Debug 組件執行 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-northern-fields` 烘焙 NW。重建會覆寫這四張第二圖的場景和配置。用 `res://tests/FieldAtlasWindow.tscn -- --northern` 驗收，另加 `--west` 驗收 NW。

在專案根目錄執行 `node tools/CheckSecondFieldPlans.mjs --preview` 可檢查規劃並產生離線預覽 `tmpbuild/bf12a/routes.html`。選擇城市後可並排檢視 NE、NW 的兩條路線。

## BF11I 共用攻城與宮殿配置

配置根目錄為 `data/scenarios/battle/`。程式由 `scripts/battle/BattleResourcePaths.cs` 統一指定下列路徑。

| 戰鬥類型 | 配置相對路徑 |
|---|---|
| 一般攻城 | `siege/01_Standard/NE.tres`、`siege/01_Standard/NW.tres` |
| 皇宮防衛戰 | `palace/01_Imperial/Defense.tres` |

48 城共用攻城配置，各城的規模與方向仍由原有場景決定。演練請直接選擇城市、規模和方向，護城河與吊橋依各城設定出現。從 NE 或 NW 攻城轉入皇宮時共用同一份宮院配置。城市野戰配置另存於 `cities/`。

## 城市場景

[48 城野戰史料索引](FIELD_HISTORY_ZH.md)收錄 96 張地圖的選圖簡介、卷次連結及改編說明。城名用於遊戲選圖，部分地圖取材自鄰近地區或人物事蹟。

在 Godot 的「檔案系統」面板開啟 `res://scenes/battle/maps/cities/` 下對應城市的 .tscn，切換到 2D。畫面中心約為 (64, 800)。縮放至 45% 左右可看全圖。48 城野戰與洛陽攻城東北、西北版均可按 F6 直接遊玩。其餘攻城靜態美術場景可獨立預覽，遊玩請由遊戲主選單進入。

**09 洛陽野戰**　[東北](../../scenes/battle/maps/cities/09_Luoyang/field/01_Default/NE.tscn) · [西北](../../scenes/battle/maps/cities/09_Luoyang/field/01_Default/NW.tscn)。每方向一份完整場景。展開 `MapRoot/LuoyangPlain` 編輯美術。西北版繼承東北版並在戰術格上逆時針轉 90°，保留獨立配置及工程座標。[旋轉規則及重建工具](../BF9I_N_BATTLEFIELD_SCENES_ZH.md#bf9j1洛陽野戰西北版逆時針-90-重製)。預設隱藏的 `GroundLayer` 和 `ObjectLayer` 保存戰術格。`UiLayer` 進入遊戲才顯示。

### BF11F 洛陽・河岸渡口

在 AI 演練選「09 洛陽 → 河岸渡口 → 東北／西北」。新戰役會在洛陽郊野與河岸渡口之間等權選圖。地圖 ID 為 `02_Ferry`，方向另依 BF11G 決定。

#### 史料考證與選圖簡介

公元 249 年正月，魏帝曹芳拜謁高平陵，曹爽兄弟隨行。陳壽在曹爽傳中記載司馬懿「先據武庫，遂出屯洛水浮橋」。這是選圖簡介採用的史實。[《三國志》卷九〈曹爽傳〉](https://zh.wikisource.org/zh-hant/三國志/卷09)　[《資治通鑑》卷七十五，嘉平元年](https://zh.wikisource.org/zh-hant/資治通鑑/卷075)

裴松之注引孫盛《魏世籍》稱高平陵位於洛水以南。據此，簡介將浮橋解讀為回洛陽的要道。《三國演義》第一百零七回亦寫司馬懿屯兵洛水浮橋，並藉曹爽一方的對話表現回城之難。[《三國志》卷四〈三少帝紀〉](https://zh.wikisource.org/zh-hant/三國志/卷04)　[《三國演義》第一百零七回](https://zh.wikisource.org/zh-hant/三國演義/第107回)

這些記載能支持洛水渡河要道的背景，無法據此確定遊戲中渡口的位置、兩處淺灘、沙洲或漁舍佈局。NE 與 NW 共用這段歷史簡介。演練與戰役沿用各自的年代及參戰人物，沒有重演高平陵之變。選圖文字由 `battlefield.json` 的 `historyKey` 連到 `28-field-atlas.locale.json` 的標題、出處、正文和地圖設計說明。

東北版寬灘在 x = 8、9，連接沙洲，窄灘在 x = 17。西北版對應 y = 16、15 和 y = 7。渡口木棧橋與篷船為景物，過河使用淺灘或原有的架橋機制。兩軍共 24 個部署格，演練有 12 支部隊。

重建前先保存手動修改。執行 `node tools/BuildLuoyangFerry.mjs` 會覆寫東北場景及其部署資源，再用 Godot Debug 執行 `--headless --path . --script res://tools/BakeLuoyangQuarterTurn.gd -- --write-ferry-nw` 重建西北版。視窗驗證使用 `res://tests/FieldAtlasWindow.tscn -- --ferry`，西北版另加 `--west`。

## AI 演練

野戰和攻城戰各有一個依城市 ID 排序的選單（01–48）。野戰選擇城市和東北／西北方向後按「進入所選野戰」，或選擇城市、規模和東北／西北方向後按「進入所選攻城戰」。09 洛陽固定為都城。兩個護城河演練仍有獨立按鈕。按「返回」會保留兩種演練各自的方向。

**其餘 47 城**　每城的 `field/01_Default/` 內有 NE、NW 兩個版本。展開 `MapRoot/RegionalField` 編輯美術。西北版繼承東北版並覆寫地形方向、物件、橋面及部署。重新編譯 Debug 後可用 Godot `--headless --path . --script res://tools/BakeWestFields.gd -- --write-west-fields` 重建這 47 城的西北版，會覆蓋西北版的手動修改。洛陽另用 `BakeLuoyangQuarterTurn.gd`。

## BF11 城市目錄與選圖

每城依「城市 → 戰鬥類型 → 地圖或規模 → 方向」排列。以洛陽為例，野戰為 `09_Luoyang/field/01_Default/NE.tscn`，西北攻城為 `09_Luoyang/siege/05_Capital/NW.tscn`。共 192 張野戰和 472 張攻城場景。

### BF11G 實戰野戰方向

玩家及 AI 新建野戰時，以主攻出發城 A 和目標城 B 的大地圖位置決定方向。聯軍使用主攻部隊的出發城。只在建立戰役時判斷一次。

| 條件（由上至下） | 方向 |
|---|---|
| B 只有一座相鄰城市 | NE、NW 各 50% |
| A 在 B 左方 | NE |
| A 在 B 右方 | NW |
| A、B 的 X 座標相同 | NE、NW 各 50% |

道路數依 B 的相鄰城市計算，不看 A 的道路數，也不按陣營篩選。方向記錄在戰役資料 `FieldBattleWest`。野戰轉攻城沿用同一方向，NE 接 NE，NW 接 NW。立即攻城、下月攻城及存讀檔都沿用此值。直接攻城和缺少方向記錄的舊攻城存檔維持奇數城東北、偶數城西北。護送戰維持原有方向，演練仍可獨立選擇方向。

### BF11E 同城多野戰地圖

演練選擇城市後，若有兩張以上啟用的野戰圖，城市與方向之間會出現地圖選單。切換城市會回到該城預設圖。從戰場返回會保留城市、地圖及方向。下表的 NE、NW 連結指向各城原有的預設圖。

每座城市的 `battlefield.json` 會嵌入遊戲組件，修改後須重新編譯。保留原有 `sceneKey` 和啟用的 `01_Default`。以下為設定範例。正式資料中洛陽有兩張野戰圖，其餘城市各一張。

```json
{
  "fieldMaps": [
    { "id": "01_Default", "enabled": true, "weight": 3 },
    { "id": "02_River", "enabled": true, "weight": 1, "titleKey": "ui.field.Ji.river" },
    { "id": "03_Pass", "enabled": true, "weight": 0 },
    { "id": "04_Draft", "enabled": false }
  ]
}
```

- 每個啟用項目都要有 `field/<id>/NE.tscn` 與 `NW.tscn`，配合各自的戰術格、部署及撤退資料。檔名大小寫須一致。ID 使用英數、底線或短橫線，同城不可重複。新增的 `titleKey` 須在語系檔提供中英文，省略時顯示 ID。
- 新建野戰或護送戰役時依正整數權重選一次。省略權重視為 1，0 供演練使用，全部為 0 時回到預設圖。停用項目不參與演練及新戰役。選圖種子來自開始年月、出發城、目標城和戰役編號。戰役沿用原方向，演練可分別選 NE、NW。
- 戰役及戰鬥快照記錄 `FieldMapId`。快照優先，載入時保留方向。舊存檔沿用原有地圖相容規則。要退役一張圖，請設 `enabled: false` 並保留登記和兩份場景，讓進行中的戰役仍可載入。移除登記或檔案會回到預設圖，原有部署可能與地形不符。
- 用 `tools/CheckStaticMaps.gd` 驗證所有啟用場景。以 Debug 執行 `tests/FieldAtlasWindow.tscn -- --atlas`，再加 `--west` 驗證西北方向。原有的西北圖重建工具只處理 `01_Default`。

共用工事在 `maps/shared/components/`，城防在 `maps/shared/walls/`。美術依用途分為 `assets/battle/shared/`、`assets/battle/regions/` 和 `assets/battle/cities/`。

## 野戰部署與撤退

- 東北版保留原有部署、援軍入口和各城撤退出口。西北版以畫面下方的南角（24,24）為攻方後方，畫面上方的北角（0,0）為守方後方。方向選單只控制演練，正式戰役的預設選圖不變。
- 西北版南北角各保留 8 格供援軍進場和撤退。紅色菱形為攻方撤退區，藍色菱形為守方撤退區。入口全部被佔時援軍留在預備隊。AI 會按實際通行成本尋路。
- 初始部署區每方 12 格，與各自出入口至少相隔 4 格（按橫向及縱向步數之和計算）。逐城參照東北版每支部隊的開局位置，48 城均以 (x,y) → (y,24−x) 逆時針旋轉 90°。先保留可用的對應位置，遇到地形阻隔或太接近出入口時，再移往鄰近可通行的空格。其餘部署格沿該城原有陣線安排。
- 生成工具依地形挑選連通主戰場的格，避開森林、據點、橋面及阻塞物。洛陽北角的出入口沿林緣配置。下邳西北版經原有兩座橋即可連通，舊鏡像版額外的北橋僅保留於既有戰鬥快照。
- 野戰配置以 `data/scenarios/battle/cities/` 為根目錄，沿用 `scenes/battle/maps/cities/` 下的城市、地圖和方向。每張野戰圖各有 `NE.tres` 和 `NW.tres`，保存天氣、部隊起點、援軍和撤退格等資料。部署圖層仍由同方向的場景保存。
- 例如薊城使用 `01_Ji/field/01_Default/NE.tres`，洛陽河岸渡口西北版使用 `09_Luoyang/field/02_Ferry/NW.tres`。新增地圖時，將兩個場景的 `ScenarioDefinition` 分別指向各自的配置。執行 `tools/CheckStaticMaps.gd` 可檢查全部野戰場景的引用。
- 重建前要先編譯 Debug 版，生成工具會一併重寫西北版的 .tres。用 `res://tests/FieldAtlasWindow.tscn -- --atlas --west` 逐城驗證。

## 如何編輯

- 在 `Relief` 下選取樹叢、山峰或固定橋。聚落、營地、城內街坊為獨立節點。透過 2D 編輯器移動、調整外觀或替換素材。固定橋的 `span`、房屋的 `building` 及碼頭的 `jetty` 中繼資料定位戰術格。
- `Rampart` 指向共用城防場景。只改本城時，右鍵啟用「可編輯的子節點」後調整。改共用元件會影響其他使用者。城樓在 `Rampart/Gatehouse/Tower`，牆段和箭樓位於 `shared/walls/sections`。保留掛點名稱及層級，方便城門開關、破損、匾額與旗幟正確連動。
- 地面沿用原解析度的地表著色器。區域場景為 `Land` 的 `layout_mask`，洛陽為 `LuoValley` 的 `land`。遮罩是場景內的 25 × 25 資料紋理，並非全景截圖。更改美術位置不會自動搬移通行、碰撞、部署格。修改河道及道路形狀時，須同步調整遮罩與戰術資料。
- 野戰的戰術格與美術由各方向的同一個場景保存。攻城使用原來兩個朝向的戰鬥外殼，加上靜態場景的 `approach` 和 `ditch` 中繼資料。各記錄依序為沿牆格、縱深格、BattleTerrainType 數值。吊橋和工事等戰鬥狀態由控制器套用。
- 洛陽固定為都城。其餘 47 城的五個規模各有獨立佈局。修改其中一級的裝飾不會同步到其他規模。

## 48 城

| 編號 | 城市目錄 | 設定 | 野戰 | 攻城（各規模內含 NE、NW） |
|---|---|---|---|---|
| 01 | [薊](../../scenes/battle/maps/cities/01_Ji/) | [JSON](../../scenes/battle/maps/cities/01_Ji/battlefield.json) | [NE](../../scenes/battle/maps/cities/01_Ji/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/01_Ji/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/01_Ji/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/01_Ji/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/01_Ji/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/01_Ji/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/01_Ji/siege/05_Capital/) |
| 02 | [襄平](../../scenes/battle/maps/cities/02_Xiangping/) | [JSON](../../scenes/battle/maps/cities/02_Xiangping/battlefield.json) | [NE](../../scenes/battle/maps/cities/02_Xiangping/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/02_Xiangping/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/02_Xiangping/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/02_Xiangping/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/02_Xiangping/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/02_Xiangping/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/02_Xiangping/siege/05_Capital/) |
| 03 | [北平](../../scenes/battle/maps/cities/03_Beiping/) | [JSON](../../scenes/battle/maps/cities/03_Beiping/battlefield.json) | [NE](../../scenes/battle/maps/cities/03_Beiping/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/03_Beiping/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/03_Beiping/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/03_Beiping/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/03_Beiping/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/03_Beiping/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/03_Beiping/siege/05_Capital/) |
| 04 | [晉陽](../../scenes/battle/maps/cities/04_Jinyang/) | [JSON](../../scenes/battle/maps/cities/04_Jinyang/battlefield.json) | [NE](../../scenes/battle/maps/cities/04_Jinyang/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/04_Jinyang/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/04_Jinyang/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/04_Jinyang/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/04_Jinyang/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/04_Jinyang/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/04_Jinyang/siege/05_Capital/) |
| 05 | [鄴](../../scenes/battle/maps/cities/05_Ye/) | [JSON](../../scenes/battle/maps/cities/05_Ye/battlefield.json) | [NE](../../scenes/battle/maps/cities/05_Ye/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/05_Ye/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/05_Ye/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/05_Ye/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/05_Ye/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/05_Ye/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/05_Ye/siege/05_Capital/) |
| 06 | [南皮](../../scenes/battle/maps/cities/06_Nanpi/) | [JSON](../../scenes/battle/maps/cities/06_Nanpi/battlefield.json) | [NE](../../scenes/battle/maps/cities/06_Nanpi/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/06_Nanpi/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/06_Nanpi/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/06_Nanpi/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/06_Nanpi/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/06_Nanpi/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/06_Nanpi/siege/05_Capital/) |
| 07 | [平原](../../scenes/battle/maps/cities/07_Pingyuan/) | [JSON](../../scenes/battle/maps/cities/07_Pingyuan/battlefield.json) | [NE](../../scenes/battle/maps/cities/07_Pingyuan/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/07_Pingyuan/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/07_Pingyuan/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/07_Pingyuan/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/07_Pingyuan/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/07_Pingyuan/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/07_Pingyuan/siege/05_Capital/) |
| 08 | [北海](../../scenes/battle/maps/cities/08_Beihai/) | [JSON](../../scenes/battle/maps/cities/08_Beihai/battlefield.json) | [NE](../../scenes/battle/maps/cities/08_Beihai/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/08_Beihai/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/08_Beihai/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/08_Beihai/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/08_Beihai/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/08_Beihai/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/08_Beihai/siege/05_Capital/) |
| 09 | [洛陽](../../scenes/battle/maps/cities/09_Luoyang/) | [JSON](../../scenes/battle/maps/cities/09_Luoyang/battlefield.json) | [NE](../../scenes/battle/maps/cities/09_Luoyang/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/09_Luoyang/field/01_Default/NW.tscn) · [渡口 NE](../../scenes/battle/maps/cities/09_Luoyang/field/02_Ferry/NE.tscn) · [渡口 NW](../../scenes/battle/maps/cities/09_Luoyang/field/02_Ferry/NW.tscn) | [Capital](../../scenes/battle/maps/cities/09_Luoyang/siege/05_Capital/) |
| 10 | [長安](../../scenes/battle/maps/cities/10_Changan/) | [JSON](../../scenes/battle/maps/cities/10_Changan/battlefield.json) | [NE](../../scenes/battle/maps/cities/10_Changan/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/10_Changan/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/10_Changan/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/10_Changan/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/10_Changan/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/10_Changan/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/10_Changan/siege/05_Capital/) |
| 11 | [許昌](../../scenes/battle/maps/cities/11_Xuchang/) | [JSON](../../scenes/battle/maps/cities/11_Xuchang/battlefield.json) | [NE](../../scenes/battle/maps/cities/11_Xuchang/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/11_Xuchang/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/11_Xuchang/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/11_Xuchang/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/11_Xuchang/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/11_Xuchang/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/11_Xuchang/siege/05_Capital/) |
| 12 | [陳留](../../scenes/battle/maps/cities/12_Chenliu/) | [JSON](../../scenes/battle/maps/cities/12_Chenliu/battlefield.json) | [NE](../../scenes/battle/maps/cities/12_Chenliu/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/12_Chenliu/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/12_Chenliu/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/12_Chenliu/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/12_Chenliu/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/12_Chenliu/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/12_Chenliu/siege/05_Capital/) |
| 13 | [濮陽](../../scenes/battle/maps/cities/13_Puyang/) | [JSON](../../scenes/battle/maps/cities/13_Puyang/battlefield.json) | [NE](../../scenes/battle/maps/cities/13_Puyang/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/13_Puyang/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/13_Puyang/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/13_Puyang/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/13_Puyang/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/13_Puyang/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/13_Puyang/siege/05_Capital/) |
| 14 | [譙](../../scenes/battle/maps/cities/14_Qiao/) | [JSON](../../scenes/battle/maps/cities/14_Qiao/battlefield.json) | [NE](../../scenes/battle/maps/cities/14_Qiao/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/14_Qiao/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/14_Qiao/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/14_Qiao/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/14_Qiao/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/14_Qiao/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/14_Qiao/siege/05_Capital/) |
| 15 | [汝南](../../scenes/battle/maps/cities/15_Runan/) | [JSON](../../scenes/battle/maps/cities/15_Runan/battlefield.json) | [NE](../../scenes/battle/maps/cities/15_Runan/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/15_Runan/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/15_Runan/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/15_Runan/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/15_Runan/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/15_Runan/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/15_Runan/siege/05_Capital/) |
| 16 | [宛](../../scenes/battle/maps/cities/16_Wancheng/) | [JSON](../../scenes/battle/maps/cities/16_Wancheng/battlefield.json) | [NE](../../scenes/battle/maps/cities/16_Wancheng/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/16_Wancheng/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/16_Wancheng/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/16_Wancheng/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/16_Wancheng/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/16_Wancheng/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/16_Wancheng/siege/05_Capital/) |
| 17 | [下邳](../../scenes/battle/maps/cities/17_Xiapi/) | [JSON](../../scenes/battle/maps/cities/17_Xiapi/battlefield.json) | [NE](../../scenes/battle/maps/cities/17_Xiapi/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/17_Xiapi/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/17_Xiapi/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/17_Xiapi/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/17_Xiapi/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/17_Xiapi/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/17_Xiapi/siege/05_Capital/) |
| 18 | [徐州](../../scenes/battle/maps/cities/18_Xuzhou/) | [JSON](../../scenes/battle/maps/cities/18_Xuzhou/battlefield.json) | [NE](../../scenes/battle/maps/cities/18_Xuzhou/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/18_Xuzhou/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/18_Xuzhou/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/18_Xuzhou/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/18_Xuzhou/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/18_Xuzhou/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/18_Xuzhou/siege/05_Capital/) |
| 19 | [江夏](../../scenes/battle/maps/cities/19_Jiangxia/) | [JSON](../../scenes/battle/maps/cities/19_Jiangxia/battlefield.json) | [NE](../../scenes/battle/maps/cities/19_Jiangxia/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/19_Jiangxia/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/19_Jiangxia/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/19_Jiangxia/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/19_Jiangxia/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/19_Jiangxia/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/19_Jiangxia/siege/05_Capital/) |
| 20 | [壽春](../../scenes/battle/maps/cities/20_Shouchun/) | [JSON](../../scenes/battle/maps/cities/20_Shouchun/battlefield.json) | [NE](../../scenes/battle/maps/cities/20_Shouchun/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/20_Shouchun/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/20_Shouchun/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/20_Shouchun/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/20_Shouchun/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/20_Shouchun/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/20_Shouchun/siege/05_Capital/) |
| 21 | [廬江](../../scenes/battle/maps/cities/21_Lujiang/) | [JSON](../../scenes/battle/maps/cities/21_Lujiang/battlefield.json) | [NE](../../scenes/battle/maps/cities/21_Lujiang/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/21_Lujiang/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/21_Lujiang/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/21_Lujiang/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/21_Lujiang/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/21_Lujiang/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/21_Lujiang/siege/05_Capital/) |
| 22 | [建業](../../scenes/battle/maps/cities/22_Jianye/) | [JSON](../../scenes/battle/maps/cities/22_Jianye/battlefield.json) | [NE](../../scenes/battle/maps/cities/22_Jianye/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/22_Jianye/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/22_Jianye/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/22_Jianye/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/22_Jianye/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/22_Jianye/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/22_Jianye/siege/05_Capital/) |
| 23 | [吳](../../scenes/battle/maps/cities/23_Wu/) | [JSON](../../scenes/battle/maps/cities/23_Wu/battlefield.json) | [NE](../../scenes/battle/maps/cities/23_Wu/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/23_Wu/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/23_Wu/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/23_Wu/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/23_Wu/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/23_Wu/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/23_Wu/siege/05_Capital/) |
| 24 | [會稽](../../scenes/battle/maps/cities/24_Kuaiji/) | [JSON](../../scenes/battle/maps/cities/24_Kuaiji/battlefield.json) | [NE](../../scenes/battle/maps/cities/24_Kuaiji/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/24_Kuaiji/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/24_Kuaiji/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/24_Kuaiji/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/24_Kuaiji/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/24_Kuaiji/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/24_Kuaiji/siege/05_Capital/) |
| 25 | [柴桑](../../scenes/battle/maps/cities/25_Chaisang/) | [JSON](../../scenes/battle/maps/cities/25_Chaisang/battlefield.json) | [NE](../../scenes/battle/maps/cities/25_Chaisang/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/25_Chaisang/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/25_Chaisang/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/25_Chaisang/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/25_Chaisang/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/25_Chaisang/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/25_Chaisang/siege/05_Capital/) |
| 26 | [天水](../../scenes/battle/maps/cities/26_Tianshui/) | [JSON](../../scenes/battle/maps/cities/26_Tianshui/battlefield.json) | [NE](../../scenes/battle/maps/cities/26_Tianshui/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/26_Tianshui/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/26_Tianshui/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/26_Tianshui/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/26_Tianshui/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/26_Tianshui/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/26_Tianshui/siege/05_Capital/) |
| 27 | [西涼](../../scenes/battle/maps/cities/27_XiLiang/) | [JSON](../../scenes/battle/maps/cities/27_XiLiang/battlefield.json) | [NE](../../scenes/battle/maps/cities/27_XiLiang/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/27_XiLiang/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/27_XiLiang/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/27_XiLiang/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/27_XiLiang/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/27_XiLiang/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/27_XiLiang/siege/05_Capital/) |
| 28 | [武都](../../scenes/battle/maps/cities/28_Wudu/) | [JSON](../../scenes/battle/maps/cities/28_Wudu/battlefield.json) | [NE](../../scenes/battle/maps/cities/28_Wudu/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/28_Wudu/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/28_Wudu/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/28_Wudu/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/28_Wudu/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/28_Wudu/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/28_Wudu/siege/05_Capital/) |
| 29 | [漢中](../../scenes/battle/maps/cities/29_Hanzhong/) | [JSON](../../scenes/battle/maps/cities/29_Hanzhong/battlefield.json) | [NE](../../scenes/battle/maps/cities/29_Hanzhong/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/29_Hanzhong/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/29_Hanzhong/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/29_Hanzhong/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/29_Hanzhong/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/29_Hanzhong/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/29_Hanzhong/siege/05_Capital/) |
| 30 | [襄陽](../../scenes/battle/maps/cities/30_Xiangyang/) | [JSON](../../scenes/battle/maps/cities/30_Xiangyang/battlefield.json) | [NE](../../scenes/battle/maps/cities/30_Xiangyang/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/30_Xiangyang/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/30_Xiangyang/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/30_Xiangyang/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/30_Xiangyang/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/30_Xiangyang/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/30_Xiangyang/siege/05_Capital/) |
| 31 | [江陵](../../scenes/battle/maps/cities/31_Jiangling/) | [JSON](../../scenes/battle/maps/cities/31_Jiangling/battlefield.json) | [NE](../../scenes/battle/maps/cities/31_Jiangling/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/31_Jiangling/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/31_Jiangling/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/31_Jiangling/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/31_Jiangling/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/31_Jiangling/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/31_Jiangling/siege/05_Capital/) |
| 32 | [武陵](../../scenes/battle/maps/cities/32_Wuling/) | [JSON](../../scenes/battle/maps/cities/32_Wuling/battlefield.json) | [NE](../../scenes/battle/maps/cities/32_Wuling/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/32_Wuling/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/32_Wuling/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/32_Wuling/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/32_Wuling/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/32_Wuling/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/32_Wuling/siege/05_Capital/) |
| 33 | [長沙](../../scenes/battle/maps/cities/33_Changsha/) | [JSON](../../scenes/battle/maps/cities/33_Changsha/battlefield.json) | [NE](../../scenes/battle/maps/cities/33_Changsha/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/33_Changsha/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/33_Changsha/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/33_Changsha/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/33_Changsha/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/33_Changsha/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/33_Changsha/siege/05_Capital/) |
| 34 | [零陵](../../scenes/battle/maps/cities/34_Lingling/) | [JSON](../../scenes/battle/maps/cities/34_Lingling/battlefield.json) | [NE](../../scenes/battle/maps/cities/34_Lingling/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/34_Lingling/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/34_Lingling/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/34_Lingling/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/34_Lingling/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/34_Lingling/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/34_Lingling/siege/05_Capital/) |
| 35 | [桂陽](../../scenes/battle/maps/cities/35_Guiyang/) | [JSON](../../scenes/battle/maps/cities/35_Guiyang/battlefield.json) | [NE](../../scenes/battle/maps/cities/35_Guiyang/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/35_Guiyang/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/35_Guiyang/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/35_Guiyang/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/35_Guiyang/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/35_Guiyang/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/35_Guiyang/siege/05_Capital/) |
| 36 | [成都](../../scenes/battle/maps/cities/36_Chengdu/) | [JSON](../../scenes/battle/maps/cities/36_Chengdu/battlefield.json) | [NE](../../scenes/battle/maps/cities/36_Chengdu/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/36_Chengdu/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/36_Chengdu/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/36_Chengdu/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/36_Chengdu/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/36_Chengdu/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/36_Chengdu/siege/05_Capital/) |
| 37 | [江州](../../scenes/battle/maps/cities/37_Jiangzhou/) | [JSON](../../scenes/battle/maps/cities/37_Jiangzhou/battlefield.json) | [NE](../../scenes/battle/maps/cities/37_Jiangzhou/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/37_Jiangzhou/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/37_Jiangzhou/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/37_Jiangzhou/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/37_Jiangzhou/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/37_Jiangzhou/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/37_Jiangzhou/siege/05_Capital/) |
| 38 | [雲南](../../scenes/battle/maps/cities/38_Yunnan/) | [JSON](../../scenes/battle/maps/cities/38_Yunnan/battlefield.json) | [NE](../../scenes/battle/maps/cities/38_Yunnan/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/38_Yunnan/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/38_Yunnan/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/38_Yunnan/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/38_Yunnan/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/38_Yunnan/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/38_Yunnan/siege/05_Capital/) |
| 39 | [南海](../../scenes/battle/maps/cities/39_Nanhai/) | [JSON](../../scenes/battle/maps/cities/39_Nanhai/battlefield.json) | [NE](../../scenes/battle/maps/cities/39_Nanhai/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/39_Nanhai/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/39_Nanhai/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/39_Nanhai/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/39_Nanhai/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/39_Nanhai/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/39_Nanhai/siege/05_Capital/) |
| 40 | [交趾](../../scenes/battle/maps/cities/40_Jiaozhi/) | [JSON](../../scenes/battle/maps/cities/40_Jiaozhi/battlefield.json) | [NE](../../scenes/battle/maps/cities/40_Jiaozhi/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/40_Jiaozhi/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/40_Jiaozhi/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/40_Jiaozhi/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/40_Jiaozhi/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/40_Jiaozhi/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/40_Jiaozhi/siege/05_Capital/) |
| 41 | [北夷城](../../scenes/battle/maps/cities/41_NorthernYizhou/) | [JSON](../../scenes/battle/maps/cities/41_NorthernYizhou/battlefield.json) | [NE](../../scenes/battle/maps/cities/41_NorthernYizhou/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/41_NorthernYizhou/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/41_NorthernYizhou/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/41_NorthernYizhou/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/41_NorthernYizhou/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/41_NorthernYizhou/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/41_NorthernYizhou/siege/05_Capital/) |
| 42 | [梓潼](../../scenes/battle/maps/cities/42_Zitong/) | [JSON](../../scenes/battle/maps/cities/42_Zitong/battlefield.json) | [NE](../../scenes/battle/maps/cities/42_Zitong/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/42_Zitong/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/42_Zitong/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/42_Zitong/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/42_Zitong/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/42_Zitong/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/42_Zitong/siege/05_Capital/) |
| 43 | [安定](../../scenes/battle/maps/cities/43_Anding/) | [JSON](../../scenes/battle/maps/cities/43_Anding/battlefield.json) | [NE](../../scenes/battle/maps/cities/43_Anding/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/43_Anding/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/43_Anding/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/43_Anding/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/43_Anding/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/43_Anding/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/43_Anding/siege/05_Capital/) |
| 44 | [永安](../../scenes/battle/maps/cities/44_Yongan/) | [JSON](../../scenes/battle/maps/cities/44_Yongan/battlefield.json) | [NE](../../scenes/battle/maps/cities/44_Yongan/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/44_Yongan/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/44_Yongan/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/44_Yongan/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/44_Yongan/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/44_Yongan/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/44_Yongan/siege/05_Capital/) |
| 45 | [上庸](../../scenes/battle/maps/cities/45_Shangyong/) | [JSON](../../scenes/battle/maps/cities/45_Shangyong/battlefield.json) | [NE](../../scenes/battle/maps/cities/45_Shangyong/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/45_Shangyong/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/45_Shangyong/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/45_Shangyong/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/45_Shangyong/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/45_Shangyong/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/45_Shangyong/siege/05_Capital/) |
| 46 | [建寧](../../scenes/battle/maps/cities/46_Jianning/) | [JSON](../../scenes/battle/maps/cities/46_Jianning/battlefield.json) | [NE](../../scenes/battle/maps/cities/46_Jianning/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/46_Jianning/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/46_Jianning/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/46_Jianning/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/46_Jianning/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/46_Jianning/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/46_Jianning/siege/05_Capital/) |
| 47 | [山越](../../scenes/battle/maps/cities/47_Shanyue/) | [JSON](../../scenes/battle/maps/cities/47_Shanyue/battlefield.json) | [NE](../../scenes/battle/maps/cities/47_Shanyue/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/47_Shanyue/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/47_Shanyue/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/47_Shanyue/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/47_Shanyue/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/47_Shanyue/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/47_Shanyue/siege/05_Capital/) |
| 48 | [南夷城](../../scenes/battle/maps/cities/48_SouthernYizhou/) | [JSON](../../scenes/battle/maps/cities/48_SouthernYizhou/battlefield.json) | [NE](../../scenes/battle/maps/cities/48_SouthernYizhou/field/01_Default/NE.tscn) · [NW](../../scenes/battle/maps/cities/48_SouthernYizhou/field/01_Default/NW.tscn) | [Small](../../scenes/battle/maps/cities/48_SouthernYizhou/siege/01_Small/) · [Medium](../../scenes/battle/maps/cities/48_SouthernYizhou/siege/02_Medium/) · [Large](../../scenes/battle/maps/cities/48_SouthernYizhou/siege/03_Large/) · [Major](../../scenes/battle/maps/cities/48_SouthernYizhou/siege/04_Major/) · [Capital](../../scenes/battle/maps/cities/48_SouthernYizhou/siege/05_Capital/) |

## 驗證及維護

- Godot 執行 `--headless --path . --script res://tools/CheckStaticMaps.gd` 可獨立檢查 664 個版本的材質、地圖數量、節點和城防掛點。用視窗模式並在最後加入 `-- --shots` 可擷取靜態場景預覽。
- Debug 測試 `res://tests/BakeMaps.tscn -- --audit` 從遊戲載入原有 285 個版本，另加 `--opposite` 可檢查 235 張反向攻城圖。如有原始快照則逐格比對。轉換期間的基準檔位於本機 tmpbuild/maps-baseline，未加入版本控制。另用 FieldAtlasWindow 及 LuoyangSiegeWindow 驗證遊戲內的畫面、讀檔及工程。
- 製作工具 `--bake-maps`（反向另加 `--opposite`） 和 `tools/PackBattleWalls.gd -- --pack-new-fronts` 僅供重建初始場景。重新生成會覆蓋人工編輯的場景。日常修改直接儲存 .tscn 即可。原繪製路徑保留供舊存檔、獨立演練和 Debug 畫面對照。
- 轉換時將 285 個版本的 178,125 格與原始快照比對。另對 48 張野戰及 48 張攻城的遊戲內 JPG，每隔 9 像素取樣，範圍為 x=122–1299、y=221–889。每張圖每通道的平均絕對差最大約 1.00／255。此數字包含動畫、戰鬥介面與壓縮差異，不代表逐像素完全一致。
- 洛陽單次 headless 計時包含場景載入、實例化與初始化，依序載入野戰、東北攻城、西北攻城。原版約 1981、403、256 毫秒，轉換後約 1967、345、329 毫秒。Godot 靜態記憶體三次取樣最高值由約 310 MB 變為 331 MB。單次測量無法判定長期幀率或記憶體峰值。
