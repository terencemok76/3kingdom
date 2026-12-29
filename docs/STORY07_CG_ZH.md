# Story 07 三國鼎立 · CG 61–74

[返回七劇本美術計劃](STORY_ARTWORK_PLAN_ZH.md) · [劇本資料](../data/story/story7/story.json)

![依編號由左至右、由上至下排列](story07-cg.jpg)

| 編號 | 插畫 | 英文圖鑑名稱 | 對應場景 | 類型 |
|---|---|---|---|---|
| 61 | [曹丕受禪](../assets/story/cg/cg61_tk_throne.png) | Cao Pi Receives the Abdication | `tk_throne` | 主章 |
| 62 | [成都稱帝](../assets/story/cg/cg62_tk_claim.png) | Liu Bei Ascends the Altar | `tk_claim.shu` | 歷史事件 |
| 63 | [火燒連營](../assets/story/cg/cg63_tk_camps.png) | The Burning Camps of Yiling | `tk_camps.fire` | 主章 |
| 64 | [白帝城託孤](../assets/story/cg/cg64_tk_trust.png) | The Legacy of Baidi | `tk_trust.shan` | 主章 |
| 65 | [南中鹽馬互市](../assets/story/cg/cg65_tk_south.png) | Salt for Horses in Nanzhong | `tk_south.trade` | 主章 |
| 66 | [祁山糧道](../assets/story/cg/cg66_tk_north.png) | The Qishan Supply Route | `tk_north.west` | 主章 |
| 67 | [江東建號](../assets/story/cg/cg67_tk_wu.png) | Sun Quan Proclaims Wu | `tk_wu.king` | 歷史事件 |
| 68 | [星落五丈原](../assets/story/cg/cg68_tk_star.png) | The Fallen Star at Wuzhang | `tk_star.loss` | 主章 |
| 69 | [高平陵之變](../assets/story/cg/cg69_tk_coup.png) | The Gaoping Tombs Coup | `tk_coup.sima` | 主章 |
| 70 | [鄧艾偷渡陰平](../assets/story/cg/cg70_tk_shu.png) | Deng Ai Crosses Yinping | `tk_shu.raid` | 主章 |
| 71 | [司馬代魏](../assets/story/cg/cg71_tk_jin.png) | The Founding of Jin | `tk_jin` | 主章 |
| 72 | [天下未定](../assets/story/cg/cg72_tk_end.png) | A Realm Still Divided | `tk_end` | 結局 |
| 73 | [天下歸一](../assets/story/cg/cg73_tk_one.png) | A Realm United | `tk_end.one` | 結局 |
| 74 | [新旗一統](../assets/story/cg/cg74_tk_new.png) | A New Banner Unites the Realm | `tk_end.new` | 結局 |

## 演出與分支

十章中，前九章各有一幅插畫，終章依局勢選用三幅結局圖之一。另有成都稱帝、江東建號兩個歷史事件。表中小數點後為分支代號，沒有分支代號的插畫只在原路線顯示。

- 夷陵火攻成功才顯示焚營。劉禪繼位後，以白帝城託孤回顧先主遺命。諸葛亮仍在世時不顯示星落五丈原。
- 終章仍有多方割據時使用「天下未定」。一般君主統一使用「天下歸一」，不指定晉朝。自創君主統一使用「新旗一統」，以背影和無字旗代表玩家，所有自創君主共用同一幅畫。
- 已記錄的結局保留統一勢力及分支。讀檔後即使城池易手，仍按原結果選圖。其他未指定 CG 的分支沿用對話背景。

## 生成提示詞

使用內建 image_gen 分別生成十四幅插畫。每幅採用以下共用段落，加上相應場景描述。

Create a single full bleed wide landscape 16:9 story CG for an original historical strategy game, Three Kingdoms period China circa 220–280 AD. Cinematic fine realist oil illustration, richly detailed weathered materials and lifelike Chinese faces, painterly brush texture, layered depth in atmospheric mist, dramatic natural chiaroscuro, muted mineral blue, russet and antique gold. Authentic late Han architecture, dark lacquer lamellar armor and cross-collared robes, adult men wear topknots or period hats. Compose like a cinematic widescreen historical epic with the main action and faces inside the central horizontal band for a 3:1 crop, quiet dark lower quarter for dialogue. No writing, no visible lettering on any objects, no logos, no UI, no borders or collage, no fantasy, no modern elements.

### 61 曹丕受禪

A solemn transfer of power in the Han palace at Xuchang. At left an exhausted deposed emperor aged forty, black ceremonial robe trimmed in muted red, presents a square gold imperial seal with a trailing vermilion ribbon on a dark tray. Opposite, Cao Pi aged thirty-three, narrow moustache, small pointed beard, dark tall court cap and luxurious indigo robe with subtle gold embroidery, receives it with both hands and a restrained bow. Rows of kneeling officials and a vacant raised throne, cold daylight between red columns. Focus on their faces and the seal.

### 62 成都稱帝

High on an open ceremonial stone altar south of Chengdu, an aged Liu Bei, long earlobes, kindly arched brows and graying pointed beard, dressed in dark green-black embroidered imperial robes with hanging bead crown, raises a jade ritual tablet with both hands toward the heavens. Below him ranks of ministers bow beside bronze incense cauldrons, vermilion streamers flutter. The green tiled roofs of Chengdu and blue Sichuan mountains in luminous spring morning mist. Low angle, epic but reverent.

### 63 火燒連營

