# Phase 7.1.3 出征兵糧預警

依 [7.1.1 實機審查](PHASE7_1_1_UI_UX_AUDIT_ZH.md) 第 01 項實作。僅處理新進攻，守城及加入既有戰役的援軍不套用這項提示。

- 按當前配兵與獨立工兵估算每日耗糧，沿用 BattleSupplySystem 的戰場計算。實戰兵力變化、援軍與補給會影響可供天數。
- 零糧時先顯示風險，確認攻擊後才能選「仍要零糧出征」或「返回調整兵糧」。原確認位置對應返回，避免連按誤送。返回保留配置並選取糧食欄。少於一天只提醒，帶糧不增加確認步驟。
- 缺糧時戰場部隊指令分列現有行動力和回復上限。沿用原規則，零糧初期上限 7，連續兩次日結無糧後為 5。有糧上限 10。沒有修改戰鬥平衡或存檔。

## 驗證

Windows Godot 4.8 .NET，繁中 960×540，獨立測試局。何進從洛陽派孔融率 1,200 步兵攻晉陽。

1. [零糧確認](../tmpbuild/phase713/decision.jpg)時洛陽仍有 2,400 人。[返回](../tmpbuild/phase713/adjust.jpg)後配兵保留，輸入 [6 糧](../tmpbuild/phase713/low.jpg)提示不足一日，[60 糧](../tmpbuild/phase713/day.jpg)可供一日。一次確認後[城市剩 1,200 人、1,740 糧](../tmpbuild/phase713/supplied.jpg)。
2. 新局選擇[仍要出征](../tmpbuild/phase713/zero.jpg)，洛陽仍有 1,800 糧。月底拒絕丁原同盟，進入[晉陽攻城戰](../tmpbuild/phase713/battle.jpg)，攻方 1,200 人、0 糧。[孔融](../tmpbuild/phase713/energy.jpg)現值 10、回復上限 7。
3. AiHarness 的 battle-environment、deployment-draft、command-helper-rules 分別通過 4、16、19 項。建置零警告、零錯誤。

截圖為本機驗證紀錄。實測後修正零糧提示的降限時點及戰場文字換行，已檢查雙語格式，尚未重拍。未實測英文、連續兩日缺糧、混合援軍或破約連續確認。
