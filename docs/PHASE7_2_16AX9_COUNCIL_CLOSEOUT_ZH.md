# 7.2.16AX9 年度會議整合驗收及階段收尾

**結論**　AJ 至 AX9 的年度會議主流程通過整合驗收，建議結束本階段功能開發。弱勢勢力軍事平衡與小視窗的視覺體驗保留追蹤。此結論以自動化操作、模擬與流程審查為依據，尚無真人試玩評分。

## 玩家體驗

| 玩家想做的事 | 已驗證的行為 | 體驗判斷 |
| --- | --- | --- |
| 快速訂定本年方向 | 年初可選全國或單城，可稍後再議、略過，三月仍可由主地圖再開 | 不需逐城下令。年初草案新增全權太守按月整備、君主決定出兵的提示 |
| 聽取不同意見 | 君主與重臣提案並列，重臣的施政和軍事表態分開；預覽可分項採納 | 可保留自己的內政、只採納軍略。預覽期間不能直接頒布 |
| 選擇進攻方向 | 常駐地圖與草案雙向選城，可比較不同出兵城、看重臣推薦、切換四個情報圖層 | 快速決策只需看路線與本月摘要。詳細推演按需展開，未知兵力維持問號 |
| 知道誰在執行 | 主地圖追蹤、施政報告、重讀存檔使用相同的整備狀態 | 直轄、半權、太守不可用、已有調動、內政已改各有提示。停戰優先顯示，過期推演不再出現 |
| 年中調整或撤回 | 檢視差異、返回修改、取消、還原、頒布與歷次版本保存 | 取消保留已頒布路線和現有命令。全權太守可調兵支援，進攻仍須君主下令 |
| 年終檢討 | 年底封存、跨年讀檔、次年一月查閱考核 | 上年進度不會被新年度城市變化改寫 |

## 本次驗收證據

- 主專案與 AiHarness 建置皆為 0 警告、0 錯誤。歷史名冊及相關回歸共 640 項通過，0 失敗。
- Godot 無視窗整合流程以隔離存檔執行，取得 `CUSTOM PASS`。紀錄中的 `ye_relief` 警告由故事編輯器拒絕格式錯誤的內容時產生。
- 1600×900 的常駐地圖為 754×258，1280×720 為 594×136。兩種尺寸都檢查頂列圖示位置。小視窗另驗證物資選單、比較表展開與收起、改案覆核、返回及取消。這些檢查無法評斷字體、色彩對比或密集城名的實機辨識度。
- 新增 `COMPACT COUNCIL CANCEL OK` 與 `COUNCIL READINESS RELOAD OK`。重讀軍事方案後，依次測試直轄、半權及停戰，確認不重複召開年會或增發命令。
- AX9 以一個種子重新抽驗動態敵軍 30 局、原版起點 20 局，共 3,000 勢力月。前者送出步兵 2,364 人，後者未發生步兵調運。跨城步兵實際送達另由專項測試覆蓋。[AX8 的 500 局完整平衡結果](PHASE7_2_16AX8_READINESS_BALANCE_ZH.md) 為前階段證據，未計入本次抽驗。

## 保留追蹤

1. **軍事平衡**　AX8 原版起點的張角在測試路線未達兵糧基準。何進與張角的進攻組在強制糧荒下也有更多缺糧城月。若後續進入戰役平衡，優先檢查弱勢方是否有可行的休整、改選或防守策略。既有模擬沒有涵蓋各國 AI 自由征戰。
2. **小視窗**　1280×720 的地圖高度有限。密集城群要使用定位和縮放，提案比較需要捲動。後續真人試玩宜觀察首次選城、判讀反對理由和找到軍情詳報的過程。

## 重跑

從專案根目錄使用 PowerShell。Godot 測試使用獨立的 APPDATA，避免修改玩家存檔。

```powershell
dotnet build ThreeKingdom.csproj --no-restore
dotnet build tools/AiHarness/AiHarness.csproj --no-restore
dotnet run --project tools/AiHarness --no-build -- --historical-roster-only
dotnet run --project tools/AiHarness --no-build -- --readiness-balance 1
dotnet run --project tools/AiHarness --no-build -- --readiness-balance 1 --original-garrisons
$priorAppData = $env:APPDATA
try {
    $env:APPDATA = (New-Item -ItemType Directory -Path "tmpbuild/ax9-$([guid]::NewGuid())").FullName
    & $env:GODOT_PATH --headless --verbose --path . --log-file "$env:APPDATA/test.log" --quit-after 12000 res://tests/CustomRulerFlow.tscn -- --test-workshop --test-story-audio
} finally {
    $env:APPDATA = $priorAppData
}
```
