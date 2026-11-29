# Phase 4 戰鬥系統 Kickoff

軍事任命的部隊戰鬥效果：大將軍攻擊傷害 +3%、受到部隊傷害 -3%；前將軍攻擊傷害 +5%；後將軍受到部隊傷害 -5%。僅作用於任職者所率部隊的對部隊攻擊、突擊及反擊，不影響攻城器械或建築傷害；傷亡上限照常生效。戰略自動戰鬥依實際參戰編制的兵力比例折算，無編制時依參戰武將平均。戰鬥部隊指令視窗顯示武將的將軍與軍師職位，沒有這些職位時不顯示職位欄。

大地圖勢力行動演出除軍隊與運輸外，也顯示我方間諜，以及各勢力的外交、登用及武將接觸。其他勢力的間諜及內應行動不公開播放，避免洩露目標或身分。演出採勢力順序及一般／快速／跳過設定。外交以目標勢力君主所在城為目的地，無有效君主城市時使用該勢力第一座城市；登用以目標武將所在地為目的地。同城行動（包含內應離間與獻城）不播放移動動畫。演出只反映已排定行動，不改變月末結算或成功判定。

敵方間諜、AI 透過間諜決策安排的武將接觸，以及敵方內應的完整排程與結算細節只在 God Mode 日誌顯示；關閉 God Mode 後，包含「全部」及複製日誌都會隱藏這些紀錄。我方間諜資訊照常顯示，敵方行動暴露時會通知我方；我方城市遭破壞、動亂、忠誠下降或武將遇害時仍記錄可見損失，不揭露未曝光的行動者。

大地圖間諜、外交、登用與接觸動畫沿地圖實際繪製的道路逐段前往目標城市，反向行走使用同一條道路的反向軌跡。尋路不限制道路上的城市所屬勢力，僅控制演出、不影響行動規則；兩城無道路連通時在出發城顯示「無道路」標記，仍照常結算。

軍師任命：軍師名額依勢力城市數成長，1–2 城 2 人、3–5 城 3 人、6–8 城 4 人、9–11 城 5 人、12 城以上 6 人；首席軍師 1 人。同一武將不可兼任兩者，轉任會解除原軍師職位，可兼任太守及軍職。任職者親自率領的戰鬥部隊使用混亂或滅火時，軍師的成功率增加 5 個百分點，首席軍師增加 8 個百分點，仍受原本 90% 上限約束；效果同時適用玩家與 AI，不作用於沒有計策成功率判定的戰略自動戰鬥。AI 優先按智力等能力補任空缺，遵守相同名額。失城或舊存檔造成軍師超額時不刪除職位，須先降至名額以下才能新增任命。

首席軍師仍在戰場且率領有兵力的部隊時，其他同勢力、同一戰鬥方的武將部隊使用混亂或滅火成功率增加 3 個百分點；一般軍師改取自己的 5 個百分點加成，不與支援疊加。首席軍師撤退、被擊敗或轉到敵方後，同場支援立即停止；參戰盟友的不同勢力不共享此效果。

部隊指令視窗顯示目前適用的計策成功率加成及其來源（首席軍師本人、軍師或首席支援）；無加成時不顯示，實際混亂及滅火成功率仍受上限約束。

部隊指令視窗也顯示任職將軍的對部隊傷害加成及所受部隊傷害減免；無適用軍職時不顯示。

戰鬥 AI 將混亂計策加入行動候選，僅對可見、未混亂且有兵力的敵軍使用，並遵守既有距離、計策點及每回合使用限制。評分依敵軍兵力與武將價值，再按實際成功率折算；滅火評分也按實際成功率折算，因此會考慮首席軍師同場支援。行動執行時再次檢查目標並沿用玩家計策結算，混亂成功或失敗皆消耗計策點並結束該部隊行動。

更新日期：2026-09-26

## 1. 文件定位

- 本文件用於啟動 `Phase 4`。
- `Phase 3` 以城市設施、建設、徵兵、俘虜與地圖 UI 收尾為主。
- `Phase 4` 改以：
  - 戰鬥系統
  - 兵種互動
  - 攻城與守城表現
  - 戰鬥 UI
  - AI 戰鬥決策
  為主線。

## 2. 啟動前提

- `Phase 3` 已視為完成：
  - 設施 / 建設點 / 徵兵解鎖
  - 攻城器基線版
  - 俘虜管理與脫逃
  - View / live localization 收尾
  - map marker / road presentation 可用版
- 因此 `Phase 4` 可直接建立在既有：
  - troop allocation
  - siege engine inventory
  - city defense
  - attack deployment UI
  之上繼續深化。

## 2.1 目前 Prototype 狀態

- 主選單已可切入 `Battle / 戰鬥`
- 已有 `25x25` isometric 攻城戰原型場景
- 已支援：
  - 滑鼠右鍵拖曳地圖
  - top bar 顯示 hover / click tile 座標
  - 攻方 / 守方 / 攻城器 marker 顯示
  - 點擊單位後顯示指令選單
  - `Move / Attack / Strategy / End Turn` 基線互動
  - 進入 battle mode 時會切換至 `bgm_battle_01.ogg` / `bgm_battle_02.ogg` 戰鬥 BGM playlist，並沿用玩家設定的 BGM 開關與音量
- 地圖表現現況：
  - `Ground / Terrain / Overlay` 進入 `TileMapLayer` 流程
  - `Structure / Unit / Effect / UI` 暫時維持節點式混合架構
- 攻城結構基線規則已接上：
  - 城牆與城門已有耐久值
  - 耐久歸零後視為 `破壞`
  - `破壞` 的城牆 / 城門不再阻擋移動
  - 守軍可在城門地面層使用 `Open Gate / Close Gate` 指令切換城門狀態
  - 右側 tile info 會顯示結構 `耐久 / 狀態`
- 目前仍屬 battle prototype，尚未進入正式素材管線與完整戰鬥規則階段
- 戰略地圖城市名稱標籤已相對城市圖示上移 10 像素，以減少與圖示底部重疊。
- 戰略地圖的顧問對話框已支援武將 `advice_profile` 視角：共用戰況結論會保留，但不同顧問會依其長策、權變、經略、交涉、果決或審慎取向說明取捨；詳見 `docs/ADVISOR_PROFILES_ZH.md`。
- 俘虜管理的招降不再顯示或計算俘虜的舊勢力忠誠；招降機率改由關係、君主魅力、贈禮、職位與野心決定，成功後以新勢力忠誠 60 加入。

## 3. Phase 4 目標

- 讓戰鬥從目前可運作基線版，提升到更清楚、更可調、更有策略差異的系統。
- 本階段以「功能完整、規則一致、可讀與可重現測試」為結案標準；不以最終數值平衡為結案條件。
- 優先處理：
  - 戰鬥流程可讀性
  - 兵種差異
  - 攻城器與城防的戰鬥意義
  - 玩家與 AI 的戰鬥決策品質

## 4. 建議範圍

### 4.1 Must

- 釐清戰鬥 phases：
  - 開戰前配置
  - 兵種對抗
  - 士氣 / 傷亡 / 城防壓制
  - 勝敗與俘虜結果
- 重整 troop interaction baseline：
  - 各兵種攻防定位
  - 克制與弱點
  - 成本、限制與戰場價值的規則語意一致性
- 補攻城戰專用規則：
  - `SiegeWorkshop`
  - `Siege`
  - `Ram / Catapult / Ladder`
  - `Defense`
  之間的交互明確化
  - 城門 / 城牆耐久、破壞、通行與攻城器互動語意
- 提升戰鬥結果可讀性：
  - summary
  - log
  - UI 顯示

### 4.2 Should

- AI 攻擊 / 防守部署邏輯補強
- 野戰 AI 測試基線：可對攻方、守方或雙方啟用 AI；以 `Start Round`、逐隊 `Next` 與玩家確認的 `End Turn` 檢閱共用移動／射程規則的決策。詳見 `docs/FIELD_BATTLE_AI_DESIGN_ZH.md`。
- 攻城器在戰鬥中的使用傾向與限制補強
- 戰鬥前摘要區顯示更清楚的兵力、攻城器與城防預估

### 4.3 Nice-to-have

- 士氣或陣型層的最小版
- 不同地形對戰鬥結果的輕量修正
- 更細的戰報呈現

### 4.4 本階段的平衡邊界

- Phase 4 只做防止規則失效的安全調整：不得有必勝／無效的明顯選項、無限循環、AI 長期卡死，或玩家與 AI 使用不同結算規則。
- 兵種、攻城器、地形、城防、援軍、補給與傷兵恢復的最終數值平衡，不在 Phase 4 收尾時定案。
- 完整平衡必須待 Phase 5 將城市特色、資源鏈、武將性格與月末結果回顧納入同一戰略循環後，再以獨立的 Balance Phase 處理。

## 5. 非本階段必做

- faction-level `Technology`
- 攻城器耐久與完整運補系統
- 完整 fog / intelligence 戰場情報系統
- 大規模戰場演出或動畫化戰鬥表現
- 最終戰鬥數值平衡與長期戰略勝率調整（移交至 Phase 5 整合後的獨立 Balance Phase）

註：
- 城門 / 城牆耐久已進入 prototype 基線，不再列為完全未開始項目。
- 受損來源、破壞演出與完整 AI 目標選擇仍應完成；最終數值平衡不阻擋 Phase 4 結案，將移交至後續獨立 Balance Phase。

## 6. 建議切入順序

1. 先完成所有戰鬥流程的結算結構與參數責任。
2. 確認 troop / siege / defense 的規則語意、限制與 UI 呈現一致。
3. 完成 `Attack` UI、結果顯示與戰役結果回寫。
4. 補足 AI 的部署、出兵與目標選擇，並以固定情境重播確認不會卡死或違反共用規則。
5. 結案後進入 Phase 5 的城市／人物／月末整合；完整數值平衡留待整合後的獨立 Balance Phase。

## 7. Prototype -> 正式 TileMap 版拆分

### 7.0 正式方向確認

- 自 `2026-07-19` 起，`Phase 4` 戰場架構正式採用混合式方向：
  - `TileMap` 只負責 scene map data 與 WYSIWYG 地圖編輯
  - `Scenario Data` 負責戰場規則補充、部署、勝敗條件與 AI hint
  - runtime `BattleMapData` 負責 controller、戰鬥規則、A*、AI 實際使用的乾淨資料
- `BattleMapData` 的 code-defined layout 仍可保留作為 prototype 與 regression 測試基線：
  - 但不應作為正式多戰場內容的主要維護方式
  - 正式地圖應逐步改由 Godot `TileMap` 手工編排
- controller 不應直接把 scene node 當成規則來源：
  - 應先將 `TileMap` 與 `Scenario Data` 轉成 runtime `BattleMapData`
  - 後續的移動、阻擋、射程、攻城器、城門、城牆、HUD 與 AI 都只依賴 `BattleMapData`
- 戰鬥 controller 的重構邊界已收斂：runtime `BattleState` 保存回合、陣營資源、環境與部隊等 authoritative simulation state；hover、選取格、指令模式與 action target collections 改由獨立 `BattleInteractionState` 保存，不納入戰鬥存檔。內部陣營名稱統一由 `BattleTeamIdentity` 解析成 `BattleTurnSide`，不再於規則、AI、顯示或存檔流程散落比對 `Attacker`／`Defender` 字串；未知陣營不會默認成守方。玩家與 AI 仍共用 `BattleActionIntent` 的合法性／執行入口，非法 intent 會還原原本選取狀態，不污染後續 UI 或 AI action context。

### 7.1 工作包

1. 戰場資料模型定型
   - 固定 `25x25` 戰場格資料結構
   - runtime `BattleMapData` 每格至少有：`ground_type`、`terrain_type`、`structure_type`、`height_tag`、`move_cost`、`block_state`
   - 攻城戰專用欄位至少有：`wall_segment`、`gate_segment`、`inside_city`、`siege_deploy_zone`
   - 視覺與遮擋相關欄位至少要能描述：`structure_facing`、`foreground_occlusion`
2. TileSet 規格定型
   - 正式 tile 尺寸先以 `128x64` 為基準
   - 圖層建議切為：`Ground`、`Road/Terrain`、`StructureBase`、`StructureOverlay`
   - 部隊、攻城器、選取提示、浮字與特效暫不 tile 化
3. 建立正式 battle tilemap scene
   - 用多層 `TileMapLayer` 取代 prototype 的地表層
   - 保留 `UnitLayer`、`EffectLayer`、`UiLayer`
   - 保留 hover / click / drag camera 的互動流程
4. 先落地最小可用 TileSet
   - 草地
   - 土路
   - 城內地面
   - 城牆步道
   - 部分樹叢 / 區域 overlay
5. 結構層採混合式
   - 地表交給 TileMap
   - 城牆、城門、塔樓、主建物可先保留獨立 scene / node
   - 等規則穩定後再決定要不要完全 tile 化
6. 全面改成 grid-first 戰鬥互動
   - 視覺用 TileMap
   - 邏輯用獨立 grid data
   - 所有 hover、click、移動、阻擋、射程都以 `Vector2I grid` 為主
7. 建立場景維護流程
   - 正式內容以 Godot `TileMap` 手工編圖為主，保留 WYSIWYG 工作流
   - `BattleMapData` 作為 runtime 轉換結果，不直接手改為正式內容來源
   - 早期不強制自製 editor
   - 等地圖數量擴大後再評估 battle map editor tool
8. 再進入正式戰鬥系統
   - 部隊選取
   - 可移動格
   - 攻擊 / 射程
   - 城門 / 城牆耐久與破壞
   - 爬梯 / 衝車 / 投石互動
   - AI 攻守行為

### 7.2 里程碑建議

1. `P4-A`：TileMap 地表替換完成
2. `P4-B`：攻城結構混合式完成
3. `P4-C`：格子規則層完成
4. `P4-D`：第一個可操作攻城戰 prototype

## 8. 完成判定

- 玩家可理解戰鬥勝負、傷亡、撤退、俘虜與戰役結果為何發生。
- 兵種、攻城器、地形與城防已各有可操作、可讀的規則差異。
- 野戰、攻城、援軍、撤退、跨月續戰與戰報可完整走通並正確回寫大地圖。
- 玩家與 AI 共用同一套合法性與結算規則；固定測試情境中 AI 不會長期卡死、違反規則或持續做出明顯無效行動。
- 最終戰鬥數值平衡不屬於本完成判定，待 Phase 5 整合城市／資源／人物／月末循環後，以獨立 Balance Phase 進行。

## 9. 目前已落地但尚未 signed off 的 Prototype 規則

正式 Campaign 戰鬥切換至電腦控制方後，回合橫幅結束即逐隊自動執行 AI，等待移動與攻擊表現完成後自動結束回合；玩家同側的盟軍仍在玩家結束回合後行動。獨立戰場保留手動單步偵錯，Campaign 的偵錯單步回合結束後恢復正式攻守控制設定。

存檔記錄保存時位於戰場或大地圖；大地圖上的跨月戰役即使保留戰場快照，讀檔仍回到大地圖。舊存檔沒有來源標記時，維持原有依快照判斷的相容行為。

Campaign 戰場偵錯面板可切換模擬援軍入口受阻；此開關只影響援軍的戰場放置，不產生部隊或更改行軍時間。偵錯開關重新開放時會立即依正式升補與戰場放置規則重試；正常戰鬥仍在下一個戰鬥日重試。此偵錯設定不寫入存檔，重新載入後入口恢復正常。另一個「行軍援軍：剩 1 日」按鈕可縮短已在行軍的訂單，讓測試不必等待原本的 ETA；它不建立額外援軍。

- 戰場為 `25x25` isometric grid，地表已使用外部 texture tileset。
- 結構層目前仍是混合式：
  - 地表 / terrain / overlay 使用 `TileMapLayer`
  - 城牆 / 城門 / 塔樓仍以 node / renderer 繪製
- 城門與城牆已有耐久欄位：
  - 城牆：`1200`
  - 城門：`1800`
- 當城門或城牆耐久降至 `0`：
  - 視為 `已破壞`
  - 該格改為 `non-block`
  - 右側資訊面板會顯示 `耐久` 與 `狀態`
- 城門通行與開關目前採 prototype 規則：
  - 城門可透過 `Open Gate / Close Gate` 指令切換開關狀態
  - 可切換目標以單位所在的城門地面層 `L0` 為準
  - 已破壞城門會保持可通行狀態
  - 關閉城門會阻擋外側地面進入或離開城門地面層；守方仍可由內城庭院移入城門地面層 `L0` 駐守、開關門或登上牆頂
  - 城內地面不可直接踏上相鄰城牆／塔樓的牆頂層 `L2`；守軍必須先移至城門地面層，再使用同座標的城門垂直通道登上牆頂
  - 攻方仍需透過開門、破門、雲梯橋接或其他有效路徑進入牆頂 / 城內路線
- 多層格互動目前以 `BattleGridKey (x, y, level)` 區分：
  - 城門、城牆、塔樓可同時存在地面層 `L0` 與牆頂層 `L2` 語意
  - hover / click / 移動 / 攻擊選格會優先解析對應層級
  - 牆頂可移動格使用 `overlay.png` 的 waypoint tile 高亮，以避免與地面可移動格混淆
  - `NorthEast` / `NorthWest` 場景的牆頂 waypoint 高亮可使用各自的獨立 offset，對齊牆頂 cross / 站位點，而不影響牆頂單位站位
  - 若牆頂單位與 waypoint 位於同一個 `BattleGridKey`，兩者應共用同一個 walltop anchor position，避免視覺上出現同格不同站位
  - 點擊牆頂上的 battle team 時，若 selected grid 與該單位是同一個 walltop 格，則不另外顯示 selected grid 高亮
- 下一步應接的不是資料欄位，而是：
  - 受損來源與數值平衡
  - 破壞後 visual feedback
  - AI 是否優先打門、翻牆或壓城

## 10. 多戰場架構方向

### 10.1 戰場類型

- 正式系統預計至少支援：
  - `FieldBattle / 野戰`
  - `SiegeBattle / 攻城戰`
  - `MoatSiegeBattle / 有護城河的攻城戰`
- 不應為每種戰場複製一套 controller 或 UI scene。
- 應保留共用的 `BattleScene`，由不同的戰場定義資料決定地圖、規則與視覺主題。

### 10.2 資料責任

- 建議建立 `BattleScenarioDefinition`：
  - 戰場類型與地圖尺寸
  - 參戰部隊、勝敗條件與回合限制
  - 可啟用的規則模組
  - 部署區、特殊目標點、事件點
  - AI hint，例如主攻路線、防守重點區、破門優先度
  - TileSet、結構視覺、BGM 等戰場主題資料
- `TileMap` 只負責 scene map data 與視覺可編輯內容：
  - `ground_type`
  - `structure_type`
  - `height_tag` 或可推導其對應資訊
  - `base_block_state`
  - `base_move_cost`
  - 可選的 `visual mask hint`
- 若 `NorthEast` / `NorthWest` 戰場需要不同牆線、道路、護城河或城門位置：
  - 應直接維護各自的 Godot `TileMap`
  - 以手工編圖維持 WYSIWYG，不依賴 runtime 自動 mirror
  - controller 仍只讀 `TileMap -> BattleMapData` 的轉換結果，不直接依賴 scene node 判規則
- runtime `BattleMapData` 負責 controller、戰鬥規則、A*、AI 使用的格子狀態：
  - `terrain_type`
  - `structure_type`
  - `height_tag`
  - `move_cost`
  - `block_state`
  - `structure_facing`
  - `foreground_occlusion`
  - `structure_hp / gate_open_state`
- `BattleScene` 共用處理：
  - 回合流程
  - 選取、移動、攻擊
  - A* pathfinding
  - HUD、動畫與結果結算
- controller 不應直接讀 scene node 來判規則：
  - 應先經過 `TileMap -> BattleMapData` 的標準化轉換
  - 城門、城牆、雲梯、護城河等差異，應由規則模組與 scenario data 決定，而不是以固定座標寫入 controller。
- AI 不應直接依賴 TileMap node：
  - 應只依賴 runtime `BattleMapData` 與 `BattleScenarioDefinition` 提供的資訊

### 10.3 各戰場的最小規則差異

- `FieldBattle / 野戰`：
  - 平原、道路、森林、丘陵、河流等地形為主
  - 不啟用城門、城牆、雲梯與攻城破壞規則
  - 騎兵機動與地形移動成本應成為主要差異
- `SiegeBattle / 攻城戰`：
  - 啟用城牆、城門、牆頂 `L2`、破壞、雲梯、衝車與投石車規則
  - 攻方需經由開門、破門、雲梯或其他有效路線進入城內／牆頂
- `MoatSiegeBattle / 有護城河的攻城戰`：
  - 在攻城戰規則上加入 `Moat / 護城河` 與 `Bridge / 橋` 格
  - 第一版護城河應阻擋步兵、騎兵與攻城器直接進入
  - 橋格、填平後格、或後續的浮橋／舟橋才可通過
  - 雲梯不應直接跨越護城河；攻城器也應先取得可通過的接近路線

### 10.4 L0、L2 與視覺遮擋約定

- `BattleGridKey (x, y, level)` 持續作為地面與牆頂的唯一格子識別。
- `L0` 表示地面／城門通道／城牆後方位置；`L2` 表示牆頂可行走位置。
- 位於城牆後方或完整城門前景遮擋區的 `L0` 單位，可用 silhouette 表示而非直接顯示完整 sprite。
- 正式版不應假設所有城牆／城門都固定朝 `NorthEast`：
  - 至少需支援 `NorthEast` 與 `NorthWest`
  - 未來如有更多戰場朝向，應沿用同一套 facing-driven 規則擴充
- 現行雙格城門 prototype 的開門視覺暫定為：
  - 左側 gate 格可正常顯示單位
  - 最右側 gate 格仍顯示 silhouette
- 此規則是現有素材的暫定視覺處理；正式版應改為由 `structure_facing` 與 scenario data 驅動的前景遮罩區域，不能依賴固定座標或 gate 群組左右順序。
- 2026-07-18 起，battle runtime 已先將城牆／城門前景遮擋旗標移入 `BattleMapData`：
  - `SiegeAssault / MoatSiegeBattle` 由 scenario layout 明確標記需要 silhouette 的 `L0` 格
  - `Use Editor Authored Layout` 模式則會依已烘焙的牆／門結構自動推導預設遮擋旗標
  - `NorthEast` 城牆的遮擋深度朝 `Y-` 延伸；`NorthWest` 城牆則朝 `X-` 延伸，確保 NW 內城一側（例如 `(6, 7)`）的攻城器也會顯示 silhouette
- 正式版的 silhouette、foreground occlusion、gate open 後的前景保留側、wall-top depth sorting：
  - 都必須改為 facing-driven
  - 不應再把 `NorthEast` 牆面遮擋或「最右側 gate 保留 silhouette」寫死在 controller
