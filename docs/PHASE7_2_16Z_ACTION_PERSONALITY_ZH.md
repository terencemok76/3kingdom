# 7.2.16Z 行動性格與劇情決策

沿用 [16Y 的選角和評分流程](PHASE7_2_16Y_STORY_PERSONALITY_ZH.md)。作者可獨立使用兩種性格。省略行動性格篩選時不限類型，省略加分時一律加 0。原版事件沿用原設定，戰場及大地圖策略 AI 維持原規則。

## 編輯器

1. 在「武將」設定行動性格，新開局時生效。
2. 到「劇情與對話 → 事件分支 → 動態事件對象」選取武將。各組可同時指定人際性格與行動性格，先篩選再排序。「均衡」只匹配均衡者。沒有符合人選時事件不觸發。
3. 在事件、段落、事件選項或對話回答的條件中選「行動性格」，再選固定武將或已綁定的對象武將。要讓所有玩家都能選、只影響 AI 順序時，請保留選項開放，僅設定下方偏好分數。
4. 在「多選項」或「段落演出 → 對話選項 → 條件與效果」指定 AI 依據。君主或對象武將的行動性格只取一欄，每欄可填 −100 至 100。流程模擬會列出預計回答、行動性格加分及總分。

總分為人際性格分數加上行動性格分數，再加上關係倍率乘以對君主的關係分。君主本人的關係倍率為 0。對話回答須為正分，直接決策依該回答評分。普通事件選項與基準 0 的主選項比較，沿用原有同分規則、條件、支付與資源保留檢查。

## MOD 範例

下列事件片段讓全勢力武力最高的合格武將提出出兵建議。重恩、剛猛且對君主關係分為 −6 時，「主動迎戰」得 10 + 6 − 12 = 4 分。若改為冷靜則得 −22 分。玩家仍能在符合條件且資源足夠時選擇迎戰。

```json
{
  "targets": { "city": "OfficerHome", "officer": "Strongest" },
  "choices": [{
    "id": "attack", "label": "主動迎戰",
    "effect": { "food": 200, "gold": 0, "loyalty": 0, "defense": 3 },
    "ai": {
      "slot": 1, "grateful": 10, "bondWeight": 2,
      "action": { "balanced": 0, "reckless": 12, "bold": 6, "calm": -20,
                  "cautious": -8, "conservative": -12, "cunning": 2 }
    }
  }]
}
```

若要限定剛猛武將才可入選，在 targets 加入 `"actionPersonality": "Bold"`。若只想讓剛猛者多說一句，在該段落加入以下條件。

```json
{ "state": { "all": [{ "kind": "ActionPersonality", "slot": 1, "key": "Bold" }] } }
```

條件的 key 依序可用 Balanced、Reckless、Bold、Calm、Cautious、Conservative、Cunning。固定武將用 officer 取代 slot。AI 的 action.balanced 代表行動均衡，外層 balanced 代表人際平衡。
