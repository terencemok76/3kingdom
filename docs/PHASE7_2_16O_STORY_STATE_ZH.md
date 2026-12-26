# Phase 7.2.16O 劇情變數、事件旗標及跨事件條件

## 編輯步驟

1. 選取事件，按「條件與效果」→「變數與旗標」。自訂選項請從「多選項」進入該列的「條件與效果」。
2. 按「新增全部成立」或「新增任一成立」。每組最多八條，兩組都要符合，空白群組不設限制。這些條件與原有的城市、分支、年月、君主及城市歸屬條件一起檢查。
3. 「變數」可使用六種數值比較。「旗標開啟」及「旗標關閉」只需填名稱。「事件已接受」「事件已拒絕」「決策成功」「決策失敗」可選任何勢力較早月份的事件。
4. 按「新增狀態變更」，設定時機、動作和名稱。可設定整數、增加或減少整數、開啟或關閉旗標。每個方案最多八條，按「上移」調整執行順序。
5. 按「套用至規則」和「套用至草稿」。自訂選項還要套用選項表單。最後按「儲存並套用」。
6. 在「流程模擬」查看條件、目前數值與變更紀錄。底部「測試數值」選單會列出已儲存的變數及旗標。旗標輸入 1 開啟、0 關閉。只影響模擬世界，重新開始即清除。可用「關聯檢查」找出缺少寫入來源的名稱及互相矛盾的旗標條件。

## 運作規則

- 狀態由同一戰局的所有勢力共用，隨遊戲存檔保存。未設定的變數為 0，旗標為關閉。舊存檔不會追溯執行已決事件的變更。
- 名稱區分大小寫，限 1 至 48 個文字、數字、底線、點及連字號。變數與旗標各自獨立。增減超出 32 位元有號整數範圍時停在上下限。不同勢力如需獨立進度，可用不同名稱，例如 ye.trust、luoyang.trust。
- 事件層級的條件控制整個事件是否出現。自訂選項的條件只控制該選項能否選取。寫入時只執行實際選中方案的變更。拒絕整個事件時只執行事件層級的拒絕變更。
- 選擇時的變更適用於該方案的所有結果。成功時及失敗時可指定整組或單一加權結果。所有符合的變更依清單順序執行。預覽、資源不足、重複按下及事件失效均不寫入。
- 直接引用事件時，已接受涵蓋預設接受及所有自訂選項。決策成功與決策失敗要求曾執行機率判定。若需指定某選項、結果或任務完成狀態，使用既有「編輯分支」。
- 同月可透過變數或旗標連動。狀態改變後會重新檢查本月尚未出現且帶有劇情條件的事件。已結算或已失效的事件不會重開。直接引用其他事件則限較早月份。

## MOD 範例

在前置事件的原始 JSON 加入 state。選擇預設接受時民望增加 5 並開啟旗標，拒絕時民望減少 2。

```json
{
  "state": {
    "all": [{ "kind": "FlagOff", "key": "已賑災" }],
    "changes": [
      { "action": "Add", "key": "民望", "value": 5 },
      { "action": "FlagOn", "key": "已賑災" },
      { "action": "Add", "key": "民望", "value": -2, "when": "Declined" }
    ]
  }
}
```

較晚月份的事件可同時要求民望、旗標和先前事件的決策。下例的兩條 all 都要成立，any 至少一條成立。

```json
{
  "state": {
    "all": [
      { "kind": "Variable", "key": "民望", "op": "AtLeast", "value": 5 },
      { "kind": "FlagOn", "key": "已賑災" }
    ],
    "any": [
      { "kind": "Accepted", "key": "ye_relief" },
      { "kind": "Succeeded", "key": "luoyang_guard" }
    ],
    "changes": [{ "action": "FlagOff", "key": "已賑災" }]
  }
}
```

| 欄位 | 可用值 |
|---|---|
| kind | Variable、FlagOn、FlagOff、Accepted、Declined、Succeeded、Failed |
| op | AtLeast、Below、AtMost、Above、Equal、NotEqual |
| action | Set、Add、FlagOn、FlagOff |
| when | Selected（預設）、Declined、Success、Failure |
| result | 指定該方案的加權結果 ID，或用 normal 表示普通結果。只可搭配 Success 或 Failure |

## 驗證

隔離 APPDATA 後執行 `tests/CustomRulerFlow.tscn`，參數 `-- --test-workshop --test-story-audio`，檢查 `STORY STATE EDITOR OK`、`WEIGHTS EDITOR OK`、`CUSTOM PASS`。執行 `tests/RunStoryContent.ps1` 驗證故事包、MOD 重啟、還原及無效資料回退。
