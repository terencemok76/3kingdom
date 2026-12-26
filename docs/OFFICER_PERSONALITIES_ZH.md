# 武將性格與原典對照

[450 人名冊](../data/person/officer_data.json)以人物編號為準。418 人取材自陳壽《三國志》及裴松之注，32 人參考《三國演義》的情節。每列連到參考卷回，部分人物在親屬傳或注文出現。演義欄表示採用小說情節，人物本身可能見於正史。

性格是遊戲設計推定。表中列出選材線索，單一事例未必能說明兩種性格。† 表示記載有限、角色定位為主或判斷較弱，適合優先複核。資料較少時以平衡和均衡為起點。蜀漢馬忠和張昭之子張承沿用[名冊考訂](PHASE5_HISTORICAL_ROSTER_ZH.md)。

- 人際性格 Temperament 取決於人物如何看待舊恩、宿怨和利害。重恩偏向記得知遇或護持故主，記仇偏向受舊怨影響，務實偏向權衡利害，平衡表示沒有明顯傾向。編輯器仍可選「自動」依 story.json 的規則判斷。
- 行動性格 ActionPersonality 描述處事方式。魯莽側重冒進，剛猛側重主動迎難，冷靜側重臨危應變，謹慎側重預先防範，保守側重維持現狀，多謀側重設計取勢，均衡表示沒有明顯傾向。[7.2.16Z](PHASE7_2_16Z_ACTION_PERSONALITY_ZH.md) 可用於劇情選角、條件和 AI 事件決策。
- [黃巾之亂](../data/scenarios/story1_scenario.json)以 initialOfficerLoyalty 按 ID 設定開局忠誠。劇本未指定時沿用舊名冊的 loyalty，兩者都沒有時預設 60。讀檔沿用該局數值。編輯器覆寫只在新開局時套用。

