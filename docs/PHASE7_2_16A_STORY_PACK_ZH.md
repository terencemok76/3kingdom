# Phase 7.2.16A　劇情、任務與詔書 JSON 資料包

## 如何製作第一個 MOD

1. 複製 [data/story/story1/story.json](../data/story/story1/story.json) 整份檔案到 `user://mods/story.json`。Windows 預設位置是 `%APPDATA%\Godot\app_userdata\3Kingdom\mods\story.json`。若使用自訂資料目錄，以 Godot 的 `user://` 為準。
2. 用 UTF-8 文字編輯器修改副本。例如找到 `events` 中的 `ye_relief`，把 `effect.food` 從 200 改為 77，再把 `quests` 中 `ye_fields` 的 `target` 從 3 改為 8。修改文字時也請同步調整內容中寫明的數字。
3. 重新啟動遊戲，在「遊戲編輯器 → 劇情與對話」檢查開倉事件及任務數值。使用新的史實戰局測試。若本機已在劇情編輯器自訂該事件，個人設定會優先於資料包的同名欄位。
4. 暫停 MOD 時可把副本改名為 `story.disabled.json` 並重新啟動。保留舊版檔案供既有存檔使用。

目前一次啟用一份完整資料包。載入順序為使用者 MOD、專案內的原版 JSON、建置時封裝的同一份 JSON。格式或關聯檢查失敗時會記錄警告並嘗試下一個來源。遊戲啟動後固定使用選定的版本。編輯器將個人修改另存於 `user://story-workshop-v1.json` 和 `user://yellow-turban-workshop-v1.json`，不會覆寫 MOD。既有存檔仍使用 ID 查找定義，請勿任意改名、移除或重用舊 ID。

## 版本 1 欄位

| 欄位 | 用途 |
|---|---|
| version、scenario | 資料格式版本、對應劇本 ID |
| rules | 開場與出征章節、關聯決策、勢力角色、副本最早日期及 AI 接受事件的門檻 |
| openings | 各勢力開局調兵的時間、君主、所在城、兩個調兵選項、兵力及糧耗 |
| chapters | 章節時間、勢力、說話人、背景、插畫。可用 requireLandOf 指定仍須持有城池的勢力 |
| events | 事件日期、人物與城池、劇情章節、支出及效果、分支、關聯任務、背景與插畫 |
| quests | 一般、事件及進獻任務的目標、期限、難度、獎金及前置任務 |
| missions | 史實勢力和自創君主立場對應的任務路線 |
| rewards、ranks | 難度 1 至 5 的積分與聲望、由低至高的評級門檻 |
| edicts | 首次徵糧年月、回覆期限、冷卻、好感、功績、聲望、出征命令、抵抗路線及動態詔書 |
| translations | 以語系鍵覆寫文字。未覆寫時沿用 [data/localization](../data/localization) |

### 分支與對話

事件 ID 使用英數字和底線，避免雙底線（動態詔書實例使用）及 `custom_` 前綴（編輯器副本使用）。無前置事件時省略 `parent` 及 `path`。拒絕分支使用 `Declined`。成功與挫敗分支使用 `Success` 或 `Setback`，並將 `requiredQuest` 設為前置事件的 `quest`。前置事件須早於分支事件且屬同一勢力。插畫 0 代表沿用背景，1 至 10 對應現有 CG。

新增事件請填寫 `story.<id>`、`story.<id>.body`、`story.<id>.accept`、`story.<id>.effect` 及 `dialogue.<id>.intro`、`.report`、`.reply`。決策說明的佔位符依序為君主、城市、庫存。效果說明依序為支出及增益。下例只替換標題，需放入完整資料包。

```json
{
  "translations": {
    "story.ye_relief": { "zhHant": "鄴城賑濟", "en": "Relief at Ye" }
  }
}
```

### 動態詔書

`edicts.triggers` 由上至下選擇第一個符合收件人及條件的規則。收件人可為朝廷保護勢力 Protector、無主朝廷的相鄰勢力 Neighbor 或其他勢力 Other。條件包括無主 Unclaimed、圍城 Besieged、糧少於月耗 LowGrain、糧少於任務目標 BelowTarget。`all` 須全部成立，`any` 至少一項成立。同時提供時兩組都必須成立。既有重複頒詔、敵對與冷卻檢查仍生效。

## 能力範圍與驗證

第一版使用現有劇本及既有條件、任務指標、效果與詔書種類。新增支援的條件運算或效果種類仍需要擴充引擎。尚未提供全欄位視覺編輯、複數 MOD 合併、腳本執行或存檔自動遷移。檢查範圍不含所有武將、城市、語系佔位符及劇情可達性。

執行 `./tests/RunStoryContent.ps1` 可在隔離目錄測試完整 MOD 以及錯誤前置事件的退回流程。原版回歸可執行 `dotnet run --project tools/AiHarness -- --historical-roster-only`。後者讀取建置時封裝的原版 JSON。