- 牆頂移動高亮與其他 `L2` 單位不可被 `L0` gate／wall 的固定高 Z 值覆蓋；結構與單位的深度規則必須以層級與地圖深度共同決定。
- 投石車一般攻擊會在發射動畫期間使用 `assets/battle/object/catapult_stone.png` 顯示旋轉石彈飛向目標格；飛行時會壓縮原素材的橫向比例，使其更接近單顆石彈，並在命中位置顯示衝擊效果。部隊與城門目標均適用。
- 弓兵與弩兵的一般攻擊會顯示飛箭，由攻擊者格子的畫面座標飛向目標格的畫面座標；動畫順序為攻擊 → 飛箭抵達 → 目標受傷、傷害數字 popup 與傷害結算，避免被擊潰單位在箭矢抵達前被移除。
- 一般戰鬥隊伍可使用 prototype `Union Attack`：
  - 選取的普通戰鬥隊伍若與敵方戰鬥隊伍四方向相鄰，且同陣營共有 `2` 到 `4` 支合格隊伍以四方向接觸同一名敵方目標，指令選單會顯示 `Union Attack (N)`。
  - 合擊目前限制在同一個 `BattleGridKey.Level`，不跨地面／牆頂層判定，也不包含攻城器。
  - 可參與合擊的兵種為 `Infantry`、`Spearman`、`Cavalry`、`Archer`、`Crossbow`、`Worker`。
  - 第一版傷害規則為主攻者 `100%` 一般攻擊傷害，加上每名支援者 `50%` 一般攻擊傷害；所有參與隊伍會面向目標播放攻擊動畫，目標只播放一次受擊動畫。
- 野戰 AI 的攻擊決策會把直接攻擊、合擊、合法的「移動後保留 `5` 能量攻擊」、Worker 工程與堡壘目標放入同一候選集，以既有預估傷害／目標 score、武將 Intelligence 與 Combat 加上可重現的微小變異排序；移動後攻擊不再只在其他方案沒有選擇時才考慮。低兵力戰隊的生存評估只計入敵軍依能量、地形路徑及攻擊格實際可達的威脅，並會比較直接攻擊、合擊與移動後攻擊收益。
- 補給車僅在相鄰友軍有重傷、士氣不高於 `30` 或受損投石車時，優先於一般戰隊行動；一般補給、補充武器及移動後補給會以回復量、士氣缺口、修理量、缺彈程度及路徑成本計分，再與攻擊、工程與堡壘候選共同排序。彈藥為 `0` 的兵器會取得額外補彈分數，投石車再取得攻城器加分；補給車可跨回合接近遠處缺彈友軍。無彈投石車若沒有相鄰弱近戰目標，會向己方補給車撤回或等待，不參與 Fortress／一般接敵移動；純移動時一般武將戰隊優先於攻城器，且投石車不會為同距或後退格來回移動，避免阻塞橋頭。
- Command Menu 的單位資訊固定顯示本地化「類型」列，讓步兵、工兵、投石車、糧車等兵種／車種可直接辨識。
- 野戰 AI 的一般戰隊可在符合安全距離與接敵條件的森林格選擇 `Hide`；隱藏後，對進入合法攻擊範圍的可見敵軍會提高攻擊候選分數以形成伏擊。AI 不會直接讀取敵方隱藏單位作為可見目標，但玩家仍可保留對森林格的盲攻。
- 一般追敵移動會先對每個可見敵軍的合法鄰近接敵格計算完整 A* 路徑，依實際 Energy 成本與步數選擇目標，再沿該路徑前進至本回合可達的最遠安全格；河流、橋梁、城門與阻擋物因此會納入追擊路線，而不再只按敵軍的直線距離移動。若受友軍堵路或地形封閉而無完整路徑，才退回既有的本回合局部合法移動。
- 新開啟的 standalone battle 預設為本月戰日 `1 / 10`；campaign battle 則以當月已完成戰日加一顯示，續戰時不會重設為第一日。
- 城門或城牆前景遮擋的單位以靜止剪影呈現；剪影一律使用該單位目前面向的 idle scene，不複製攻擊、受傷或移動中的暫態動畫，避免遮擋重新整理後剪影持續播放攻擊／受傷動作。
- 任一受遮擋單位移動時，只會移除正在移動者起點的靜態剪影；其他靜止的城門／城牆前景遮擋剪影會持續顯示。只有移動起點或終點本身受遮擋時，才暫時揭露該單位以播放移動動畫，完成後立即重建。移動中的原始 marker 在 tween 結束前會暫時保留可見，避免資料已先更新為受遮擋終點格時被 visibility refresh 隱藏而造成由起點直接跳至終點。
- 智略至少 `70` 的 AI 武將若站在道路上、確實令尚未行動的同隊一般戰隊無法取得完整接敵路徑，且可安全移往相鄰非道路、非橋梁格，會先讓出道路；只會讓位給同隊、可因該格騰空而重新取得 A* 路徑的戰隊。驗證路線時會把讓位終點視為新佔用格，因此不能把原道路阻擋移到橋梁、單一路口或同一條必經路線；衝車通往完整城門的 A* 路徑，以及已部署雲梯的地面攀登落點，亦會保留為攻城通道，不能成為讓位終點。不會穿越或取代任何友軍／敵軍佔格。AI 先檢查可一擊破門的決定性攻門；若不能立即破門，則道路讓位會先於一般攻擊與移動後攻擊，避免武將以普通攻門傷害耗盡本回合而持續堵住雲梯、城門或破口的推進路線。讓位後下一個 AI step 會重新規劃被阻擋戰隊的正常行動。
- 工兵、糧車、投石車、雲梯與衝車沒有個人武將時，會在 `8` 格指揮半徑內取同隊、未混亂、仍在場武將的最高智略作為「指揮智略」；沒有合格武將時固定使用基礎值 `50`。這個值只調整工程、補給、投石與攻城器的風險／優先評分，不能改寫合法路徑，也不會令器械追隨武將位置。雲梯與衝車仍先以牆頂入口／城門、附近友軍跟進、守軍與威脅決定攻城目的地。
- 工兵的新建橋梁計畫會以路徑縮短幅度、工期、接近成本、智略及威脅評分；除了野戰河流，也會在 Moat Siege 的壕溝評估可連接己方與敵軍／目標的壕溝走廊。若新橋與既有可通行橋相鄰、至少兩支同隊非工兵部隊在該 crossing 周邊壅塞，且新橋完成後仍可通往同一目標，會作為平行分流橋候選，即使最短步數不縮短；不存在上述壅塞時仍須至少縮短 `3` 格。既有木橋受損仍可作為修復／續建目標；工程決策與移往施工位的紀錄均本地化。
- 步兵、槍兵與近衛兵可花費 `5` Energy 對相鄰受損橋梁做緊急修復（`150` 耐久），也可對相鄰、未破且受損的守方城門做緊急修復（`250` 耐久）；工兵維持較高的正式工程效能，分別修復橋梁 `450`、城門 `600` 耐久。修城門會關門；若仍有同隊地面部隊在城外，玩家指令與 AI 都不得修門，以免把友軍關在外面。守方 AI 會把受威脅或低於半耐久的城門維修列為候選，並優先於一般橋梁維修。
- AI 的所有 `Decision:` 紀錄（雲梯部署與留守、補給、守備、撲火、修橋、堡壘、攻擊、隱蔽、無彈投石車與移動後攻擊）均透過 `log.ai.*` locale keys 顯示；數值、座標、分數與變異維持可檢閱。
- 野戰 AI 會比較雙方 Food 可供應日數：敵方少於 `2` 日、且比己方更接近斷糧時，提高守堡、Guard、Hide 與攻擊敵方 `SupplyCart` 的候選分數；只剩 `1` 日或更少時，位於 Building／己方 Fortress 的一般戰隊會將 Guard 放入全域候選，並降低一般非必殺攻擊的分數，讓 AI 優先拖延或切斷補給線。例外是存在任何合法直接攻擊目標（包含弓／弩遠距）時：Guard 不會列入候選，直接攻擊不會受低糧扣分並獲得同等戰術加分；必殺與最後堡壘勝利仍保留既有高分。已在其目標 Fortress 的單位不會產生接近同一堡壘的移動候選，沒有直接攻擊時 Guard 留守。
- 所有獨立戰場測試（野戰及攻城戰）與由 gameplay 進入的戰鬥 top bar 都有 `偵錯 / Debug`，會開啟非模態、可由標題列拖曳的 Debug 浮動面板；不顯示暗幕，也不攔截面板外的戰場輸入。獨立測試戰場預設攻守雙方均為 AI 單步檢閱；Debug 面板可使用「啟用／停用 AI、開始回合、下一步、攻方／守方糧食：1 日、本月上限：1 日」，而時間、天氣、風向與風力按鈕保留在 top bar 並可直接調整。campaign battle 未開始時維持原有正式回合流程；按下「開始回合」後會與獨立測試相同，將攻守雙方都設為 AI 單步檢閱，因此目前行動方的「下一步」可立即使用。Debug 回合進行中仍可對目前行動方切換 AI／玩家控制；停用 AI 後可手動接管尚未行動的隊伍，再啟用 AI 則可繼續用「下一步」測試。兩個一日糧食按鈕會將指定方 Food 設為其目前 active troops 的一日消耗，方便驗證低糧 AI 行為，不修改 Scenario 初始資源。「本月上限：1 日」在任何 Debug 戰場均可按下，將上限設為目前日數；下一個完整戰鬥日結束即顯示本月暫停結果。戰役會保存 snapshot、提示下月續戰後返回 Gameplay；獨立測試會保留月末結果，提示重新開始測試即可模擬下月續戰。它不改變一般每月 10 日規則。一日分為 `Dawn / Morning / Afternoon /Night` 四個時段；攻、守雙方各完成一次行動後才結束一個時段。每個時段扣除當日 Gold／Food 消耗的四分之一，整數餘數會帶到後續時段，避免四次取整令實際消耗增加；只有 `Night -> Dawn` 才讓日期前進，結算整日低糧／斷糧士氣與逃兵效果。
- 開戰及攻守方回合切換顯示回合 banner 時，鏡頭會同步移到目前行動陣營所有在場單位的畫面位置中心；若該方沒有在場單位則保留目前鏡頭位置。
- 若 Food 不足以支付整日消耗，Food 會歸零，該方全隊扣 `15` 士氣，並讓每支一般戰隊立即流失 `10%` 現役兵力；流失量以傷害數字與 Battle Log 顯示，令斷糧效果可觀察且可測試。
- Food 為 `0` 時，所有一般戰隊、攻城器與補給車會在各自回合開始依連續零糧完整日數，將 Energy 上限由 `10` 依序降至 `7`、`5`、`5`；Food 回復後，下一個己方回合立即回復 `10`。第 3 日起為固定瀕餓作戰：移動範圍最多 `1` 格，且一般攻擊、合擊與 Charge 傷害均為正常 `50%`，移動後沒有足夠 Energy 再攻擊。車體本身不會因而扣 HP，但 Energy 低於 `5` 時補給車無法補給／補彈，投石車無法一般射擊。
- battle team 可使用 prototype `Retreat`，但必須先走入己方撤離區才可離開戰場：攻方預設為 SW、守方預設為 NE 的 `2×4` 格；每張 `BattleScenarioDefinition` 可覆寫雙方撤離格。兩方撤離區會常駐顯示：攻方紅色、守方藍色；未抵達前 Retreat 按鈕會停用並顯示提示。AI 的危急撤退會先朝可到達的撤離區推進，抵達後才離場。獨立測試戰場維持只移除戰場單位的既有行為；Campaign 中，有武將的隊伍抵達出口後，守方以目標城市、攻方以出發城市為錨點，僅可選擇相鄰的己方或無主城市。玩家會看到選城對話框；AI 優先撤往駐軍較強的己方城市，沒有己城才會進入無主城。進入無主城時立即轉為該隊伍勢力；若沒有合法目的地，保留在戰場並顯示「沒有可前往的城市」。沒有武將的 Worker、補給車與攻城器不選城，會回到隊伍自己的 `OriginCityId`；來源城市不存在或已失去同勢力控制時同樣不能撤退。成功的 Campaign 撤退會立即寫回目的地，並記錄 `RetreatDestinationCityId`，所以戰役結算不會重複歸還部隊、器械或武將。成功撤退後，該隊伍會從目前格子與畫面移除，並釋放佔用格；top bar 的對應陣營總兵力會扣除該隊伍撤退時的剩餘 `TroopCount`。無論玩家或 AI 觸發撤退，畫面中央皆會顯示單位名稱及 `Retreat` 的提示框約 2 秒後自動消失；武將隊顯示「武將名／兵種」，Worker 等無武將隊伍顯示本地化兵種名。
- 有武將的戰隊撤退時，原撤退武將仍先播放既有 `retreat` 台詞；其台詞結束後有 `55%` 機率播放本地化的 `enemy_retreat` 回應台詞：優先從撤退位置 `6` 格內的可見敵方武將隨機選擇；若附近沒有，則從戰場上任一可見敵方武將隨機選擇。這不影響撤退結算，重要高優先台詞仍可覆蓋此回應。
- 攻城戰所有城門均關閉且未破壞時，城外 L0 的攻方弓兵、弩兵與投石車不能鎖定或傷害城內 L0 守軍；可攻擊關閉城門本體，亦可攻擊城牆 L2 的守軍。攻擊關閉城門只使用結構傷害，不會依同格守軍計算兵種相剋或在 Battle Log 顯示兵種相剋。關閉且未破壞的城門 L0 即使被火計點燃，仍只承受城門耐久傷害；同格守軍不會承受火計初始、持續火勢或進入火格傷害。燃燒中的完整關門格亦是火勢終點，風向不能使火勢由它傳入或傳出內城；開門或破門後，才恢復一般火勢傳播與該 L0 守軍的火傷。任一城門開啟或破壞後，城外至城內 L0 的遠距攻擊恢復合法；AI 使用相同攻擊合法性。
- 城門開啟或破壞後，攻方衝車與雲梯不可進入城內 L0 courtyard：衝車由 AI 優先移往攻方後方以清出城門通道；雲梯維持在城外牆邊作為登牆支援，只有佔住城門格時才向後撤離。後方被友軍佔據而沒有合法路線時，攻城器會原地待命，不會穿過或推開己方武將；破門後的雲梯留守、攻城器後撤與無路留守，以及一般破門攻擊的兵種名稱均透過 `log.ai.*` locale keys 顯示。
- 攻城 AI 的雲梯車會先建立「靠牆架梯」任務：只選擇可同時接到外側地面與牆頂 `L2` 的非城門格，以完整 A* 路線成本、空置牆頂入口數及附近可攀登的攻方步兵／槍兵／弓兵數量評分。抵達後雲梯固定在原地，讓既有跨層移動規則把己方部隊帶上牆頂；不會再以一般追敵邏輯把雲梯開離可用牆段。留守紀錄使用 `log.ai.ladder_hold` locale key 顯示。
- 攻方 AI 會另行比較完整城門的突破候選：可合法攻擊城門的衝車以結構傷害、預估破門回合與自身受威脅程度評分，並優先移至合法攻門格；一般戰隊只在預估兩擊內能收尾時才攻門，避免以低結構傷害取代衝車。關閉城門格上的守軍不會被一般攻擊、合擊或移動後攻擊誤當作目標；只有破門專用候選可攻擊城門。若守方尚有未行動、可合法修門的部隊，且其下回合維修量足以完全抵銷本次非收尾攻門傷害，該攻門候選會被拒絕，避免弓兵等單位無限耗彈。雲梯仍維持登牆／奪門的平行入口；一旦攻方佔領城門 `L0`，會以既有開門行動讓地面主力突入。
- 城門每次承受一般攻擊或持續火勢的耐久傷害，都會新增本地化 Battle Log 記錄，顯示來源、目標格、實際傷害與剩餘耐久；因此「攻擊城門」不再只留下出手紀錄而看不到耐久變化。完成 `Work` 後的 Action 記錄亦會依實際目標顯示修建／修復橋梁、修復城門或設置／拆除木柵，不能把城門工程誤記為橋梁工程。同一座城門組首次耐久歸零時，戰場中央會以非模態通知顯示「城門 `(x, y, L0)` 已被攻破」；若破門來源是有武將的一般戰隊，會同步觸發資料驅動的 `gate_breach` 台詞，優先度高於一般攻擊台詞，且不受同武將一般發言冷卻限制。火焰攻破沒有可歸屬的武將時，仍顯示通知但不顯示台詞。
- 玩家攻方的 AI 盟軍在城門全數關閉且未破時，城外可攻擊城門的一般戰隊會尋找可到達的攻門位置並優先攻門；即使尚需多次攻擊或守方能修復，也會嘗試突破。城門開啟或被攻破後恢復一般追敵決策。
- 城門突破的資格、候選評分與排序由不依賴場景節點的 `BattleAiSiegePlanner` 處理；控制器仍負責收集戰場狀態、尋路及執行行動。可用 AiHarness 的 `--battle-ai-siege-planner-only` 驗證這些決策。
- 補給 AI 的需求判斷、補給效益、直接／移動補給候選與可達路徑排序由 `BattleAiSupplyPlanner` 處理；控制器保留目標查詢、可達性與安全檢查、尋路和行動執行。可用 `--battle-ai-supply-planner-only` 驗證規劃決策。
- 工程 AI 的橋梁與城門修復評分由 `BattleAiEngineeringPlanner` 處理，現場修復資格、威脅查詢與施工仍由控制器負責；可用 `--battle-ai-engineering-planner-only` 驗證修復決策。
- 工程 AI 的建橋／木柵評分與前後路線影響亦由 `BattleAiEngineeringPlanner` 評估；策略路徑搜尋由 `BattleAiStrategicPathfinder` 執行，控制器提供地圖通行條件、施工位置及行動執行。
- AI 進攻候選依計策、即時戰鬥、補給及工程／移動分組建立，再以既有最終分數、變異值與原始分數選擇並執行；同分保留候選加入順序。排序由 `BattleAiPlanner` 處理，可用 `--battle-ai-strategy-scoring-only` 驗證。
- AI 單次行動依序嘗試協同指令、攻城、緊急補給、生存、讓路、一般行動、堡壘推進及後備移動，第一項成功即停止；皆無法執行時才等待。此順序亦適用盟軍逐隊行動的既有等待流程。
- 城門開關改為玩家與 AI 共用的 `ToggleGate` action：一般戰隊必須實際站在未破壞的城門地面層 `L0` 才能切換。攻方 AI 已控制關閉的城門時會開門供地面主力進攻；不能隔牆、隔格或由攻城器開門。
- 守方 AI 的 `Gate Defense` 優先順序為：先反擊或回防攻方已佔的城門，其次關閉己方控制的開門；若攻方位於城門／相鄰外側格／該城門牆頂，或雲梯已提供相鄰牆頂入口，守方會把城門列為高優先移動與 Guard 目標。守門優先度同時估算衝車／可收尾戰隊到達攻門格的 A* 能量回合、城門現有耐久與所需破門攻擊回合，因此接近破門的城門會比單純鄰近敵軍優先。位於受威脅城門牆頂的守軍會先保留直接攻擊，沒有合法目標才 Guard 固守；城內隊伍則保留既有的合法攻擊與生存／掩體決策。守方只有在外側僅一支攻方、城門牆頂未被攻方控制、兩支以上一般戰隊在兩格內支援、門外有可踏出的空格，且沒有衝車／收尾戰隊可在短期破門時，才建立跨回合 `SortiePlan`：本回合開門、下個守方回合由守門隊真正走到城外格並攻擊指定孤立敵軍。出城隊兵力低於出發時 35%、低士氣、遭兩支相鄰攻方包圍、目標消失，或城門即將被破時，會優先穿過開門回到內城；支援守軍接手站上城門後關門。雙格城門在 `SortiePlan` 期間被視為同一座門，任一格建立的開門計畫都會保留整個門組，不能由另一格的普通關門邏輯提前關閉。計畫持續期間不會被一般關門邏輯立即取消。守方工兵位於內城時，不能因一般追敵或移動後攻擊評估而穿過已開城門到城外；只有明確的工程或 `SortiePlan` 任務才可另行授權出城。其餘狀況不主動開門。
- 關閉且未破壞的城門 `L0` 上若有守軍，正常單位立繪會被門樓前景遮住，只顯示低透明度的陣營陰影、名字牌與兵力條；陰影直接對齊該單位的邏輯城門格中心，不另行向內城偏移。一般可見性刷新亦不得重新顯示被遮蔽的原始 marker，確保同一名武將不會同時顯示為兩個人物。城門開啟或破壞後恢復正常立繪。此為純渲染規則，不改變城門控制、移動或攻擊合法性。
- 受門樓／前景遮擋的單位受傷時，會先暫時顯示正常受傷動畫；動畫完成並切回 idle 後才重建其 silhouette，避免以受傷 sprite 複製出永久動畫陰影。
- 武將在城門 `L0` 執行開門或關門時，會透過既有非模態、資料驅動的武將發言框顯示 persona 對應台詞；玩家與 AI 使用相同 `ToggleGate` executor，因此兩者皆可觸發。開門與關門事件不受一般同武將發言冷卻抑制，以確保守門／出城反擊的關鍵狀態變化能被看見。
- 戰場加入非模態的武將發言框：左上顯示武將肖像、姓名與台詞，4 秒後自動關閉，不會暫停玩家輸入或 AI。發言與指令選單的人像會優先依 campaign team 的 officer ID，讀取 `data/person/person_image_1..9.json` 對應的 portrait atlas；因此 gameplay battle 的繁中姓名（如周倉）亦可顯示正確頭像，舊 prototype 英文姓名對照保留作 fallback。`data/battle/officer_speeches.json` 只存觸發事件、persona、優先權與 locale key；實際繁中／英文台詞存於 `data/localization/21-battle-officer-speeches.locale.json`。目前可在開戰、進入森林／丘陵／橋／沼澤、一般攻擊、Charge、合擊、奪取防禦據點／糧車、摧毀有歸屬的敵方部隊或攻城器、兵力低於 35% 及撤退時觸發；同一武將有 20 秒冷卻（撤退例外），高優先事件可覆蓋低優先發言。persona 依現有戰鬥智略／戰鬥數值與既有武將定位推導，不改變任何戰鬥規則、AI 判斷或地圖資料。
- 戰鬥畫面以 locale 顯示勢力名稱：內部仍以 `Team A / Attacker`、`Team B / Defender` 供戰鬥規則與 AI 判斷；頂欄兩支勢力資訊固定以「攻方：君主名」與「守方：君主名」顯示，不使用 `【】` 包裝。行動方提示、HUD 與武將發言框同樣使用君主名（英文為 ruler name）。top bar 的戰況時間線格式為「`191 年 04 月｜本月戰日：4 / 10｜早晨｜回合：15`」：campaign 使用目前月已完成戰日加一，獨立測試戰場使用目前日期日數；兩者均以每月 `10` 戰日為上限。發言框順序為勢力名、武將名、台詞。
- `Unit Command` menu 的 action buttons 超過 `4` 個可見指令時，指令區會限制高度並啟用垂直捲動；title 與 unit info 保持固定顯示。
- `Unit Command` 的 unit info 只保留戰鬥相關資料：不顯示勢力、兵種與彈藥，但保留指令行；一般戰隊的兵力合併為「兵力：現役（傷兵）」一行，括號只顯示傷兵數。投石車、衝車、雲梯與補給車不顯示士氣。
- 游標位於 `Unit Command` 面板時，滑鼠滾輪事件會由面板攔截，不會縮放地圖；游標在地圖範圍時仍可用滾輪縮放。
- 點選有武將的一般戰隊時，`Unit Command` menu 會從既有角色肖像圖集裁切並顯示該武將肖像，以及目前戰鬥實際採用的 `Intelligence`／`Combat`／`Command` 屬性；`Command = 統率×45% + 戰鬥×35% + 武力×20%`，轉為受限於 `85%～125%` 的傷害倍率。繁中介面顯示中文姓名與「智略／戰鬥／指揮」，英文介面維持英文名稱；地圖名字牌會在切換語言時同步更新，無武將單位也會以本地化兵種名顯示（如投石車、衝車、工兵、糧車）。Worker、補給車、攻城器及沒有武將的單位不顯示肖像或屬性。
- 點選非目前 `Acting Side` 的單位時仍會顯示 unit info menu，但 action buttons 會隱藏，並在資訊中標示 `Command: Not Acting Side`，避免看起來像 command menu 無法彈出。
- Worker 被任何傷害來源消滅時，中央會顯示本地化的「勢力＋工兵隊被消滅」提示；可受攻擊的木橋因一般攻擊或火焰而耐久歸零、回復為 River 時，也會顯示包含座標的本地化木橋摧毀提示。兩者仍會同步寫入 Battle Log。
- battle team 具有 prototype `Morale` 屬性：
  - 一般戰鬥隊伍預設 `Morale 100`，Worker 預設 `Morale 80`。
  - 一般 battle team 的兵力分為 `Active Troops` 與 `Wounded Troops`：`Active` 會參與戰鬥與 HUD 總兵力，`Wounded` 暫時不能戰鬥但可被糧草車恢復。
  - 一般 battle team 的 marker HP bar 採三段顯示：綠色為 `Active Troops`、粉紅色為 `Wounded Troops`、黑色為 `Dead / Killed Troops`。
  - HP 傷害、HP 維修與士氣變化會以 battle piece 上方浮字呈現，所有這些增減浮字顯示 `4` 秒；士氣浮字與 HP 傷害浮字使用不同顏色，`Morale +N` / `士氣 +N` 偏藍，`Morale -N` / `士氣 -N` 偏琥珀，避免和紅色傷害數字混淆。
