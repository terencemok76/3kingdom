# Story 06 赤壁之戰 · CG 47–60

[返回七劇本美術計劃](STORY_ARTWORK_PLAN_ZH.md)

![依編號由左至右排列](story06-cg.jpg)

| 編號 | 插畫 | 英文圖鑑名稱 | 對應場景 | 類型 |
|---|---|---|---|---|
| 47 | [曹操南征](../assets/story/cg/cg47_cb_south.png) | Cao Cao Marches South | `cb_south` | 主章 |
| 48 | [長坂坡](../assets/story/cg/cg48_cb_slope.png) | The Flight at Changban | `cb_slope` | 主章 |
| 49 | [趙雲救民](../assets/story/cg/cg49_cb_rescue.png) | Zhao Yun Guides the Refugees | `cb_slope.safe` | 主章分支 |
| 50 | [孫劉聯盟](../assets/story/cg/cg50_cb_pact.png) | The Sun–Liu Alliance | `cb_pact` | 主章 |
| 51 | [草船借箭](../assets/story/cg/cg51_cb_arrows.png) | Harvesting Arrows in the Fog | `cb_arrows` | 歷史事件 |
| 52 | [火燒赤壁](../assets/story/cg/cg52_cb_fire.png) | Red Cliffs Ablaze | `cb_fire` | 主章 |
| 53 | [斬纜避火](../assets/story/cg/cg53_cb_cut.png) | Cutting the Cables | `cb_fire.cut` | 主章分支 |
| 54 | [荊州之爭](../assets/story/cg/cg54_cb_jing.png) | The Dispute over Jingzhou | `cb_jing` | 主章 |
| 55 | [潼關之戰](../assets/story/cg/cg55_cb_pass.png) | Battle of Tong Pass | `cb_pass` | 主章 |
| 56 | [劉備入蜀](../assets/story/cg/cg56_cb_shu.png) | Liu Bei Enters Shu | `cb_shu` | 主章 |
| 57 | [張遼威震逍遙津](../assets/story/cg/cg57_cb_ford.png) | Zhang Liao at Xiaoyao Ford | `cb_ford.liao` | 主章分支 |
| 58 | [漢中爭道](../assets/story/cg/cg58_cb_han.png) | The Roads to Hanzhong | `cb_han` | 主章 |
| 59 | [水淹七軍](../assets/story/cg/cg59_cb_flood.png) | The Flooded Camps | `cb_flood` | 歷史事件 |
| 60 | [白衣渡江](../assets/story/cg/cg60_cb_white.png) | The River Raid in White | `cb_river.wu` | 主章分支 |

## 哪些選擇會改變插畫

[劇本資料](../data/story/story6/story.json)涵蓋十章及兩個歷史事件。長坂坡與赤壁各有兩種插畫，逍遙津與荊州之殤則在指定分支展示。其餘分支沿用場景背景，原有 CG 01–46 保留編號。遊戲按已記錄的劇情結果回顧，不會因重播再次結盟或扣糧。

- 長坂坡一般路線以失散家人為焦點。預留通道且趙雲能出勤時，改為 CG49 救民。
- 孫劉結盟才顯示 CG50。曹孫停戰或兩家各自為戰時不展示聯盟插畫。
- 火攻成功時顯示 CG52。北軍以短纜成功避火時改為 CG53。停戰或北軍糧船通過時兩幅都不會出現。
- 荊州分巡、潼關聯軍、成都已易手或漢中已有歸屬時，不播放相應的原定場景插畫。
- CG57 對應張遼突襲鼓車。CG60 只在呂蒙成功突襲江陵時顯示。關羽巡防成功、友軍送回傷兵或船夫身份未明時，均不揭示伏兵。

同一局無法同時收錄長坂坡和赤壁各自互斥的結果，玩家可透過不同選擇補齊圖鑑。

## 生成提示詞

使用內建 image_gen 分別生成十四幅插畫。每幅採用以下共用段落，加上相應場景描述。

Create a single full bleed wide landscape 16:9 story CG for an original historical strategy game, late Eastern Han China circa 208–219 AD. Cinematic fine realist oil illustration, richly detailed weathered materials and lifelike Chinese faces, painterly brush texture, layered depth in atmospheric mist, dramatic natural chiaroscuro, muted mineral blue, russet and antique gold. Authentic late Han architecture, dark lacquer lamellar armor and cross-collared robes, adult men wear topknots or period hats. Compose like a cinematic widescreen historical epic with the main action and faces inside the central horizontal band for a 3:1 crop, quiet dark lower quarter for dialogue. No writing, no visible lettering on any objects, no logos, no UI, no borders or collage, no fantasy, no modern elements.

### 47 曹操南征

Morning at a broad military training ground in Xu. On the right Cao Cao, a shrewd commander in his early fifties, trimmed graying beard, dark lamellar armor and deep crimson cloak, scrutinizes northern cavalrymen awkwardly learning to balance on a swaying wooden platform suspended above the ground by thick ropes to imitate a ship’s deck. One soldier bends his knees and spreads his arms for balance. Tethered horses, lines of infantry, distant timber watchtowers and banners in pale golden dust.

### 48 長坂坡

On a dusty hillside road during the retreat at Changban, two wooden ox carts are locked wheel to wheel. Among displaced families a desperate young mother in faded indigo raises a single tiny red cloth child’s shoe, searching the faces around her. She is the emotional focus, sharp waist-up view. A procession of refugees stretches into the hills behind, distant silhouettes of pursuing cavalry in a towering plume of dust. Hot ochre light, deeply humane, no injuries or gore.