| ID | 武將 | 人際 | 行動 | 參考篇章 | 選材線索 |
|---:|---|---|---|---|---|
| 1 | 劉備 | 重恩 | 均衡 | [三國志卷32](https://zh.wikisource.org/wiki/三國志/卷32) | 攜民渡江 |
| 2 | 關羽 | 重恩 | 剛猛 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 報曹歸劉 |
| 3 | 張飛 | 重恩 | 魯莽 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 敬士暴下 |
| 4 | 諸葛亮 | 重恩 | 謹慎 | [三國志卷35](https://zh.wikisource.org/wiki/三國志/卷35) | 受託治蜀 |
| 5 | 趙雲 | 重恩 | 冷靜 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 當陽護主 |
| 6 | 馬超 | 平衡 | 剛猛 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 潼關起兵 |
| 7 | 黃忠 | 重恩 | 剛猛 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 定軍突陣 |
| 8 | 姜維 | 重恩 | 剛猛 | [三國志卷44](https://zh.wikisource.org/wiki/三國志/卷44) | 屢次北伐 |
| 9 | 龐統 | 務實 | 多謀 | [三國志卷37](https://zh.wikisource.org/wiki/三國志/卷37) | 進取益州 |
| 10 | 法正 | 記仇 | 多謀 | [三國志卷37](https://zh.wikisource.org/wiki/三國志/卷37) | 報怨獻策 |
| 11 | 魏延 | 記仇 | 剛猛 | [三國志卷40](https://zh.wikisource.org/wiki/三國志/卷40) | 爭先與楊儀不和 |
| 12 | 蔣琬 | 平衡 | 謹慎 | [三國志卷44](https://zh.wikisource.org/wiki/三國志/卷44) | 從容承政 |
| 13 | 費禕 | 平衡 | 冷靜 | [三國志卷44](https://zh.wikisource.org/wiki/三國志/卷44) | 調解將相 |
| 14 | 關平 † | 重恩 | 剛猛 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 隨父戰死（子平） |
| 15 | 關興 † | 重恩 | 均衡 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 承父職（子興） |
| 16 | 張苞 † | 平衡 | 均衡 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 早卒記載少（長子苞） |
| 17 | 馬岱 | 平衡 | 剛猛 | [三國志卷40](https://zh.wikisource.org/wiki/三國志/卷40) | 追斬魏延 |
| 18 | 李嚴 | 務實 | 多謀 | [三國志卷40](https://zh.wikisource.org/wiki/三國志/卷40) | 糧運諉責 |
| 19 | 劉禪 | 平衡 | 保守 | [三國志卷33](https://zh.wikisource.org/wiki/三國志/卷33) | 降魏保全 |
| 20 | 簡雍 | 平衡 | 冷靜 | [三國志卷38](https://zh.wikisource.org/wiki/三國志/卷38) | 談笑進諫 |
| 21 | 曹操 | 務實 | 多謀 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 用兵權變 |
| 22 | 曹丕 | 記仇 | 多謀 | [三國志卷2](https://zh.wikisource.org/wiki/三國志/卷02) | 爭嗣用人 |
| 23 | 曹叡 | 務實 | 冷靜 | [三國志卷3](https://zh.wikisource.org/wiki/三國志/卷03) | 應對邊警 |
| 24 | 夏侯惇 | 重恩 | 剛猛 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 救援持軍 |
| 25 | 夏侯淵 | 平衡 | 魯莽 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 疾進輕敵 |
| 26 | 張遼 | 重恩 | 剛猛 | [三國志卷17](https://zh.wikisource.org/wiki/三國志/卷17) | 合肥突擊 |
| 27 | 徐晃 | 務實 | 冷靜 | [三國志卷17](https://zh.wikisource.org/wiki/三國志/卷17) | 解樊城圍 |
| 28 | 張郃 | 務實 | 多謀 | [三國志卷17](https://zh.wikisource.org/wiki/三國志/卷17) | 善處營陣 |
| 29 | 樂進 | 平衡 | 剛猛 | [三國志卷17](https://zh.wikisource.org/wiki/三國志/卷17) | 先登陷陣 |
| 30 | 于禁 | 務實 | 謹慎 | [三國志卷17](https://zh.wikisource.org/wiki/三國志/卷17) | 持軍嚴整 |
| 31 | 典韋 | 重恩 | 剛猛 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 宛城死戰 |
| 32 | 許褚 | 重恩 | 剛猛 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 護衛曹操 |
| 33 | 司馬懿 | 務實 | 謹慎 | [三國志卷3](https://zh.wikisource.org/wiki/三國志/卷03) | 持軍拒蜀 |
| 34 | 司馬昭 | 務實 | 多謀 | [三國志卷4](https://zh.wikisource.org/wiki/三國志/卷04) | 掌政伐蜀 |
| 35 | 司馬師 | 務實 | 冷靜 | [三國志卷4](https://zh.wikisource.org/wiki/三國志/卷04) | 廢立應變（司馬景王） |
| 36 | 荀彧 | 重恩 | 謹慎 | [三國志卷10](https://zh.wikisource.org/wiki/三國志/卷10) | 匡佐漢室 |
| 37 | 荀攸 | 平衡 | 多謀 | [三國志卷10](https://zh.wikisource.org/wiki/三國志/卷10) | 帷幄奇策 |
| 38 | 賈詡 | 務實 | 多謀 | [三國志卷10](https://zh.wikisource.org/wiki/三國志/卷10) | 審勢自保 |
| 39 | 程昱 | 務實 | 剛猛 | [三國志卷14](https://zh.wikisource.org/wiki/三國志/卷14) | 守城拒敵 |
| 40 | 郭嘉 | 務實 | 多謀 | [三國志卷14](https://zh.wikisource.org/wiki/三國志/卷14) | 料敵決策 |
| 41 | 孫權 | 務實 | 均衡 | [三國志卷47](https://zh.wikisource.org/wiki/三國志/卷47) | 聯劉抗曹 |
| 42 | 孫策 | 平衡 | 魯莽 | [三國志卷46](https://zh.wikisource.org/wiki/三國志/卷46) | 輕騎出獵 |
| 43 | 孫堅 | 平衡 | 剛猛 | [三國志卷46](https://zh.wikisource.org/wiki/三國志/卷46) | 先鋒攻堅 |
| 44 | 周瑜 | 重恩 | 剛猛 | [三國志卷54](https://zh.wikisource.org/wiki/三國志/卷54) | 力主抗曹 |
| 45 | 魯肅 | 平衡 | 多謀 | [三國志卷54](https://zh.wikisource.org/wiki/三國志/卷54) | 倡議聯劉 |
| 46 | 呂蒙 | 務實 | 多謀 | [三國志卷54](https://zh.wikisource.org/wiki/三國志/卷54) | 取荊州 |
| 47 | 陸遜 | 平衡 | 謹慎 | [三國志卷58](https://zh.wikisource.org/wiki/三國志/卷58) | 夷陵待機 |
| 48 | 甘寧 | 記仇 | 剛猛 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 勇決記怨 |
| 49 | 太史慈 | 重恩 | 剛猛 | [三國志卷49](https://zh.wikisource.org/wiki/三國志/卷49) | 突圍求援 |
| 50 | 黃蓋 | 重恩 | 多謀 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 火攻破敵 |
| 51 | 程普 | 重恩 | 剛猛 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 歷事孫氏 |
| 52 | 韓當 | 平衡 | 剛猛 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 勇健從征 |
| 53 | 周泰 | 重恩 | 剛猛 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 護主負傷 |
| 54 | 凌統 | 重恩 | 剛猛 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 救主突圍 |
| 55 | 張昭 | 平衡 | 保守 | [三國志卷52](https://zh.wikisource.org/wiki/三國志/卷52) | 主張迎曹 |
| 56 | 顧雍 | 平衡 | 謹慎 | [三國志卷52](https://zh.wikisource.org/wiki/三國志/卷52) | 沉默審事 |
| 57 | 諸葛瑾 | 重恩 | 冷靜 | [三國志卷52](https://zh.wikisource.org/wiki/三國志/卷52) | 婉轉規諫 |
| 58 | 孫尚香 † | 平衡 | 剛猛 | [三國志卷37](https://zh.wikisource.org/wiki/三國志/卷37) | 孫夫人侍婢持刀 |
| 59 | 步騭 | 務實 | 謹慎 | [三國志卷52](https://zh.wikisource.org/wiki/三國志/卷52) | 治理交州（歩騭） |
| 60 | 丁奉 | 重恩 | 剛猛 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 雪中奮兵 |
| 61 | 呂布 | 務實 | 魯莽 | [三國志卷7](https://zh.wikisource.org/wiki/三國志/卷07) | 反覆易主 |
| 62 | 董卓 | 記仇 | 魯莽 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 報隙濫刑 |
| 63 | 袁紹 | 平衡 | 謹慎 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 議戰多疑 |
| 64 | 袁術 | 務實 | 魯莽 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 僭號自立 |
| 65 | 公孫瓚 | 記仇 | 剛猛 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 爭奪幽州 |
| 66 | 張角 | 務實 | 多謀 | [演義第1回](https://zh.wikisource.org/wiki/三國演義/第001回) | 組織起事 |
| 67 | 張寶 † | 平衡 | 多謀 | [演義第1回](https://zh.wikisource.org/wiki/三國演義/第001回) | 地公起兵 |
| 68 | 張梁 † | 平衡 | 剛猛 | [演義第2回](https://zh.wikisource.org/wiki/三國演義/第002回) | 廣宗作戰 |
| 69 | 華雄 † | 平衡 | 剛猛 | [演義第5回](https://zh.wikisource.org/wiki/三國演義/第005回) | 迎戰聯軍 |
| 70 | 顏良 † | 平衡 | 剛猛 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 白馬交鋒 |
| 71 | 文醜 † | 平衡 | 剛猛 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 延津交鋒 |
| 72 | 李傕 | 務實 | 魯莽 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 反攻長安 |
| 73 | 郭汜 | 記仇 | 魯莽 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 長安相攻 |
| 74 | 馬騰 | 重恩 | 均衡 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 入朝留子（父騰） |
| 75 | 韓遂 | 務實 | 多謀 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 關中合縱 |
| 76 | 孔融 | 平衡 | 剛猛 | [三國志卷12](https://zh.wikisource.org/wiki/三國志/卷12) | 直言不屈 |
| 77 | 蔡邕 | 平衡 | 謹慎 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 婉諫董卓 |
| 78 | 禰衡 | 記仇 | 魯莽 | [演義第23回](https://zh.wikisource.org/wiki/三國演義/第023回) | 擊鼓罵曹 |
| 79 | 王允 | 務實 | 多謀 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 密謀誅卓 |
| 80 | 貂蟬 | 重恩 | 多謀 | [演義第8回](https://zh.wikisource.org/wiki/三國演義/第008回) | 連環計 |
| 81 | 董允 | 重恩 | 剛猛 | [三國志卷39](https://zh.wikisource.org/wiki/三國志/卷39) | 匡諫後主 |
| 82 | 傅彤 | 重恩 | 剛猛 | [三國志卷45](https://zh.wikisource.org/wiki/三國志/卷45) | 斷後戰死（傅肜） |
| 83 | 孫乾 | 重恩 | 均衡 | [三國志卷38](https://zh.wikisource.org/wiki/三國志/卷38) | 奔走使聘 |
| 84 | 糜竺 | 重恩 | 均衡 | [三國志卷38](https://zh.wikisource.org/wiki/三國志/卷38) | 資助劉備（麋竺） |
| 85 | 糜芳 | 務實 | 保守 | [三國志卷54](https://zh.wikisource.org/wiki/三國志/卷54) | 獻城降吳（麋芳） |
| 86 | 馬良 | 平衡 | 謹慎 | [三國志卷39](https://zh.wikisource.org/wiki/三國志/卷39) | 出使東吳 |
| 87 | 馬謖 | 務實 | 魯莽 | [三國志卷39](https://zh.wikisource.org/wiki/三國志/卷39) | 街亭違令 |
| 88 | 王平 | 重恩 | 冷靜 | [三國志卷43](https://zh.wikisource.org/wiki/三國志/卷43) | 收軍自持 |
| 89 | 鄧芝 | 平衡 | 剛猛 | [三國志卷45](https://zh.wikisource.org/wiki/三國志/卷45) | 出使復盟 |
| 90 | 李恢 | 務實 | 多謀 | [三國志卷43](https://zh.wikisource.org/wiki/三國志/卷43) | 南中平亂 |
| 91 | 霍峻 | 重恩 | 謹慎 | [三國志卷41](https://zh.wikisource.org/wiki/三國志/卷41) | 堅守葭萌 |
| 92 | 嚴顏 | 重恩 | 剛猛 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 拒降被釋 |
| 93 | 張嶷 | 平衡 | 多謀 | [三國志卷43](https://zh.wikisource.org/wiki/三國志/卷43) | 安撫部族 |
| 94 | 廖化 | 重恩 | 剛猛 | [三國志卷45](https://zh.wikisource.org/wiki/三國志/卷45) | 脫吳歸蜀 |
| 95 | 周倉 † | 重恩 | 剛猛 | [演義第28回](https://zh.wikisource.org/wiki/三國演義/第028回) | 追隨關羽 |
| 96 | 關索 † | 重恩 | 剛猛 | [演義第87回](https://zh.wikisource.org/wiki/三國演義/第087回) | 南征先鋒 |
| 97 | 諸葛瞻 | 重恩 | 剛猛 | [三國志卷35](https://zh.wikisource.org/wiki/三國志/卷35) | 綿竹死守 |
| 98 | 諸葛尚 † | 重恩 | 剛猛 | [三國志卷35](https://zh.wikisource.org/wiki/三國志/卷35) | 隨父赴難（長子尚） |
| 99 | 孟達 | 務實 | 多謀 | [三國志卷40](https://zh.wikisource.org/wiki/三國志/卷40) | 易主圖返 |
| 100 | 沙摩柯 † | 平衡 | 剛猛 | [演義第84回](https://zh.wikisource.org/wiki/三國演義/第084回) | 夷陵作戰 |
| 101 | 鄧艾 | 務實 | 多謀 | [三國志卷28](https://zh.wikisource.org/wiki/三國志/卷28) | 偷渡陰平 |
| 102 | 鍾會 | 務實 | 多謀 | [三國志卷28](https://zh.wikisource.org/wiki/三國志/卷28) | 滅蜀圖變 |
| 103 | 郭淮 | 務實 | 謹慎 | [三國志卷26](https://zh.wikisource.org/wiki/三國志/卷26) | 因勢布防 |
| 104 | 曹真 | 重恩 | 剛猛 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 督軍拒蜀 |
| 105 | 曹仁 | 重恩 | 剛猛 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 江陵救圍 |
| 106 | 滿寵 | 務實 | 謹慎 | [三國志卷26](https://zh.wikisource.org/wiki/三國志/卷26) | 料敵守城 |
| 107 | 李典 | 平衡 | 冷靜 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 釋嫌合戰 |
| 108 | 曹洪 | 重恩 | 剛猛 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 讓馬救主 |
| 109 | 龐德 | 重恩 | 剛猛 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 抬櫬決戰 |
| 110 | 文聘 | 重恩 | 謹慎 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 鎮守江夏 |
| 111 | 蔣濟 | 務實 | 多謀 | [三國志卷14](https://zh.wikisource.org/wiki/三國志/卷14) | 謀解樊圍 |
| 112 | 陳群 | 平衡 | 謹慎 | [三國志卷22](https://zh.wikisource.org/wiki/三國志/卷22) | 建制品評（陳羣） |
| 113 | 淳于瓊 † | 平衡 | 魯莽 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 烏巢失守 |
| 114 | 羊祜 | 平衡 | 冷靜 | [三國志卷58](https://zh.wikisource.org/wiki/三國志/卷58) | 與陸抗互信 |
| 115 | 杜預 | 務實 | 剛猛 | [三國志卷48](https://zh.wikisource.org/wiki/三國志/卷48) | 進軍江陵 |
| 116 | 陸抗 | 重恩 | 謹慎 | [三國志卷58](https://zh.wikisource.org/wiki/三國志/卷58) | 西陵平叛 |
| 117 | 朱然 | 重恩 | 冷靜 | [三國志卷56](https://zh.wikisource.org/wiki/三國志/卷56) | 江陵固守 |
| 118 | 徐盛 | 務實 | 多謀 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 疑城拒魏 |
| 119 | 蔣欽 | 平衡 | 冷靜 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 不計前嫌 |
| 120 | 潘璋 | 務實 | 剛猛 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 追擊斬獲 |
| 121 | 朱桓 | 記仇 | 剛猛 | [三國志卷56](https://zh.wikisource.org/wiki/三國志/卷56) | 濡須迎敵 |
| 122 | 全琮 | 平衡 | 謹慎 | [三國志卷60](https://zh.wikisource.org/wiki/三國志/卷60) | 持重用兵 |
| 123 | 賀齊 | 務實 | 多謀 | [三國志卷60](https://zh.wikisource.org/wiki/三國志/卷60) | 平定山越 |
| 124 | 管亥 † | 平衡 | 剛猛 | [演義第11回](https://zh.wikisource.org/wiki/三國演義/第011回) | 圍攻北海 |
| 125 | 大喬 † | 平衡 | 均衡 | [三國志卷54](https://zh.wikisource.org/wiki/三國志/卷54) | 事跡有限（大橋） |
| 126 | 小喬 † | 平衡 | 均衡 | [三國志卷54](https://zh.wikisource.org/wiki/三國志/卷54) | 事跡有限（小橋） |
| 127 | 何進 | 務實 | 魯莽 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 召兵入京 |
| 128 | 盧植 | 重恩 | 剛猛 | [三國志卷32](https://zh.wikisource.org/wiki/三國志/卷32) | 平亂授業 |
| 129 | 皇甫嵩 | 平衡 | 冷靜 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 直面董卓 |
| 130 | 朱儁 | 平衡 | 剛猛 | [演義第2回](https://zh.wikisource.org/wiki/三國演義/第002回) | 征討黃巾 |
| 131 | 陳宮 | 重恩 | 多謀 | [三國志卷7](https://zh.wikisource.org/wiki/三國志/卷07) | 兗州迎呂 |
| 132 | 高順 | 重恩 | 剛猛 | [三國志卷7](https://zh.wikisource.org/wiki/三國志/卷07) | 陷陣守節 |
| 133 | 臧霸 | 務實 | 均衡 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 統領青徐 |
| 134 | 田豐 | 重恩 | 剛猛 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 犯顏直諫 |
| 135 | 沮授 | 重恩 | 謹慎 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 持久之議 |
| 136 | 審配 | 重恩 | 剛猛 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 守鄴不降 |
| 137 | 許攸 | 記仇 | 多謀 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 投曹獻計 |
| 138 | 閻圃 | 務實 | 謹慎 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 勸緩稱王 |
| 139 | 張任 | 重恩 | 剛猛 | [三國志卷32](https://zh.wikisource.org/wiki/三國志/卷32) | 拒降殉主 |
| 140 | 劉璋 | 平衡 | 保守 | [三國志卷31](https://zh.wikisource.org/wiki/三國志/卷31) | 開城息戰 |
| 141 | 劉表 | 平衡 | 保守 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 據守荊州 |
| 142 | 劉焉 | 務實 | 多謀 | [三國志卷31](https://zh.wikisource.org/wiki/三國志/卷31) | 割據益州 |
| 143 | 張魯 | 務實 | 謹慎 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 封存府庫 |
| 144 | 孟獲 | 平衡 | 剛猛 | [三國志卷35](https://zh.wikisource.org/wiki/三國志/卷35) | 反覆交鋒 |
| 145 | 祝融夫人 † | 重恩 | 剛猛 | [演義第90回](https://zh.wikisource.org/wiki/三國演義/第090回) | 飛刀助戰 |
| 146 | 木鹿大王 † | 平衡 | 多謀 | [演義第90回](https://zh.wikisource.org/wiki/三國演義/第090回) | 驅獸作戰 |
| 147 | 兀突骨 † | 平衡 | 魯莽 | [演義第90回](https://zh.wikisource.org/wiki/三國演義/第090回) | 藤甲追敵 |
| 148 | 程遠志 † | 平衡 | 魯莽 | [演義第1回](https://zh.wikisource.org/wiki/三國演義/第001回) | 迎戰義軍 |
| 149 | 鄒氏 † | 平衡 | 均衡 | [演義第16回](https://zh.wikisource.org/wiki/三國演義/第016回) | 宛城情節 |
| 150 | 卞夫人 | 平衡 | 冷靜 | [三國志卷5](https://zh.wikisource.org/wiki/三國志/卷05) | 節儉持家（武宣卞皇后） |
| 151 | 王朗 | 務實 | 謹慎 | [三國志卷13](https://zh.wikisource.org/wiki/三國志/卷13) | 治郡議政 |
| 152 | 華歆 | 平衡 | 謹慎 | [三國志卷13](https://zh.wikisource.org/wiki/三國志/卷13) | 奉命持重 |
| 153 | 司馬孚 | 重恩 | 冷靜 | [三國志卷4](https://zh.wikisource.org/wiki/三國志/卷04) | 哭悼曹髦 |
| 154 | 王基 | 平衡 | 多謀 | [三國志卷27](https://zh.wikisource.org/wiki/三國志/卷27) | 淮南進軍 |
| 155 | 裴元紹 † | 務實 | 魯莽 | [演義第28回](https://zh.wikisource.org/wiki/三國演義/第028回) | 攔路奪馬 |
| 156 | 曹休 | 重恩 | 魯莽 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 石亭中計 |
| 157 | 曹彰 | 平衡 | 剛猛 | [三國志卷19](https://zh.wikisource.org/wiki/三國志/卷19) | 北征烏桓 |
| 158 | 張闓 † | 務實 | 魯莽 | [演義第10回](https://zh.wikisource.org/wiki/三國演義/第010回) | 劫財殺人 |
| 159 | 諸葛誕 | 重恩 | 剛猛 | [三國志卷28](https://zh.wikisource.org/wiki/三國志/卷28) | 淮南舉兵 |
| 160 | 夏侯霸 | 務實 | 謹慎 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 避禍入蜀 |
| 161 | 劉曄 | 務實 | 多謀 | [三國志卷14](https://zh.wikisource.org/wiki/三國志/卷14) | 料敵獻策 |
| 162 | 董昭 | 務實 | 多謀 | [三國志卷14](https://zh.wikisource.org/wiki/三國志/卷14) | 迎帝議事 |
| 163 | 辛毗 | 平衡 | 剛猛 | [三國志卷25](https://zh.wikisource.org/wiki/三國志/卷25) | 牽裾進諫 |
| 164 | 司馬朗 | 重恩 | 謹慎 | [三國志卷15](https://zh.wikisource.org/wiki/三國志/卷15) | 護族避亂 |
| 165 | 蔣幹 | 務實 | 多謀 | [三國志卷54](https://zh.wikisource.org/wiki/三國志/卷54) | 遊說周瑜 |
| 166 | 虞翻 | 平衡 | 剛猛 | [三國志卷57](https://zh.wikisource.org/wiki/三國志/卷57) | 直諫獲罪 |
| 167 | 呂範 | 重恩 | 謹慎 | [三國志卷56](https://zh.wikisource.org/wiki/三國志/卷56) | 掌管財計 |
| 168 | 卞喜 † | 務實 | 多謀 | [演義第27回](https://zh.wikisource.org/wiki/三國演義/第027回) | 設伏關羽 |
| 169 | 龔都 † | 重恩 | 剛猛 | [三國志卷32](https://zh.wikisource.org/wiki/三國志/卷32) | 汝南作戰 |
| 170 | 劉辟 † | 重恩 | 剛猛 | [三國志卷32](https://zh.wikisource.org/wiki/三國志/卷32) | 聯劉抗曹 |
| 171 | 曹昂 | 重恩 | 剛猛 | [演義第16回](https://zh.wikisource.org/wiki/三國演義/第016回) | 宛城讓馬 |
| 172 | 曹純 | 重恩 | 剛猛 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 統虎豹騎（仁弟純） |
| 173 | 吳夫人 | 重恩 | 冷靜 | [三國志卷50](https://zh.wikisource.org/wiki/三國志/卷50) | 訓子輔政 |
| 174 | 甄氏 † | 平衡 | 謹慎 | [三國志卷5](https://zh.wikisource.org/wiki/三國志/卷05) | 內廷自持 |
| 175 | 韓忠 † | 平衡 | 剛猛 | [演義第2回](https://zh.wikisource.org/wiki/三國演義/第002回) | 南陽作戰 |
| 176 | 趙弘 † | 平衡 | 剛猛 | [演義第2回](https://zh.wikisource.org/wiki/三國演義/第002回) | 宛城起事 |
| 177 | 楊松 | 務實 | 多謀 | [演義第67回](https://zh.wikisource.org/wiki/三國演義/第067回) | 受賄進讒 |
| 178 | 孫仲 † | 平衡 | 剛猛 | [演義第2回](https://zh.wikisource.org/wiki/三國演義/第002回) | 突圍作戰 |
| 179 | 劉巴 | 務實 | 謹慎 | [三國志卷39](https://zh.wikisource.org/wiki/三國志/卷39) | 財政籌劃 |
| 180 | 秦宓 | 平衡 | 冷靜 | [三國志卷38](https://zh.wikisource.org/wiki/三國志/卷38) | 辯對使臣 |
| 181 | 趙範 † | 務實 | 均衡 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 歸附桂陽 |
| 182 | 劉封 | 記仇 | 剛猛 | [三國志卷40](https://zh.wikisource.org/wiki/三國志/卷40) | 爭權拒援 |
| 183 | 孟優 † | 平衡 | 多謀 | [演義第88回](https://zh.wikisource.org/wiki/三國演義/第088回) | 詐降入營 |
| 184 | 鄂煥 † | 平衡 | 剛猛 | [演義第87回](https://zh.wikisource.org/wiki/三國演義/第087回) | 勇戰被擒 |
| 185 | 朵思大王 † | 務實 | 多謀 | [演義第89回](https://zh.wikisource.org/wiki/三國演義/第089回) | 借險設防 |
| 186 | 韓暹 | 務實 | 均衡 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 護駕轉徙 |
| 187 | 楊奉 | 務實 | 剛猛 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 護帝東歸 |
| 188 | 李儒 | 務實 | 多謀 | [演義第3回](https://zh.wikisource.org/wiki/三國演義/第003回) | 勸立新君 |
| 189 | 牛輔 | 務實 | 魯莽 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 棄營逃走 |
| 190 | 徐榮 | 平衡 | 剛猛 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 汴水迎擊 |
| 191 | 鮑信 | 重恩 | 剛猛 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 救曹戰死 |
| 192 | 孔伷 † | 平衡 | 均衡 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 參與討董 |
| 193 | 陶謙 | 平衡 | 保守 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 據守徐州 |
| 194 | 高昇 † | 平衡 | 魯莽 | [演義第2回](https://zh.wikisource.org/wiki/三國演義/第002回) | 出戰張飛 |
| 195 | 橋瑁 | 平衡 | 多謀 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 傳檄討董 |
| 196 | 馬休 † | 平衡 | 均衡 | [演義第57回](https://zh.wikisource.org/wiki/三國演義/第057回) | 隨父入京 |
| 197 | 馬鐵 † | 平衡 | 均衡 | [演義第57回](https://zh.wikisource.org/wiki/三國演義/第057回) | 隨父入京 |
| 198 | 鄧茂 † | 平衡 | 魯莽 | [演義第1回](https://zh.wikisource.org/wiki/三國演義/第001回) | 出戰張飛 |
| 199 | 何儀 † | 務實 | 均衡 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 汝南降曹 |
| 200 | 祖茂 | 重恩 | 剛猛 | [三國志卷46](https://zh.wikisource.org/wiki/三國志/卷46) | 易幘引敵 |
| 201 | 朱治 | 重恩 | 謹慎 | [三國志卷56](https://zh.wikisource.org/wiki/三國志/卷56) | 輔佐孫氏 |
| 202 | 丁原 | 平衡 | 剛猛 | [三國志卷7](https://zh.wikisource.org/wiki/三國志/卷07) | 率兵進京 |
| 203 | 張楊 | 重恩 | 均衡 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 庇護故交 |
| 204 | 橋玄 | 平衡 | 冷靜 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 識拔曹操 |
| 205 | 陳珪 | 務實 | 多謀 | [三國志卷7](https://zh.wikisource.org/wiki/三國志/卷07) | 離間呂袁 |
| 206 | 公孫越 † | 平衡 | 剛猛 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 助戰袁術（從弟越） |
| 207 | 公孫範 † | 重恩 | 均衡 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 領郡支援（從弟範） |
| 208 | 嚴綱 † | 重恩 | 剛猛 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 界橋先鋒 |
| 209 | 梁興 † | 平衡 | 剛猛 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 關中起兵 |
| 210 | 程銀 † | 平衡 | 剛猛 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 關中起兵 |
| 211 | 馬玩 † | 平衡 | 剛猛 | [三國志卷36](https://zh.wikisource.org/wiki/三國志/卷36) | 關中起兵 |
| 212 | 曹豹 | 記仇 | 魯莽 | [三國志卷32](https://zh.wikisource.org/wiki/三國志/卷32) | 徐州內爭 |
| 213 | 袁譚 | 記仇 | 剛猛 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 爭位引曹 |
| 214 | 袁熙 † | 平衡 | 保守 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 北奔遼東（中子熙） |
| 215 | 袁尚 | 務實 | 剛猛 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 兄弟爭位（少子尚） |
| 216 | 劉琮 † | 平衡 | 保守 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 舉州降曹 |
| 217 | 張邈 | 重恩 | 均衡 | [三國志卷7](https://zh.wikisource.org/wiki/三國志/卷07) | 救急濟人 |
| 218 | 陳登 | 務實 | 多謀 | [三國志卷7](https://zh.wikisource.org/wiki/三國志/卷07) | 聯曹制呂 |
| 219 | 臧洪 | 重恩 | 剛猛 | [三國志卷7](https://zh.wikisource.org/wiki/三國志/卷07) | 為友拒袁 |
| 220 | 劉虞 | 重恩 | 謹慎 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 撫民罷兵 |
| 221 | 公孫度 | 務實 | 剛猛 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 拓境自立 |
| 222 | 公孫淵 | 務實 | 魯莽 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 反覆稱燕 |
| 223 | 張燕 | 務實 | 冷靜 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 率眾歸附 |
| 224 | 張繡 | 務實 | 謹慎 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 從賈詡議 |
| 225 | 韓浩 | 重恩 | 冷靜 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 制止劫持 |
| 226 | 史渙 | 重恩 | 剛猛 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 宿衛征戰 |
| 227 | 曹爽 | 務實 | 魯莽 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 失勢交權 |
| 228 | 鄧颺 | 務實 | 多謀 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 結黨用事 |
| 229 | 何晏 | 務實 | 多謀 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 輔政選官 |
| 230 | 夏侯尚 | 重恩 | 多謀 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 襲取上庸 |
| 231 | 夏侯玄 | 平衡 | 謹慎 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 名望受忌 |
| 232 | 王經 | 重恩 | 剛猛 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 不負魏主 |
| 233 | 袁渙 | 重恩 | 冷靜 | [三國志卷11](https://zh.wikisource.org/wiki/三國志/卷11) | 拒詆舊主 |
| 234 | 張範 | 重恩 | 均衡 | [三國志卷11](https://zh.wikisource.org/wiki/三國志/卷11) | 讓親救難 |
| 235 | 涼茂 | 平衡 | 剛猛 | [三國志卷11](https://zh.wikisource.org/wiki/三國志/卷11) | 折公孫度 |
| 236 | 國淵 | 務實 | 謹慎 | [三國志卷11](https://zh.wikisource.org/wiki/三國志/卷11) | 清核戶籍 |
| 237 | 田疇 | 重恩 | 多謀 | [三國志卷11](https://zh.wikisource.org/wiki/三國志/卷11) | 引軍辭封 |
| 238 | 王修 | 重恩 | 剛猛 | [三國志卷11](https://zh.wikisource.org/wiki/三國志/卷11) | 哭袁冒禁（王脩） |
| 239 | 邴原 | 重恩 | 謹慎 | [三國志卷11](https://zh.wikisource.org/wiki/三國志/卷11) | 守義辭辟 |
| 240 | 管寧 | 平衡 | 保守 | [三國志卷11](https://zh.wikisource.org/wiki/三國志/卷11) | 避亂講學 |
| 241 | 崔琰 | 平衡 | 剛猛 | [三國志卷12](https://zh.wikisource.org/wiki/三國志/卷12) | 正色選士 |
| 242 | 毛玠 | 務實 | 謹慎 | [三國志卷12](https://zh.wikisource.org/wiki/三國志/卷12) | 清選節用 |
| 243 | 徐奕 | 重恩 | 冷靜 | [三國志卷12](https://zh.wikisource.org/wiki/三國志/卷12) | 守職不移 |
| 244 | 何夔 | 平衡 | 謹慎 | [三國志卷12](https://zh.wikisource.org/wiki/三國志/卷12) | 持法自全 |
| 245 | 邢顒 | 平衡 | 保守 | [三國志卷12](https://zh.wikisource.org/wiki/三國志/卷12) | 辭任守禮 |
| 246 | 鮑勳 | 重恩 | 剛猛 | [三國志卷12](https://zh.wikisource.org/wiki/三國志/卷12) | 直諫不避（鮑勛） |
| 247 | 司馬芝 | 務實 | 冷靜 | [三國志卷12](https://zh.wikisource.org/wiki/三國志/卷12) | 斷獄持平 |
| 248 | 鍾繇 | 務實 | 多謀 | [三國志卷13](https://zh.wikisource.org/wiki/三國志/卷13) | 經略關中 |
| 249 | 鍾毓 | 平衡 | 冷靜 | [三國志卷13](https://zh.wikisource.org/wiki/三國志/卷13) | 應答敏捷（毓） |
| 250 | 王肅 | 平衡 | 剛猛 | [三國志卷13](https://zh.wikisource.org/wiki/三國志/卷13) | 論經爭議 |
| 251 | 劉放 | 務實 | 多謀 | [三國志卷14](https://zh.wikisource.org/wiki/三國志/卷14) | 參定顧命 |
| 252 | 劉馥 | 務實 | 謹慎 | [三國志卷15](https://zh.wikisource.org/wiki/三國志/卷15) | 築守合肥 |
| 253 | 梁習 | 務實 | 多謀 | [三國志卷15](https://zh.wikisource.org/wiki/三國志/卷15) | 安集并州 |
| 254 | 張既 | 務實 | 多謀 | [三國志卷15](https://zh.wikisource.org/wiki/三國志/卷15) | 安撫涼州 |
| 255 | 溫恢 | 平衡 | 冷靜 | [三國志卷15](https://zh.wikisource.org/wiki/三國志/卷15) | 預判樊危 |
| 256 | 賈逵 | 重恩 | 剛猛 | [三國志卷15](https://zh.wikisource.org/wiki/三國志/卷15) | 守城援軍 |
| 257 | 賈充 | 務實 | 多謀 | [三國志卷4](https://zh.wikisource.org/wiki/三國志/卷04) | 協助司馬 |
| 258 | 任峻 | 務實 | 謹慎 | [三國志卷16](https://zh.wikisource.org/wiki/三國志/卷16) | 推行屯田 |
| 259 | 蘇則 | 重恩 | 剛猛 | [三國志卷16](https://zh.wikisource.org/wiki/三國志/卷16) | 平亂直諫 |
| 260 | 杜畿 | 務實 | 多謀 | [三國志卷16](https://zh.wikisource.org/wiki/三國志/卷16) | 安定河東 |
| 261 | 鄭渾 | 務實 | 謹慎 | [三國志卷16](https://zh.wikisource.org/wiki/三國志/卷16) | 整治郡縣 |
| 262 | 倉慈 | 平衡 | 均衡 | [三國志卷16](https://zh.wikisource.org/wiki/三國志/卷16) | 敦煌恤民 |
| 263 | 朱靈 | 重恩 | 剛猛 | [三國志卷17](https://zh.wikisource.org/wiki/三國志/卷17) | 慕曹留軍 |
| 264 | 李通 | 重恩 | 剛猛 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 拒袁赴援 |
| 265 | 孫觀 † | 重恩 | 剛猛 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 從征負傷 |
| 266 | 呂虔 | 平衡 | 均衡 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 任賢治郡 |
| 267 | 龐淯 | 重恩 | 剛猛 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 冒險救主 |
| 268 | 閻溫 | 重恩 | 剛猛 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 城下不屈 |
| 269 | 曹植 | 平衡 | 魯莽 | [三國志卷19](https://zh.wikisource.org/wiki/三國志/卷19) | 任性失節 |
| 270 | 王粲 | 務實 | 均衡 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 勸附曹操 |
| 271 | 陳琳 | 務實 | 均衡 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 轉事曹氏 |
| 272 | 楊修 | 務實 | 多謀 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 參與奪嫡（楊脩） |
| 273 | 衛覬 | 務實 | 謹慎 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 議徙關民（衞覬） |
| 274 | 劉劭 | 平衡 | 多謀 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 考課人才 |
| 275 | 傅嘏 | 務實 | 多謀 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 料敵籌策 |
| 276 | 桓階 | 重恩 | 剛猛 | [三國志卷22](https://zh.wikisource.org/wiki/三國志/卷22) | 冒險請喪 |
| 277 | 陳泰 | 平衡 | 冷靜 | [三國志卷26](https://zh.wikisource.org/wiki/三國志/卷26) | 拒蜀解圍 |
| 278 | 陳矯 | 務實 | 冷靜 | [三國志卷22](https://zh.wikisource.org/wiki/三國志/卷22) | 臨變定策（陳矫） |
| 279 | 徐宣 | 重恩 | 剛猛 | [三國志卷22](https://zh.wikisource.org/wiki/三國志/卷22) | 臨危不動 |
| 280 | 衛臻 | 平衡 | 謹慎 | [三國志卷22](https://zh.wikisource.org/wiki/三國志/卷22) | 持正拒私 |
| 281 | 盧毓 | 平衡 | 謹慎 | [三國志卷22](https://zh.wikisource.org/wiki/三國志/卷22) | 選人重行 |
| 282 | 趙儼 | 務實 | 冷靜 | [三國志卷23](https://zh.wikisource.org/wiki/三國志/卷23) | 協調諸軍 |
| 283 | 高柔 | 平衡 | 謹慎 | [三國志卷24](https://zh.wikisource.org/wiki/三國志/卷24) | 審獄求實 |
| 284 | 孫禮 | 重恩 | 剛猛 | [三國志卷24](https://zh.wikisource.org/wiki/三國志/卷24) | 力爭疆界 |
| 285 | 楊阜 | 重恩 | 剛猛 | [三國志卷25](https://zh.wikisource.org/wiki/三國志/卷25) | 起兵討馬 |
| 286 | 田豫 | 平衡 | 多謀 | [三國志卷26](https://zh.wikisource.org/wiki/三國志/卷26) | 臨機制敵 |
| 287 | 牽招 | 重恩 | 多謀 | [三國志卷26](https://zh.wikisource.org/wiki/三國志/卷26) | 離間烏桓 |
| 288 | 徐邈 | 平衡 | 冷靜 | [三國志卷27](https://zh.wikisource.org/wiki/三國志/卷27) | 斷事有度 |
| 289 | 胡質 | 平衡 | 謹慎 | [三國志卷27](https://zh.wikisource.org/wiki/三國志/卷27) | 清廉自持 |
| 290 | 王昶 | 務實 | 謹慎 | [三國志卷27](https://zh.wikisource.org/wiki/三國志/卷27) | 訓子戒躁 |
| 291 | 王凌 | 重恩 | 魯莽 | [三國志卷28](https://zh.wikisource.org/wiki/三國志/卷28) | 密議廢立 |
| 292 | 毌丘儉 | 重恩 | 剛猛 | [三國志卷28](https://zh.wikisource.org/wiki/三國志/卷28) | 起兵反司馬 |
| 293 | 文欽 | 記仇 | 魯莽 | [三國志卷28](https://zh.wikisource.org/wiki/三國志/卷28) | 負氣起兵 |
| 294 | 華佗 | 平衡 | 冷靜 | [三國志卷29](https://zh.wikisource.org/wiki/三國志/卷29) | 診治疑症 |
| 295 | 管輅 | 平衡 | 多謀 | [三國志卷29](https://zh.wikisource.org/wiki/三國志/卷29) | 占候解疑 |
| 296 | 軻比能 | 務實 | 剛猛 | [三國志卷30](https://zh.wikisource.org/wiki/三國志/卷30) | 統合諸部 |
| 297 | 許靖 | 平衡 | 均衡 | [三國志卷38](https://zh.wikisource.org/wiki/三國志/卷38) | 流寓交遊 |
| 298 | 伊籍 | 重恩 | 冷靜 | [三國志卷38](https://zh.wikisource.org/wiki/三國志/卷38) | 出使善對 |
| 299 | 董和 | 平衡 | 謹慎 | [三國志卷39](https://zh.wikisource.org/wiki/三國志/卷39) | 勤政反覆 |
| 300 | 陳震 | 重恩 | 均衡 | [三國志卷39](https://zh.wikisource.org/wiki/三國志/卷39) | 奉使結盟 |
| 301 | 呂乂 | 務實 | 謹慎 | [三國志卷39](https://zh.wikisource.org/wiki/三國志/卷39) | 治事嚴整 |
| 302 | 彭羕 | 記仇 | 魯莽 | [三國志卷40](https://zh.wikisource.org/wiki/三國志/卷40) | 失意怨言 |
| 303 | 廖立 | 記仇 | 剛猛 | [三國志卷40](https://zh.wikisource.org/wiki/三國志/卷40) | 貶議群臣 |
| 304 | 劉琰 | 記仇 | 魯莽 | [三國志卷40](https://zh.wikisource.org/wiki/三國志/卷40) | 怒責妻室 |
| 305 | 楊儀 | 記仇 | 魯莽 | [三國志卷40](https://zh.wikisource.org/wiki/三國志/卷40) | 爭權失言 |
| 306 | 霍弋 | 重恩 | 謹慎 | [三國志卷41](https://zh.wikisource.org/wiki/三國志/卷41) | 審明後降 |
| 307 | 王連 | 務實 | 謹慎 | [三國志卷41](https://zh.wikisource.org/wiki/三國志/卷41) | 勸阻南征 |
| 308 | 向朗 | 重恩 | 均衡 | [三國志卷41](https://zh.wikisource.org/wiki/三國志/卷41) | 隱匿友人 |
| 309 | 向寵 | 平衡 | 冷靜 | [三國志卷41](https://zh.wikisource.org/wiki/三國志/卷41) | 統軍和睦 |
| 310 | 張裔 | 重恩 | 冷靜 | [三國志卷41](https://zh.wikisource.org/wiki/三國志/卷41) | 對答孫權 |
| 311 | 楊洪 | 務實 | 冷靜 | [三國志卷41](https://zh.wikisource.org/wiki/三國志/卷41) | 急發援軍 |
| 312 | 費詩 | 平衡 | 剛猛 | [三國志卷41](https://zh.wikisource.org/wiki/三國志/卷41) | 逆意進言 |
| 313 | 譙周 | 務實 | 保守 | [三國志卷42](https://zh.wikisource.org/wiki/三國志/卷42) | 勸降息兵 |
| 314 | 郤正 | 重恩 | 謹慎 | [三國志卷42](https://zh.wikisource.org/wiki/三國志/卷42) | 隨主入洛 |
| 315 | 黃權 | 重恩 | 冷靜 | [三國志卷43](https://zh.wikisource.org/wiki/三國志/卷43) | 江北受阻 |
| 316 | 呂凱 | 重恩 | 剛猛 | [三國志卷43](https://zh.wikisource.org/wiki/三國志/卷43) | 守義拒降 |
| 317 | 馬忠 | 平衡 | 冷靜 | [三國志卷43](https://zh.wikisource.org/wiki/三國志/卷43) | 寬濟南中 |
| 318 | 張翼 | 務實 | 謹慎 | [三國志卷45](https://zh.wikisource.org/wiki/三國志/卷45) | 反對黷武 |
| 319 | 宗預 | 平衡 | 剛猛 | [三國志卷45](https://zh.wikisource.org/wiki/三國志/卷45) | 抗辯使節 |
| 320 | 楊戲 | 平衡 | 均衡 | [三國志卷45](https://zh.wikisource.org/wiki/三國志/卷45) | 品評同僚 |
| 321 | 劉繇 | 平衡 | 謹慎 | [三國志卷49](https://zh.wikisource.org/wiki/三國志/卷49) | 揚州抗袁 |
| 322 | 笮融 | 務實 | 魯莽 | [三國志卷49](https://zh.wikisource.org/wiki/三國志/卷49) | 殺主奪地 |
| 323 | 士燮 | 務實 | 謹慎 | [三國志卷49](https://zh.wikisource.org/wiki/三國志/卷49) | 保境交州 |
| 324 | 孫靜 | 重恩 | 多謀 | [三國志卷51](https://zh.wikisource.org/wiki/三國志/卷51) | 獻策攻城 |
| 325 | 孫瑜 | 重恩 | 謹慎 | [三國志卷51](https://zh.wikisource.org/wiki/三國志/卷51) | 拒絕冒進 |
| 326 | 孫皎 | 重恩 | 剛猛 | [三國志卷51](https://zh.wikisource.org/wiki/三國志/卷51) | 仗義疏財 |
| 327 | 孫賁 | 重恩 | 均衡 | [三國志卷51](https://zh.wikisource.org/wiki/三國志/卷51) | 收合舊眾 |
| 328 | 孫翊 | 平衡 | 魯莽 | [三國志卷51](https://zh.wikisource.org/wiki/三國志/卷51) | 性急用刑 |
| 329 | 孫韶 | 平衡 | 多謀 | [三國志卷51](https://zh.wikisource.org/wiki/三國志/卷51) | 邊防設伏 |
| 330 | 孫桓 | 重恩 | 剛猛 | [三國志卷51](https://zh.wikisource.org/wiki/三國志/卷51) | 夷陵抗敵 |
| 331 | 張承 | 平衡 | 謹慎 | [三國志卷52](https://zh.wikisource.org/wiki/三國志/卷52) | 識人預戒 |
| 332 | 顧邵 | 平衡 | 均衡 | [三國志卷52](https://zh.wikisource.org/wiki/三國志/卷52) | 訪賢施政 |
| 333 | 張紘 | 重恩 | 謹慎 | [三國志卷53](https://zh.wikisource.org/wiki/三國志/卷53) | 規諫孫權 |
| 334 | 嚴畯 † | 平衡 | 保守 | [三國志卷53](https://zh.wikisource.org/wiki/三國志/卷53) | 辭領兵職 |
| 335 | 闞澤 | 重恩 | 均衡 | [三國志卷53](https://zh.wikisource.org/wiki/三國志/卷53) | 薦才解難 |
| 336 | 薛綜 | 務實 | 多謀 | [三國志卷53](https://zh.wikisource.org/wiki/三國志/卷53) | 籌議交州 |
| 337 | 陳武 | 重恩 | 剛猛 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 合肥戰死 |
| 338 | 董襲 | 重恩 | 剛猛 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 斷索死守 |
| 339 | 呂據 | 重恩 | 剛猛 | [三國志卷56](https://zh.wikisource.org/wiki/三國志/卷56) | 舉兵討綝 |
| 340 | 朱異 | 平衡 | 剛猛 | [三國志卷56](https://zh.wikisource.org/wiki/三國志/卷56) | 拒命失利 |
| 341 | 陸績 | 重恩 | 均衡 | [三國志卷57](https://zh.wikisource.org/wiki/三國志/卷57) | 懷橘奉母 |
| 342 | 張溫 | 重恩 | 均衡 | [三國志卷57](https://zh.wikisource.org/wiki/三國志/卷57) | 聘蜀稱美 |
| 343 | 駱統 | 平衡 | 剛猛 | [三國志卷57](https://zh.wikisource.org/wiki/三國志/卷57) | 上疏恤民 |
| 344 | 朱據 | 重恩 | 剛猛 | [三國志卷57](https://zh.wikisource.org/wiki/三國志/卷57) | 力保太子 |
| 345 | 呂岱 | 務實 | 多謀 | [三國志卷60](https://zh.wikisource.org/wiki/三國志/卷60) | 出兵交州 |
| 346 | 周魴 | 務實 | 多謀 | [三國志卷60](https://zh.wikisource.org/wiki/三國志/卷60) | 詐降誘休 |
| 347 | 潘濬 | 重恩 | 剛猛 | [三國志卷61](https://zh.wikisource.org/wiki/三國志/卷61) | 圖除權臣 |
| 348 | 陸凱 | 平衡 | 剛猛 | [三國志卷61](https://zh.wikisource.org/wiki/三國志/卷61) | 切諫孫皓 |
| 349 | 是儀 | 平衡 | 謹慎 | [三國志卷62](https://zh.wikisource.org/wiki/三國志/卷62) | 謹守職事 |
| 350 | 諸葛恪 | 務實 | 魯莽 | [三國志卷64](https://zh.wikisource.org/wiki/三國志/卷64) | 輕進新城 |
| 351 | 韓馥 | 平衡 | 保守 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 讓冀州 |
| 352 | 劉岱 | 記仇 | 魯莽 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 殺橋瑁 |
| 353 | 王匡 † | 平衡 | 剛猛 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 河陽迎戰 |
| 354 | 張超 | 重恩 | 剛猛 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 守雍丘 |
| 355 | 袁遺 † | 平衡 | 均衡 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 參與討董 |
| 356 | 眭固 | 務實 | 剛猛 | [三國志卷1](https://zh.wikisource.org/wiki/三國志/卷01) | 北走求援 |
| 357 | 楊彪 | 重恩 | 剛猛 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 護漢抗董 |
| 358 | 黃琬 | 平衡 | 剛猛 | [三國志卷6](https://zh.wikisource.org/wiki/三國志/卷06) | 議政抗董 |
| 359 | 麴義 | 務實 | 多謀 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 界橋伏擊 |
| 360 | 田楷 † | 重恩 | 剛猛 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 青州爭戰 |
| 361 | 閻柔 | 務實 | 均衡 | [三國志卷8](https://zh.wikisource.org/wiki/三國志/卷08) | 統合邊眾 |
| 362 | 董承 | 重恩 | 多謀 | [三國志卷32](https://zh.wikisource.org/wiki/三國志/卷32) | 密受衣帶詔 |
| 363 | 蔡瑁 | 務實 | 保守 | [三國志卷32](https://zh.wikisource.org/wiki/三國志/卷32) | 擁立劉琮 |
| 364 | 鄒靖 † | 平衡 | 剛猛 | [三國志卷32](https://zh.wikisource.org/wiki/三國志/卷32) | 討黃巾 |
| 365 | 劉度 † | 平衡 | 保守 | [三國志卷32](https://zh.wikisource.org/wiki/三國志/卷32) | 零陵歸附 |
| 366 | 韓玄 † | 平衡 | 保守 | [三國志卷32](https://zh.wikisource.org/wiki/三國志/卷32) | 長沙歸附 |
| 367 | 金旋 † | 平衡 | 保守 | [三國志卷32](https://zh.wikisource.org/wiki/三國志/卷32) | 武陵歸附 |
| 368 | 胡軫 | 平衡 | 魯莽 | [三國志卷46](https://zh.wikisource.org/wiki/三國志/卷46) | 進攻陽人 |
| 369 | 黃祖 | 記仇 | 保守 | [三國志卷46](https://zh.wikisource.org/wiki/三國志/卷46) | 江夏拒孫 |
| 370 | 許貢 | 務實 | 多謀 | [三國志卷46](https://zh.wikisource.org/wiki/三國志/卷46) | 密奏制策 |
| 371 | 祖郎 | 務實 | 剛猛 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 聚眾抗孫 |
| 372 | 凌操 | 平衡 | 魯莽 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 先登中箭 |
| 373 | 嚴白虎 | 平衡 | 保守 | [三國志卷56](https://zh.wikisource.org/wiki/三國志/卷56) | 據地自保 |
| 374 | 陳瑀 | 務實 | 多謀 | [三國志卷56](https://zh.wikisource.org/wiki/三國志/卷56) | 密圖襲吳 |
| 375 | 何曾 † | 平衡 | 謹慎 | [三國志卷12](https://zh.wikisource.org/wiki/三國志/卷12) | 歷仕魏晉（子曾） |
| 376 | 司馬岐 | 平衡 | 冷靜 | [三國志卷12](https://zh.wikisource.org/wiki/三國志/卷12) | 決獄明辨（岐） |
| 377 | 程曉 | 平衡 | 剛猛 | [三國志卷14](https://zh.wikisource.org/wiki/三國志/卷14) | 諫抑校事（曉） |
| 378 | 劉陶 † | 平衡 | 多謀 | [三國志卷14](https://zh.wikisource.org/wiki/三國志/卷14) | 善論縱橫 |
| 379 | 劉靖 | 務實 | 謹慎 | [三國志卷15](https://zh.wikisource.org/wiki/三國志/卷15) | 屯田水利（馥子靖） |
| 380 | 游楚 | 重恩 | 剛猛 | [三國志卷15](https://zh.wikisource.org/wiki/三國志/卷15) | 守郡拒蜀 |
| 381 | 張緝 | 重恩 | 多謀 | [三國志卷9](https://zh.wikisource.org/wiki/三國志/卷09) | 密謀倒司馬 |
| 382 | 孟建 † | 平衡 | 均衡 | [三國志卷15](https://zh.wikisource.org/wiki/三國志/卷15) | 遊學交友 |
| 383 | 杜恕 | 平衡 | 剛猛 | [三國志卷16](https://zh.wikisource.org/wiki/三國志/卷16) | 論政直言（子恕） |
| 384 | 王祥 | 重恩 | 謹慎 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 侍親治郡 |
| 385 | 張恭 | 重恩 | 剛猛 | [三國志卷18](https://zh.wikisource.org/wiki/三國志/卷18) | 迎護使者 |
| 386 | 徐幹 | 平衡 | 保守 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 辭辟著述 |
| 387 | 阮瑀 | 務實 | 均衡 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 掌管文書 |
| 388 | 應瑒 † | 平衡 | 均衡 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 文學交遊 |
| 389 | 劉楨 | 平衡 | 剛猛 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 不拘禮法 |
| 390 | 丁儀 | 記仇 | 多謀 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 助植爭嗣 |
| 391 | 丁廙 † | 重恩 | 多謀 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 隨兄助植 |
| 392 | 應璩 | 平衡 | 謹慎 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 借文諷諫 |
| 393 | 阮籍 | 務實 | 謹慎 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 飲酒避禍 |
| 394 | 嵇康 | 平衡 | 剛猛 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 拒絕出仕 |
| 395 | 吳質 | 務實 | 多謀 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 助丕爭嗣（質字季重） |
| 396 | 劉廙 | 重恩 | 冷靜 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 為兄陳情 |
| 397 | 仲長統 | 平衡 | 多謀 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 著論時政 |
| 398 | 夏侯惠 † | 平衡 | 均衡 | [三國志卷21](https://zh.wikisource.org/wiki/三國志/卷21) | 文才任職 |
| 399 | 裴潛 | 務實 | 謹慎 | [三國志卷23](https://zh.wikisource.org/wiki/三國志/卷23) | 治郡清儉 |
| 400 | 王觀 | 平衡 | 剛猛 | [三國志卷24](https://zh.wikisource.org/wiki/三國志/卷24) | 依法治縣 |
| 401 | 高堂隆 | 重恩 | 剛猛 | [三國志卷25](https://zh.wikisource.org/wiki/三國志/卷25) | 上疏規諫 |
| 402 | 唐咨 | 務實 | 均衡 | [三國志卷28](https://zh.wikisource.org/wiki/三國志/卷28) | 輾轉魏吳 |
| 403 | 州泰 | 務實 | 剛猛 | [三國志卷28](https://zh.wikisource.org/wiki/三國志/卷28) | 領兵立功 |
| 404 | 王弼 | 平衡 | 多謀 | [三國志卷28](https://zh.wikisource.org/wiki/三國志/卷28) | 玄理辨析 |
| 405 | 馬鈞 | 務實 | 多謀 | [三國志卷29](https://zh.wikisource.org/wiki/三國志/卷29) | 改進器械 |
| 406 | 劉永 † | 平衡 | 保守 | [三國志卷34](https://zh.wikisource.org/wiki/三國志/卷34) | 受讒疏遠 |
| 407 | 劉理 † | 平衡 | 均衡 | [三國志卷34](https://zh.wikisource.org/wiki/三國志/卷34) | 宗室受封 |
| 408 | 劉璿 † | 平衡 | 均衡 | [三國志卷34](https://zh.wikisource.org/wiki/三國志/卷34) | 成都遇難（後主太子璿） |
| 409 | 徐庶 | 重恩 | 多謀 | [三國志卷35](https://zh.wikisource.org/wiki/三國志/卷35) | 薦亮辭主 |
| 410 | 劉琦 | 務實 | 多謀 | [三國志卷35](https://zh.wikisource.org/wiki/三國志/卷35) | 問計避禍 |
| 411 | 石韜 † | 平衡 | 均衡 | [三國志卷35](https://zh.wikisource.org/wiki/三國志/卷35) | 荊州遊學 |
| 412 | 陳祗 | 務實 | 多謀 | [三國志卷39](https://zh.wikisource.org/wiki/三國志/卷39) | 內外用事 |
| 413 | 陳到 † | 重恩 | 謹慎 | [三國志卷40](https://zh.wikisource.org/wiki/三國志/卷40) | 統領宿衛 |
| 414 | 何祗 | 務實 | 冷靜 | [三國志卷41](https://zh.wikisource.org/wiki/三國志/卷41) | 治事敏捷 |
| 415 | 杜微 | 平衡 | 保守 | [三國志卷42](https://zh.wikisource.org/wiki/三國志/卷42) | 辭疾避仕 |
| 416 | 周群 | 平衡 | 謹慎 | [三國志卷42](https://zh.wikisource.org/wiki/三國志/卷42) | 觀象示警（周羣） |
| 417 | 杜瓊 | 平衡 | 謹慎 | [三國志卷42](https://zh.wikisource.org/wiki/三國志/卷42) | 慎言術數 |
| 418 | 許慈 | 記仇 | 魯莽 | [三國志卷42](https://zh.wikisource.org/wiki/三國志/卷42) | 爭書相訟 |
| 419 | 尹默 † | 平衡 | 保守 | [三國志卷42](https://zh.wikisource.org/wiki/三國志/卷42) | 專心授業 |
| 420 | 李譔 † | 平衡 | 均衡 | [三國志卷42](https://zh.wikisource.org/wiki/三國志/卷42) | 博學著述 |
| 421 | 句扶 † | 重恩 | 剛猛 | [三國志卷43](https://zh.wikisource.org/wiki/三國志/卷43) | 統兵有功 |
| 422 | 劉基 | 平衡 | 冷靜 | [三國志卷49](https://zh.wikisource.org/wiki/三國志/卷49) | 宴中解圍（繇長子基） |
| 423 | 孫奐 | 平衡 | 剛猛 | [三國志卷51](https://zh.wikisource.org/wiki/三國志/卷51) | 統兵討賊 |
| 424 | 孫輔 | 務實 | 多謀 | [三國志卷51](https://zh.wikisource.org/wiki/三國志/卷51) | 私通曹操 |
| 425 | 孫匡 † | 平衡 | 均衡 | [三國志卷51](https://zh.wikisource.org/wiki/三國志/卷51) | 宗室記載少 |
| 426 | 張奮 † | 務實 | 多謀 | [三國志卷52](https://zh.wikisource.org/wiki/三國志/卷52) | 創製攻具 |
| 427 | 張休 | 重恩 | 剛猛 | [三國志卷52](https://zh.wikisource.org/wiki/三國志/卷52) | 芍陂作戰 |
| 428 | 顧譚 | 平衡 | 冷靜 | [三國志卷52](https://zh.wikisource.org/wiki/三國志/卷52) | 持議抗辯 |
| 429 | 顧承 | 重恩 | 剛猛 | [三國志卷52](https://zh.wikisource.org/wiki/三國志/卷52) | 芍陂赴戰（譚弟承） |
| 430 | 諸葛融 † | 務實 | 保守 | [三國志卷52](https://zh.wikisource.org/wiki/三國志/卷52) | 襲職守境（弟融） |
| 431 | 程秉 | 平衡 | 保守 | [三國志卷53](https://zh.wikisource.org/wiki/三國志/卷53) | 講學授徒 |
| 432 | 薛瑩 | 平衡 | 謹慎 | [三國志卷53](https://zh.wikisource.org/wiki/三國志/卷53) | 修史進言 |
| 433 | 陳表 | 重恩 | 冷靜 | [三國志卷55](https://zh.wikisource.org/wiki/三國志/卷55) | 撫卒得心 |
| 434 | 施績 | 平衡 | 剛猛 | [三國志卷56](https://zh.wikisource.org/wiki/三國志/卷56) | 領兵拒魏 |
| 435 | 虞汜 | 平衡 | 剛猛 | [三國志卷57](https://zh.wikisource.org/wiki/三國志/卷57) | 進諫出征（第四子汜） |
| 436 | 陸瑁 | 平衡 | 冷靜 | [三國志卷57](https://zh.wikisource.org/wiki/三國志/卷57) | 平議人物 |
| 437 | 吾粲 | 重恩 | 剛猛 | [三國志卷57](https://zh.wikisource.org/wiki/三國志/卷57) | 保護太子 |
| 438 | 孫登 | 平衡 | 謹慎 | [三國志卷59](https://zh.wikisource.org/wiki/三國志/卷59) | 薦賢自省 |
| 439 | 孫和 | 平衡 | 謹慎 | [三國志卷59](https://zh.wikisource.org/wiki/三國志/卷59) | 禮士失位 |
| 440 | 孫霸 | 務實 | 多謀 | [三國志卷59](https://zh.wikisource.org/wiki/三國志/卷59) | 爭奪儲位 |
| 441 | 鍾離牧 | 重恩 | 剛猛 | [三國志卷60](https://zh.wikisource.org/wiki/三國志/卷60) | 救民拒敵 |
| 442 | 陸胤 | 平衡 | 冷靜 | [三國志卷61](https://zh.wikisource.org/wiki/三國志/卷61) | 招撫交州（胤字敬宗） |
| 443 | 胡綜 | 務實 | 多謀 | [三國志卷62](https://zh.wikisource.org/wiki/三國志/卷62) | 草擬文書 |
| 444 | 徐詳 † | 平衡 | 謹慎 | [三國志卷62](https://zh.wikisource.org/wiki/三國志/卷62) | 掌理機密 |
| 445 | 聶友 | 重恩 | 剛猛 | [三國志卷64](https://zh.wikisource.org/wiki/三國志/卷64) | 出征海南 |
| 446 | 滕胤 | 重恩 | 剛猛 | [三國志卷64](https://zh.wikisource.org/wiki/三國志/卷64) | 起兵抗綝 |
| 447 | 孫峻 | 務實 | 多謀 | [三國志卷64](https://zh.wikisource.org/wiki/三國志/卷64) | 伏殺諸葛恪 |
| 448 | 孫綝 | 記仇 | 魯莽 | [三國志卷64](https://zh.wikisource.org/wiki/三國志/卷64) | 擅權殺戮 |
| 449 | 濮陽興 | 務實 | 多謀 | [三國志卷64](https://zh.wikisource.org/wiki/三國志/卷64) | 議立孫皓 |
| 450 | 留贊 | 重恩 | 剛猛 | [三國志卷64](https://zh.wikisource.org/wiki/三國志/卷64) | 帶病出征 |