- 一般攻擊造成的有效傷害目前拆為約 `40% killed / 60% wounded`；fire damage 拆為約 `70% killed / 30% wounded`。Battle Log 會顯示 killed 與 wounded 數字。
- 一般戰隊的普通攻擊傷害以現役兵力為基礎：步兵／槍兵／騎兵約為現役兵力 `8%`、弓兵／弩兵為 `6.5%`、工兵為 `4%`；再套用攻守雙方指揮倍率、兵種相剋（有利 `120%`、不利 `85%`）、伏擊、士氣、補給與既有地形／守備修正。普通攻擊、合擊與 Guard 反擊單次最多造成守方現役兵力 `35%` 傷亡；Charge 最高 `45%`。因此 10 人殘隊即使先攻或有武將優勢，也不會保留滿編隊的固定傷害而一次消滅 100 人。
- 投石車的對部隊與結構傷害均會依本體 HP 比例縮放：`實際傷害 = 基礎傷害 × clamp(目前 HP / 最大 HP, 30%, 100%)`。因此滿血維持完整火力，受損後逐步變弱，最低仍保留 `30%` 的可操作火力；AI 的傷害與破門回合預估使用同一規則。
- 投石車對部隊基礎傷害為 `350`，對城門與其他結構維持 `700`；定位是遠程破壞與攻城壓力，而非以固定高傷害取代滿編部隊的反人員輸出。
- 所有車體（衝車、雲梯、投石車、糧車）依 HP 顯示三段狀態：`71%～100%` 完好、`41%～70%` 受損、`1%～40%` 嚴重受損；受損車體移動範圍 `-1`，嚴重受損 `-2`，最低保留 `1`。衝車對結構傷害依 HP 比例縮放且最低 `30%`；受損雲梯讓部隊登牆額外消耗 `1` 移動範圍，嚴重受損額外消耗 `2`；嚴重受損糧車的士氣補給、傷兵恢復與器械維修量為正常 `60%`，AI 評分使用相同縮放。這些效果固定可見，不使用隨機登牆失敗。
- **後續功能：戰前陷阱系統。** 現有場景的 `Trap` 結構維持為可阻路、可由工兵清除的地形；正式陷阱另由城市「防衛工程」或守城確認前準備，不能在戰場中無限臨時設置。每組建造成本暫定為 Wood `20`、Stone `10`、Gold `50` 與一名武將一個月；城市最多可準備 `1～3` 組，實際上限應與城防／防衛設施連結。進入真戰場時，守方在己方部署區選擇有限位置，攻方初始不可見；第一版僅提供「阻滯陷阱」：敵軍踏入後立即停止本次移動、失去剩餘移動範圍、騎兵不能 Charge、承受小幅士氣下降，陷阱公開並消耗。不採用隨機即死或高額直接傷害。未進入真戰場而採自動結算時，每組有效陷阱只在首個交戰回合套用一次固定攻方壓力（暫定攻方戰力 `-3%` 或等值首回合損失），其後消耗；戰報必須列出陷阱影響。攻方偵察／破壞與工兵清除可在後續迭代加入。
- 任一傷害來源（一般攻擊、Charge、反擊、火焰或其他戰場傷害）擊破帶武將的一般 battle team 時，該武將視為被俘；戰隊實際移除後，中央會顯示本地化的「勢力＋武將被俘」提示框，約 3 秒自動關閉。
  - `Ram`、`Ladder`、`Catapult`、`SupplyCart` 等攻城器／後勤車沒有 morale，UI 以 `-` 表示。
  - 糧草車 `SupplyCart` 可每回合一次使用後勤行動，`Recovery / Repair` 與 `Resupply Weapon` 共用同一個每回合次數。
  - AI 的 `SupplyCart` 與據點目標移動會先以完整合法 A* 路徑評估目標，再取本回合可沿路徑前進的最遠格；橋樑、深水、山地、阻擋單位與行動力都納入路徑。糧車紀錄會標明預定補給位置與完整路徑成本；據點計畫若完整路徑後仍為負分，AI 不會執行。
  - `Recovery / Repair`：對八方向 1 格內的同隊一般 battle team 恢復 `Morale +8`，上限仍為 `120`；若附近同隊 battle team 有 wounded，則每次最多恢復 `600` 名傷兵回到 `Active Troops`；若自己或八方向 1 格內同隊攻城器受損，則可維修 `HP +450`，不超過各自最大 HP。
  - `Building`／己方 `Fortress` 的休整：一般戰隊在己方回合結束時，若 Food 大於 `0`、仍駐守該格、格子未起火、八方向沒有敵軍，且該回合未移動或使用指令，最多可將 `150` 名 wounded troops 回復為 active troops。休整不復活 dead troops，並且弱於補給車的 `600` 傷兵恢復。
  - `Resupply Weapon`：對八方向 1 格內同隊 `Archer`、`Crossbow`、`Catapult` 補滿武器彈藥。
  - `Archer` 武器彈藥為 `6/6`、`Crossbow` 為 `4/4`、`Catapult` 為 `3/3`；普通攻擊、合擊中的遠程參與者，以及 `Strategy (Fire)` 各消耗 `1` 發。`Archer` / `Crossbow` / `Catapult` 彈藥為 `0` 時仍可使用 1 格 `Weak Close Attack`，傷害約為各自原攻擊的 `35%`，且不播放箭矢／石彈彈道；`Strategy (Fire)` 仍需要彈藥。
  - `Archer` / `Crossbow` 使用 `Strategy (Fire)` 時會播放攻擊動畫與箭矢彈道；`Catapult` 則播放投石車攻擊動畫與投石彈道，再於目標格點燃 fire。
  - 每個完整戰鬥時段（攻守雙方各完成一次行動）會扣除雙方當日 Gold／Food 消耗的四分之一；目前 prototype 以每日每 `100` active troops 消耗 `Food 5` 與 `Gold 1` 計算，整數餘數帶到後續時段，確保四個時段合計等於整日需求。若該日任何時段糧食不足，Food 歸零，並在 `Night -> Dawn` 換日結算時讓該隊一般 battle team `Morale -15`、每支流失 `10%` active troops；若整日沒有短缺但換日後剩餘糧食低於下一日需求，則 `Morale -6`。攻城器與補給車沒有 morale，也不套用兵員流失；但 Food 持續為 `0` 時，它們和一般戰隊一樣會在各自回合的 Energy 上限按零糧完整日數降為 `7`、`5`、`5`。第 3 日起為固定瀕餓作戰：移動範圍最多 `1` 格、一般攻擊／合擊／Charge 傷害為 `50%`；Food 回復後下一個己方回合回到 `10`。
  - 糧草車被摧毀時，同隊 Gold / Food 會額外損失 `25%`，同隊仍在場的一般 battle team 士氣會立刻降為目前值的 `50%`；糧草車主動撤退不觸發此懲罰。
  - 一般 battle team 若相鄰敵方 `SupplyCart`，command menu 會顯示 `Capture Cart`；成功後敵方 Gold / Food 損失 `25%` 並轉移給俘獲方，敵方仍在場的一般 battle team 士氣降為目前值的 `50%`，俘獲方一般 battle team `Morale +10`，且該糧草車會轉為俘獲方陣營並留在戰場，可由俘獲方後續控制與使用。
  - 一般 battle team 若同層 2 格內有敵方 officer / general 隊伍，command menu 會顯示 `Hire Officer`；點擊後會 highlight 所有可招降目標，玩家再點選要招降的目標。花費 Gold 可直接招降該隊伍並轉入己方，目前 prototype 先固定成本為 `100 Gold`。招降成功後會播放金色牽引線、目標格光環與 `招降成功` 浮字，招降方仍在場的一般 battle team `Morale +8`，被招降方仍在場的一般 battle team `Morale -8`。
  - Battle piece 在 `Forest` 地形可使用 prototype `Hide`，包含一般 battle team 與 `Ram` / `Ladder` / `Catapult` / `SupplyCart` 等攻城／後勤車；hidden 後己方仍可看見 marker，單位／車體本體使用暗綠半透明 hidden visual，name plate、HP bar、team arrow 與 `HIDE` 狀態 badge 保持正常清楚顯示，但不再額外顯示 hidden 狀態外圈 ring；敵方回合則完全看不到、不能選取，也不能以可見單位目標方式被 Union Attack / Duel / Strategy (Mess) / Hire Officer 指定。若敵方直接攻擊 hidden 單位所在的 `Forest` tile，或該 `Forest` tile 起火造成 fire damage，hidden 單位仍會像一般 battle team 一樣受傷並顯示傷害結果。hidden 一般 battle team 從森林發動一般 Attack 時會觸發一次 `Ambush`，傷害 `+25%` 並立刻解除 hidden；不套用於火計、反擊、Charge 或 Union Attack 的支援者。其他 hidden 指令維持不會自動解除 hidden，移動後離開 `Forest` 也會轉回非 hidden。
  - `Cavalry` 不可將移動目的地設在 `Forest`；可從其他地形繞行，若因既有佈署或存檔已在森林內，仍可正常移出森林。
  - `Cavalry` 可使用 prototype `Charge`：只支援 `L0` 四方向相鄰敵方 battle team，目標格不可是 `Forest`，且目標後方同方向一格必須在地圖內、不是 `Forest`、沒有任何 battle team，並可通行。執行時騎兵先對目標造成 `1,650` charge damage，再穿過目標格落到後方格；即使目標被擊破，騎兵仍會完成穿越。若目標是 `Spearman`，charge damage 降為 `900`，且騎兵會承受 `600` counter damage；反傷不會阻止穿越。使用 `Charge` 後，該騎兵本回合不能再使用 `Move` / `Attack` / `Union Attack`。
  - 一般 `Attack`、Guard 反擊與 `Union Attack` 已套用固定兵種克制；有利方傷害為基礎傷害的 `125%`：`Infantry → Spearman`、`Spearman → Cavalry`、`Cavalry → Archer / Crossbow`、`Archer / Crossbow → Infantry`。只作用於一般隊伍間的傷害，不作用於攻城器、建築／城門或單挑。`Charge` 對 Spearman 的既有 `900` 傷害與 `600` 反傷為獨立特殊規則，不再額外疊加此 25%。Battle Log 會標記觸發的克制。
  - `Farm` 內的騎兵不可使用 `Charge`，且 Charge 的目標格或穿越後落點也不可是 `Farm`；騎兵仍可正常進出農田與使用一般攻擊。
  - `Hill` 保持每格移動消耗 `2`；站在 Hill 的 `Archer`／`Crossbow` 普通攻擊距離 `+1`。此加成不套用於 `Catapult`、彈藥耗盡的 weak close attack 或 `Strategy (Fire)`；夜晚遠程距離減少仍會先套用。
  - `SupplyCart` 目前使用 `supplycar_idle_ne.png` / `supplycar_idle_sw.png` 專用 idle 動畫素材；`NE/NW` 為 `2x2` 四幀，`SW/SE` 為 `1x3` 三幀。
  - morale 已接入 prototype 士氣壓制：`Morale <= 30` 的一般 battle team 有移動懲罰，effective move range 會降低 `1`，但最少保留 `1`；`Mess` 狀態中的隊伍 effective move range 會被壓到 `1`。
  - `Morale <= 15` 的一般 battle team 在自己回合開始時有機率自動陷入 `Mess`；`Mess` 狀態中不能 Attack、Union Attack、Duel 或使用 Strategy，Worker 也不能 Bridge / Wood Fence，且自己回合開始會有 `5%` active troops 離隊。
  - `Mess` 狀態會在 battle marker 上長駐顯示 `MESS` 徽章與橙紅色警示外圈，直到狀態被 `Calm` 清除或回合倒數歸零。
- 一般部隊將領可使用 prototype `Duel / 單挑`：
  - 選取有將領的一般 battle team，若 2 格範圍內八方向有敵方將領隊伍，command menu 會顯示 `Duel`。
  - 單挑可跨 `L0` / `L2` 層，例如地面隊伍可挑戰牆頂隊伍，牆頂隊伍也可挑戰地面隊伍。
  - 點擊後可選擇相鄰 opponent；攻城器與 Worker 不可發起或接受單挑。
  - opponent 是否接受由 prototype battle score 判斷；差距過大時弱勢方可拒絕。
  - 單挑只比較 officer / general battle attribute，不套用兵種修正或 morale bonus；勝方 morale 增加，敗方將領被俘且該 battle team 離場，並在實際離場後顯示本地化的「勢力＋武將被俘」提示框約 3 秒；平手時雙方保留並各自小幅增加 morale。
- top bar 的 Team A / Team B 總兵力會隨部隊損兵更新；一般攻擊、合擊、牆頂投放攻擊與 fire damage 造成的 `TroopCount` loss 都會扣到對應陣營。
  - `Troops` 以 `active / wounded` 顯示一般戰鬥隊伍兵員，包含 Worker，但不包含攻城器 HP；active 會參與戰鬥，wounded 暫時不能戰鬥。
  - `Generals` 顯示目前仍在戰場上的一般部隊將領數量；`Worker` 與攻城器不算將領。
  - 任一方 `Generals` 變成 `0` 時 battle 立即結束；畫面中央會顯示本地化的戰鬥結果覆蓋層（戰鬥結束、勝方、敗方已無武將率領戰隊的原因），並停止 End turn / command 操作。雙方均無武將戰隊的平手、以及攻方固守所有防禦據點的勝利原因也使用相同 locale keys；勝方與敗方名稱會用既有的陣營名稱格式化，避免顯示內部 `Team A / Attacker`。
  - `Siege` 另行顯示目前仍在戰場上的攻城器數量；攻城器撤退或被摧毀時會扣除。
  - `Ram`、`Ladder`、`Catapult`、`SupplyCart` 不掛 officer name；name plate 與 log 直接顯示攻城器／後勤車名稱。
- 右下角新增 prototype `Battle Log` 面板：
  - 記錄 battle team 的 `Move`、`Attack`、`Hurt`、`Retreat`、`Strategy`、`Action` 與回合切換事件。
  - 每條紀錄的回合標籤以本地化的「攻方／守方」（英文為 `Attacker`／`Defender`）取代內部 `A`／`B` 代號，避免玩家把實作側別誤認為勢力或單位名稱。
  - 面板只顯示最新 80 條以維持可讀性，但「複製全部」會將本場自開戰至目前的完整 Battle Log 依時間正序放入系統剪貼簿，可直接貼到偵錯視窗、聊天室或文字檔；未 quick save 的紀錄仍會在關閉遊戲後消失。事件類別均使用 locale；武將名與兵種名也沿用戰場既有本地化資料（繁中如「夏侯淵／步兵」）。城戰 AI 的城門控制、破門、雲梯與出城反擊，以及移動、移動後攻擊原因、火計決策／執行、回合與 AI 控制／開局計畫事件皆使用繁中／英文 locale key；其他較少見的 prototype 事件敘述保留後續逐批整理。
  - battle team 受傷紀錄會顯示受擊隊伍、傷害數字，以及造成傷害的攻擊隊伍；fire damage 則標記為 fire 來源。
- log 可切換 `All` 或 `Self`；`Self` 目前依當前 acting side 顯示該隊伍相關紀錄。
- 面板採用 gameplay floating log 風格，支援拖曳移動、最小化／還原，以及右下角 resize grip 調整大小。
- Gameplay 大地圖的浮動「軍報記錄」複製按鈕會依目前篩選寫入系統剪貼簿：選 `本勢力` 時只複製本勢力相關日誌，選 `全部` 時複製完整時間順序日誌；按鈕會分別顯示「複製本勢力」或「複製全部」，完成後顯示「已複製」。
- Battle UI 已接入 `LocalizationService`，會跟隨 options language 顯示繁中或英文；目前涵蓋 top bar、battle log panel chrome、command menu、unit menu info、Tile Info/Selected Piece 面板，以及地形／建物／天候／時段／風向／指令狀態等可見 UI 文案。Tile Info/Selected Piece 是 debug 用資訊面板，已改為 scrollable text，方便檢查較長的格子與單位狀態。Top bar 保留 battle-only `Option` 與 `偵錯 / Debug` 入口。由 gameplay 進入 campaign battle 時，top bar 會顯示實際攻守勢力、目標城市戰役名稱、campaign 日期、各方戰場上已部署兵力及 campaign 金糧，而不是 prototype 固定的曹操／董卓、鄴與預設資源；內城、預備與尚未抵達的增援不列入戰場兵力。Option popup 內可執行 battle quick save/load、切換語言、切換 BGM/SFX、調整 BGM/SFX volume，並透過 `OptionSettingsStore` 儲存設定；音訊設定與主遊戲共用同一份 options 存檔。Battle Log 的逐條事件敘述仍保留 prototype 文字，待後續整理成 log locale keys。
- Command menu 只顯示目前可實際執行的 action；若 Move / Attack / Strategy / Charge / Hide / Capture Cart / Hire Officer / Supply / Worker action 等沒有合法目標或條件不足，就不在 action list 佔位顯示 disabled button。
- Command menu 開啟時維持在 Battle Log 之上，因此兩個可拖曳面板重疊時，指令按鈕仍可正常點擊；它仍低於 battle option 與 battle finished overlay。
- 牆頂單位可使用 prototype 專用攻擊：
  - `Drop Stone`：對城牆面向正前方的 `L0` 敵方部隊造成 `1,200` 傷害；`NorthEast` 為 `(x, y+1, L0)`，`NorthWest` 為 `(x+1, y, L0)`。
  - `Pour Oil`：對同一個 facing-driven 目標格的敵方部隊造成 `1,000` 傷害。
  - 兩者只在單位位於可行走的城牆／城門／塔樓 `L2` 時顯示；可直接投向正前方空格，只有該格有敵軍時才結算傷害。
  - 每支部隊預設有 `Drop Stone x3`、`Pour Oil x2`；次數會顯示在按鈕上，並可在 Inspector 調整。
  - `Drop Stone` 會顯示由牆頂落向目標的石塊與落點衝擊效果，並沿用一般受擊動畫。
  - `Pour Oil` 會顯示由牆頂傾倒的熱油流與落點濺射效果，並沿用一般受擊動畫。
  - 兩種牆頂投放攻擊均不播放一般武器攻擊動畫；兩者的範圍傷害與狀態效果，留待後續規則模組處理。
- battle scenario 現在可定義 `TimeOfDay`、`Weather`、`WindDirection` 與 `WindPower`：
  - top bar 會以按鈕顯示目前戰場時段、天氣、風向與風力；一般遊戲中按鈕不可手動改變環境，游標提示會顯示已預先決定的下一時段之時段／天氣／風向／風力。只有在 Inspector 開啟 `Enable Environment Debug Controls` 時，才可點擊循環切換 prototype runtime 狀態。
  - 攻守雙方完成一輪後自動依 `Dawn -> Morning -> Afternoon -> Night -> Dawn` 推進；同一時段內雙方使用完全相同的環境。天氣只在 `Night -> Dawn` 換日時變化：晴天只會維持或轉陰，陰天可轉晴／維持／轉雨，雨天只會維持或轉陰。
  - 風向與風力每個時段更新一次；風向有 `60%` 維持、其餘只向相鄰方向轉一級，不會直接反轉。風力只會在 `Calm <-> Breeze <-> Strong` 相鄰級別間變化，晴天偏向維持／減弱，雨天提高增強機率。
  - 每場新戰鬥建立獨立 environment seed；下一時段結果由 seed 與 environment step 可重現地產生，quick save/load 會保存兩者以及時段補給餘數，避免讀檔後重抽環境。
  - `Dawn / Morning / Afternoon / Night` 先作為輕量全域戰鬥條件；目前 `Night` 會令弓兵／弩兵／投石車有效攻擊射程 -1，但最少保留 1 格。
  - 時段會以戰場 overlay 呈現：`Dawn` 偏淡橙、`Morning` 微暖、`Afternoon` 偏金色、`Night` 偏深藍；切換時段時會用短 tween 過渡，且不遮住 top bar、tile info、command menu 或 battle log。
  - 天氣會以第二層戰場 overlay 呈現：`Sunny` 透明，`Cloudy` 套用灰藍 tint，`Rain` 套用更深灰藍 tint 並顯示斜向雨線；weather overlay 疊在 time overlay 上方、UI panel 下方，不攔截滑鼠。
  - `Tile Info` 不再重複顯示 scenario、weather、wind、time 等全域戰場狀態，只保留格子、地形、結構、部署與單位資訊。
  - `Strategy` 的第一個落地版本為 fire tactic：目前由弓兵／弩兵／投石車使用，選擇 `L0` 目標格後建立 fire；選擇火計目標時，游標指向合法目標會以另一種高亮預覽按目前風向、風力與地形排序後最可能延燒的格子。
  - 一般 battle team 可使用 prototype `Strategy (Mess / Calm)`：對同層 `3` 格 Chebyshev 範圍內敵方一般 battle team 可施加 `Mess`，成功後目標 `Mess 2 turns` 並 `Morale -12`；對同隊已 `Mess` 的一般 battle team 可使用 `Calm`，解除 `Mess` 並 `Morale +15`。
  - Team A / Team B 各自有 `Strategy Plans 6/6` 限制；`Strategy (Fire)`、`Strategy (Mess)`、`Strategy (Calm)` 每次成功進入施放流程消耗 `1` 點，Mess 失敗也算已消耗計策。
  - 同一 battle team 每個己方行動回合只能使用一次 Strategy；用過後直到下一次己方回合前不可再次使用。
  - `Mess` 成功率會依施術者與目標 officer battle attribute、目標 morale 與低士氣狀態調整；第一版不允許混亂部隊攻擊友軍，以避免隨機失控造成過強負回饋。
