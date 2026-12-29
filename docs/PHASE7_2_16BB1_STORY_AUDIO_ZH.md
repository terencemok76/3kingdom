# 7.2.16BB1 劇情語音與 MOD 音訊

## 玩家設定

在主選單或主地圖的選項中點擊「劇情語音」切換模式。音量獨立，預設 85%，預設為「無語音」。劇情字幕固定顯示，語言跟隨遊戲介面，切換配音不會改變字幕。選項自動保存。史實模式選完整體驗或自由劇情，亦可從劇情回顧或編輯器預覽播放。純策略預設跳過演出。

| 模式 | 播放方式 |
|---|---|
| 無語音 | 不播放人聲，配樂和音效維持原設定 |
| 粵語 | 只播放粵語錄音 |
| 普通話 | 只播放普通話錄音 |
| 英語 | 只播放英語錄音 |

在劇情演出、回顧或預覽中，按「重播劇情」（Replay story）會從本段劇情的開場重新播放，保留自動播放設定。尚未結算的分支可重新選擇，回顧則沿用已記錄的路線。若正在查看對話紀錄，請先按「返回劇情」。

舊版的「跟隨字幕」及「只播錄音」會按已儲存的介面語言轉為粵語或英語。

播放時先找 MOD 錄音。未啟用自訂劇情包且所選語言的台詞與原版相符時，才會用內建錄音。缺少對應錄音時只顯示字幕，保留配樂和音效，不使用語音合成。播放內建錄音不需要網絡或語音服務帳號。

## 內建錄音

使用 `assets/story/voice/<語言>/<台詞鍵>.<語言>.ogg`。台詞鍵見 `data/localization/story-dialogue.locale.json`。粵語和普通話共用繁中原文。第一章旁白的三個檔案如下。

```text
assets/story/voice/can/chapter.yellow_sky.intro.can.ogg
assets/story/voice/chi/chapter.yellow_sky.intro.chi.ogg
assets/story/voice/en/chapter.yellow_sky.intro.en.ogg
```

章節用 `chapter.<章節ID>.intro`（旁白）及 `chapter.<章節ID>.speech`（演說）。事件用 `dialogue.<事件ID>.intro`（旁白）、`.report`（報告）、`.reply`（回應）。例如鄴城開倉的粵語報告應放在 `assets/story/voice/can/dialogue.ye_relief.report.can.ogg`。每個台詞鍵對應一個 Ogg Vorbis 檔。

原版固定台詞可搭配不同語言的錄音。含變數的自訂句子、未儲存的修改或舊回顧可能只有顯示語言可用，未提供對應錄音或譯文時該句保持靜音。自動播放等待語音結束，手動換句或跳過會中斷語音。回顧保留新紀錄的原行號和靜態譯文，錄音本身不寫入存檔。

主選單和遊戲內的劇情回顧會按目前介面語言顯示原版章節及事件的標題、說話者、字幕和對話紀錄。配音可獨立選擇。例如使用英文介面和粵語配音重播第一章，畫面會顯示「The Rise of the Yellow Sky」和「Narrator」，並播放粵語旁白。

未啟用自訂劇情包時，遊戲會核對劇本、場景和整段台詞。完全符合原版的兩句章節或三句事件，會在顯示時取得譯文，並為缺少語音索引的舊回顧補上錄音編號。不會修改存檔。自訂分支、改寫台詞及未能配對的紀錄保留原文。

## MOD 路徑

Windows 預設的 `user://` 是 `%APPDATA%\Godot\app_userdata\3Kingdom\`。可自行建立下列目錄。以第一章第一句和鄴城事件第二句為例。

```text
user://mods/
  voice/yue/chapter.yellow_sky.001.ogg
  voice/chi/chapter.yellow_sky.001.ogg
  voice/en/chapter.yellow_sky.001.ogg
  voice/yue/event.ye_relief.002.wav
  voice/en/event.ye_relief.002.mp3
  sfx/chapter.yellow_sky.001.ogg
  sfx/event.ye_relief.002.wav
  bgm/my_story.ogg
```

- 演出中的每句使用 `chapter.章節ID.三位行號` 或 `event.事件ID.三位行號`。章節先依換行排列旁白，再排列演說。一般事件依序為開場、報告、回應。自訂分支按原始演出行號，從 001 起算，跳過的句子不重新編號。複製的事件使用副本 ID。
- 語音和單句音效優先讀取 `user://mods/library/<啟用的MOD識別碼>/` 下的同名路徑，然後讀共用目錄。依序嘗試 Ogg Vorbis、MP3、WAV，單檔上限 16 MiB，不循環。更新檔案或調整台詞順序後，請重新預覽。音效每次顯示該句時播放，跟隨音效總開關及劇情環境音比例。
- 劇情音樂沿用 AR。在 `user://mods/bgm/` 放置 Ogg Vorbis 或 MP3，單檔上限 64 MiB。在章節或事件編輯器重新整理並選曲，或填寫 `"bgm": "my_story.ogg"`。空字串沿用，`silent` 靜音。原有風聲及換景效果可與單句音效同時播放。
- 不需要新增 JSON 屬性。原版資料包仍採嚴格欄位驗證。匯出 MOD JSON 時不會自動封裝音檔，發佈時請一併提供目錄及安裝說明。

## 錄音清單

執行 `python tools/story_audio_audit.py > tmpbuild/bb1-lines.json` 可產生目前原版的中英台詞及配樂對照。用記事本查看 `caption` 台詞鍵、`voice` 三語路徑及 `present` 已收錄的語言。執行 `python tools/story_audio_audit.py --csv` 可同步更新 `docs/story-voice-map.csv`。這些是製作清單，不用放入 MOD 資料夾。工具只處理目前原版的標準章節及事件格式，遇到自訂演出會提示需另外擷取。
