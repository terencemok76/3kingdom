# BF4 八地域地表素材庫

從[獨立戰鬥 · AI 演練](menu.jpg)選「八地域地表預覽」。上方可切換部隊、[格線與 75% 遠景](zoom0.jpg)、100% 原尺寸、[135% 近景](zoom2.jpg)。按返回或 Esc 回到演練選單。[英文版畫面](english.jpg)

## 地貌取材

八區是戰場美術分類。城市歸類取典型景觀，跨區城市可逐圖調整。例如河北取燕北開闊地，鄴附近仍可鋪農田。巴蜀取山道，成都平原可增加耕地。《史記》用於補充較早的地理背景。色彩、植物種類、作物畦距、水位與道路走向均屬美術設計。

| 地域與實機圖 | 取材和畫面設計 |
| --- | --- |
| [中原農田](plains.jpg) | 許下屯田提供農地題材，金色穀畦與淺土路沿田界交接。[《三國志》武帝紀及裴注引《魏書》](https://zh.wikisource.org/zh-hant/三國志/卷01) |
| [河北草原](hebei.jpg) | 取上谷至遼東遠而人稀的記載，用低草及零星青苗留出視野。[《史記》貨殖列傳](https://zh.wikisource.org/zh-hant/史記/卷129) |
| [西北黃土](west.jpg) | 天水、隴西、北地的畜牧與險地，轉成乾燥土坡、碎石與赭色車跡。[《史記》貨殖列傳](https://zh.wikisource.org/zh-hant/史記/卷129) |
| [關中峽谷](pass.jpg) | 取潼關對峙與渡渭行軍，以石岸和河道夾出通路。[《三國志》武帝紀](https://zh.wikisource.org/zh-hant/三國志/卷01) |
| [荊州濕地](jing.jpg) | 取圍樊時漢水秋汛，以濕泥、蘆葦與漫灘表現岸線。[《三國志》關羽傳](https://zh.wikisource.org/zh-hant/三國志/卷36) |
| [江東水鄉](wu.jpg) | 從吳地江湖與江東沃野取意，明亮水渠切分青秧田。[《史記》貨殖列傳](https://zh.wikisource.org/zh-hant/史記/卷129) [《三國志》周瑜、魯肅傳](https://zh.wikisource.org/zh-hant/三國志/卷54) |
| [巴蜀山道](shu.jpg) | 斜谷出兵與運糧啟發淺石山徑，深色苔岩襯出道路。[《三國志》諸葛亮傳](https://zh.wikisource.org/zh-hant/三國志/卷35) |
| [南方密林](south.jpg) | 參考南方低濕、多竹木的描述，以蕨葉、紅土與落葉表現林下地面。[《史記》貨殖列傳](https://zh.wikisource.org/zh-hant/史記/卷129) |

## 後續地圖使用

- [素材目錄](../../assets/battle/remake/regions/)有四張 2 × 2 圖集。north、south 按上表順序，由左至右、由上至下。track 依序為砂土、黃土、碎石、紅土，crop 為金穀、青苗、秧田、闊葉作物。
- [BattleSurfaceLibrary](../../scripts/battle/BattleSurfaceLibrary.cs) 的 ForCity 用遊戲城市 ID 查預設，未知城市回傳 null，呼叫端可保留原底圖。Create 接受地域與逐格地形讀取函式，例如 `(x,y) => map.Cells[x,y].Terrain`。材質覆蓋 3200 × 1600 的投影矩形，中心對齊第 (12,12) 格。
- [著色器](../../assets/battle/remake/regions/surface.gdshader) 使用 25 × 25 遮罩，RGBA 分別控制道路、水面、田地、陰影。地表貼圖在相鄰區塊交疊取樣。橋面、樹冠、牆體及建物另疊，地表不參與尋路。
- 本階段只有預覽呼叫 Sample 產生示意地格。BF5 補地形物件，BF7–BF9 逐圖套用。保留 BF2、BF3 洛陽專用美術及既有遊戲規則。

## 驗收

[RegionalSurfaceWindow](../../tests/RegionalSurfaceWindow.cs) 在 Debug 視窗由主選單進入，核對 48 城與八區對應、各頁說明、縮放、部隊開關及返回。繁中 1600 × 900、英文 1280 × 720 均通過。圖為 Godot 視窗渲染結果，未進行 48 城實戰測試。