- fire 會在 battle piece 完成移動、進入已燃燒的 `L0` 格時立刻結算一次火傷；留在火場內的單位只在攻守雙方完成該完整時段後再結算一次火傷、持續時間與延燒，不會每個單方 `End Turn` 重複結算。火勢依 `WindDirection`、鄰格方向與地形權重擴散；風向提供偏好，但不再只沿單一直線延燒。每個火源每時段最多擴散至 `2` 個新火格，新火格要到下一時段才可繼續擴散。
  - 帶武將的一般 battle team 在自身格或同層八方向 `1` 格內有 fire 時，Strategy 會切換為 `Extinguish`；每次消耗 `3` 行動力且本回合不能再使用 Strategy，不消耗 Strategy Plan。成功率依武將 intelligence、天候與火場地形決定；成功會移除該格 fire，失敗則火勢保留，兩者皆顯示本地化浮字與 Battle Log。AI 同樣可使用，但只會在火場威脅己方 battle piece 或己方 Fortress 時加入決策池；糧車、投石車、衝車、雲梯與 Worker 均不可滅火。
  - `WindPower` 會影響 fire spread speed：`Calm` 只允許森林／草地／木柵欄慢速帶火，每 3 個 burn tick 最多擴 1 格；`Strong` 會增加擴散格數並縮短 spread interval。
  - 森林與草地會燒得較久且擴散較快；道路、橋與庭院擴散較慢；護城河、城牆與牆頂不會成為 fire spread 目標。
  - fire visual 的 depth band 會高於 battle team，避免火焰被單位 sprite 蓋住。
  - `Sunny / Cloudy / Rain` 會分別影響 fire 的持續回合與每回合傷害；`Rain` 會明顯抑制 fire spread。

### 10.5 建議落地順序

1. 將目前固定的 `BuildSiegeAssaultLayout()` 抽為第一份 `SiegeScenarioDefinition`。
2. 建立不含城牆結構的 `FieldScenarioDefinition`，驗證同一個 `BattleScene` 可載入野戰。
3. 新增 `Moat`、`Bridge` 地形與 A* 可通行／移動成本規則。
4. 將城門、牆頂與 silhouette 的視覺遮擋改為資料驅動的前景遮罩設定。
5. 為野戰、一般攻城與護城河攻城各建立最少一張測試地圖，覆蓋移動、攻擊、部署與勝敗條件。

### 10.6 已實作的基線

- `BattleSceneController` 已提供 Inspector `Scenario Type`：
  - `SiegeAssault`
  - `FieldBattle`
  - `MoatSiegeBattle`
- 三種 scenario 目前共用同一個 `BattleScene`、HUD、單位 marker、移動與 A*。
- `FieldBattle` 會建立不含城牆／城門的道路、森林、障礙物與雙方部署區。
  - 野戰不部署 `Ram` 或 `Ladder`；兩者僅保留給攻城／護城河攻城情境。
  - 目前野戰仍以程序式地形為主，但會額外疊加 scene `ObjectLayer` 內的 `Building` 圖塊，讓共用 `BattleScene` 的測試建築可直接出現在野戰模式。
- 戰鬥選單保留洛陽、漢中野戰，並新增鄴、晉陽、下邳、建業、襄陽、江陵六張地區野戰；各 `FIELD_<CITY>` 都載入自己的 `scenes/battle/field/FieldBattle<City>.tscn`，繼承共用戰鬥 UI，並以 `UseEditorAuthoredLayout` 讀取可在 Godot 直接編輯的 `GroundLayer`、`ObjectLayer` 與 `OverlayLayer`。
- 新增野戰時須遵循 `docs/FIELD_BATTLE_DESIGN_RULES_ZH.md`：先定義核心行軍問題、前線與縱深，再配置堡壘、地形及部署；未來四張野戰沿用該文件的檢查表。
- `FieldBattle` 的 editor preview 必須隱藏繼承自共用攻城 scene 的 `CastleLayer`，避免父 scene 的城牆資料在編輯器殘留顯示；野戰場景的 WYSIWYG 預覽應與 runtime 地圖一致。
- 所有戰鬥場景共用 `BattleSceneController` 的相機縮放：滑鼠滾輪上為放大、下為縮小，`Camera2D.Zoom` 限制在 `0.75..1.35`（`0.75` 最近、`1.35` 最遠）；每次縮放後會重新夾住地圖位置，避免露出地圖外部。游標位於頂欄、格子資訊、戰鬥紀錄、`Unit Command` 或其他 UI 控制項時，滾輪不會觸發戰場縮放。
- 新城市野戰應從 `scenes/battle/field/FieldBattleTemplate.tscn` 複製，建立對應的 `data/scenarios/battle/field_<city>.tres`；地圖視覺仍在 TileMap，runtime 規則、A* 與 AI 則由轉換後的 `BattleMapData` 使用。
  - `FieldBattleLuoyang.tscn` 以洛陽盆地的縮尺地形作為第一個城市野戰範例：北方以連續邙山山脊與疏密相間的山腳森林界定戰場，中央保留洛水河谷、兩岸濕地／岸地與穿越河谷的渡口道路；渡口北岸有兩座聚落建築，南方道路旁有兩座農舍與開闊農地。渡口三格寬的主線使用「官道」，山腳與農地支線使用「磨損道路」。`RiverEffectLayer` 只覆蓋洛水深水河格，沿用既有 `moat_water.gdshader` 呈現流動水光，渡口、淺水與河岸過渡保持靜態。場景使用既有 floor、building、tree、rock、forest、wood、hill、mountain 與 farm tiles。投石車初始部署由洛陽專屬 Scenario Data 設為南岸可通行格 `(14,17)`，避免共用預設 `(14,15)` 落在河面。
  - `FieldBattleHanzhong.tscn` 以漢中盆地為第二個城市野戰範例：北側秦嶺與南側大巴山的山林夾住中央漢水，河道在戰場內蜿蜒；單格中央官道直接接到 `bridge_01.png` 第二列的雙格石橋 `(12,11)`、`(12,12)`，橫越河段後連接南側平壩道路，南岸配置農地與聚落。橋前南北主線使用「官道」，平壩與聚落支線使用「磨損道路」；西側另有三格寬的淺灘 `(2..4,10..11)`，可通行但每格消耗 `2` 點移動力，形成較慢的側翼／伏擊路線。兩座堡壘後撤至北岸山前縱深 `(9,5)`、`(16,5)`，分別由守軍出生點 `(10,6)`、`(14,6)` 掩護；攻方必須先通過主橋或淺灘、再深入北岸防區才可同時奪取，不能把渡河本身當成直接勝利。兩個石橋格各自保留可通行、可受攻擊的 `Bridge` 地形、耐久度與水面底圖；`RiverEffectLayer` 只覆蓋深水河格，沿用既有 `moat_water.gdshader` 呈現流動水光，並置於橋物件下方；場景僅使用既有 floor、building、forest、swamp、hill、mountain、wood、farm、rock 與 bridge tiles；所有部署皆由 `field_hanzhong.tres` 定義。
  - 六張新增地區野戰均為 25×25，且只使用既有 floor／forest／swamp／hill／mountain／farm／bridge 與河岸物件圖集；它們刻意有不同的行軍問題：鄴是沒有河橋阻隔的開闊農田會戰，中央作物會抑制騎兵 Charge、兩翼草地可包抄；雙格可通行乾溪是中央低窪減速帶，守軍直接駐守北側堡壘 `(10,4)`、`(14,5)`，攻方必須突破後再分兵奪堡。晉陽以雙格汾河、兩格主橋與西側淺灘構成狹河谷搶橋；下邳的兩條水道把戰場分成數個陸塊，兩處小橋與堤路決定支援路線；建業將長江放在不可跨的西側邊界，東側以丘陵、森林與山地壓縮行軍；襄陽以雙格漢水、雙格橋頭和北側丘陵讓弓弩部隊控制渡口；江陵不放橋梁或深水主河，而以蘆葦沼澤、淺水渠與兩條堤路形成慢速濕地伏擊戰。各場景另有 `field_<city>.tres` 保存天候、時段與日後可獨立調整的部署資料；`RiverEffectLayer` 只由該場景的深水格生成，不能沿用其他場景的水面資料。
- 晉陽與襄陽野戰在相同「單河、單橋」基礎上刻意採取相反地貌：晉陽是單條雙格汾河及唯一雙格主橋，南北兩岸的左右側各有多格厚山體、內側接可通行丘陵，中央河谷和橋頭才容得下主力推進；橋北出口的 `(10,8)`、`(12,8)` 是左右兩座小型建築，圍繞主路據點 `(11,8)` 形成步兵防線。晉陽另以大面積林緣樹群描出兩側山腳、在南岸農地形成兩組補給農莊，並以船筏與河道物件加強汾河寬度，使峽谷在縮小檢視時仍清晰可辨。襄陽則以單條雙格漢水及唯一雙格主橋形成橋頭正面攻防，北岸為大面積、可通行的丘陵弓弩陣地，最北端山脊只作背景與側翼界線，沒有大片濕地。兩圖的初始部隊改為緊湊的橋頭／谷口兵團，而非橫跨地圖的兩排；指揮與工人留在後方丘陵支援；所有野戰的一般戰鬥單位與 Worker 可直接出生於 Building／Fortress 格，表現駐守與據點防禦，攻城車與補給車則不會出生於建築格。船筏、木樁與礁石只放在深水河格，農地與森林邊緣則加入農事及林緣物件；這些分層地物只加強辨識度，不改變底層地形、移動、A* 或 AI 規則。
- 下邳兩處橋梁各使用兩格 bridge tile；依實際視覺方向，左側／南側 `(7,17)`、`(8,17)` 的兩格在 TileMap alternative tile 寫入 `Flip H`，右側／東側 `(17,10)`、`(17,11)` 的兩格則保留 `bridge_01.png` 原圖方向。runtime 讀取與 rebuild 會保留各橋格的水平鏡像，不改變橋梁的地形、耐久、移動或 A* 規則。
- 下邳補強為水網縱深戰：西南水道的 `(6..9,21..22)` 是較寬、但消耗移動力的淺水側路，提供不經橋梁的代價性包抄；北側水網後方以穀倉聚落建築 `(13,8)`、`(15,8)` 作步兵支點，兩座堡壘 `(16,3)`、`(20,6)` 分守不同堤路出口，讓攻方過河後仍須選擇深入方向。船筏、木樁、河岸物件只放在深水格，農具只用於聚落辨識；這些裝飾均為 visual-only，不改變底層地形、移動、A* 或 AI。
- 建業重構為石頭城、鍾山與長江防線：西側長江保持不可跨越，沿江低地以 wet grass／mud 表現濕地行軍代價但不形成淺灘；江岸石頭城堡壘 `(4,5)` 與建築 `(3,6)`、`(5,6)` 控制沿江支路，鍾山外圈以連續山體、內側兩團較密森林與階梯狀小丘壓縮東側行軍，驛站堡壘 `(16,7)` 與聚落 `(13,8)`、`(15,8)` 形成第二道防線。深水以不均勻的新船 `(0,2)`、礁石 `(1,2)`、船筏與木樁表現航道及岩岸；石頭城、濕地岸線、鍾山山腳與南側農莊分別加入林緣或農事 visual-only 裝飾。建業不加入橋梁或淺灘，底層移動、A* 與 AI 規則維持不變。
- 江陵補強為雙堤路與蘆葦沼澤伏擊戰：兩條橫向淺水渠不設深水或石橋，西、東堤路北端的濕地寨堡 `(5,3)`、`(15,3)` 位於兩條水渠與中央泥沼之後，守軍可出生於堡壘與相鄰建築 `(6,3)`、`(14,3)`，兩座寨堡後方另有堤上補給聚落。攻方必須跨水、穿越泥地縱深後才可奪取。淺水渠以不均勻分布的木樁、小舟及水面物件辨識；三片泥沼邊緣加密蘆葦感林緣、竹叢、倒木與樹樁，農具集中在南側高地農莊。這些物件均為 visual-only，不改變堤路、淺水、泥地、A* 或 AI。
- `SiegeAssault` 與 `MoatSiegeBattle` 會各部署一名攻方與守方 `Worker`：使用 `worker_idle_ne.png`／`worker_idle_se.png` 的四格 idle animation，具備低近戰與移動能力。
  - Worker 移動時使用 `worker_move_ne.png`／`worker_move_se.png` 的三格 walk animation；NW／SW 以對應方向的水平翻轉顯示。
  - 選取 Worker 後顯示專用的 `Bridge` 與 `Wood Fence` actions，不顯示 `Strategy`；每個 action 只會標示四向相鄰的有效施工格，並使用綠色菱形 highlight。
  - `Bridge` 可在 MoatSiegeBattle 的護城河上建橋，或修復受損橋面。半 HP 的施工中橋面會另外保存 `IsBridgeUnderConstruction`，攻守雙方均不可通行，必須由 Worker 修到滿血才完成。
- Worker 可在 `MoatSiegeBattle` 的相鄰 `Moat` 格建造橋、修復受損橋面、修復受損城門及移除 `Trap`；橋梁需兩次 `Work` 才會完成，第一次為半 HP 的施工中橋面且不可通行，第二次回滿 HP 後才可通行。
  - `FieldBattle` 的 Worker 亦可在相鄰深水 `River` 格架設木橋；每格需兩次 `Work`，完成後供一般 battle team 與 Worker 通行，但 `Catapult`、`SupplyCart`、`Ram`、`Ladder` 等攻城器不可通過。雙格河道須依序完成兩格，單名 Worker 最少需四次施工才能跨河；木橋被摧毀時回復為 `River`，可再次施工，且 quick save/load 會保存其狀態。
  - 已完成的石橋／木橋受損後，只要 HP 仍高於 `0`，一般 battle team 與 Worker 仍可通行；HP 不高於最大值 `50%` 時，每個嚴重受損橋格消耗 `3` 行動力及 `3` 格移動格數，可達範圍、A*、移動預覽、實際扣除與 AI 路徑均使用相同成本，且所有攻城器與糧車不可通過。石橋 HP 高於 `50%` 時攻城器與糧車可通行；木橋無論 HP 多高都只供一般 battle team 與 Worker 通行。HP 歸零後攻守雙方皆不可通行。
  - Infantry、Spearman、Guard 可對四向相鄰、已完成但受損的橋使用 `Repair Bridge`：每次恢復 `150 HP`、消耗 `5` 行動力並視為本回合已攻擊；不限制附近是否有敵軍。這些兵種不能續建施工中橋面，也不能在橋毀後新建或重建；Worker 仍每次恢復 `450 HP`，並獨佔建橋／重建能力。
  - AI 的 Infantry、Spearman、Guard 使用與玩家相同的 `Work` action intent 與合法性規則；相鄰受損橋會依低耐久危急度、修復後是否跨越 `50%` 重損門檻、附近友軍數量及武將 Intelligence 計分，再與攻擊、移動、Worker 工程及據點候選共同排序，不設固定修橋優先。
  - `Wood Fence` 會合併安裝與拆除：點選無單位、無結構的乾地會安裝木柵欄；點選相鄰木柵欄則拆除。Worker 新建木柵欄時會隨機套用水平翻轉，避免連續柵欄視覺過於單一。
  - 木柵欄有 `600 HP`，所有戰鬥單位可依其結構傷害攻擊；HP 歸零後會立即移除木柵欄視覺並恢復通行。
  - 橋梁有獨立 HP，所有戰鬥單位可依其結構傷害攻擊橋面；HP 歸零時橋面會移除，攻城護城河橋還原為阻擋移動的 `Moat`，野戰木橋則還原為 `River`。施工、修復、破壞完成後立即更新 `MoatLayer`、`ObjectLayer` 與通行規則。
  - 施工時播放 `worker_work.png` 的工作動畫，Worker 會面向目標格；上排為 NE、下排為 SE，各為四格；NW／SW 以對應排的水平翻轉顯示。
  - Worker 受擊時使用 `worker_hurt_ne.png`／`worker_hurt_se.png` 的兩排、每排三格動畫；NW／SW 以水平翻轉顯示。
  - Worker 攻擊時使用 `worker_attack_ne.png`／`worker_attack_se.png` 的兩排、每排三格動畫；NW／SW 以水平翻轉顯示。
- `MoatSiegeBattle` 會在攻城 prototype 的接近路線加入：
  - 不可直接通行的 `Moat`
  - 位於中央接近路線、可通行的 `Bridge`
- `assets/battle/floor/floor.png` 是共用 floor atlas；第一列依序為 grass、road、courtyard、wall walk、forest、river（Moat）、river2（River）與 swamp；第二列依序為 coast、wet grass、mud、pebble、shallow water、worn road、official road、dry river bed。shallow water 是可涉渡淺灘，可通行但每格移動消耗為 `2`。wet grass 依 Grass 規則、mud 依 Swamp 規則、pebble／worn road／official road／dry river bed 依 Road 規則。乾河床預留給宛、襄陽、涼州等野戰場景；River 不可通行，Swamp 可通行但移動消耗為 2，Coast 是可通行岸地；只有 river（Moat）可套用攻城橋樑規則。橋格使用 `assets/battle/object/object_01.png` 的第四格 bridge tile，繪製於 `ObjectLayer`。
- `MoatLayer` 會額外套用輕量水流 shader，對 river tile 做緩慢 UV 位移與微弱明暗起伏；此效果僅為場景表現，不改變 `BattleMapData`、橋樑施工/破壞或任何移動／A* 規則。
- `assets/battle/object/river_object_01.png` 為 `512x384` 的 `4x3` atlas：前兩列保留既有八種船、輕舟、棧橋、木棧台、蘆葦蓮葉、礁石、水面擾動與木筏物件；第三列只登錄新增的兩格：`(0,2)` 為船、`(1,2)` 為礁石。共用 Object TileSet 以 source 9 登錄。野戰場景將其放在獨立的 `RiverObjectLayer`，因此只作河道視覺裝飾，不會改變水域、橋格、移動、A* 或 AI 規則。
- `assets/battle/object/farm_object_01.png` 提供草垛、稻草人、收穫木車、穀袋、蔬果籃與其他農事擺設；共用 Object TileSet 以 source 10 登錄。野戰場景將其放在獨立的 `FarmObjectLayer`（z=6，高於農田所在的 `ObjectLayer` z=5），只作農地視覺裝飾，並避開道路、建築、作物與部署格，不改變地形、移動、A* 或 AI 規則。
- `assets/battle/object/forest_object_01.png` 提供倒木、樹樁、高樹、灌木、枯木、苔石、竹叢與果實灌木；共用 Object TileSet 以 source 11 登錄。野戰場景將其放在獨立的 `ForestEdgeObjectLayer`，配置於既有森林外緣，只作視覺裝飾，不改變森林地形、車輛可否停留、騎兵森林限制、移動、A* 或 AI 規則。
- `MoatSiegeBattle` 現在應以 scene 的 `MoatLayer` 承載護城河資料；`GroundLayer` / `ObjectLayer` 繼續承載道路、庭院與橋面，不再把 moat/bridge/road/courtyard 座標硬寫進 `.tres`。
- `TileMap -> BattleMapData` 轉換時，只有 `ScenarioType == MoatSiegeBattle` 可以讀入 `MoatLayer`；`SiegeAssault` / `FieldBattle` 即使共用同一份 scene、且 scene 內保留了 moat tiles，也不能讓隱藏的 moat data 繼續阻擋移動、攻城車或 A*。
- `ObjectLayer` 內的 bridge tile 在 `MoatSiegeBattle` 應讀成 `Bridge` 地形；同一份 scene 在 `SiegeAssault` 模式下，這些格應回填為 `Road`，避免接近路線中斷成草地。
- `assets/battle/object/object_01.png` 的第 5 格（atlas 索引 `4`）為 `WoodenFence`；`ObjectLayer` 讀取該圖塊時應建立可阻擋移動、可由 Worker 移除的木柵欄。
- `assets/battle/object/building_01.png` 是 `ObjectLayer` 的 building atlas source，規格為 `1 row x 3 frame`、每格 `128x128`；三個 frame 都讀成可駐守的 `Building` 結構，runtime rebuild / battle quick save/load 需保留選到的 building frame。
- `assets/battle/object/fortress_01.png` 是 `ObjectLayer` source ID `12` 的防禦堡壘 atlas，規格為 `1 row x 3 frame`、每格 `128x128`，只登錄前兩格。堡壘沿用 `Building` 的可駐守、20% 直接傷害減免及攻城器禁止進入規則；初始歸守方，runtime 額外顯示藍旗。野戰堡壘本體會保留在 editor 原有的 `ObjectLayer`，與相鄰森林一起使用原始等角深度排序；只有可變的歸屬旗標放入 runtime depth layer，避免重繪堡壘後跨圖層壓住森林。任何一般戰鬥單位抵達堡壘格後，堡壘即改歸該隊，攻方為紅旗、守方為藍旗；旗幟不會在移動動畫尚未抵達前提早切換。歸屬與選用 frame 會被 battle quick save/load 保存。堡壘是縱深防線與反擊目標，不得貼近橋頭、渡口等前線突破格；應位於渡河／過隘之後的丘陵、道路分岔或防區內，讓攻方必須先突破前線、再深入才能爭奪勝利目標。晉陽以橋北主路控制點 `(11,8)` 配合東側山麓側防點 `(15,6)`；襄陽則有四座堡壘：西側丘陵 `(4,4)`、東側丘陵 `(19,4)`、北側預備線 `(10,5)` 與東側橋頭 `(14,8)`。襄陽攻方可選擇殲滅守軍，或在守方回合結束前同時佔領所有堡壘取勝。
- 野戰勝利條件為：任一方沒有仍在場的帶 officer 一般 `Battle Team`（`Worker`、無 officer 的一般單位、`Ram`／`Ladder`／`Catapult`／`SupplyCart` 均不計入）即敗北；因此只剩車輛不能繼續戰鬥。此外，攻方只要所有防禦堡壘均為攻方歸屬，並在守方回合結束後仍保持該狀態，即以堡壘控制獲勝。此時點讓守方獲得完整一回合反奪堡壘的機會；守方沒有對稱的堡壘反佔勝利，仍以擊潰或逼退攻方取勝。
- `assets/battle/object/forest_01.png` 是 `ObjectLayer` source ID `2` 的 forest atlas，規格為 `2 rows x 4 frame`、每格 `128x128`；八個 frame 都讀成 `Forest` 地形並保留選到的變體，供 WYSIWYG 場景編輯與 runtime rebuild / battle quick save/load 使用。
- `assets/battle/object/wood_01.png` 是 `ObjectLayer` source ID `6` 的第二組 forest atlas，規格為 `2 rows x 4 frame`、每格 `128x128`；規則與 `forest_01.png` 相同，但 runtime rebuild / battle quick save/load 會額外保留圖集來源，避免將 wood 變體換回第一組森林圖。
- `assets/battle/object/swamp_01.png` 是 `ObjectLayer` source ID `3` 的 swamp atlas，規格為 `2 rows x 4 frame`、每格 `128x128`；八個 frame 都讀成 `Swamp` 地形並保留選到的變體，移動消耗仍為 2，供 WYSIWYG 場景編輯與 runtime rebuild / battle quick save/load 使用。
- `assets/battle/object/hill_01.png` 是 `ObjectLayer` source ID `4` 的 hill atlas，規格為 `2 rows x 4 frame`、每格 `128x128`；八個 frame 都讀成可通行的 `Hill` 地形，移動消耗為 2，供 WYSIWYG 場景編輯與 runtime rebuild / battle quick save/load 使用。
- `assets/battle/object/mountain_01.png` 是 `ObjectLayer` source ID `5` 的 mountain atlas，規格為 `2 rows x 4 frame`、每格 `128x128`；八個 frame 都讀成不可通行、不可起火的 `Mountain` 地形，供 WYSIWYG 場景編輯與 runtime rebuild / battle quick save/load 使用。
- `assets/battle/object/farm_01.png` 是 `ObjectLayer` source ID `7` 的 farm atlas，規格為 `3 rows x 4 frame`、每格 `128x128`；十二個 frame 都讀成可通行、移動消耗為 1 的 `Farm` 地形，不提供建築防禦或森林 Hide，供 WYSIWYG 場景編輯與 runtime rebuild / battle quick save/load 使用。
- `Building` 格只可容納一般人類 battle team，攻城梯、衝車、投石車與補給車等攻城器不可進入；駐守時承受的直接傷害降低 `20%`；火焰傷害不受減免，且建築格正在燃燒時防禦加成暫時失效。騎兵不可對建築格發動或穿越 Charge，格子資訊會顯示建築防禦狀態。
- 一般 `Building` runtime 會從固定 `ObjectLayer` 提升至與單位共用的 `BattleDepthLayer`，以 `grid.X + grid.Y` 排序：位於建築後方的單位會被遮住，位於前方或同格駐守的單位會顯示在建築前。野戰 `source 12` 防禦堡壘例外，保留其 editor 的 `ObjectLayer` tile 以維持與森林等靜態物件的原始深度關係。可移動／施工及選取格高亮與一般 Building 在同一深度帶，但排序在建築之後、單位之前；因此合法移動至或直接點選防禦據點時，菱形 grid 仍清楚可見。
- `BattleScene.tscn` 的 `ObjectLayer` 在 `(6, 12)` 放置 `building_01` frame 0，作為戰場內可直接測試的建築防禦據點。
- runtime 需額外保留 bridge 的 visual flag，讓 `MoatLayer` 的河水底圖與 `ObjectLayer` 的橋面 sprite 可以同時存在，不會因 terrain 正規化而把橋面吃掉。
- 若橋面或木柵欄在 editor 內使用了 `Flip H`，runtime 也必須保留該 object tile 的 `alternativeTile` 水平翻轉設定，否則 `NW` scene 進入遊戲後橋面方向或柵欄變化會跑掉。
- 讀取 `Use Editor Authored Layout` 的 scene 時，應先讀取原始 `TileMapLayer` 內容，再重建 shared tileset 與 runtime 視覺；不能在讀取前先重新指定 layer tileset，否則 bridge 之類的 editor-authored flip 資訊可能會遺失。
- 目前 `NorthWest` 戰場的 bridge visual 應預設跟隨 `DefaultStructureFacing = NorthWest` 套用水平翻轉，避免即使 editor flip 資訊遺失，遊戲內橋面方向仍與 `NW` 場景相反。
- `NE` / `NW` 戰場的「城內地面格」判定不應靠掃描牆線方向推測，應直接使用 runtime `BattleMapData` 的 `Terrain == Courtyard` 作為內城地面判定；這樣可同時避免 `NW` 關門守軍退城誤判，也不會讓 `SiegeAssault` 的攻城車在外城草地／道路被錯誤當成城內而無法移動。
- battle prototype top bar 具備 battle-only `Save` / `Load`：存到 `user://saves/battle_quicksave.json`，讀回同一個 battle scene 的戰鬥狀態。Version 2 保存 scenario type、turn、time/weather/wind、environment seed／step、時段補給整數餘數、Gold/Food、strategy plan、可變地圖 cell、存活單位位置與兵力/HP/士氣/彈藥/hidden 狀態、牆頂攻擊剩餘次數、fire state 與 battle log；Load 時會重用 scene 既有 battle piece marker 並更新位置／陣營／狀態，避免重複建立單位。舊版 battle quick save 不作轉換，可直接刪除或由新存檔覆蓋；尚未併入大地圖 `WorldState` slot save/load。
- `Battle / 戰鬥` 入口目前已支援 5 個模式選項：
  - `FieldBattle`
  - `NE SiegeAssault`
  - `NE MoatSiegeBattle`
  - `NW SiegeAssault`
  - `NW MoatSiegeBattle`
