# 七劇本 59 章視窗及雙語對白驗收

在 Godot 4.8 Mono 的 Windows 遊戲視窗完成兩輪主章驗收。繁中 1600 × 900、英文 1280 × 720 各 59 章，各有 59 句旁白和 59 句角色發言。下表逐章列出實際選用的分支。兩輪的分支、日期、發言人編號、素材路徑一致，兩個語言的替代字幕均與另一輪實際顯示的文字吻合。

## 方法與限制

[測試流程](../tests/CustomRulerFlow.ChapterWindow.cs) 從主選單開啟歷史模式與自由故事，依序選張角、董卓、曹操、袁紹、劉備、孫權、曹丕。每局依劇情日曆直接設定年月，交由遊戲判定事件及主章。測試使用正式 HUD，逐句顯示並按下一句，檢查標題、字幕、角色姓名、立繪、場景、控制項邊界和完成狀態，逐局存讀檔比對劇情紀錄。歷史事件按遊戲規則寫入日誌，另計於主章之外。

- 張角病重選「派人尋醫，設營救傷」。廣宗下一章出現藥材和傷兵，已核對選項紀錄及 medicine 分支。
- 劉備未能請出諸葛亮，後續採用等待分支。赤壁未結盟，沒有火號。三國終章仍為割據。這些均為本次局勢的結果。
- 修正涼州商隊運馬的描述及江陵兩隊稅吏的量詞，更新兩份配音表。兩句均未錄音。重跑中英文全部章節並覆核截圖。
- 主輪保留初始人員，日期跳轉不會觸發自然死亡。測試僅涵蓋每章實際選中的一條路線，沒有逐月進行完整策略戰局、全分支窮舉或逐句聽驗配音。

## 三國鼎立逐月補測

另以繁中執行 220 至 280 年的 10 章，共 20 句。透過 AdvanceMonth 推進武將老化、死亡、人才補充及繼承，略過年度會議、每月經濟結算與戰爭。遇到玩家繼承時使用首位候選人。本局於 259 年 6 月由曹植繼承曹丕，章節均成功結束並讀檔。下列發言人隨局勢改變，其他章節與主輪相同。自然死亡的月份與繼承人可能因局而異。

| 章 | 直接推進日期 | 逐月推進 |
|---|---|---|
| 07-06 | 劉備 | 諸葛亮 |
| 07-08 | 劉備 | 費禕 |
| 07-09 | 曹丕 | 曹植 |
| 07-10 | 孫權 | 徐安建 |

## 重測

使用獨立 APPDATA，在 Debug 建置後執行以下場景。每輪在 user://chapters-* 寫出逐句截圖、lines.jsonl 和本輪存檔。本機截圖對照頁與封存檔在 tmpbuild/chapter-review.html 及 tmpbuild/chapter-review.zip，清理暫存前請保留需要的檔案。

```text
--windowed --resolution 1600x900 --max-fps 55 --path . res://tests/CustomRulerFlow.tscn -- --chapter-window --test-story-audio
--windowed --resolution 1280x720 --max-fps 55 --path . res://tests/CustomRulerFlow.tscn -- --chapter-window --test-story-audio --english
--windowed --resolution 1600x900 --max-fps 55 --path . res://tests/CustomRulerFlow.tscn -- --chapter-window --test-story-audio --monthly-succession
```

## 主輪逐章紀錄

