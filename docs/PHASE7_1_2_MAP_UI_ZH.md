# Phase 7.1.2 大地圖主介面、視窗管理及操作統一

對應 [Phase 7.1.1 實機審查](PHASE7_1_1_UI_UX_AUDIT_ZH.md) 第 03、05 項，並補充第 09 項的運輸入口提示。本次沒有調整出征、補給、AI 或存檔格式。

## 操作

| 操作 | 結果 |
|---|---|
| 新局、讀檔 | 依 MainCityRules 選城及定位。君主可用時優先所在己城，其餘依既有備用規則。何進開局顯示長安，先前依列表順序選到洛陽。 |
| 點城、返回主城 | 一般點城保留鏡頭，金框標出所選城市。無對話框時按 Home 或點城市欄的主城圖示可重新定位，即使已選中主城也有效。定位受地圖邊界限制。 |
| 策略地圖 | 選城後按「定位城市」返回主圖。出征等選取模式保留「取消／確認選擇」，不直接改變出發城。 |
| 切換左側指令 | 同級表單暫時隱藏，返回同一指令可繼續填寫。重按目前指令不重設。選人、建言、地圖選取等共用子窗會退出。 |
| Esc | 先收起下拉清單或退出編輯，再逐層關閉表單。存讀檔確認框視為取消。外交提案、俘虜處置等需要明確決定的視窗不會因 Esc 自動拒絕或確認。 |
| 日誌 | 空白時縮成右側短標題列。第一筆紀錄展開日誌，玩家手動縮小則維持縮小。保留拖曳、縮放及篩選。 |
| 指令說明 | 滑鼠停留可查看非己城、戰役結算及缺少商人的停用原因。軍事提示列出物資運輸入口。 |

草稿只存在當前遊戲工作階段。切城、換月、讀檔、切換語言、成功執行命令或城市與武將狀態更新時，會清除暫存表單，避免使用過期資源或人選。主動關窗不保留該窗草稿。

## 實機回歸

Windows、Godot 4.8 .NET、繁中、獨立資料目錄 3KingdomAudit712a。連結為本機測試截圖，涵蓋開發及複測各輪。畫面以最後一輪為準。

- [1280×720 薊](../tmpbuild/phase712/ji.jpg)及 [960×540 薊](../tmpbuild/phase712/small.jpg)均可見城名和旗幟。另測[長安](../tmpbuild/phase712/changan.jpg)、[手動選洛陽](../tmpbuild/phase712/luoyang.jpg)、[定位雲南](../tmpbuild/phase712/yunnan.jpg)及 [Home 回薊](../tmpbuild/phase712/back.jpg)。
- 內政執行月數調到 4，依序切商人、間諜、民事，再回內政仍為 4。武將選擇按 Esc 回內政，再按回地圖。另測[關羽 1,000 步兵](../tmpbuild/phase712/army.jpg)切[民事](../tmpbuild/phase712/civilFinal.jpg)，[回軍事](../tmpbuild/phase712/armyResume.jpg)保留北平、關羽及兵數，沒有提交攻擊。
- [攻擊選城](../tmpbuild/phase712/target.jpg)取消後回出征表單。[軍事提示展開](../tmpbuild/phase712/hover.jpg)時按一次 [Esc](../tmpbuild/phase712/escHover.jpg) 可關窗。[下拉清單](../tmpbuild/phase712/drop.jpg)按 [Esc](../tmpbuild/phase712/dropEsc.jpg) 保留軍事主窗。
- 徵兵表單開啟時改選襄平，舊窗關閉，停用按鈕顯示[原因](../tmpbuild/phase712/disabled.jpg)。點[主城圖示](../tmpbuild/phase712/homeButton.jpg)回薊。
- F5／F9、[讀檔後日誌展開](../tmpbuild/phase712/expanded.jpg)、手動縮小後再讀檔、[存檔確認](../tmpbuild/phase712/confirm.jpg)按 [Esc 取消](../tmpbuild/phase712/cancel.jpg)均已測。劉焉一月結束後[月報](../tmpbuild/phase712/report.jpg)按 Esc 回[二月大地圖](../tmpbuild/phase712/feb.jpg)。
- 主專案與 AiHarness 建置零警告、零錯誤。AiHarness 的 save-load 12、command-helper-rules 19、spy-log-privacy 7、deployment-draft 16，共 54 項通過。這些是相關規則回歸，視窗行為由前述實機操作驗證。

尚未逐一實測英文、任意拖移後的自訂面板位置、所有強制決策流程及全部指令組合。戰場選單裁切、獨立野戰入口及零糧出征警告留待戰鬥與出征階段處理。
