# Phase 7.2.11　共用劇情背景圖集

12 張原創 PNG，寬 2172–2207 像素，高 712–724 像素。旁白展示全景，對話時左右兩側留給武將肖像。場景為遊戲美術想像，建築與器物未作逐項史實考證。

| 預覽 | 場景 | 劇情用途 |
|---|---|---|
| ![漢朝宮廷](../assets/story/backgrounds/bg01_palace.png) | BG01　漢朝宮廷 | 預留給朝會、封賞 |
| ![君主議事廳](../assets/story/backgrounds/bg02_council.png) | BG02　君主議事廳 | 已用於洛陽戒備 |
| ![軍營大帳](../assets/story/backgrounds/bg03_command_tent.png) | BG03　軍營大帳 | 已用於守糧之策 |
| ![城池街道](../assets/story/backgrounds/bg04_street.png) | BG04　城池街道 | 已用於青黃不接 |
| ![城牆及城門](../assets/story/backgrounds/bg05_gate.png) | BG05　城牆及城門 | 已用於鄴城開倉、城樓聯防、補築缺口 |
| ![鄉村農田](../assets/story/backgrounds/bg06_farmland.png) | BG06　鄉村農田 | 已用於流民定居 |
| ![山林道路](../assets/story/backgrounds/bg07_mountain_road.png) | BG07　山林道路 | 預留給行軍、伏擊 |
| ![戰場平原](../assets/story/backgrounds/bg08_battlefield.png) | BG08　戰場平原 | 預留給野戰、決戰 |
| ![夜間軍營](../assets/story/backgrounds/bg09_night_camp.png) | BG09　夜間軍營 | 已用於坊間夜巡 |
| ![黃巾軍祭壇](../assets/story/backgrounds/bg10_altar.png) | BG10　黃巾軍祭壇 | 預留給起義、誓師 |
| ![監獄](../assets/story/backgrounds/bg11_prison.png) | BG11　監獄 | 預留給拘押、審訊 |
| ![寢室與病榻](../assets/story/backgrounds/bg12_bedchamber.png) | BG12　寢室與病榻 | 預留給休養、託付 |

## 接入與驗證

在 `scripts/core/StoryDialogue.cs` 的 `Scenes` 選用 `Background` 成員，`BackgroundPath` 對應到 `res://assets/story/backgrounds/`。劇情畫面等比放大、居中裁切。原有災害及其他月度城池事件繼續使用 `assets/event/`。

Godot 的 `res://tests/CustomRulerFlow.tscn` 測試全部 12 張紋理載入及兩條開局劇情的背景對應。1280×720 視窗目視驗證「鄴城開倉」，中央城門未被張角及張寶肖像遮住。其餘 11 張檢查原圖縮圖。