- `BattleScene.tscn` 與 `BattleSceneNorthWest.tscn` 目前都以 scene 內手工編排的 `TileMapLayer` 為主。
- runtime 會直接讀取這兩個 scene 的 editor-authored layout，讓 `NorthEast` / `NorthWest` 都維持 WYSIWYG 工作流。
- 若需測試其他手工編輯 TileMap 場景，可在 Inspector 開啟 `Use Editor Authored Layout`，讓 controller 讀取 scene 內 baked layout，而不是用 scenario data 重建。
- 每個 battle team 單位在其所屬行動方開始時，會回復至 `10/10` 行動力。移動會按選定路徑扣除行動力：道路每格 `1`、一般地每格 `2`、森林／沼澤／丘陵／淺水等高移動成本地形每格 `3`。一般攻擊消耗 `5` 行動力；單位可先移動後攻擊，但攻擊成功後會標記為已攻擊，本次己方行動階段不可再移動或再次一般攻擊。選取單位時，指令視窗與 Tile Info 會顯示目前行動力；Move／Attack 按鈕也會顯示路徑耗能或攻擊成本。進入 Move 選擇時，移動後仍有至少 `5` 行動力的格子顯示綠色，仍可到達但不足一般攻擊成本的格子顯示黃色；指向格子時 top bar 會同步顯示耗能、剩餘行動力、剩餘移動格數與能否攻擊。battle quick save/load 會保存單位行動力與本次行動方是否已攻擊。
- `MoveRange` 同時是每個單位在其所屬行動方內累積可走的最大格數，不是每次點選 Move 的獨立上限。一般移動每跨一格扣除 `1` 點剩餘移動格數，嚴重受損橋格則依橋梁規則扣除 `3` 點；因此步兵的 `4/4` 在一般地先走兩格後會成為 `2/4`，即使行動力仍足夠也不能在同一行動方再走超過兩格。普通移動本身不會完成該隊行動：只要仍有 Energy 與剩餘移動格數，仍可再次 Move，或改用攻擊、Guard、計略等合法指令；移動動畫完成後，玩家的指令選單會自動重新顯示，即使單位位於關閉城門的遮蔽區。攻擊、Guard、Hide、補給、工程與城門切換等終結行動才會標記已行動。騎兵維持自己的較高 `MoveRange`（目前為 `6`），同樣受行動力與累積移動格數雙重限制。battle quick save/load 亦保存剩餘移動格數。
- 合擊由發起單位與相鄰、符合攻擊條件的同陣營友軍共同執行。發起單位消耗 `5` 行動力並標記為已攻擊；每名實際加入的友軍消耗 `4` 行動力，但不標記為已攻擊，仍可依其剩餘行動力與移動格數在同一行動方移動或一般攻擊。本階段不設定每回合合擊參與次數上限；合擊按鈕會顯示參與人數、發起成本與每名友軍成本。
- 一般人類戰鬥單位（不含 Worker）可使用 `Guard`，消耗 `5` 行動力並完成行動。Guard 持續到下一次己方行動階段開始：受到近戰、弓兵或弩兵的一般攻擊時，初始傷害減少率暫定為 `20%`；每次有效攻擊後，下一次減傷率乘以 `0.5`（20%、10%、5%、2.5%…）。只有首次近戰直傷會以一般攻擊力 `40%` 反擊一次；投石、火計與牆頂投放均不減傷且不觸發反擊。每次 Guard 減傷都會在戰鬥紀錄顯示比例與減傷前後數值；單位狀態會顯示下次減傷率與反擊是否已用，quick save/load 會保存該狀態。
- 補給車的恢復／維修與補充武器均消耗 `5` 行動力並完成行動；玩家與 AI 的補充武器共用相同 Action Intent／Executor 路徑。AI 會先嘗試原地補給，再將可用的一般攻擊、合擊、一般補給、補彈與可達防禦堡壘放入同一批候選行動，以預計傷害、擊破獎勵、目標武將價值、補給效益、合擊友軍行動力機會成本及堡壘目標分數計分；同分或相近分數以可重現的小幅變異打破固定行為。堡壘不是固定優先：攻方奪取未佔堡壘、守方回奪失守堡壘／防衛受威脅堡壘的分數均扣除距離，並受該 battle team officer Intelligence 影響；最後一座攻方未佔領堡壘另有勝利加分。失守／敵方堡壘上的敵軍也會獲得額外 attack score。若可用行動力扣除路徑成本後仍保留 `5`，則會先完成移動動畫，再直接攻擊規劃時保留的目標（不在移動後重選）；Battle Log 會記錄該 score／variance，若攻擊因單位狀態、目標或射程失效而取消，也會記錄明確原因。若選擇純移動，log 會額外列出路徑耗能、移動後剩餘行動力／移動格數，以及沒有可用移動後攻擊方案的原因。否則僅移動至最接近目標的最遠合法位置並完成行動。
- 攻方若沒有可見敵軍，仍會維持「殲滅或佔領全部 Fortress」的勝利任務：一般戰隊會以完整 A* 路徑朝未佔 Fortress 逐回合推進，不受一般據點分數被長距離成本扣成負值的限制。此時不會因敵軍低糧而選擇 Guard 或原地留守，避免放棄奪堡勝利條件；真正低兵力的撤退與火場等生存處理仍保留。每名候選單位的路徑判定均使用其自身兵種規則，不會沿用玩家最後點選或前一名 AI 的規則；因此騎兵不能進森林、攻城器不能過木橋等限制仍各自正確。若 Fortress 已被 hidden 守軍佔用，AI 會先前進到合法相鄰格，等待發現或逼出守軍；若橋頭或狹道暫被己方單位堵塞，完整路徑暫時無法建立時，AI 會改選本回合可合法到達且距 Fortress 更近的格子推進，而非等待。Battle Log 會標示 `mission advance while enemy is hidden` 及完整 A* 或 local progress 的路徑成本。
- AI 的火計會與一般攻擊、合擊、據點、補給與工程行動同列評分；僅限有策略點、彈藥、未混亂且本回合未用過策略的弓兵、弩兵與投石車。AI 以當前天氣下的預計火傷、持續回合、可見敵方目標、武將價值與晴天強風加分評估目標格及第一波可能擴散格；若火場或預測擴散格有友軍，該方案直接排除。雨天不計擴散，仍只會在可傷及敵方的情況列入候選。Battle Log 記錄火計目標、預估敵我傷害、目標數、擴散格數、score 與 variance。
- AI 不會把正在燃燒的 `L0` 格當作移動終點；此規則同時套用於一般移動、移動後攻擊、補給、避險與 Worker 工程移動。玩家仍可自行選擇進入火場，並在移動完成時立即承受火傷。
- 野戰 Worker 會把相鄰河格的新木橋及未完工木橋視為工程候選；AI 模擬單格或連續最多四格河段全數完工後，友軍一般戰隊抵達敵軍或爭奪堡壘的最短路徑。僅在至少縮短 `3` 格、並以施工段數、接近施工岸距離、敵方威脅與 officer Intelligence 計分後勝過其他攻擊／合擊／堡壘候選時，Worker 才會先移往施工岸，跨回合完成施工／修復。開局與工程 Battle Log 會列出橋格、目標、路徑縮短值、score 與 variance。
- 野戰 Worker 的木柵工程也屬同一 AI score 池：AI 只會在敵軍距離 `5` 格內、附近有己方戰隊支援、且木柵會讓敵軍到己方已佔 Fortress 的最短路徑增加至少 `3` 格時設置；若模擬顯示木柵會令己方通往敵軍的主路徑增加超過 `2` 格或中斷，則不會設置。現有木柵若已造成該己方路徑阻塞，Worker 可拆除。工程 Battle Log 會列出 build/remove、保護目標或重新開路理由、路徑影響、score 與 variance。
- 設置木柵消耗 `5` 行動力，拆除消耗 `3` 行動力，兩者均完成 Worker 本回合行動；不足行動力時不顯示為可選工作目標。AI 木柵候選 score 會扣除此工程行動力機會成本。
- Worker 木柵使用獨立 `WorkerFenceLayer`（z=7，且在農田物件之後）覆蓋於 `FarmObjectLayer` 之上；因此農田與其他 visual-only 地物會保留，木柵、其阻擋格與耐久資料也能同時一致可見。
- 低兵力／HP（最大值 45% 以下）的 AI 一般戰隊另有存活決策：它會將目前可攻擊收益與預估敵方射程威脅比較，並依 officer Intelligence 評估移至 Building／己方 Fortress、接近補給車、Guard／留守或撤退。低於 22% 且威脅高於可立即攻擊收益時，撤退會成為候選；所有存活決策都會在 Battle Log 寫出原因、score 與 Intelligence。每次 AI 回合開始亦寫入開局堡壘／殲敵計畫與低兵力隊伍數。
- 投石車一般攻擊的動畫順序為：投石車攻擊 → 石彈飛行完成 → 目標受傷與傷害數字 popup；弓兵與弩兵同樣在箭矢命中後才觸發傷害結算、戰鬥紀錄與 Guard 判定。弓／弩射向相鄰一格時維持直射；相隔至少兩格時，箭矢以隨距離增加、設有上限的二次 Bézier 拋物線飛行，並沿飛行切線轉向，讓遠射有自然拋射觀感而不改變命中結算時機。
- 頂欄會依目前語系顯示戰場名稱、日期與 Field Battle AI 控制鈕；繁中日期格式為 `YYYY 年 MM 月 DD 日`，英文維持 `YYYY Apr D`。
- 戰鬥開始會先聚焦攻方發言武將並播放開戰台詞，再聚焦守方發言武將並播放開戰台詞；兩段發言結束後才在畫面中央顯示目前勢力的本地化回合橫幅（如「曹操軍回合／董卓軍回合」）。其後每次行動方切換仍立即顯示橫幅。橫幅於 `1.5` 秒後自動關閉，並在顯示期間鎖定戰場與 UI 輸入。

## 11. 跨月戰役、戰前外交與援軍（第一版實作中）

本章同時記錄正式戰役層的規則與目前落地狀態。第一版已把持續戰役資料納入 `WorldState`／正式存檔，並以 Campaign snapshot 在 Gameplay 與戰場間傳遞；battle-only quick save 不再負責跨場景流程，舊 quick save 不保證相容。

目前可玩的主幹包含：玩家參與的 Attack 建立 Campaign、守方選擇野戰或守城、實際出征隊伍進入戰場、每月 `10` 個作戰日、跨月保存／續戰、援軍確定性 ETA 與 `12` 隊上限、野戰勝利後三選一、城戰前資料層重編守恆、跨月傷兵恢復，以及勝負後城市／兵力／軍資結算。AI 對 AI 仍沿用快速戰略結算。

戰前外交與守方援軍介面現可指定來源、兵力、請求金糧與承諾報酬；玩家也可移除守方請求或取消尚未開戰的攻方邀請。玩家以相鄰本國城市增援既有攻城戰時，攻擊面板使用「增援／確認增援」，確認即建立 `ReinforcementOrder` 並立即扣除、鎖定來源武將、兵力與金糧。完整玩家互動、外部入口與援軍返還仍需實機驗證。

### 11.1 每月十個作戰日與跨月續戰

- 攻方可在外交視窗選擇同盟勢力、目標城市、使者、兵力及承諾金糧，於戰前提出聯合進攻。盟軍接受後協議會保存在世界資料；玩家攻擊該目標並建立互動戰役時，盟軍 AI 才依當時路線、可用兵力及邊境威脅選擇來源城並嘗試派兵。結果顯示實際來源城、兵力與 ETA，或局勢變化無法派兵；派遣會重新檢查同盟與目標歸屬。

- 每個戰略月份最多進行 `10` 個戰鬥日；一個戰鬥日仍由 `Dawn / Morning / Afternoon / Night` 四個時段組成，每個時段要等攻守雙方各完成一次行動才結束，因此每月最多推進 `40` 個完整戰鬥時段。
- 第 `10` 日 Night 結束後仍未達成勝利、撤退或投降條件時，戰鬥只會暫停，不強制判定勝負或平手。系統保存兵力、傷兵、HP、士氣、Energy、彈藥、Gold／Food、火勢、可變地圖／建築耐久、據點歸屬、環境 seed／step、待命援軍及 Battle Log，先顯示「本月戰鬥暫停／下月續戰」結果，再返回 Gameplay 大地圖；Debug 的一日上限測試走同一條 snapshot／續戰流程。
- 下一個戰略月重新載入既有 snapshot 時，保留部隊位置、城門／橋梁／火勢及其他地圖狀態，但日期一律改為新月份的本月戰日 `1 / 10`、時段回到 Dawn、行動方回到攻方，並清除上月的已行動／已使用指令狀態與重置雙方 Energy／移動力。跨月傷兵恢復與為恢復支付的 Food 以 Campaign 資料為準回寫到戰場戰隊，不能被舊 snapshot 覆蓋。
- 大地圖採用「本月指令階段 → 本月戰鬥階段 → 才進下月」。未結束戰役的目標城市會直接疊加 `assets/map/battle_icon.png` 戰鬥圖示；不使用紅色環或 `BATTLE` 文字。月末戰場暫停後會回到大地圖並進入本月戰鬥結算階段：城市一般指令全部停用，只能檢視與結束回合。按結束回合後才會載入同月下一場待處理戰鬥；若沒有剩餘戰鬥才進入下月、解除指令鎖定。援軍與其他城市指令只在下一月的指令階段派遣。玩家與 AI 可先下本月指令，下一次按結束回合時才載入本月可續戰的 snapshot。攻城準備階段仍停留大地圖等待玩家決定。世界目前只有 Year／Month，未加入世界日曆前，UI 應顯示「本月作戰第 N／10 日」，不要將其誤寫成完整世界日期。
- 戰役資料開始以 `TroopType.Engineer` 表示原有的攻城兵人員；舊 `siegeTroops` 存檔欄位會映射為工兵。`BattleEquipmentType` 用於無武將統率的戰役裝備（補給車、衝車、雲梯、投石車），並有獨立的工兵支援部署資料。每方補給車上限為 `1`；器械在完成 UI／戰場遷移前仍沿用既有三項器械配置。
- 登用人士不是即時結果：玩家必須自本城指派一名可用武將為登用使者；確認後使者會鎖定至月底，登用接受判定與資源支付均在本月結束的待辦命令結算。每城每月只能安排一項登用。
- 城市 `View` 的武將名冊會使用戰役的有效位置：來源城市不再列出已投入未結束戰役的武將；點選帶有戰鬥圖示的目標城市時，則列出該戰役攻守雙方所有具武將的參戰／預備／行軍戰隊。這只改變檢視位置，不覆寫 officer 的持久 `CityId`，故戰後結算、撤退及傷兵回歸仍以既有資料處理。
- 戰鬥城市的參戰武將名冊會另顯示「勢力」欄，直接採用戰役戰隊的 `FactionId`，因此能分辨本國、同盟與敵方同盟援軍；敵方參戰武將仍只公開姓名、官職、戰隊兵種與「攻方／守方－位置」等可觀察戰場資訊，年齡、忠誠及能力數值仍按一般情報規則顯示 `??`，除非已有完整情報或開啟 God Mode。
- 戰役中的武將、戰隊、軍資及來源城市兵力必須被鎖定，不能同時再用於其他命令；所有一般城市指令的武將候選清單（包括下一月重新開放的 Attack、Move、內政與人事）都會排除未結束戰役的參戰、預備、行軍與邀請使者，避免 UI 顯示可選、正式結算卻拒絕的情況。戰場目標城市在戰役結束前亦不能被一般即時攻擊結算重複處理。
- 第一版不設跨月後的強制勝負；以糧盡、士氣、撤退、投降、殲滅、據點或城市陷落自然結束。若實測出現長期無進展，優先提高攻方 AI 的撤退意願，而不是硬判一方獲勝。

### 11.2 本國援軍

- 攻守雙方均可在 Gameplay 的持續戰役面板，從相同勢力的其他城市派遣武將、戰隊、Gold 與 Food；本國增援是軍事命令，不需要外交接受判定。
- 玩家守城時可向可達的外國來源城派出未部署的本城使者。使者在等待回覆期間鎖定，回覆後依接受結果解鎖或隨援軍借調步兵；使者隊的控制權依其所屬勢力決定，借調步兵仍屬盟國。接受後盟友 AI 按請求上限分配借調與盟軍隊伍，並從回覆完成後才開始計算援軍行軍 ETA。
- 每筆請求確認後先顯示預計回覆時間；回覆當日的戰場日誌會顯示接受、拒絕及實際派遣內容。盟軍正式援軍依請求規模選擇 `1`／`2`／`3` 名可用武將，使者借調步兵與這些 AI 部隊合計不超過請求上限。
- 援軍來源為同盟城時，按鈕標示為「提出請求」；來源為己方鄰城時標示為「編組援軍」，進入配兵後標示為「儲存援軍」，避免把外交請求誤解為直接出兵。
- 來源城市必須與戰場有完整友軍路線、沒有被包圍或參與另一場戰役，且派出後仍保留依周邊威脅計算的最低守軍。每座城市每個戰略月最多派出一次援軍。
- 下一月指令階段若同一攻方勢力的城市對既有持續戰役目標使用 Attack，UI 會改顯示「增援／確認增援」；確認當下直接建立 `ReinforcementOrder`，而非新增第二場攻擊。命令確認時立即從來源城市扣除並鎖定武將、兵力與軍資，建立 `ReinforcementOrder`；尚在行軍中的資源不能再被其他命令使用，也不會提前加入戰場補給。
- 援軍來源城市預設必須保留全域平衡常數 `MinimumCityGarrison = 1,000` 的守軍，防止城防被完全抽空；這是目前程式常數而非城市 UI 設定。若增援失敗，UI 必須顯示具體原因：本月已派出、沒有友軍路線、派出後守軍／最低守軍、配置無效、兵種／金糧不足或攻城器不足。
- 暫定確定性抵達時間：原始攻方出發城市與被攻城市守軍在開戰時部署；直接鄰接的本國城市於 `2` 個戰鬥日後抵達，相隔兩條／三條城市連接分別於 `4`／`6` 日後抵達。山區路線或出發時的惡劣天候可固定增加 `1` 日，但抵達日必須在確認派遣前顯示，不應於途中隨機重抽。
- 援軍只在己方時段開始前的 Dawn 進場。野戰援軍在己方後方兩排的可通行、未佔用格進場：攻方使用南側（地圖 Y 最大的兩排），守方使用北側（Y 最小的兩排）。優先使用中央入口，受阻時只沿同一側後方尋找可用格；全數受阻則留在 Reserve，不跨至敵方後方。City Battle 沿用既有外側入口規則，守方援軍不能直接生成於內城。中央提示與戰鬥紀錄列出援軍資料；實際部署後才結算士氣變化，提示亦會等待回合 banner 隱藏。
- 援軍實際部署到戰場時，該側所有在場本國／盟軍戰隊獲得 `+5` Morale，對側所有在場戰隊承受 `-4` Morale；每筆援軍只結算一次，僅處於 Reserve 而尚未進場時不觸發。此效果表示士氣振奮與敵軍壓力，不改變兵力、Food 或原始 ETA。
- 戰役提前結束時，未抵達援軍與軍資停止行軍並返回來源城市；已抵達但未使用的本國軍資於戰後按正式結算規則返回控制方城市。

### 11.3 戰前外交、盟國與其他國家援助

