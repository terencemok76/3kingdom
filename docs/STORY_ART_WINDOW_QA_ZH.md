# Story 01–07 劇情視窗驗收

在 Windows、Godot 4.8 stable Mono、Vulkan Forward+、GeForce GTX 1060 上以獨立使用者目錄執行。七個劇本共 74 張 CG 及 24 張背景均已載入並檢視。

| 視窗 | 旁白插畫 | 雙武將背景 | 結果 |
|---|---:|---:|---|
| 修正前繁中 1600 × 900 | 74 | 24 | 64 張插畫及 12 張背景上下裁切明顯 |
| 修正後繁中 1600 × 900 | 74 | 24 | 全部符合畫框，字幕及操作列正常 |
| 修正後英文 1280 × 720 | 74 | 24 | 全部符合畫框，兩行英文字幕完整 |

## 修正與取捨

原本 1516 × 491 的畫框使用填滿裁切，CG 11–74 只顯示原圖高度的 57.55%，BG 13–24 為 57.58%。CG 63 主將面部和 CG 68 的流星在畫框外。[StoryStage](../scripts/ui/StoryStage.cs) 已改用等比例置中，16:9 圖左右保留深色空間。寬幅原圖仍然接近滿寬。武將立繪按原設計覆蓋部分背景兩側，中央場景可辨認。原始素材未變更。

## 驗收方式及限制

[視窗測試場景](../tests/StoryArtWindow.tscn) 直接呼叫正式劇情重播介面，使用圖鑑標題、固定測試字幕及劉備、關羽立繪。每張核對載入路徑、畫框比例、字幕行數、武將及按鈕位置，擷取遊戲視窗內容。另觀察 Windows 原生視窗並覆核兩輪縮圖。測試涵蓋上述兩種配置，沒有逐條遊玩 59 章、測試所有長度的台詞或每種螢幕比例。

編譯後以獨立 APPDATA 在視窗模式執行以下兩組參數。每輪在 user://art-* 下產生 frames.csv 及 98 張 JPG，成功時記錄 STORY ART WINDOW PASS 98。

```text
--windowed --resolution 1600x900 --max-fps 30 --path . res://tests/StoryArtWindow.tscn
--windowed --resolution 1280x720 --max-fps 30 --path . res://tests/StoryArtWindow.tscn -- --english
```

本次本機證據位於 tmpbuild/story-art-review.html 及相鄰的 artwin-baseline、artwin-zh、artwin-en 目錄。清理 tmpbuild 後須重新產生截圖。另已通過 CustomRulerFlow 的故事音訊、BB2、圖鑑及編輯器回歸測試。
