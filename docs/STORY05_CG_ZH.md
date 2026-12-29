# Story 05 三顧茅廬與隆中對 · CG 41–46

[返回七劇本美術計劃](STORY_ARTWORK_PLAN_ZH.md)

![按插畫編號由左至右排列](story05-cg.jpg)

| 編號 | 插畫 | 英文圖鑑名稱 | 對應場景 | 種類 |
|---|---|---|---|---|
| 41 | [白狼山之戰](../assets/story/cg/cg41_lz_wolf.png) | White Wolf Mountain | `lz_wolf` | 主章 |
| 42 | [水鏡薦賢](../assets/story/cg/cg42_lz_mirror.png) | The Water Mirror Recommends Two Scholars | `lz_mirror` | 主章 |
| 43 | [再顧・雪前之約](../assets/story/cg/cg43_lz_second.png) | A Second Visit Before the Snow | `lz_second` | 劉備決策 |
| 44 | [三顧茅廬](../assets/story/cg/cg44_lz_visits.png) | The Third Visit | `lz_visits` | 主章 |
| 45 | [臥龍渡江赴吳](../assets/story/cg/cg45_lz_wu.png) | The Sleeping Dragon Sails for Wu | `lz_visits.wu` | 訪賢分支 |
| 46 | [隆中對](../assets/story/cg/cg46_lz_plan.png) | The Longzhong Plan | `lz_plan` | 主章 |

## 演出與分支

- 白狼山之戰和水鏡薦賢按原版章節分支及君主身份選圖。若諸葛亮已出仕或不能應聘，薦賢場面沿用背景。
- 再顧的插畫描繪等候回音的使者。玩家在看完開場後才決定是否親訪。雪景沿用原劇本七月事件的雪地山路設定。
- 兩次親訪後，若諸葛亮仍可受聘，劉備第三次登門時顯示 CG44。江東成功接走諸葛亮時，同一章改用 CG45，隨後的對話轉到碼頭，江東議策則用議事廳。兩幅圖分屬不同結果，需走不同路線才可集齊。
- CG46 描繪劉備與諸葛亮以三隻茶盞推演局勢。若已取得襄陽、諸葛亮在江東或另有去向，則沿用相應分支背景。

[劇本資料](../data/story/story5/story.json)以 `illustration` 指定主章或決策插畫，`lz_visits` 另以 `variantIllustrations` 將 `wu` 對應至 45。選圖沿用存檔的招募結果。原有 CG 01–40 保留編號，回顧使用當時記錄的插畫。

## 生成提示詞

使用內建 image_gen 獨立生成六幅插畫。每幅採用以下共用段落，加上相應的場景描述。

Create a single full bleed wide landscape 16:9 story CG for an original historical strategy game, late Eastern Han China circa 207 AD. Cinematic fine realist oil illustration, richly detailed weathered materials and lifelike Chinese faces, painterly brush texture, layered depth in atmospheric mist, dramatic natural chiaroscuro, muted mineral blue, russet and antique gold. Authentic late Han architecture, dark lacquer lamellar armor and cross-collared robes, adult men wear topknots or period hats. Compose like a cinematic widescreen historical epic with the main action and faces inside the central horizontal band for a 3:1 crop, quiet dark lower quarter for dialogue. No writing, no visible lettering on any objects, no logos, no UI, no borders or collage, no fantasy, no modern elements.

### 41 白狼山之戰

On the windswept northern frontier, framed through the open side of a campaign tent. A weathered mounted scout now on foot pours a thin stream of pale sand from his fist onto a hide relief map with two winding routes on a low table. Cao Cao, a sharp-eyed middle-aged commander with a short black beard, black lamellar armor and deep red cloak, leans forward, studying it. Beyond, a handful of light horsemen on a high ochre ridge scout distant cavalry between barren blue mountains. Pale sunlight, whipping dust, strong diagonal composition.

### 42 水鏡薦賢

An intimate conversation in a shaded open wooden pavilion amid bamboo. Sima Hui, elderly silver-haired scholar with long flowing white beard and grey linen robes, dips a fingertip into tea and traces faint evaporating wet strokes on a dark wooden low table, no legible words. Facing him, Liu Bei, a dignified man aged 46 with softly arched brows, long earlobes, neat black moustache and short pointed beard, black cloth cap and muted dark green cross-collar robe, leans in, captivated. A celadon cup, soft late spring light filtering through leaves, a kingfisher-blue stream beyond.

### 43 再顧・雪前之約

A waiting messenger at the threshold of a mountain guest hall, before a decision. A lone young adult courier in a dark wool travelling cloak and straw rain cape stands under the eaves holding a folded ivory calling card and a small tied gift parcel, turning to look out. A saddled chestnut horse waits outside with no rider. First sparse snowflakes over a winding stone footpath through bamboo and snowy pines toward a distant thatched cottage. Warm hanging lantern on one side contrasts with the blue-white mountain mist. Quiet expectancy. No lord, no meeting.

### 44 三顧茅廬

A serene autumn afternoon outside the rustic cottage at Longzhong. Liu Bei, a dignified man aged 46 with softly arched brows, long earlobes, neat black moustache and short pointed beard, black cloth cap and muted dark green cross-collar robe, stands patiently at the foot of stone steps. He raises one open hand gently to stop a young house attendant in a plain tan tunic from waking the scholar. Both in profile. Through an open lattice window on the right a young scholar in pale robes can be glimpsed sleeping on a woven mat. Slanting golden sunlight, distinct bamboo shadows crossing half the window, weathered thatched eaves and a few falling russet leaves. Emphasize restraint and respect.

### 45 臥龍渡江赴吳

A different fate for Zhuge Liang. A slim young Chinese scholar aged 26 with thoughtful eyes, fine narrow moustache, small pointed goatee, blue grey folded scholar headcloth and ivory robes edged in dark indigo steps from a wooden riverside pier onto the gangplank of a small covered timber boat. He carries a long silk-wrapped Chinese guqin zither across his back and a bundle of bamboo books. A waiting boatman holds the ropes, a quiet envoy bows aboard. Wind lifts the scholar’s sleeves. Broad misty Yangtze river, reeds, mountains and a peach dawn, rear three-quarter view with face turned back toward home. No other generals.

### 46 隆中對

Inside a humble timber and thatch study, an intimate slightly elevated three-quarter view of two men and one large hand-painted terrain map on a low table. On right Zhuge Liang, a slim scholar aged 26 with thoughtful eyes, fine narrow moustache, small pointed goatee, blue grey folded scholar headcloth and ivory robes edged in dark indigo, points to a winding river on the map. On left Liu Bei, aged 46, softly arched brows, long earlobes, neat black moustache and short pointed beard, black cloth cap and dark green robe, leans close with rapt attention. Exactly THREE small celadon teacups rest apart in a triangle directly on the illustrated map, anchoring its three geographic regions. No other cups. Ink mountains and rivers without labels. Warm amber oil lamp, cool moonlight through bamboo lattice, bookshelves and a white feather fan set aside. Faces and map clearly visible.