### 49 趙雲救民

A heroic Zhao Yun, handsome athletic commander with a focused face, silver-grey scale armor, simple silver helmet with white plume and flowing white cloak, wheels a white stallion back beside a winding refugee column on the dusty hills at Changban. He holds a long spear upright and gestures with the other arm toward a clear escape lane, guiding villagers carrying children and bundles past ox carts. Low angle, bright rim light, dynamic movement and hopeful expressions.

### 50 孫劉聯盟

On a covered command deck overlooking the broad Yangtze in clear morning light. Two mature Chinese diplomatic envoys in contrasting dark green and muted russet robes, standing on opposite sides of a wooden table, align two separate river defense maps edge to edge until their painted blue river meets. Each has a small bronze seal. Advisors watch with restrained relief, through open curtains two squadrons of wooden patrol vessels meet midstream. Intimate balanced composition, blue and amber light.

### 51 草船借箭

River at blue dawn as a dense white mist parts. Several ancient covered wooden boats with sides densely padded in bound golden straw return quietly to camp. Hundreds of dark feathered arrows embedded point-first in straw, shafts protruding at a consistent upward angle. In the foreground two boatmen in rough linen bind together a recovered bundle of arrows with straw rope, grinning with relief, a pale sun dissolves in the fog behind them. Close waterline view, silver reflections, no fire.

### 52 火燒赤壁

Epic climactic naval battle of Red Cliffs at night. A low wooden fire ship with a wind-swollen square sail has reached a tightly moored wall of enormous northern Han tower ships. A blazing line races along thick mooring ropes from one warship to the next, orange inferno reflected on the black river, sparks twisting diagonally into indigo clouds. In foreground at left the veteran Huang Gai, grey-bearded and helmeted in battered dark lamellar armor, watches from a small escape skiff rowed away by two men. Wide sweeping scale, silhouettes, strong focal fire, no gore.

### 53 斬纜避火

Alternative outcome at Red Cliffs by moonlight. A northern sailor in a soaked dark tunic and leather armor swings a broad iron axe down onto a short thick mooring rope stretched over a wooden gunwale, severed strands whipping apart. His crew thrust long poles to push apart two intact tower ships. In the open gap beyond, a single small abandoned fire raft drifts harmlessly past. Cool blue moonlit fleet, intact dark sails, a localized amber glow far away, no burning warships. Close kinetic deck-level composition.

### 54 荊州之爭

Outside a grain warehouse in Jiangling, two rival civil officials in contrasting forest green and rust robes and black gauze caps each hold out a different folded land register bearing a small red seal to the same bewildered older farmer. One official gestures toward sacks of grain, the other insists on his ledger. A wooden balance, grain baskets, curious villagers and a walled city gate. Warm spring light, expressive human faces, subtle tension, documents angled away.

### 55 潼關之戰

The windswept western pass of Tongguan. Two separate formations of western cavalry on muscular horses gallop along diverging tracks across a dusty plain below a monumental timber-topped Han gate built between steep loess cliffs. One mounted scout in dark leather and fur-edged armor looks over his shoulder as the wind erases their hoofprints. Two distant camps with different plain pennants, curling ochre dust, sliver of Yellow River, dramatic wide view.

### 56 劉備入蜀

The perilous mountain roads into Shu. A dignified Liu Bei in his early fifties with softly arched brows, long earlobes, neat moustache and pointed graying beard, muted deep green cloak over armor, dismounts and walks beside a pack horse. Exhausted porters hand off bundles of supplies to fresh carriers at a rustic mountain checkpoint. A narrow timber plank road clings to a dramatic vertical cliff above a mist-filled emerald gorge, long line of troops on foot. Humid diffuse jade light and deep perspective. No captured city.

### 57 張遼威震逍遙津

Bright afternoon cavalry ambush at Xiaoyao Ford. A fierce bearded Zhang Liao, seasoned commander in black iron lamellar armor and a helmet with a dark red plume, charges on a chestnut horse with a long spear at the head of a small group of light cavalry. At right a startled drummer turns at a large red barrel-shaped war drum on a wooden cart near a narrow timber bridge with missing planks. River spray, dust, startled defenders, strong motion from left to right, no gore.

### 58 漢中爭道

After heavy rain at a rugged mountain fork in Hanzhong. In foreground three scouts in wet cloaks crouch around three distinct unfolded route maps illustrated with river and mountain lines on a boulder. One points toward a wooden supply wagon stuck axle-deep in mud on the steep short trail. The other winding paths vanish into pine forests and mist past wooden guard towers. Slate skies lifting, wet green mountains and shining puddles. No banners of victory.

### 59 水淹七軍

Ferocious flooding of the Han River. A wide view across a vast ancient military camp inundated by churning brown water. Only tent roofs, pennant tips and the upper parts of wooden palisades remain above the flood. A round shield and overturned iron cooking pot float prominently by in foreground. Soldiers on a crowded timber raft reach to pull a comrade from a half-submerged watchtower, distant hills swallowed in squalls, storm clouds split by an eerie silver light. No gore.

### 60 白衣渡江

A stealth landing at Jiangling before sunrise. Several small reed-covered merchant boats have just nudged a silent timber jetty. Close foreground: disciplined soldiers peel off loose white linen boatmen’s coats to reveal dark Han lamellar armor underneath. A stern mustached commander in his forties, Lü Meng, signals silence with one raised hand while stepping ashore. In the background a startled sentry at a torchlit watchpost raises a bronze signal horn. Blue river fog and quiet amber reflections, tense covert moment, no victory flags.