- 玩家在指令階段發起的「締結同盟」會於月底結算；無論成功、遭拒或因目標失效而未成立，均會寫入「本勢力」Gameplay Log，並以既有戰報風格的「結盟結果」確認視窗顯示實際結果，避免玩家只從日誌篩選或外交關係表推斷。
- 攻方在確認宣戰前可進入「戰前外交／動員」階段，邀請盟國共同攻擊目標城市，請求戰隊、Gold、Food 或全面支援。受邀國接受後才從其來源城市保留資源並建立援軍命令；盟軍仍需行軍若干日，不會在戰鬥第一日無延遲出現。
- 本階段不實作聯軍情報洩露或戰前預警時間；守方安排的請求自戰役建立後開始推進。
- 守方收到來襲情報、但尚未進入戰場前，可從未部署參戰的武將中指派使者，向盟國或其他國家請求戰隊、Gold 與 Food。使者在任務完成或返回前不能加入戰場；其 Intelligence 與後續外交屬性會影響回覆速度、接受機率及可取得的支援量。
- 守城 UI 可選擇有合法友方路線的國外來源城、使者、兵力與請求金糧，以及承諾金糧；非同盟國只能請求金糧，兵力支援需要有效同盟。確認守城後請求保持 Pending，依使者智力＋魅力計算回覆需 `1／2／3` 個作戰日（總和至少 `160`／至少 `100`／低於 `100`），超過一段路線的每額外一段加一日，最多加兩日。回覆時重新檢查外交、使者、路線和來源資源；接受後援軍另按每段兩日行軍。面板分別顯示回覆與行軍時間，可移除已安排的請求；同一使者不能同時負責多筆請求。本國相鄰城的援軍也可攜帶指定金糧。
- 守方國外請求記錄原受邀勢力；若戰役建立前來源城易主、消失、路線中斷或參與其他戰役，該請求記錄為未能派援，使者返回預備隊，其他請求繼續處理。來源城易主不會把邀請自動改送給新城主。
- 攻方透過外交邀請選擇目標、盟軍來源城與使者，分別輸入請求兵力、金糧及承諾報酬；兵力為零時請求資源，金糧為零時請求兵力，兩者都有時請求混合支援。已接受的待開戰請求可檢視及取消；實際派遣仍須在開戰時確認同盟、路線與來源資源。
- 承諾金糧會影響 AI 的戰前初步同意與戰役內正式回覆：以 Gold 加半數 Food 計算報酬誘因，基礎加分上限 `10`，再按受邀國對邀請方的信任比例縮減。承諾不會預先扣款；戰後能否支付仍依實際資源結算。
- AI 的初步同意與正式回覆會以目標戰役對手計算威脅，指定來源城的路線每超過一段使接受分數 `-2`，最多 `-8`；對手威脅超過 `50` 時，受邀國仍有效的君主或首席軍師中較高的 Intelligence 會再提高謹慎程度，最多 `-5`。未指定來源的戰前協議暫不計距離懲罰，正式回覆選定來源後才計算。
- 戰前聯合進攻邀請先進入待回覆，使者鎖定；由於大地圖目前只有月而沒有世界日曆，初步回覆於進入下月時結算，重新檢查同盟、目標、使者與路線並寫入 Gameplay Log。若在收到初步同意前開戰，該請求不適用於這場戰役，即使戰役跨月亦不會補派；邀請仍在下月結算，若獲同意可供其後的新戰役使用。初步同意後協議自接受當月起有效六個月；若六個月內未對指定城市建立新戰役，跨入到期月份時自動結束並解除使者鎖定。外交介面會顯示待回覆或剩餘月數，均可取消。
- 外交武將候選會排除參戰、負責其他待辦邀請、隨物資行軍、進行內政、已受命或不在職的武將；戰前邀請的資料層也會重新驗證使者所屬與可用狀態，避免重複派遣。
- AI 攻方與守方在互動戰役建立及跨月時，會依現有兵力與五日金糧需求評估一次外交求援：缺兵時優先向可派兵的盟國求援；缺金糧時可向盟國或關係友好的中立勢力請求資源；同時缺少時可請求混合支援。AI 必須有可用使者及合法來源路線，每方每月最多嘗試一次，同一勢力已參與時不重複邀請；受邀 AI 沿用接受判定、最低守軍與行軍 ETA。
- AI 在選擇求援來源時會排除已參與其他戰役、本月已派遣、無友方路線或不具友好關係的候選；AI 勢力的可派兵與糧食判斷使用其實際安全守軍、糧食保留及對敵條約，玩家勢力仍由玩家決定支援量。正式回覆時重新檢查來源與武將，等待期間已被俘等不可用的武將不會派出。
- AI 盟軍編組會先篩選可用武將，再分配所請兵力；城市名冊超過十二人時，名冊後方的合格武將仍可被選為援軍主將。
- 援軍路線不能以另一場未結束戰役的目標城作為出發點或中轉站；目標戰場本身仍可作為路線終點。參與其他未結束戰役的來源城也不能派出援軍，相關戰役結束後可重新評估路線及派遣資格。
- 盟城可出兵但不足以滿足請求時，AI 會縮減派遣數量，確保盟軍部隊及使者借兵合計不超過最低守軍以上的可用兵力；回覆會列出實際派遣數。
- AI 受邀派兵時會保留至少 `1,000` 人，並在相鄰非同盟／停戰勢力兵力較強時提高留守上限至最強鄰城兵力的一半；同時保留原城市兵力五日口糧（每 `100` 人每日 Food `5`）。沒有超出該口糧的糧食時不派兵，可改送少量金錢；提供 Food 時也不動用該口糧。這些是 AI 自願援助的保守判斷，不改變玩家派兵的合法最低守軍。
- AI 對 AI 的攻擊結算前，符合條件的攻守方可向第三方玩家發出求援。玩家可拒絕，或選擇可達來源城、武將、兵種及部分兵力／金糧；只有確認接受且戰役建立後才扣除資源並建立行軍援軍。拒絕時維持原本的快速戰略結算；接受時建立玩家參與的互動戰役。進行中戰役的對玩家請求會保持待回覆，跨月或進入戰役前顯示，不會自動代玩家接受。
- 玩家以第三方身分支援戰役時，戰後會收到戰報，並依玩家支援的攻方或守方判定勝負；行軍途中返回的援軍也會列入戰報。
- 有多份玩家相關的未讀戰報時，依產生次序逐份確認；確認全部戰報後再處理隨戰報排入的君主變更與俘虜視窗。
- 已建立戰役中的 AI 求援也依相同使者回覆時間推進；向玩家發出的請求到期後會保留待玩家接受或拒絕，不自動扣除資源。戰役在回覆前結束時，未回覆請求取消。包圍準備跨月時，回覆與其後尚有的行軍時間會依該期間推進。AI 對 AI 攻擊時，攻方兵力不超過守方或攜糧不足三日，且有合格使者與可提供支援的玩家時，可延後至下月結算求援；出征兵力、軍資及使者在等待期間保留。下月結算攻擊前由玩家回覆；條件改變使攻擊無效時，預留物資返還己方城市。守方戰前對玩家的求援目前仍即時決定。已預約的攻方盟援進入戰役後，正式派遣仍需等待回覆與行軍。
- 戰場因玩家援助請求到期而暫停時，只處理該戰役已到期的請求；若有多項則逐一回覆，再恢復原戰場。其他戰役的請求仍保留待處理。
- 延後進攻在出發城易主後失效時，預留兵力、裝備和軍資返回己方備用城市；仍屬原勢力、未被俘且仍在原出發城的出征武將與使者一同返回，已被俘、死亡或轉屬者不會被強制移回。
- 若延後進攻取消時勢力已沒有城市，預留部隊解散、裝備與軍資不再返還；仍屬原勢力且未被俘的出征武將及使者轉為在野。君主保留原勢力身分，玩家君主可依流亡規則移動及復國。
- 無城返還而轉為在野的武將會清除原勢力所屬欄位，避免日後被誤算作舊勢力成員；流亡君主另保留復國所需的原勢力紀錄，復國後重新加入勢力。
- 請求到期或玩家回覆前，會重新核對使者是否仍屬於求援國、存活且未被俘；條件失效時請求結束，不會扣除玩家資源，也不顯示可接受的過期請求。
- 正式 `Alliance` 可派遣戰隊、武將與軍資；`Truce` 不等於共同參戰。普通友好國家原則上只提供 Gold／Food；若派出正式戰隊，即視為加入戰爭，必須產生對敵方的外交後果，且同一國家不能同時支援攻守雙方。
- 外國勢力首次正式派兵時，即降低與對方主導勢力的關係 `18`、對方對其信任 `35`，並終止雙方仍有效的同盟／停戰；同一戰役該勢力再次派兵不重複扣減，純金糧支援不觸發。AI 若與對手仍有有效同盟或停戰，不會派兵，可以改送少量金糧；玩家收到求援時，介面會按對手條約狀態提示派兵後果。此外交後果在成功派出時發生，援軍是否抵達不影響已生效的外交改變。
- 互斥檢查在邀請及實際派遣入口共用：已有對側待覆邀請、已接受請求、行軍／待命／已部署援軍或參戰隊伍的勢力，不能再加入另一側。守方預先安排的請求若與攻方協議衝突，記錄為拒絕並讓使者返回預備隊；AI 對 AI 戰前亦不會向已受攻方邀請的玩家提出守方支援。
- 外國 AI 依同盟／關係、共同敵人、距離、路線、自身城市安全、可用兵力與糧食、戰役重要性、預計抵達日、君主／軍師能力及承諾報酬判斷是否接受。自身無法安全保留最低守軍時，不派兵而改以較少的 Gold／Food 支援；若連軍資也無法負擔才完全拒絕。
- 外交回覆時間暫定最少 `1` 日，再按城市連接距離加入行軍日數；直接鄰接盟國的第一批援軍通常在第 `2` 日 Dawn 抵達。Gold／Food 第一版可與戰隊共用同一抵達日，日後再擴充獨立補給車隊與攔截玩法。
- 攻下城市預設歸戰役發起國；盟國依出兵數、傷亡、軍資、參戰日數與戰功獲得報酬、關係或聲望。邀請時承諾的報酬若未履行，應降低關係及後續接受求援的機率。
- 勝方盟國有實際支援時，戰後支付報酬並檢查承諾金糧；付款不足會標示未履約、降低雙方關係及盟國對邀請方的信任，影響日後求援。敗方現階段不支付勝利報酬，也不以未支付勝利報酬處罰。
- 若戰役在外國援助抵達並投入前結束，未交付軍資及部隊依既有規則返還；戰報標示援助未抵達，不支付參戰報酬，也不以此判定任何一方違約。
- 同一盟國同時有已投入及仍在途的多筆援助時，戰報保留派遣總數；報酬貢獻分數只計已部署兵力及已交付金糧，不把返還的在途援助算入。
- 戰報記錄的各勢力金糧貢獻只計已交付軍資；同一勢力另有在途或受阻軍資時，返還的未交付部分不計入貢獻。原始主力攜帶的戰役金糧維持原有記錄。
- 同一援軍訂單只有部分隊伍已入場、其餘仍在預備隊時，已入場隊伍仍計入該盟國的參戰貢獻與報酬；尚未入場兵力及未交付金糧不計貢獻。若入口受阻、所有隊伍均未入場且軍資未交付，則不計為已參戰。
- 援軍即使已加入戰役隊伍清單，首次進場仍因入口受阻時，亦會記作尚未部署；戰役結束將其兵力與武將返還，戰報列為返還而非戰場殘存。實際進場標記隨戰役存檔保存，曾進場後再回預備隊的隊伍仍保留參戰紀錄。
- 援軍的進場紀錄只在戰場棋子成功建立後寫入；同側在場已達上限時，其餘隊伍留在預備隊，不會被預先計為參戰。某隊找不到入口時，不佔用其他隊伍可用的進場名額。
- 外國援軍命令記錄所屬邀請；同一盟國多筆已投入請求的承諾金糧彙總，戰功報酬與關係變化只結算一次，仍在途請求不加入承諾。此流程以新存檔資料為準，不處理舊存檔的邀請關聯遷移。
- 大地圖及戰場的外交回覆訊息按邀請 ID 對應實際援軍，避免同一國家／來源城有多筆請求時顯示另一筆兵力、金糧或 ETA；使者因改送軍資而返回時，戰場日誌亦顯示返回狀態。AI 戰前使者及玩家派兵武將會檢查所屬、所在地與被俘／死亡狀態。

### 11.4 戰場陣營、國籍與控制權

- 戰場始終只有 Attacker／Defender 兩個 `BattleSide`；聯軍不建立 Team C／Team D。每支戰隊另外保存實際 `FactionId`、`ControllerType`、`ReinforcementOrderId` 與可選的 `CooperationObjective`，使勝負與敵我規則沿用兩個陣營，外交、戰功及戰後返還則按實際國籍處理。
- 玩家直接控制本國初始部隊及本國援軍，包括移動、攻擊、Strategy、Supply、撤退與進場優先順序；抵達日仍由行軍命令決定，不能由玩家任意提前。
- 外國援軍由所屬國 AI 控制。玩家只能提出「自由作戰、攻擊指定區域、守備 Fortress／城門、保護補給、支援指定戰隊、保持陣地或建議撤退」等協同請求；AI 依關係、主將能力、士氣、補給與風險決定如何執行，合理請求在高關係下應有較高遵從率。
- 不為每個參戰國建立獨立大回合；仍在攻方／守方行動階段內完成同側所有部隊行動。玩家結束本國操作後，同側尚未行動的盟軍 AI 完成行動，之後才交給敵方。
- 外國軍資分為 `Gift` 與 `Expedition Supply`：Gift 抵達後加入戰役主導國可用資源；Expedition Supply 優先供援助國自己的部隊使用，由該國 AI 管理。戰後剩餘量依來源與承諾返還，避免邀請盟軍後直接奪取其全部補給。

### 11.5 同時在場上限與援軍待命隊列

- 25×25 prototype 地圖的第一版暫定每個陣營最多同時在場 `12` 個 battle pieces；本國、盟國、初始部隊與後續援軍共用同一上限。Supply Cart 最多 `2` 輛、攻城器最多 `3` 部，且包含在 `12` 個總上限內；各 Scenario 日後可依地圖大小覆寫。
- 超過上限的已抵達援軍進入 Reserve Queue，不算作可直接操作的在場單位；在場部隊潰退、撤退或被消滅後，空出的名額才可由預備隊於下一個合法 Dawn／己方階段開始前補入。援軍由己方初始部署區中可用的外側格進場；`BattleScenarioDefinition` 可指定較優先的入口格，但該格仍必須屬於同方部署區，否則會略過。入口沒有可用格時，該援軍維持 Reserve，不會生成到敵軍旁或被當作陣亡，Battle Log 會明確記錄「入口受阻」。
- 本國預備隊由玩家決定進場優先順序；盟國預備隊由所屬國 AI 決定。相同優先級依預計抵達日與派遣順序排列，入口受阻時繼續等待。
- 已抵達戰區但等待部署的預備隊仍消耗 Food，避免利用在場上限囤積不耗糧的無限援軍。HUD／持續戰役面板至少顯示「在場 N／12、待命援軍數、下一批援軍所屬勢力與預計抵達日」。

### 11.6 建議資料與實作順序

- 在 `WorldState`／正式存檔新增持續戰役資料，例如 `ActiveBattleCampaignData`、`BattleParticipantData`、`BattleInvitationData` 與 `ReinforcementOrderData`；共同保存攻守主導國、來源／目標城市、本月與累積作戰日、完整 BattleState snapshot、各國參戰貢獻、援軍 ETA、待命隊列及戰役結果。
- 玩家參與的戰役使用上述持續戰役流程；AI 對 AI 戰爭第一版可繼續採用戰略層自動結算，待持續戰役資料穩定後再決定是否模擬多場並行戰場。
- 建議落地次序：跨月保存與返回 Gameplay → 本國援軍與抵達隊列 → 外國 Gold／Food 支援 → 外國戰隊與控制權 → AI 邀請、接受、協同及戰後報酬。

### 11.7 守方迎擊方式與野戰轉守城戰

- Debug／God Mode 開啟時，玩家主動攻擊敵城的出征面板會額外顯示 `Debug：強制守方迎擊`，可選 `AI 自動決定（不覆寫）`、`出城野戰` 或 `固守城市`。此 override 只用於重現與測試兩種場景；God Mode 關閉時不顯示，正式玩法仍由守方 AI 決定。
- 守方配置守軍及送出求援後，在進入戰場前選擇 `Field Intercept`（出城野戰）或 `City Defense`（固守城市）。
- Field Intercept 不提供城牆、城門或城市 Defense 加成，且 Ladder／Ram 不得部署於 FieldBattle；攻方已帶來的 Ladder／Ram 保留在攻城隊列，只有戰役進入 City Battle 才可出場。Catapult 是否可用仍由各 Field Scenario 部署資料決定。
- 守方野戰勝利會擊退攻方並結束本次城市攻擊；守方野戰失敗後，每支存活戰隊可依合法路線選擇退入目標城市、撤往友方鄰城、繼續作戰或投降。玩家戰隊抵達守方撤退區後，目的地視窗會把「退回城內防守：目標城」列為首項，再列相鄰己方／無主城市；選此項會保留同一 Campaign 的兵力、傷兵與武將為 `InnerCity` 戰隊，供攻方野戰勝利後的後續城戰使用。只有實際抵達守方撤退區／內城入口且未被包圍的戰隊可進入後續守城戰，不能在野戰敗北時自動傳送回城。
- 撤往鄰城的戰隊立即離開戰場，進入行軍狀態，抵達前不可在該城市使用；路線必須保持本國／獲准盟國控制，目的地不能正被包圍。無合法撤退路線的敗軍可能潰散、投降或被俘。
- 只要至少一支帶武將且仍有現役兵力的有效戰隊退入內城、城內仍有未參加野戰的有效守軍，或已有守方援軍成功進城，戰役便由 `FieldBattle` 轉入 `SiegeAssault`／`MoatSiegeBattle`。只有 Worker、Supply Cart、攻城器或無武將殘兵留城時，不足以阻止城市陷落。
- 若野戰結束時城內沒有任何有效守軍，攻方直接取得城市，不建立空城 City Battle。戰役狀態應以同一份 `ActiveBattleCampaignData` 將 `CampaignStage` 從 FieldBattle 改為 CityBattle，而不是結算舊戰役後另建一場無關的新戰鬥。
- 守方若一開始選擇 City Defense，所有合法守軍直接使用城市部署區與城防；一旦此階段敗北便失去城市，不再獲得另一場退回城內的戰鬥。這與 Field Intercept 的取捨是：野戰有機會提早擊退敵軍及拖延援軍，但沒有城防，而且敗軍可能無法撤回城市。
- 守方 AI 的迎擊方式評估可考慮城防、兵力、地形、騎兵比例、安全撤退路線、援軍 ETA、Food，以及武將 Intelligence／Combat；目前實作採用部分因素。

### 11.8 野戰勝利後的攻方決策

- 攻方贏得 FieldBattle、且城內仍有有效守軍時，玩家或攻方 AI 必須選擇 `Immediate Assault`（立即攻城）、`Prepare Next Month Siege`（持續包圍、下月攻城）或 `Withdraw`（撤退）。若城內沒有有效守軍，則跳過此選擇並直接取得城市。
- Immediate Assault 在下一個 Dawn 轉入 City Battle，沿用當前已抵達部隊、兵力、傷兵、士氣、彈藥與 Gold／Food；守方傷兵不因場景切換自動恢復，雙方也不能提前使用尚未抵達的援軍。Ladder／Ram 此時才可由攻方攻城隊列加入部署。
- Immediate Assault 仍受本月十個作戰日限制。例如第 `8` 日野戰勝利後，攻城只剩第 `9..10` 日；第 `10` 日 Night 仍未攻陷便保存並跨月。若野戰在第 `10` 日結束，當月已沒有合法攻城時段，只能建立下月包圍或撤退。
- Prepare Next Month Siege 不代表攻方離開，而是把 `CampaignStage` 設為 `SiegePreparation`、維持城外營地與包圍後返回 Gameplay。下月攻方可由本國鄰城補充戰隊、Gold、Food、Ladder、Ram，亦可再次請求盟國；守方同樣可由本國與盟國求援，但援軍能否進城取決於包圍、外部進場路線及城門控制。
- 延後期間雙方持續支付補給；守方可使用城市資源有限修復城門、城牆及設施，不能免費完全恢復。攻方若無法維持 Food、缺乏攻城器或敵方大批援軍即將抵達，應提高撤退意願。
- Withdraw 會正式結束戰役，守方保有城市；攻方存活部隊、未使用軍資及尚未抵達援軍依路線返回來源城市。日後再次攻擊必須建立新的 Attack／Campaign，不能直接續用已撤退戰役，但野戰傷亡、戰功與武將經驗仍保留。
- 攻方 AI 依野戰後可用兵力、城內守軍、城防、攻城器、雙方士氣、糧食、十日內行軍援軍、主將統率／武力／智力與來源城威脅作出確定性決策：糧食不足一日或兵力少於守軍四分之一時撤軍；來源城受威脅且兵力未達守軍兩倍時也撤軍。兵力與士氣有優勢且至少有三日糧食時，依城防、主將武力與攻城器決定是否立即攻城；其餘情況準備下月攻城。本月作戰日已滿時不選立即攻城。玩家守方會看到 AI 決定，若戰役繼續，可先重編本國隊伍後再繼續；玩家攻方仍自行選擇。

### 11.9 城戰前重編成與跨月傷兵恢復

