# Phase 7.2.16G 皇帝詔書編輯器

從「主選單 → 遊戲編輯器 → 皇帝詔書」進入。選「新增詔書」可撰寫標題與正文，設定最早年月、接收勢力、頒詔條件、目標、期限與獎懲。右欄預覽會隨設定更新。

## 頒詔與結算

- 每次月結在朝廷收支結算後檢查。達到最早年月且條件成立才頒發。同月可有多道詔書，每道自訂詔書每局對同一勢力只發一次。
- 適用於資料包指定劇本中仍有皇帝與朝廷所在城的戰局。沿用朝廷資格檢查，僅向有可用城池的合資格玩家勢力頒發。黃巾及選擇黃巾立場的自創君主不收詔。指定勢力由 AI 控制時不會接詔。
- 回覆期限從頒詔月起算，可在截止月內回覆。拒詔與逾期未答覆使用同一組好感與聲望扣減。若答覆前君主更替或目標城市易主，詔書失效，免罰。
- 奉詔立即調整好感，任務不可放棄。執行期限從奉詔月起算。例為四月奉詔、執行期三個月，七月結算先檢查達標，再判定失敗。奉詔後失敗另計懲罰。
- 城市目標使用頒詔時指定的己方城市，以奉詔時數值為基準。農業、商業及城防上限為 100。武將、城池計算勢力淨增量。戰役勝利只計奉詔後有完整結算的戰報。
- 完成獎勵包括好感、功績、金錢，以及難度對應的積分和聲望。已按編輯設定頒發的詔書會將條款存入戰局，修改或刪除範本不會重算。
- 內建徵糧、出征與緊急詔書保留原有條件、文字和目標。可個別調整期限、難度、金錢及朝廷獎懲。還原時移除該筆編輯設定，恢復資料包及既有回覆期限設定。

## JSON 與 MOD

編輯器以 UTF-8 寫入 `user://edict-workshop-v1.json`。相同 ID 優先使用本機設定。原版 `data/story/story1/story.json` 的 `edicts.decrees` 預設為空陣列。製作 MOD 時，將完整劇情資料包放在 `user://mods/story.json`，把以下物件加入 `edicts.decrees`。

```json
{
  "id": "decree_market", "year": 184, "month": 2, "faction": 1,
  "trigger": "date", "metric": "commerce", "target": 4,
  "replyMonths": 2, "months": 5, "gold": 200, "difficulty": 3,
  "acceptFavor": 1, "completedFavor": 5, "completedMerit": 12,
  "declinedFavor": -5, "declinedPrestige": -2,
  "failedFavor": -3, "failedPrestige": -1,
  "zh": { "title": "興市詔", "body": "命卿振興市集。" }
}
```

- 自訂 ID 使用 `decree_` 前綴，限英數及底線，不可含雙底線或重複。只有自訂詔書可放入此陣列。至少提供 `zh` 或 `en` 其中一種文字。標題最多 50 字，正文最多 220 字。
- `faction` 為 0 時適用所有合資格玩家。正數指定勢力 ID。
- `trigger` 可選 `date` 到期、`protector` 控制皇帝所在城、`unclaimed` 皇帝所在城無主、`besieged` 皇帝所在城被圍、`lowGrain` 御倉不足一個月用糧。
- `metric` 支援 `farm`、`commerce`、`defense`、`food`、`gold`、`troops`、`horses`、`officers`、`expand`、`victory`。最後一項的目標固定為 1。
- 回覆期為 1 至 12 個月，執行期為 1 至 120 個月，難度為 1 至 5。懲罰填 0 或負數。

## 驗證入口

`tests/CustomRulerFlow.tscn` 加上 `-- --test-workshop --test-story-audio` 可檢查表單、還原、刪除、頒發、存讀檔及四種結算結果。請使用隔離的 APPDATA。`tests/RunStoryContent.ps1` 檢查 MOD 詔書及無效資料包回退。