Yiling battle at night from a rocky ridge overlooking a great river bend. At the left Lu Xun, a composed refined Chinese commander aged thirty-nine, short dark beard, ornate dark armor, russet cloak and small bronze topknot crown, raises his command sword to signal. Wind-driven orange flames leap from wooden palisade to palisade through a seemingly endless chain of Shu camps along the forested riverbank. Fleeing silhouettes abandon grain carts. Fire reflections in black water, slanting embers and towering indigo smoke. No burning ships.

### 64 白帝城託孤

The last charge of Liu Bei at Baidi, an intimate remembered moment. The frail old ruler aged sixty-two with a silver pointed beard in ivory silk reclines against brocade cushions on a low wooden sickbed. He entrusts a rolled bamboo register with both hands to a kneeling Zhuge Liang aged forty-two in blue grey scholar headcloth, ivory robes, fine moustache and thoughtful long beard. Liu Shan, his adolescent son in formal dark green robes, kneels respectfully beside them. Single bronze oil lamp, distant river cliffs in rain through a lattice window. Tender, grief held back, no gore.

### 65 南中鹽馬互市

A peaceful market newly opened in the green mountains of Nanzhong after a downpour. An envoy in a plain russet Han robe offers a woven basket of rough white salt crystals to a local horse breeder in indigo woven cloth and a simple patterned head wrap, who hands him the braided lead of a sturdy small chestnut horse. Smiling traders, open stockade gates and raised timber houses with thatched roofs, pack horses, lush terraced hills and shafts of humid afternoon light. Human-scale handshake of trust.

### 66 祁山糧道

On the northern expedition toward Tianshui a long-awaited column of supply carts and pack mules laden with bundled grain reaches a cliffside wooden plank road high in the Qishan mountains. At a small watchpost a relieved Shu officer and exhausted porters unload the first sack from a mule. Dark green pennants against dramatic layers of grey crags, pine forests and a gorge disappearing into cloud, chilly morning sunlight cutting across the path. Daring high vantage, strong diagonal depth.

### 67 江東建號

The new emperor Sun Quan aged forty-seven, broad face, distinctive rich reddish-brown beard, dark red and gold ceremonial robe and flat imperial crown with bead curtains, stands on a riverside palace terrace, gazing outward with measured pride as a sailor hoists a brilliant golden silk banner bearing only a subtle embroidered dragon motif. A vast fleet of timber warships with fresh golden pennants fills the river below, sunlit sails and rolling green hills. Warm wind, glowing water, regal maritime panorama.

### 68 星落五丈原

A deeply quiet elegy after Zhuge Liang’s death at Wuzhang Plains. No body. An empty low commander’s seat in a dark open campaign tent, with his distinctive white feather fan resting on a bound bundle of military bamboo records beside a dying bronze oil lamp. Two grieving officers in dark armor bow their heads by the entrance. Through the wide opening a single subtle falling star trails across a deep blue night above faint campfires and misty mountains. Close still life in foreground, solemn restrained moonlight.

### 69 高平陵之變

A tense dawn coup at the great palace gate of Luoyang. A stern senior commander of the Sima household in charcoal silk over dark armor holds up half of a small bronze tiger-shaped military tally to an alarmed palace captain holding the matching half. Ranks of fresh guards march through the massive opening behind them, as the former watch is disarmed. Cold fog, red gate doors, blue morning light and burning torches. Focus on the tiger tally and searching faces, no fighting.

### 70 鄧艾偷渡陰平

A breathtaking perilous mountain descent on the Yinping route. An older determined Deng Ai, greying moustache and beard, battered iron helmet and worn leather armor, braces against a sheer rock face and grips a thick knotted rope while his soldiers lower themselves down a steep wet cliff using ropes and rolled felt mats. Far below a fertile basin and tiny storehouses emerge through pale mountain mist. Close heroic diagonal composition, accurate hands and footing, damp moss and rain, no victory procession.

### 71 司馬代魏

At the completion of the Jin accession ceremony in Luoyang a young emperor Sima Yan, about thirty, neatly trimmed moustache, dark silk ceremonial robe with opulent gold trim and formal flat bead crown, sits on the elevated throne in the center background. In the foreground an official hands newly bound yellow calendar scrolls with red silk ribbons to bowing couriers about to leave for the provinces. A long symmetrical hall with dark lacquer pillars, bronze censers, shafts of winter sunlight through carved screens, monumental orderly sense of a new era.

### 72 天下未定

An unresolved ending. In a frontier council hall in late winter three weary envoys stand apart in silence around a broad illustrated relief map of China without labels, bent over separately colored clusters of small wooden markers in ochre, blue and russet divided by mountain ridges and rivers. An official’s hesitant hand hangs over the gap between the pieces. Through an open window faraway fortresses on opposite sides of a valley still burn separate beacons. Blue dusk, cold mist, almost spent candles, a sense of unfinished business.

### 73 天下歸一

A triumphant yet humane ending for any victorious historical faction, no specific emperor or dynasty. At sunrise under an immense newly opened city gate, provincial officers arriving from different corners of China present their tied rolls of household registers to one central administrator at a low table. Beyond them soldiers lower their spears, families reunite and trading carts move freely down a single sunlit road through fields and a vast peaceful valley. Plain matching ivory banners, warm gold and soft green, confident sweeping composition. No faction emblems.

### 74 新旗一統

An alternate-history final victory for the player’s own newly founded kingdom. A solitary sovereign seen ONLY from behind, face and hair hidden by ceremonial headgear, age and gender indeterminate, in a majestic deep teal cloak trimmed with gold, stands on the high palace terrace beside a huge billowing unmarked teal standard. Below, countless matching teal flags rise in unison above citizens and soldiers in the capital, distant rivers, bridges, tiled rooftops and mountains reach to an immense golden dawn. Epic emotional final frame, windblown petals, open sky. Absolutely no lettering or faction insignia.