- FieldBattle 轉入 City Battle 前提供一次 `Army Reorganization`。玩家可重編本國戰隊，外國盟軍由所屬國 AI 自行重編；不同國家的士兵不能互相轉入對方武將戰隊。
- 重編清單顯示武將、兵種、城外／城內／預備位置與現役、傷兵、容量；尚未部署的已抵達援軍另有標示。輸入轉移數量時預覽各來源城的現役與傷兵數，轉移成功後顯示實際轉移總量。
- 玩家選擇立即攻城或準備下月攻城時，攻守雙方的 AI 勢力各自按勢力及兵種整理已到達戰隊：只有當較弱隊伍的全部現役能放入另一隊剩餘容量時才合併，傷兵留在原隊；不跨勢力或陣營調動，也不調動玩家隊伍或行軍中的援軍。這項整理共用重編轉移與來源守恆規則，不會提前部署預備援軍或支付其金糧。選擇撤軍時不執行。
- 重編前後必須分別保持現役兵力總數、傷兵總數與各兵種總數不變。只允許相同勢力、相同兵種間調動，不能把傷兵轉成現役、把步兵轉成騎兵／弓兵，或透過場景切換創造兵力。每隊仍受武將統率／戰隊容量限制；現役調至 `0` 的戰隊進入 Reserve，不佔部署名額。預備隊重新取得現役兵力後，可按空位與既有入口規則補入；已部署過的援軍也可再次補入，不能重複建立戰隊或重複發放資源。
- 重編帶兵上限為 `1,000 + clamp(統率, 0, 100) × 40 + 軍職加成`：大將軍 `+1,500`，前將軍或後將軍 `+500`，無軍職 `+0`；同時具備職位時只取最高加成。上限獨立於戰報出征兵數，轉移時兩隊出征兵數總額守恆。舊存檔或既有隊伍若超過上限，保留原有兵力，但不可再轉入，直到低於上限。
- 攻方重編池由野戰存活部隊與已抵達本國援軍組成；守方重編池由成功撤回城內的部隊、原有城內守軍及已抵達城市的本國援軍組成。盟國各自保存獨立兵力池。尚在行軍中的援軍不加入本次重編。
- 守軍由野戰退回同一戰役的 InnerCity 時仍可重編；進入城戰或攻方直接撤軍結算時，清除該次城內退守的暫時撤退標記，讓守軍按正常流程返還，不會誤當作已經返回戰略城市；已經撤到戰略城市的隊伍不重複返還。
- 重編後重新部署時，若一般戰隊或援軍找不到可用入口，戰隊留在 Reserve，待入口及部署名額可用時再進場；不會因場上暫無單位而被戰場同步誤判消滅。
- 援軍訂單獨立記錄金糧是否已交付：首次進場受阻時收回尚未使用的暫列補給；曾經進場並交付補給的隊伍再次受阻或重編後進場時，不會扣回已使用的金糧，也不會再次發放或在結算時重複返還。舊存檔中 Deployed 訂單視為已交付。
- 援軍提示只在抵達或由預備轉為部署時出現；已交付補給的訂單重新部署不會再次顯示金糧收入，也不會重複觸發援軍士氣效果。
- 成功重編轉移後，轉出及轉入戰隊的混亂清除、Energy 和彈藥回到下次部署的預設值；士氣仍依轉入兵力加權。傷兵與現役分別轉移及守恆，不會因重編立即痊癒。同勢力同兵種可跨來源城或已部署援軍批次轉移；戰隊分別保存各來源的現役與傷兵。戰鬥只提供戰隊總傷亡，因此轉移、傷亡及恢復以來源城市 ID 升序決定來源，並非逐名士兵追蹤。舊存檔無台帳時以原隊來源城及既有傷兵來源初始化。
- 舊存檔若未保存隊伍來源城市，建立來源台帳前會先使用援軍訂單的來源城；沒有援軍訂單時，攻方使用戰役出發城、守方使用防守城。已保存的來源不會被覆蓋。
- 混編戰隊發生武將倒戈時，留在原勢力的現役與傷兵按同一來源台帳返還仍屬原勢力的來源城；來源已失效時使用原有後備城市。跟隨倒戈的兵力繼續保留來源記錄，戰報仍記錄原勢力已返回的兵數。
- 已部署援軍倒戈時，該隊會從原援軍訂單移除，其他尚未部署隊伍及訂單資源維持原狀；讀取舊存檔時也會清除舊訂單中可辨識的倒戈隊伍副本，避免重複返還兵力。
- 戰役結束時，戰報及參戰勢力貢獻會計入已派出但尚未部署援軍的出征兵數，並將其現役與傷兵列為返還，避免跨隊轉移後誤報損失；已部署隊伍不重複計算。
- 戰報中的器械隊兵數以該器械實際所需的工兵操作員計算，而不是把器械棋子算成一人；器械存活、摧毀、撤回或無城解散時，操作員分別計入現役、陣亡、返還或解散。
- 尚未部署援軍於戰役結束時，若來源城已易主、消失，或正於本次結算中失守，則把兵力、武將及未交付金糧返還同勢力的其他城市，不交給敵方。若該勢力已沒有可用城市，部隊解散、未交付軍資不再返還，所屬武將成為在野；戰報另列解散兵力，不當作陣亡或已返還。若隊伍武將仍有另一所屬勢力及其城市，該武將返回自己的勢力。
- 第一版在戰役結束時立即結算未投入援軍的返還，不另計返程行軍時間。若戰役來源或目標城市資料缺失，則中止戰役而不臆測勝負；主力及行軍中／待命援軍依所屬勢力返還，無城可返時依既定解散規則處理，剩餘軍資退至己方城市，並產生標示「勝負未判定」的戰報。此異常流程不判定獲勝報酬或承諾違約；已被俘或已死亡的武將不會被重新加入城市名冊。攻城器械隊的生還操作員回到工兵池，器械已毀則不返還。
- 已部署的外國援軍在戰役結束後，來源城已不屬於援軍勢力時，生還部隊改返同勢力其他城市；若沒有可返回的城市，生還兵力解散並依相同規則處理武將，戰報從戰場殘存移至解散數，不列作陣亡。
- 攻方撤軍結算時，若原出征城已易主，生還部隊及剩餘戰役金糧改返攻方其他城市；攻方已無城市時，生還部隊解散、武將轉為在野，剩餘軍資不交給易主城市。戰報將解散數與陣亡分開。
- 出征來源城被太守獻出時，已隨持續戰役出征或行軍的武將留在原部隊及勢力，不會隨城市轉入新勢力。玩家失去最後城市但君主仍在持續戰役時，先繼續戰役；待戰後君主生還且無城可返時進入流亡，被俘或死亡則依原有規則處理。
- 戰後返還借兵使者時，兵力與使者分別依自己的所屬勢力處理；使者原返城失效時改返己方其他城市，若己方已無城市則成為在野，不會被加入借兵盟國的武將名冊。
- 戰役中借兵使者主動撤退時，使者前往所選合法城市；借調兵力的來源城已易主時，改返其勢力其他城市。若借兵勢力已無城市，借兵解散；戰報以解散而非陣亡或返還顯示，跨月及存讀檔仍保留數量。
- 野戰跨月續戰及準備下月攻城時，攻守雙方 Field 傷兵各自消耗己方 Food，最多恢復 `50%`；攻守雙方 Reserve 視為在後方休整，最多恢復 `100%`；守方 InnerCity 亦最多恢復 `100%`。每恢復最多 20 名傷兵消耗 1 Food；Food 不足依可支付量減少恢復，亦不可超出戰隊容量。行軍中、已撤離、潰滅及被俘戰隊不恢復。
- 傷兵在戰役結束或撤退時返回城市後，自動轉為一般城市兵力，不保留獨立城市傷兵狀態。
- 野戰或城戰跨月續戰時，先還原上月戰場位置並套用傷兵恢復，再讓有現役兵力的預備隊按既有入口及名額規則嘗試進場；受阻者繼續等待。
- 攻方也保留較低的營地恢復，避免「等待下月」只單方面強化守方而令 AI 永遠不應選擇；守方的完整恢復則代表城市醫療、人口與後勤優勢。實際比例應做成 balance setting，經跨月戰役 playtest 後再調整。

### 11.10 City Battle 援軍外部進場

- City Battle 進行期間，不論本國或外國、攻方或守方，後續抵達的戰隊均先到達城市外圍合法 entry zone，不可直接傳送到城內、城牆、城門格或敵軍旁邊。守方援軍的預設入口為城牆外側的地圖邊緣；依城牆朝向選擇 `x = 0`、`x = 24` 或其中實際位於城外的一側，不在城門外一、兩格直接出現。
- 守方由玩家控制的使者借調步兵與本國援軍，頭頂陣營三角標記沿用原始守軍藍色；守方盟軍 AI 援軍使用青綠色；攻方援軍使用黃橘色。此為援軍辨識用途，不改變攻守陣營、控制權、路徑或攻擊判定。
- 攻方援軍由攻方營地／攻城側地圖邊界加入；守方本國與盟國援軍以外部救援軍身分從守方後方地圖邊界加入，再嘗試突破包圍並抵達仍由守方控制的外城門。只有存在安全路線及可用城門時才能進城，否則留在城外與攻方交戰或等待後續時段。
- 援軍只在己方合法 Dawn／行動階段開始前加入，並受每方同時在場 `12` 個 battle pieces 與 Reserve Queue 規則限制。entry zone 被佔、城門失守或路線切斷時延後部署，不重新隨機計算原始 ETA。

### 11.11 分階段實作計畫

1. **已完成—持續戰役資料層**：已新增 `CampaignStage`、`ActiveBattleCampaignData`、參戰勢力、戰場 snapshot、每月／累積作戰日、結果、Invitation 與 Reinforcement 資料，正式 WorldState 序列化會一併保存。
2. **已完成—Attack resolution 切分**：玩家參與的 Attack 建立 Campaign；AI 對 AI 保留戰略 `CombatResolver`。參戰城市與武將會鎖定，衝突命令退回已保留資源。
3. **已實作、待互動驗證—戰前決策 UI**：守方提示提供 Field Intercept／City Defense；攻方外交邀請與守方使者均可指定來源、請求內容及承諾報酬，並可取消或移除尚未執行的安排。
4. **已完成—snapshot 與場景切換主幹**：第十個完整作戰日後將戰場 DTO 寫入 Campaign、返回 Gameplay，下一月可由「持續戰役」重載；Field → City 使用同一 Campaign 並清除不相容地圖 snapshot。
   - 戰役真正結束後會在 Gameplay 載入獨立 `BattleReportDialog.tscn` 戰報，逐一列出攻守兩方的出征、陣亡、傷兵、撤回／返還與戰場殘存兵力，以及勝方與俘虜；攻、守統計卡標題分別顯示該側現任君主，例如「攻方：張角」與「守方：橋瑁」。並顯示各方的金、糧戰時消耗與獲得。攻方攻陷城市時，「獲得」只計守方戰後仍留於戰場資源池、且隨奪城轉移的金糧；己方未用完的補給不被誤列為戰利品。撤退而先回城的生還兵力會保留在「撤回／返還」，不會再被誤顯示為零兵。戰報沿用主地圖的深色面板、金棕框線與指令按鈕樣式，並以醒目的「戰果：勝利／敗北」直接顯示玩家結果（金色勝利、紅色敗北），不要求玩家由勝方勢力名稱自行判斷。戰報首次開啟時，玩家勝利播放 `bgm_victory_01.ogg`、敗北播放 `bgm_defeat_01.ogg`，且遵從 BGM 開關與音量；關閉戰報時先停止勝敗曲，再播放 Gameplay 的 `bgm_world_map_01.ogg`／`bgm_world_map_02.ogg` 曲目。玩家確認戰報後才進行該戰役產生的俘虜處置。AI 攻擊玩家城市時，防守確認會保留原 Attack queue 項目並立即以玩家配置建立／載入戰役，不能因外交提案或月結算而遺失。戰日用盡而跨月續戰只顯示戰況，不能處置俘虜。
   - 同月若還有已排定的攻擊或玩家防守，返回 Gameplay 時維持「本月戰鬥結算中」；一般城市指令維持鎖定，玩家按結束回合才依序載入下一場，所有同月戰鬥處理完才進入下月。
   - Option UI 提供持久化的「AI 決策偵錯」開關，預設關閉。開啟時向 Gameplay 日誌追加每座 AI 城的評估起始狀態、最終執行結果與實際決策理由；外交理由列出類型、目標勢力與命中的門檻／兵力／關係值（停戰、毀約、索貢、同盟或送禮），攻擊理由列出目標、派遣兵力、情報是否可見、君主野心與實際門檻。已知情報時，進攻門檻為 `clamp(550 - 野心 × 5, 50, 450)`，野心 50 維持既有 +300；無情報時，盲攻門檻為 `clamp(3000 + (50 - 野心) × 8, 2600, 3400)`。關閉時所有 AI 理由日誌均不顯示，不因目標是否為玩家而例外。開啟時，目標為玩家的攻擊與外交偵錯行會標記為「本勢力」相關，故可在日誌的「本勢力」篩選看見；其他 AI 偵錯行則在「全部」篩選查看。不修改 AI 評分、隨機性或行動結果。所有 Gameplay 日誌均由共用入口加上當前年月，例如「184年2月｜…」，避免月結、災害、移動、偵查與 AI 偵錯各自使用不一致的日期格式。
   - 策略地圖的類型下拉新增「事件」與「商人」：事件圖層顯示目前年月月結已發生的所有城市事件，負面事件使用紅色、豐收使用綠色，提示與底部詳情會列出事件；商人不會出現在每座城市，而是每月依城市商業值決定駐留地點，並保證玩家勢力至少一座城市可交易。城市完整資訊、軍事／發展／商人圖層共用 `WorldState.CanFactionViewCity`：我方或有效間諜情報可見，God Mode 只為玩家顯示全資訊；無情報城市在軍事、發展與商人圖層均為灰色，提示與底部詳情遮蔽數值。間諜情報的城市資訊面板、策略地圖 Tooltip 與底部詳情都標示剩餘月數，月結後隨情報失效即時遮蔽。商人圖層對可見城市公開駐留與庫存，並以庫存量上色；其餘非我方與中立城市均為灰色，提示與底部詳情只顯示「商人資訊未知」。已知城市無商人時明示「本月無商人」；交易按鈕、AI 與指令解析皆共用此駐留限制。商人面板開啟後改選城市或進入新回合都會即時更新：己方有商人顯示「商人｜城市」與當月商品，己方無商人顯示「無商人駐留｜城市」；有間諜情報或 God Mode 的非己方城市可唯讀查看當月商品，交易控制維持停用；沒有情報的非己方城市仍顯示「商人｜城市」，但商品清單為空並明示「非我方城市，無法交易」。AI 只按與玩家相同的勢力情報規則讀取我方或有效間諜情報，God Mode 不會提供 AI 額外資訊。兩者均不改變城市選取、勢力篩選或既有戰鬥／經濟結算。
   - 所有已結算的間諜任務（成功、失敗與身份暴露）均會列出發動勢力君主與執行武將，例如「184年2月｜【張角】管亥 偵查『濮陽』成功」或「184年2月｜【張角】何儀 對『長安』執行『偵查敵情』失敗，且身份暴露」；不再誤列被偵查城市的君主或行政官，且日期不會重複顯示。
   - 攻擊與守城配兵的每位武將列均提供 locale 化的「最大／Max」按鈕。按下後只填入該兵種扣除其他已配武將後的剩餘兵力；切換兵種或修改數量會立即更新其他列的可填上限，避免同一兵種重複配置。兵種選單保留彈性寬度，但以固定最小寬度搭配緊湊的最大按鈕，減少畫面浪費；最大按鈕沿用確認指令按鈕主題。攻擊目標選單以「【君主】城市」顯示，守城時亦會標示來襲君主，避免只看城市名稱而無法辨認敵軍歸屬。戰場頂欄的行動方、攻方與守方也以「【君主】」顯示，不再附加「軍」字；戰鬥紀錄的「本勢力」篩選固定依玩家實際攻守方過濾，不能隨目前行動方錯誤切到敵軍紀錄。
   - `TopHeaderRow` 是 `TopBorder` 的子節點，並將戰型、地點、年月、戰日、時段、天氣圖示／名稱及風向分為獨立標籤，以不同字級呈現；戰型、地點與紅／藍旗上的君主姓氏會在啟動時從隨遊戲發佈的霞鶩文楷 TC（LXGW WenKai TC，OFL）載入字型資料，並以較厚深色描邊形成金色書法標題感；無法載入時才回退到 Noto Serif TC。戰鬥紀錄面板沿用 `top_card.png` 的 `NinePatchRect` 細金框；由於原圖是 710×120 橫卡，面板改以貼近 7px 外框的固定深色內容底覆蓋會形成寬空帶的內紋，再從同一張原圖疊回四個角花。內容區固定保留 14px 水平與 12px 垂直邊距，最小寬度為 360px，避免中文標題和四個按鈕擠出框外；可拖曳、縮放與既有按鈕均保留。時間、天氣、風向與風力的切換按鈕只保留在 Debug 浮動面板。`TopBar`、`TopBorder` 與 `TopHeaderRow` 會傳遞滑鼠輸入，選項、偵錯與結束回合按鈕則直接接收點擊。戰場中央回合卡把回合與行動方拆為 `TurnLabel` 與 `ActionLabel`。AI 單步檢閱的 `AiRoundStatusLabel` 是隱藏的 `TopBar` 除錯兄弟節點，不屬於玩家可見的回合卡。
   - 同一結算月份內，同勢力對同一目標城市的多筆出征，在互動戰役建立前合併為一場聯軍戰役。每支部隊保留原本武將、兵種與來源城市，因此戰後撤退與回歸仍會回到各自來源；資源會合併為攻方戰役資源。合併命令從待結算佇列移除，避免戰後重複建立第二場戰役。戰役開始後才追加的出征仍走既有援軍流程。
   - 戰役撤退目的地會列出可返回的來源城與戰役錨點相鄰的己方／無主城市；守方處於 Field Battle 且已抵達撤離區時，目標城額外以「退回城內防守」列為首項，選取後戰隊留在同一 Campaign 的內城等待後續城戰。City Battle 中目標城正是交戰地點，守方不可把它當作「返回來源城」再選一次；其他撤退仍只可選相鄰合法城市。若沒有合法目的地，撤退不會執行。
   - 在戰鬥結算中查看戰役城市的武將清單，參戰者的「狀態」會顯示公開戰況 `攻方／守方－在場／城內／預備／行軍／撤往鄰城／已潰滅／被俘`；仍不公開敵方兵力、能力或其他受情報遮蔽數值。
5. **已實作、待互動驗證—撤退與階段結果**：已有 Field／SiegePreparation／City／Resolved 狀態機、有效內城守軍檢查與空城直接陷落；玩家帶武將戰隊抵達撤離區後可由目的地對話框選擇來源城或相鄰友方／無主城市，守方野戰另可選擇退入內城。指定鄰城的兵力、傷兵與武將會立即回寫目的城，並記錄撤退目的地以避免戰役結算重複返還。第一版不設戰役中投降 UI。
6. **已完成—攻方三選一**：野戰勝利後可選 Immediate Assault、Prepare Next Month Siege、Withdraw；處理跨月準備、城市所有權與主力資源返還。
7. **部分完成—重編成與恢復**：野戰勝利決策面板提供「重編兵力」，玩家可在本國、同兵種的武將戰隊間跨來源及援軍批次分別轉移現役與傷兵，包含已抵達但尚未部署的 Reserve 援軍；行軍中、已撤離、俘虜及器械隊不納入。待部署隊伍仍留在援軍訂單，不會因重編提前進場或發放訂單金糧；零現役隊伍保留待命，正常部署後才發放金糧。轉移不得超出容量，接收方士氣依現役與傷兵總數加權；成功轉移後兩隊混亂清除、Energy 和彈藥於下次部署使用預設值，無現役的來源隊伍進入 Reserve。本國以外的盟軍不可操作。傷兵維持傷兵數量並以來源台帳記錄，混編後傷亡／恢復按來源城市 ID 升序分配。跨月 Field 雙方最多恢復 `50%`，雙方 Reserve（包括已抵達未部署援軍）與守方 InnerCity 最多恢復 `100%`，均使用各方 Food；攻方自動撤軍及未部署援軍結算時，具來源台帳的兵力依來源返還仍屬己方的城市，來源失效則回原有後備目的城；玩家主動選擇撤退城市時整隊仍抵達所選城。傷兵返回城市後自動轉為一般兵力。尚須實機檢查 UI 及野戰至城戰流程。
8. **已實作、待互動驗證—本國援軍**：已完成友軍城市路徑、最低守軍、來源扣除、每城每月一次、`2 × route links` ETA、Reserve Queue、`12` 隊上限、抵達後部署，以及野戰雙方各自後方入口與入口阻塞待命。玩家可從相鄰本國城市的攻擊面板編組兵種、武將、金糧並直接派遣至進行中的攻城戰；確認後會立即建立行軍訂單而非排入新的 Attack。戰役結束時未投入援軍依返還規則立即結算；完整操作與戰報仍待實機驗證。
9. **部分完成—外國援軍與控制權**：已有 Invitation、同盟／關係／城市安全接受判定、Gift／Expedition、`FactionId`／`ControllerType` 與跨國返還資料。玩家同側回合只可操作 `Player` 隊伍；按下結束回合後，未行動的同側 `Ai` 隊伍會逐隊使用共用 `BattleActionIntent` 與既有戰鬥 AI 完成行動，完成後才交給敵方。選取同側盟軍可設定「自由作戰／保持陣地／建議撤退／攻擊指定區域／保護指定隊伍」：保持陣地會優先 Guard，建議撤退會在已到達撤離區時優先依既有 Campaign 撤退規則離場；攻擊指定區域會進入目標選取，點選格子後盟軍 AI 優先向該格合法推進，若該格有可攻擊敵軍則直接攻擊；保護指定隊伍則選擇同側玩家隊伍，盟軍優先靠近，抵達相鄰格後 Guard。此為可拒絕的作戰建議，不轉移玩家操作權。每筆戰報現會保存各參戰勢力的投入、陣亡、撤回、現役、傷兵與實際在場作戰日數；已接受且實際派出部隊或資源的外國盟軍，在勝方時由該方主城按投入、傷亡與戰日支付有上限的 Gold／Food 報酬，並提高邀請方對盟軍的關係與信任。接受邀請卻沒有任何派遣貢獻者則扣減關係與信任，會直接影響日後援軍接受率。防守配置視窗在選擇盟軍來源城後會顯示「承諾報酬（金／糧）」兩個欄位，輸入值隨援軍請求建立 invitation；戰報會逐一列出盟軍投入、傷亡、撤回、戰日、報酬、關係／信任變化與履約結果。承諾仍受勝方支付城市現有資源限制。攻方邀請與守方使者 UI 已接入自訂支援，仍需完整互動驗證。
10. **進行中—AI 與整體驗證**：已有守方迎擊 AI 與 Campaign lifecycle／援軍 ETA／重編守恆自動測試；新增攻陷城市的閉環回歸：同一案例會核對城市易主、舊內政排程清除、守將去重俘虜與待處置佇列、出征隊伍駐入、雙方戰役金糧一次回寫，以及戰報的戰利品數字。援軍回歸另覆蓋「抵達時同側 `12` 隊名額已滿而停在 Reserve，已有在場隊伍離場釋出入口名額後，立即轉為 Field／Deployed」的等待隊列閉環。仍需以原生 Godot 互動確認其入口視覺位置與完整 Field → Gameplay → City 玩家流程；指定目標型盟軍協同與逐隊撤退則仍需補充互動 smoke test。

11. **已完成—戰後俘虜、繼承與復國**：Campaign 奪城俘虜會與戰報回到 Gameplay；玩家勝方以既有俘虜面板選擇招募、釋放、監禁或處決，AI 勝方則依能力與忠誠自動選擇四種處置。攻城時同一守將可能同時存在於城市名冊與戰役戰隊，結算以 officer ID 集合確保只俘虜、排入處置及列入戰報一次；戰報顯示亦會再去重以兼容舊存檔。AI 處置結果（招募、釋放、監禁、處決）不再被丟棄：即時戰略戰會在攻防結果後、Campaign 則在戰報顯示前，各自新增 Gameplay Log；每一行都以處置方的現任君主標記，例如「【丁原】已釋放武將『何進』」，故俘虜由「下獄」轉為「在野」時可追溯釋放事件。若被俘者為君主，俘虜面板會明示其君主身分與原勢力已進入繼承程序；戰鬥結果日誌也會列出「君主被俘」及 AI 繼位／勢力瓦解結果。即時戰略攻擊會在戰鬥判定前、Campaign 則在建立時，凍結攻方原君主的 officer ID；故被俘觸發自動繼位後，日誌與君主更替視窗都會正確記錄發動出征的原君主，而非繼位後的新君主，並可隨 locale 顯示姓名。AI 勢力的君主被俘而自動產生繼位者時，無論是即時戰略結算或 Campaign 戰報確認後，都會另外排入既有戰報風格的「君主更替」確認視窗，不會只藏在 Battle Log 文字內；視窗會先列出年月、原出征君主、來源城、目標城及被俘君主，明示觸發繼位的戰役原因，再列出前任與繼任者。本月攻擊結算會在結果視窗排隊期間暫停；玩家確認君主更替／勢力滅亡後，才繼續顯示下一場守城配兵或處理下一筆命令，故兩個 modal 不會重疊。玩家君主被俘或死亡時，繼承視窗會明示前任姓名與原因，要求玩家從全勢力所有存活、未被俘且未參戰的武將選擇新君主；其候選表會顯示統率、武力、智力、政治、魅力、忠誠，以及與前任君主的關係類型；關係資料即使只在任一方記錄亦會辨識，現有 `family` 類型顯示為「親族」。AI 的死亡／被俘自動繼位使用相同全勢力資格：有合格親族時必先在親族中按能力與忠誠選擇，無親族才由非親族選擇；前任資料遺失時才只比較能力。確認後的「君主更替」結果視窗亦會分別標示前任被俘或死亡。人事指令與 AI 主動改立亦會標示為人事任命／勢力人事決策：前者僅能從本勢力未被俘、未死亡、未參戰的現役武將選擇，確認後解除原君主的 Lord 職務並設置新君主；同樣會寫入日誌與顯示君主更替提示。AI 每月在安定狀態評估改立：不處理進行中戰役或外交命令的勢力，高齡或接近已知壽命的君主，僅在合格候選人的綜合能力明顯較高（或君主忠誠過低）時才讓位；候選人要求忠誠至少 70，計入統率、智力、政治、魅力、野心及家族關係。改立後原君主保留為一般武將、忠誠 +5；新君主野心超過 70 時，其餘部將會承受小幅忠誠下降，且六個月內不再改立。AI 改立會寫入 Gameplay Log 並顯示既有君主更替提示。勢力只保留一位君主，名稱、外交與頂欄立即更新。釋放時優先回到被俘前的 `HomeCityId`，以在野身分停留。因無繼承人而亡國的被俘君主會保留原勢力 ID；後續在野移動進入無主城市時會立即佔城、恢復君主與原勢力。無繼承人時勢力城市轉無主。玩家失去所有城市時，若君主已流亡在外且自由存活，遊戲繼續；玩家可在君主所在城市的資訊面板按「移動」，每月選擇前往一座相鄰城市；抵達無主城市後，需在城市資訊面板按「佔領」才會復國。流亡期間僅顯示可用的移動、查看、地圖及佔領等操作，暫不能登用武將；城市若已有歸屬或捲入進行中戰役，不能佔領。君主不符合流亡條件時仍敗北；若仍有城市但所屬武將全數死亡，也會敗北。