| 章 | 年月 | 標題 | 發言人 | 選用劇本鍵 |
|---|---|---|---|---|
| 01-01 | 184 年 2 月 | 蒼天已死，黃天當立 | 張角 | `chapter.yellow_sky` |
| 01-02 | 184 年 3 月 | 朝廷三路討伐 | 何進 | `chapter.three_armies` |
| 01-03 | 184 年 5 月 | 長社之戰 | 皇甫嵩 | `chapter.changshe` |
| 01-04 | 184 年 9 月 | 張角病重 | 張角 | `chapter.zhang_illness` |
| 01-05 | 184 年 10 月 | 廣宗藥車 | 張角 | `chapter.guangzong.medicine` |
| 01-06 | 184 年 12 月 | 未竟之役 | 何進 | `chapter.honors.unfinished` |
| 01-07 | 185 年 3 月 | 涼州烽火 | 何進 | `chapter.liangzhou` |
| 01-08 | 187 年 6 月 | 張純之亂 | 何進 | `chapter.zhang_chun` |
| 01-09 | 188 年 3 月 | 廢史立牧 | 何進 | `chapter.governors` |
| 01-10 | 188 年 8 月 | 西園八校尉 | 何進 | `chapter.western_garden` |
| 02-01 | 189 年 4 月 | 靈帝駕崩 | 何進 | `chapter.dz_mourning` |
| 02-02 | 189 年 8 月 | 十常侍之亂 | 何進 | `chapter.dz_palace` |
| 02-03 | 189 年 9 月 | 董卓入京 | 董卓 | `chapter.dz_entry` |
| 02-04 | 190 年 1 月 | 十八路諸侯 | 袁紹 | `chapter.dz_coalition` |
| 02-05 | 190 年 3 月 | 留守洛陽 | 何進 | `chapter.dz_fire.stay` |
| 02-06 | 191 年 4 月 | 聯軍瓦解 | 曹操 | `chapter.dz_split` |
| 02-07 | 192 年 4 月 | 鳳儀亭風雲 | 何進 | `chapter.dz_plot` |
| 02-08 | 192 年 6 月 | 東西兩京 | 董卓 | `chapter.dz_changan.east` |
| 03-01 | 194 年 3 月 | 徐州風雲 | 劉備 | `chapter.rw_xu` |
| 03-02 | 194 年 6 月 | 兗州之變 | 呂布 | `chapter.rw_yan` |
| 03-03 | 195 年 3 月 | 孤帆候潮 | 孫策 | `chapter.rw_river.delay` |
| 03-04 | 195 年 7 月 | 車駕未發 | 李傕 | `chapter.rw_east.stay` |
| 03-05 | 196 年 9 月 | 行在另有其主 | 曹操 | `chapter.rw_xuclan.local` |
| 03-06 | 197 年 3 月 | 冠冕入匣 | 袁術 | `chapter.rw_crown.wait` |
| 03-07 | 198 年 12 月 | 白門樓之殤 | 呂布 | `chapter.rw_gate` |
| 03-08 | 199 年 3 月 | 易京陷落 | 袁紹 | `chapter.rw_north` |
| 03-09 | 199 年 10 月 | 南北雙雄 | 曹操 | `chapter.rw_rivals` |
| 04-01 | 200 年 2 月 | 討曹檄文 | 袁紹 | `chapter.gd_call` |
| 04-02 | 200 年 4 月 | 白馬之圍 | 曹操 | `chapter.gd_ford` |
| 04-03 | 200 年 6 月 | 江東虎旗仍在 | 孫策 | `chapter.gd_wu.ce` |
| 04-04 | 200 年 8 月 | 官渡對峙 | 曹操 | `chapter.gd_line` |
| 04-05 | 200 年 10 月 | 烏巢無火 | 曹操 | `chapter.gd_fire.hold` |
| 04-06 | 202 年 6 月 | 河北繼承之爭 | 袁紹 | `chapter.gd_heirs` |
| 04-07 | 204 年 8 月 | 鄴城攻防戰 | 曹操 | `chapter.gd_ye` |
| 04-08 | 206 年 9 月 | 袁氏守土 | 袁紹 | `chapter.gd_realm.yuan` |
| 05-01 | 207 年 2 月 | 白狼山之戰 | 曹操 | `chapter.lz_wolf` |
| 05-02 | 207 年 5 月 | 水鏡薦賢 | 劉備 | `chapter.lz_mirror` |
| 05-03 | 207 年 9 月 | 柴門未啟 | 劉備 | `chapter.lz_visits.refused` |
| 05-04 | 207 年 12 月 | 圖留案上 | 劉備 | `chapter.lz_plan.wait` |
| 06-01 | 208 年 4 月 | 曹操南征 | 曹操 | `chapter.cb_south` |
| 06-02 | 208 年 8 月 | 長坂坡 | 劉備 | `chapter.cb_slope` |
| 06-03 | 208 年 10 月 | 江上各自為戰 | 孫權 | `chapter.cb_pact.split` |
| 06-04 | 208 年 12 月 | 北軍據江 | 曹操 | `chapter.cb_fire.cao` |
| 06-05 | 210 年 3 月 | 荊州之爭 | 劉備 | `chapter.cb_jing` |
| 06-06 | 211 年 9 月 | 潼關之戰 | 馬騰 | `chapter.cb_pass` |
| 06-07 | 214 年 6 月 | 劉備入蜀 | 劉備 | `chapter.cb_shu` |
| 06-08 | 215 年 8 月 | 張遼突陣 | 孫權 | `chapter.cb_ford.liao` |
| 06-09 | 219 年 3 月 | 漢中爭霸 | 劉備 | `chapter.cb_han` |
| 06-10 | 219 年 11 月 | 荊州之殤 | 劉備 | `chapter.cb_river` |
| 07-01 | 220 年 10 月 | 漢祚未絕 | 曹丕 | `chapter.tk_throne.han` |
| 07-02 | 222 年 6 月 | 夷陵之戰 | 孫權 | `chapter.tk_camps` |
| 07-03 | 223 年 5 月 | 白帝議政 | 劉備 | `chapter.tk_trust.alive` |
| 07-04 | 225 年 9 月 | 南征平亂 | 孟獲 | `chapter.tk_south` |
| 07-05 | 228 年 4 月 | 出師北伐 | 劉備 | `chapter.tk_north` |
| 07-06 | 234 年 8 月 | 燈火未熄 | 劉備 | `chapter.tk_star.live` |
| 07-07 | 249 年 2 月 | 高平陵之變 | 曹丕 | `chapter.tk_coup` |
| 07-08 | 263 年 11 月 | 蜀道猶存 | 劉備 | `chapter.tk_shu.hold` |
| 07-09 | 266 年 2 月 | 另有天命 | 曹丕 | `chapter.tk_jin.other` |
| 07-10 | 280 年 12 月 | 天下未定 | 孫權 | `chapter.tk_end` |