12. **已完成—勢力結果提示**：Gameplay 偵測到原本持有城市的勢力失去全部城市時，會在既有日誌之外以同戰報風格的 modal 顯示勢力滅亡；日誌、外交關係表與勢力顯示一律解析現任君主，不使用舊式 `xx軍` 後綴。多個勢力會依序顯示。玩家失去全部城市且沒有自由存活的流亡君主，或沒有存活的所屬武將而敗北時，顯示「遊戲敗北」modal；確認後隱藏地圖與 Gameplay HUD、恢復 Main Menu 與主選單音樂。若戰報仍在畫面上，結果提示會等戰報關閉後才顯示。

13. **已完成—共用存檔欄位的 Campaign 戰役續戰**：獨立測試戰場不支援 Save／Load。Campaign battle 的選項面板以一個「儲存／讀取」入口開啟既有 `SaveLoadDialog.tscn`，使用 Gameplay 相同的 50 個欄位（`slot01.json` 至 `slot50.json`），開始選單亦可讀取所有欄位；視窗內保留選 slot、描述、儲存與讀取按鈕。視窗初次開啟會置中，標題列可拖曳，並限制於目前 viewport；dialog 會攔截滑鼠輸入，不能在其上操作地圖。儲存前將目前 `BattleSaveData` 寫入 active campaign 的 `BattleSnapshotJson`，再存完整 `WorldState`。從任何位置讀取一般 Gameplay slot 時維持 Gameplay；若 slot 內有玩家參與、未結束且含 snapshot 的 Campaign，會自動重新開啟對應戰場、套用 snapshot。戰鬥結束後仍按既有流程回 Gameplay 處理戰報與後續回合。所有 Save／Load slot list 與儲存詳情會標示「大地圖」或「戰役戰鬥」；類型依存檔來源判定，舊存檔則依未結束 Campaign 的 snapshot 判定，不依賴玩家輸入的描述。

14. **已完成—玩家戰役撤退目的地對話框**：玩家帶武將戰隊抵達撤離區後，會以 `RetreatDestinationDialog.tscn` 顯示有效的來源己方城市及相鄰己方／無主城市；Field Battle 守方另會把目標城列為「退回城內防守：城市」，選擇後不會把部隊結算回大地圖，而是保留為同一 Campaign 的內城守軍。來源城市永遠優先列出為「返回來源城：城市」，每個其餘候選都是明確的「撤往：城市」按鈕，而非不可辨識的文字。使者借用盟軍步兵時亦開啟此對話框，但候選依使者的原勢力判定；選定城市只接回使者，盟軍步兵另行返還盟軍來源城。此候選集合同時由 `BattleCampaignService` 驗證與執行，AI 也使用相同規則。對話框沿用主遊戲深色面板、金棕標題列與指令按鈕樣式，初次置中、可拖曳並攔截戰場輸入。沒有合法目的地時不開啟空白選單，直接顯示「沒有可前往的城市，無法撤退。」

15. **已完成—回合 banner 行動鎖定**：開戰時由第一句開場武將台詞（包含台詞前的短暫鏡頭延遲）起，到 `TurnBanner` 完全隱藏為止，同步啟用全畫面透明輸入遮罩與戰場 `_Input`／`_UnhandledInput` 狀態門檻；玩家不能點選地圖、部隊、指令、Options 或拖曳面板。相同狀態亦會封鎖 AI 的單步決策、AI 控制切換及結束回合，並停用相應按鈕，因此玩家與 AI 都必須等 banner 完全隱藏後才可控制／執行部隊。其後每次攻守回合切換亦使用同一門檻。banner 由同一 serial 計時器隱藏時才解除鎖定並刷新指令，避免連續回合的舊 timer 提早恢復輸入或行動。

16. **已完成—繼承血緣優先**：`relationship_type` 的 `family,blood` 與 `family,non-blood` 分別表示血親與非血親。玩家繼承表會分別顯示「血親」與「非血親」及依本局年份計算的年齡；AI 在君主死亡或被俘時，從全勢力合格武將依血親、非血親、無關係排序，再於同一關係層級比較能力與忠誠。關係資料只要任一方向有記錄即可辨識。開發期間，任何存檔載入都會從目前 `data/person/officer_data.json` 重新同步每位武將的 `relationship_type`；城市、所屬、忠誠、經驗與其他存檔中的戰役狀態仍保持原值。

17. **已完成—戰役俘虜批次繼承**：即時戰略攻城與 Campaign 戰役均先處理該戰役全部戰死與俘虜，再為每個受影響勢力只執行一次繼承。已於本戰死亡的武將會從俘虜候選排除，故不會再同時出現「戰死、被俘、被釋放」；同城守將亦不會被先選為新君主、隨即在同一戰役再次被俘。若全數合格人選均已死亡或被俘，才按既有規則進入勢力滅亡或玩家繼承流程。

18. **已完成—武將選擇表排序與所在地篩選**：共用武將選擇表支援點擊任一欄位標題排序；文字欄首次點擊為升冪、數值欄首次點擊為降冪，再點擊同欄位切換方向，且數值欄依數值而非字串排序。候選武將分布於多個所在地時，表格顯示「所在地」下拉篩選。登用人士額外顯示勢力（現任君主名稱；無所屬勢力則為在野）、城市、狀態、年齡、忠誠、野心、統率、武力、智力、政治、魅力與戰鬥等資料；`CityId = 0`、未落在地圖城市的武將不會列為登用候選。在野武將的忠誠顯示 `--`，並於忠誠排序時作為無數值處理。解除武將候選表保留官職、狀態，並顯示年齡、忠誠、統率、武力、智力、政治、魅力與戰鬥，讓玩家在執行前完整比較。軍事面板確認移動或攻擊時，若沒有相連的合法友方或敵方城市，會直接在面板內顯示原因，而不只寫入 Gameplay Log。

19. **已完成—攻擊面板軍師建言**：攻擊面板將「軍師建言」按鈕置於底部、與「確認攻擊」並列。按下後優先由本勢力仍可用的首席軍師發言；未任命或該軍師不可用時，改由來源城市智力最高的本地武將建言。建言會開啟既有參謀對話框，以武將肖像、姓名、職位與訊息方式呈現。建言只讀取目前目標與玩家已配置的出征武將、兵力、糧草、外交關係及已取得的城市情報，不會自動勾選武將、改變配兵或送出命令；目標城不在已知情報內時不顯示守軍與城防數字，而是建議先偵查。已知情報時則以出征兵力、守軍及城防提示「不宜強攻／謹慎出擊／可考慮出擊」；未配兵、未帶糧或將撕毀仍有效的同盟／停戰時，各自優先提示準備、補給或外交風險。

20. **已完成—外交目標關係值**：外交面板的「目標勢力」下拉清單在每個勢力名稱後顯示目前關係值（正值附 `+`）與關係狀態，例如「劉焉｜關係 +35｜同盟」，使玩家可在提出同盟、停戰或其他外交行動前比較目標。

21. **已完成—使者與賞賜人選能力比較**：外交使者選擇表顯示城市、狀態、忠誠、魅力、智力及政治；年齡與統率不屬外交選派的判斷資料，故不顯示。賞賜武將選擇表顯示職務、任命、城市、狀態、年齡、忠誠與全部能力。兩者均沿用共用表格的欄位標題排序，故可按忠誠或所需能力比較後再選人。

22. **已完成—內政計畫丞相建言**：內政面板將「丞相建言」置於「新增計畫」旁。按下後優先由本勢力仍可用的丞相發言；未任命或該丞相不可用時，改由來源城市政治最高、再以智力排序的本地武將建言。建言使用既有參謀對話框的肖像、姓名、職位與訊息呈現方式，讀取目前選定的內政項目、每月投入金、執行月數及城市農業、商業、城防、防災、Gold／Food 狀態，提示投資優先順序；不會自動改變項目、武將、金額或新增計畫。

23. **已完成—徵兵面板招募建言**：徵兵面板將「招募建言」置於確認按鈕旁。按下後優先由本勢力仍可用的首席軍師發言；未任命或該軍師不可用時，改由來源城市智力最高、再以統率排序的本地武將建言。建言使用既有參謀對話框的肖像、姓名、職位與訊息呈現方式，讀取目前選定的兵種、徵兵數量、可徵上限、Gold／Food 成本與兵種特性；接近可徵上限時提醒保留人口與資源，騎兵、攻城兵、遠程兵及一般兵種各有不同的招募取捨提示，不會自動改變兵種、數量或確認徵兵。

24. **已完成—外交計畫建言**：外交面板將「外交建言」置於確認按鈕旁。按下後優先由本勢力仍可用的首席軍師發言；未任命或該軍師不可用時，改由來源城市魅力最高、再以智力排序的本地武將建言。建言使用既有參謀對話框的肖像、姓名、職位與訊息呈現方式，讀取目前選定的外交行動、目標勢力、關係值、條約月數、Gold／Food／Horse 條件、使者能力、對方君主、來源城市民心與雙方兵力。贈禮明示月底結算與關係提升 `3..25` 的預期，毀約明示立即回到中立與關係 `-18`；同盟、停戰與索取則顯示以現有資料估算的成功機率，以及有利／謹慎／風險偏高的策略提示。建言不會自動變更或送出外交命令。

25. **已完成—間諜計畫建言**：間諜面板將「間諜建言」置於「確認間諜」旁。按下後優先由本勢力仍可用的首席軍師發言；未任命或該軍師不可用時，改由來源城市智力最高、再以魅力排序的本地武將建言。建言使用既有參謀對話框的肖像、姓名、職位與訊息呈現方式，讀取目前選定的間諜行動、目標城市、執行武將、敵城武將平均智力／魅力、敵城城防、來源城市民心與城防、執行者間諜階級，顯示以目前資料估算的成功率與身分暴露率；數值仍可能受裝備等實際結算資料影響。偵查明示約三個月的城內情報，破壞明示 Gold／Food／城防的實際隨機損失範圍，煽動明示民心損失範圍，暗殺則明示指定目標與較高暴露風險。建言不會自動選擇武將、改變行動或送出間諜命令。

26. **已完成—賞賜建言**：賞賜面板將「賞賜建言」置於「確認賞賜」旁。按下後優先由本勢力仍可用的丞相發言；未任命或該丞相不可用時，改由來源城市政治最高、再以智力排序的本地武將建言。建言比較本城可賞賜的非君主武將，優先推薦忠誠較低、野心較高者；選有道具時，另將武器、馬匹、書籍、寶物分別偏向武力／戰鬥、統率／戰鬥、智力／政治、魅力／政治較適合的人選。建言會明示目前選定武將、Gold／Food／道具帶來的忠誠增量、忠誠上限 100、道具會直接裝備給受賞者，以及建議人選是否與目前選擇一致；不會自動改選武將、改變資源或送出賞賜。

27. **已完成—人事指令建言**：指派職位、改立君主、太守授權、解除武將與索回道具的確認按鈕旁均提供對應建言。優先由丞相、否則由本城政治最高的可用武將以既有肖像式參謀對話框發言。任命建言顯示接任／替換效果與候選的政治、智力、統率；繼位建言顯示候選能力、忠誠與野心；太守建言區分未授權、玩家指定的半授權、太守自行規劃的完全授權；解除建言明示在野、職務清除與道具返還；索回建言明示移除的裝備能力與忠誠效果。建言不會自動送出任何人事命令。

28. **已完成—未選武將的任命建言**：指派職位面板即使尚未選擇武將，仍會依目前職位下拉選項，在本勢力可任命、非君主武將間評分並推薦最佳人選；太守依政治、智力、魅力，軍師依智力、政治、魅力，丞相依政治、智力、魅力，首席軍師依智力、統率、戰鬥評分。已選武將時，建言並列目前人選與最佳人選的分數，明示目前選擇是否已是最佳、或只是可任命但較弱的選擇；分數只供建言比較，不改變既有任命規則。

29. **已完成—改立君主建言與清除選擇**：改立君主面板的「繼位建言」與「清除選擇」均為 locale 化按鈕。清除選擇後，確認改立會在同一面板以警告提示先選擇武將；未選擇時建言依全部合法候選推薦綜合最佳人選，並列出統率、武力、智力、政治、魅力、戰鬥、野心、年齡與現任君主關係。血親、非血親關係與約 30 至 60 歲的成熟年齡各有推薦加分；71 歲以上或過於年輕者會降低建言評分。已選擇時建言顯示該候選的資料及綜合評分，與現任君主比較，並在有更佳合法候選時明示其姓名與分數；忠誠不納入此處的評分或顯示。這些評分僅作決策輔助，不改變原有繼位資格或自動繼承規則。

30. **已完成—半授權計畫建言**：太守授權面板選擇半授權時，授權建言會以與完全授權 AI 相同的城市需求評估，考慮農業、商業、城防、防災、人口、Gold、Food、兵力、太守能力與已進行的內政，推薦一個內政項目及 2 至 4 個月的執行期；同時比較目前玩家指定的項目／月數是否一致。建言只提供建議，不會修改半授權的下拉選項或月數。

31. **已完成—解除武將的可決策建言**：解除武將面板的「人事建言」改為結論、預期結果、風險、替代方案四段式。建言會讀取被選武將的既有任命、丞相／首席軍師職位、統率、智力、政治與持有道具數量；未持有職務時提示可解除，持有職務但本城沒有可用非君主候補時提示暫不建議解除，否則會明示候補武將並建議先補位。候補評分依太守、軍師、丞相、首席軍師的相應能力需求選擇，不採用忠誠作為解除判斷，也不會自動任命、解除或移動任何武將／道具。

32. **已完成—索回道具的分階段建言**：索回道具面板的「道具建言」會依選擇狀態提供不同內容：未選持有人時，若本城有持有人與道具則提示一組可先檢視的對象，否則明示沒有可索回目標；已選持有人但尚未選道具時，會從其持有道具中推薦對既有職務影響較低者；選定道具後則以結論、預期結果、風險、替代方案四段式顯示能力／忠誠損失、職務加權影響及可改索回的低影響道具。若沒有其他持有道具，替代方案會依武器、馬匹、書籍、寶物的對應能力建議本城較適合的非君主受賞者，或建議先保留於勢力庫存。建言只讀取資料，不會自動選擇、索回或賞賜道具。

33. **已完成—登用人士的建言、清除與面板警告**：登用人士面板在武將選擇列加入「清除選擇」，並於確認按鈕旁加入「登用建言」。未選登用對象時，建言會在可見且合法的候選中，依魅力、智力、政治、統率、武力、戰鬥的綜合評分推薦優先接觸者；已選對象時，建言會列出能力、目前所屬、基本登用金與已設定的金／糧／道具贈禮，並明示成功後加入本城及原有職務解除的結果。候選評分僅供比較，實際登用仍依既有出仕意願結算。清除選擇後，確認登用會在同一面板顯示「請選擇武將」警告，不只寫入 Gameplay Log；建言與按鈕均不會自動選人或送出登用。

34. **已完成—登用接受分數建言**：登用建言會以與 `ExecuteHireOfficer` 共用的接受分數與門檻，直接顯示目前贈金、贈糧與贈送道具下的「可成功」或「目前不足」，並列出接受分數／門檻及高出或尚差的分數。自由人士門檻為 80，受僱武將門檻為 40；分數會沿用既有的城市民心／君主魅力／目標魅力／野心，或受僱者的忠誠／野心，以及贈禮加成。這是既有確定性接受判定的預覽，不另行引入隨機百分比，故與確認登用的實際結算一致。

35. **已完成—登用的君主關係加成**：候選武將與玩家君主的關係會納入登用接受分數：血親 `+20`、非血親親族 `+10`、一般親族 `+8`，未知或無關係為 `0`。關係會雙向讀取角色資料，與既有繼位關係判斷一致；登用建言會同時顯示關係名稱與加成。此加成由接受分數共用函式提供，確認登用與建言使用相同結果。

36. **已完成—俘虜管理建言**：俘虜管理面板將「俘虜建言」置於招降、釋放、處決按鈕旁，並沿用既有肖像式參謀對話框。未選俘虜時，建言會依目前贈金、道具與任命職位，推薦招降成功率最高、再比較綜合能力的俘虜；選定後會顯示招降成功率、能力、忠誠、野心、目前贈禮與對應建議。成功率預估與招降結算共用同一公式，包含關係、君主魅力、忠誠、野心、城市民心、贈金、道具與任命職位，並保留既有 5% 至 95% 的隨機成功率範圍；建言不會自動處置任何俘虜。

37. **已完成—工兵與戰役裝備獨立配置**：攻擊與守城面板的武將配兵僅保留步、槍、騎、弓、弩五種兵種；工兵改為不需武將統率的「戰役支援」數量。補給車、衝車、雲梯、投石車亦改由此支援列配置，每方各限一輛／具；選擇任何裝備必須同時派出至少一隊工兵。確認命令時工兵與三種城市庫存攻城器會一併保留，月末建立戰役時工兵與每項設備會作為無武將的戰役隊伍加入；補給車提供既有補給車戰場能力。舊的武將統率攻城兵配置不再由 UI 產生。

38. **已完成—測試工具的戰役支援補給**：God Mode 的測試工具新增「戰役裝備 +1」與「工兵 +300」。兩者只對目前選取的玩家城市生效；前者將補給車、衝車、雲梯、投石車庫存各加一，後者直接加入 300 名工兵。補給車已具城市庫存，戰役支援列會檢查並在出征時保留一輛。操作會寫入 Gameplay Log 並刷新城市面板。

39. **已完成—城市檢視補給車欄位**：查看城市的城市表格在雲梯後新增「補給車」欄位。資訊可見時以與其他攻城器械一致的「庫存（建造進度／所需進度）」格式顯示，例如 `1 (0/100)`；敵方未取得完整情報時維持未知遮罩；欄位可點擊排序。

40. **已完成—補給車建造**：內政的「建設」項目在工坊達 Lv.1 後提供「補給車」。它與衝車、投石車、雲梯共用建造武將、每月投入與 100 點完成一輛的進度規則；完成後增加城市補給車庫存，供戰役支援列選用。

41. **已完成—戰役裝備工兵需求**：戰役支援依裝備加總所需工兵：補給車 `20`、衝車 `30`、雲梯 `50`、投石車 `50`。每項裝備各自佔一列，避免在窄面板內橫向捲動；城市沒有庫存的裝備不顯示，有庫存的裝備可直接點選。若當下配置的工兵不足，按鈕會保持未選取並在同一面板提示所需／已配置數量。確認攻擊或守城時會再次驗證，避免配置在資料變動後失效。

42. **已完成—工兵隊與裝備操作員分離**：戰役支援的工兵輸入改為「工兵隊」，而非包含裝備操作員的總數。每件已選裝備會先從城市工兵總數預留操作員；工兵隊可分配上限為城市總工兵扣除該預留數。例如 300 工兵選補給車後，補給車操作員占 20，工兵隊最多可配置 280；實際出征與城市扣除為工兵隊加上操作員總數。

43. **已完成—戰後戰役裝備返還**：補給車、衝車、雲梯與投石車在出征時自城市庫存保留。戰役結束、部隊撤退或未部署援軍返還時，仍存活的裝備隊會把該裝備與相應的工兵操作員一併返還至其目的城市；裝備隊在戰場被摧毀時，裝備與操作員才會損失。月末攻擊在建立戰役前取消、衝突或失敗的返還路徑亦會歸還補給車庫存。

44. **已完成—測試工具設施升級**：God Mode 的測試工具新增「弓坊升級」與「馬場升級」。按鈕只對目前選取的玩家城市生效，每次將相應設施提升一級並把該設施建造進度重設為 `0`；操作會寫入 Gameplay Log 並刷新城市資訊。

45. **已完成—城市移動兵種與軍資配置**：城市「移動」視窗的目標城市標題會使用 locale key；步兵、槍兵、騎兵、弓兵、弩兵及工兵會各自顯示「城內」可用數量，讓玩家逐項選擇移動量；補給車、衝車、雲梯與投石車亦各自顯示庫存。各列提供本地化的「最大」按鈕以一次填入上限；兵種或軍資的城內數量為 `0` 時整列不顯示。Gold、Food 與 Horse 亦有「最大」按鈕，且初始值均為 `0`。命令與月末結算會保留原選擇的兵種配置，不會以其他兵種替代補足；俘虜在檢視與移動名冊的忠誠欄均顯示 `-`。

46. **已完成—大地圖與戰場行動音效**：大地圖軍隊／攻擊／援軍移動動畫播放 `move_army.ogg`，攜帶金糧、資源或戰役裝備的後勤移動播放 `move_logistics.ogg`。戰場的人類步兵、槍兵、弓弩兵與工兵移動共用隨機 `infantry_movement_X.ogg`，騎兵使用隨機 `cavalry_movement_X.ogg`；投石車、補給車、衝車與雲梯四種車輛共用隨機 `catapult_movement_X.ogg`。人類或騎兵的路徑跨過橋格時，以相應的 `*_cross_bridge.ogg` 取代一般移動聲。步／槍／工兵攻擊使用隨機 `infantry_attack_X.ogg`，弓弩攻擊使用隨機 `archer_attack_X.ogg`，騎兵使用隨機 `cavalry_attack_X.ogg`，投石車使用隨機 `catapult_attack_X.ogg`；人類受傷使用隨機 `human_hurt_X.ogg`，城門開啟使用隨機 `gate_open_X.ogg`、關閉使用 `gate_close.ogg`。工兵造橋或木柵播放 `engineer_build_X.ogg`，修橋或城門播放 `engineer_repair_X.ogg`，拆除木柵或陷阱播放 `engineer_destroy_X.ogg`；目前沒有工兵拆橋指令。上述事件由玩家與 AI 的共用行動路徑觸發，遵從既有 SFX 開關及音量；播放採多聲道池並快取已載入音源，攻擊與受傷聲可重疊而不互相截斷。

47. **已完成—工兵修城門指令辨識**：守方工兵與受損、未毀壞城門相鄰時，工程按鈕顯示「修理城門（+600 耐久）」；其餘工程目標維持「架橋」。修門仍沿用既有規則：城門開啟時，守方城外不可有同隊友軍；修理成功會關門。工兵站在城門格本身不能修理，必須站在上下左右相鄰格並將城門作為 Work 目標。
