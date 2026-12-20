# Changelog (開發日誌)

本專案的所有重要變更都會記錄在此檔案中。

## - 2026-12-D(by複製格式用)
### Added
- 新增的功能(完成 or 未完成)

### Changed
- 更改的內容(完成 or 未完成)

### Fixed
- 修復的 Bug (完成 or 未完成)

### Note
- 無

> 下一篇開發日誌放這↓

## - 2026-12-20(by 張晨煥)
### Added
- 一鍵輸出 Windows exe：選單 Build > Windows EXE，輸出到 `Builds/Windows/Zombie.exe`，使用 Build Settings 勾選的場景（`WindowsExeBuilder.cs`）(完成)
- `ZombieDirector` 每關新增「隱藏波數提示」選項（`hideWaveBanner`），勾選的關卡不顯示第幾波來襲、倒數與剩餘殭屍 (完成)
- `ZombieSpawnManager` 新增 `hideMarkersInGame`（預設勾選）：遊戲執行時隱藏生成點與路線點的方塊，編輯器 Scene 裡照樣看得到 (完成)
- 補血區自動在小地圖產生綠色圖示（`HealZone`）(完成)

### Changed
- 音效包接入 `GameSounds.asset`：關卡流程、UI／商店、玩家、基地、殭屍（呻吟／攻擊／受傷／死亡／丟石頭／自爆）、砲台（建造／機槍／火焰／榴彈）共 31 個欄位；取代原本用 M82 槍聲、舊機槍 mp3、AmmoOut 暫代的音效 (完成)
- 自爆殭屍（`zombie3.prefab`）爆炸聲改為 `SFX_Zombie_Bomber_Explode` (完成)
- 砲台價錢：重機槍 150→250、火焰噴射 250→400、迫擊 400→500（場景與 `TurretBuildUIGenerator` 同步）(完成)
- Boss 關（BOSS - MAPU）關閉波數提示文字 (完成)
- 遊戲內 UI 文字中文化：砲台建造提示、商店（防彈衣、背包、備用彈匣、裝備中／已擁有／已滿級）、補給區與彈藥提示；TMP 預設字型加入 Noto Sans TC 備援字型 (完成)
- `HudVisibility` 改為管理波數橫幅（`waveBannerPanel`）(完成)
- `ReleaseLogDisabler` 改為只在手機關閉 log，電腦版保留 Player.log 方便查錯 (完成)

### Fixed
- 修復輸出 exe 後有聲音沒畫面（黑畫面）的問題 (完成)
- 生成點與路線點在遊戲中會被看到的問題（12-19 Note 待辦）(完成)

### Note
- 第 3 關通關後的休息倒數（含「下一關 BOSS」）與全破訊息仍會顯示，若也要隱藏再另外處理
- 包內 `BGM_Main_Apocalypse_Loop`、`BGM_Boss_Battle_Loop` 與 `SFX_Turret_04_Cannon_Fire`（目前沒有加農砲台）尚未使用
- 改到場景 `s1.unity` 時，Unity 開著的話要選 Reload，不要存檔覆蓋

## - 2026-12-20(by 張博鈞)
### Added
- 新增並整理 34 個結構化命名的遊戲音效與 BGM 素材，涵蓋殭屍、砲塔、玩家、UI 與關卡流程 (完成)
- 新增關卡難度遞增系統（`ZombieStatMultiplier` 與 `IZombieScalable` 介面，串接 `ZombieHealth`、`ZombieWaypointPatrol`、`ZombieExploder`），每通過一關自動強化殭屍血量、攻擊力與移動速度 (完成)
- 新增每波開打前的「第幾波來襲與倒數」橫幅 UI（`WaveBannerPanel`、`WaveTitleText`、`WaveCountdownText`），於 `ZombieDirector` 實作倒數與自動隱藏邏輯 (完成)
- 匯入 `NotoSansTC-Bold` 靜態字體並建立動態（Dynamic）繁體中文 TextMeshPro 字體資產 (完成)

### Changed
- 調整場景血月天空盒、主光源與線性血霧（Fog Start: 300, End: 950），強化末日氛圍 (完成)
- 重新規劃四關波數結構、殭屍總數與開路規則，全場共計 1,881 隻：第 1 關 5 波 350 隻（首波 50 隻起跳，前 3 波開 1 路、後 2 波開 2 路）、第 2 關 5 波 550 隻與第 3 關 5 波 680 隻（皆為前 3 波開 2 路、後 2 波開 3 路）、第 4 關 1 隻 Boss 搭配 3 路隨機 300 隻殭屍，並同步縮短出怪間隔 (完成)
- 將關卡狀態 UI（`levelstate`）的剩餘殭屍計數由「整關總數」改為顯示「當前波數剩餘殭屍數」（`WaveRemainingCount`），Boss 關附屬小怪自動合併計算 (完成)
- 調整 `WaveBannerPanel` 外觀：背景改為深灰半透明、縮短橫幅寬度避開小地圖，並將內部兩行文字改為置中對齊 (完成)

### Fixed
- 修復場景地形全黑與血霧過濃導致畫面能見度過低的問題 (完成)
- 修復波數橫幅 UI 顯示中文字元變成方框（`□□□`）的問題 (完成)
- 修復 `levelstate` 遺失與錨點跑位（文字擠在畫面中央折行），以及 Game 視窗縮放導致角落 UI 被裁切的問題 (完成)
- 修正 `WaveBannerPanel` 元件衝突、子物件命名與文字框寬度問題，排除綁定異常與文字折行 (完成)

### Note
- 因全場總殭屍數拉高至 1,881 隻，後續實測可依幀數與經濟節奏微調 `ZombieDirector` 的 `Max Alive At Once`（建議 60～80）、殭屍 `Money Reward` 及每關血量倍率。


## - 2026-12-20(by陳耘笙)
### Added
- 開始畫面（Title 場景）：標題「殭屍安可」＋副標「末日順起來」、遊戲開始按鈕、基地背景、火星粒子，支援鍵盤／手把（Tools > 開始畫面）(完成)
- 開場劇情：按遊戲開始後文字往上捲動，右下角 SKIP 可跳過，配樂 Prologue_Music（Tools > 開始畫面 > 加上開場劇情）(完成)
- 每關開始顯示 CHAPTER I～IV 關卡標題（Tools > 加上關卡標題）(完成)
- 每關不同 BGM（Resources/Music/Level1～3），換關時淡入淡出；Boss 關用 Boss 音樂，Boss 倒下後繼續播，天亮後換成溫和音樂（LevelMusic.cs）(完成)
- 結局：打完所有關卡 → 天亮 → 直升機降落在停機坪 → 走到機艙門登機 → 起飛後畫面變暗 → 結局劇情（可跳過）→ 通關畫面（Tools > 加上結局：天亮與直升機撤離）(完成，持續調整中)
- 通關畫面：MISSION COMPLETE、結語、戰績（通關時間／擊殺殭屍／死亡次數／基地耐久）、S～C 評價印章、再玩一次／回到主畫面（Tools > 加上通關畫面）(完成)
- 失敗畫面：基地被破壞後先播失敗後序（可跳過），再顯示 MISSION FAILED、戰績、「失守」印章、再試一次／回到主畫面；原本的 Game Over 面板自動隱藏（Tools > 加上失敗畫面）(完成，未完整實測)
- 第四關難度：Mapu 血量 12000、每次怒吼召喚 12 隻、戰鬥中每 20 秒增援 6 隻（上限 30 隻）(完成，未實測)

### Changed
- 槍聲 50%、腳步聲 25%（SoundBalance.cs）(完成)
- 背景音樂音量 0.5 → 0.8（GameSounds）(完成)
- 砲台音量：機槍 10%、火焰 25%、迫擊炮發射 30%、迫擊炮爆炸 40%（TurretController／FlamethrowerTurret／MortarTurret／MortarShell 各加一個音量欄位）(完成)
- GameAudio：Boss 倒下後音樂不停、新增 CrossfadeMusic 換歌功能(完成)

### Fixed
- 從開始畫面切到 s1 時 Unity 閃退：關閉 PC_RPAsset 的 GPU Resident Drawer(完成)

### Note
- 有改到組員的檔案：GameAudio.cs、GameSounds.asset、TurretController.cs、FlamethrowerTurret.cs、MortarTurret.cs、MortarShell.cs、PC_RPAsset.asset
- Boss_Music.wav 是 GTA VI 專輯曲目，只限私人作業使用，不要公開散布

## - 2026-12-19(by張博鈞)
### Added
- 新增地圖邊緣空氣牆(完成)
- 新增音效包(完成)

### Changed
- 將重生點移到基地內(完成)

### Fixed
- 修復基地空氣牆(完成)

### Note
- 殭屍重生點和紀錄點記得要隱藏

## - 2026-12-19(by張晨煥)
### Added
- 第一關前新增教學關卡（TutorialManager，ZombieDirector 自動加上），共 8 步：畫面資訊、移動、射擊、建造砲台、用大地圖找殭屍、擊退殭屍（Path_0 生成 3 隻）、恢復血量、購買補給(完成，未實測)
- 教學文字只寫手把操作，長按 B 2 秒跳過；錢不夠時自動補到剛好夠用(完成，未實測)
- 教學補血、補給步驟加入 3D 半透明方向箭頭，指向最近的補血區／補給區(完成，未實測)
- 玩家血量改成數字（HP 100 / 100）顯示在子彈上方，基地血量改成數字（BASE 500 / 500）顯示在左下角，低血量變紅(完成，未實測)
- 基地被破壞演出（BaseDestroyedEffect）：連環爆炸、鏡頭晃動、飛到基地上方俯視、畫面變灰、慢動作，停頓 3 秒後才顯示 Game Over(完成，未實測)
- HudVisibility：購買頁面、建造砲台、玩家死亡、基地爆炸時自動隱藏不該出現的 UI（規則表寫在 HudVisibility.cs 開頭）(完成，未實測)
- Game Over 畫面支援手把：自動選取 Restart，十字鍵切換、A 確認，選取中按鈕變金黃色(完成，未實測)
- 每關殭屍生成前先顯示關卡資訊（關卡名稱、殭屍總數、倒數秒數）(完成，未實測)
- Boss（Mapu）加上地圖圖示（洋紅色、較大）(完成，未實測)
- 音效系統（GameSounds 設定檔 + GameAudio 播放器）：所有音效集中在 Assets/_Project/Resources/GameSounds.asset 指定，留空不播(完成，未實測)
- 補上音效接點：殭屍呻吟／攻擊／受傷／死亡、丟石頭／石頭碎裂、自爆殭屍引信／嗶嗶聲、四種砲台、建造砲台、購買／錢不夠／拿到錢、選單開關與移動、玩家受傷／死亡／空膛、基地警報與爆炸、關卡開始／過關／全破、Game Over、教學步驟、背景音樂與 Boss 音樂(完成，音效檔待補)

### Changed
- 砲台價錢與數值(完成，未實測)
- 重機槍：$150、射程 160
- 火焰噴射：$250、射程 90、每秒傷害 45、扇形 45°
- 迫擊砲：$400、射程 280、最小射程 50、爆炸半徑 40、射速 0.33（約 3 秒一發）
- 起始金錢 100000 → 350；擊殺獎金 zombie1 50→20、zombie2 80→30、zombie3 60→25(完成，未實測)
- 遠程殭屍（zombie2）從開槍改成丟石頭：拋物線飛行、玩家可閃避、會被牆擋，每顆傷害 = Damage × 3，手上的槍模型自動隱藏(完成，未實測)
- Boss 走路與追擊速度都改成 1.1，動畫只用走路（Walk → Run 轉換設為 Mute）(完成，未實測)
- 小地圖移到左上角，關卡提示移到小地圖下方(完成)
- 地圖殭屍路線改成淺色虛線(完成，未實測)
- 地圖移除出生點圖示，三種殭屍圖示統一為紅色(完成)
- 教學與 HUD 文字放大(完成)
- 基地被破壞時關閉補給商店與砲台建造選單，之後不能再開(完成，未實測)
- 重新開始遊戲會跳過教學，直接從第一關開始(完成，未實測)

### Fixed
- 教學方向箭頭編譯錯誤（HealZone／SupplyZone 不能轉成 Transform）(完成)
- 基地爆炸時出現奇怪的大片光源（爆炸閃光燈範圍太大，基地爆炸改成不加閃光燈）(完成，未實測)
- 基地爆炸俯視畫面太暗（不再沿用死亡畫面的壓暗設定）(完成，未實測)

### Note
- 今天的修改大多還沒在 Unity 實際測試，請先確認 Console 沒有紅字再 Play
- 已用現有檔案先填入的音效：空膛 AmmoOut.wav、重機槍砲台 Gun Machine Gun 353.mp3、基地爆炸／迫擊砲爆炸沿用自爆殭屍爆炸聲
- 基地與玩家受傷音效已由 GameSounds 播放，不要再在 BaseAttackAlert／PlayerHitEffect 手動指定 alertSound／hitSound，否則會播兩次
- 需要另外找的音效（拖進 GameSounds.asset 對應欄位）：
- 優先度高
  - musicNormal：一般戰鬥背景音樂（緊張、可無縫循環，2~3 分鐘）
  - zombieGroans：殭屍呻吟／低吼 3~5 個（每個 1~2 秒，隨機播）
  - zombieAttack：殭屍攻擊嘶吼／揮擊 2~3 個
  - zombieDeath：殭屍死亡 2~3 個
  - playerHurt：玩家受傷悶哼（0.3~0.5 秒）
  - baseAlert：基地被攻擊警報（1~2 秒）
  - turretFlame：火焰噴射（必須可循環）
  - turretMortarFire：迫擊砲發射（低沉的砰）
- 優先度中
  - musicBoss：Boss 戰音樂（可循環）
  - zombieHurt：殭屍被打中 2~3 個
  - playerDeath：玩家死亡
  - rockThrow / rockImpact：丟石頭揮動聲 / 石頭砸碎聲
  - exploderFuse / exploderBeep：自爆殭屍引信嘶嘶聲 / 快爆炸嗶嗶聲
  - turretBuild：砲台建造完成（機械組裝聲）
  - baseExplosion：基地最後大爆炸（目前沿用自爆殭屍爆炸聲，建議換更大的）
- 優先度低（UI／流程）
  - uiMove / uiOpen / uiClose：選單移動 / 打開 / 關閉
  - uiBuy / uiDenied：購買成功 / 錢不夠
  - coin：擊倒殭屍拿到錢（很短的金幣聲）
  - levelStart / levelClear / victory：關卡開始 / 過關 / 全破
  - gameOver：Game Over
  - tutorialStep：教學完成一步的「叮」
- 背景音樂匯入後建議 Load Type 設 Streaming；免費音效可找 freesound.org、Pixabay、Kenney.nl
- 專案內沒用到的音效檔：Gun Machine Gun 434／444、M249、mixkit-game-gun-shot、MV66M8V uzi、Cut_Convert_az_recorder…（內容不明），WM6UKZE-gun-reloading (1) 與另一個重複可刪

## - 2026-12-18(by趙恒)
### Added
- 無

### Changed
- 關卡設計(測試使用M60，除彈鏈加滿外無強化):
- 第一關: 共75隻
- Path_5-Path_6_2: 15隻*5波zombie1
- 第二關: 共168隻
- Path_5-Path_6_2: (zombie1 *10 + zombie2 *4) *8波
- Path_7-Path_10: (zombie1 *4 + zombie2 *3) *8波
- 第三關: 共280隻
- Path_5-Path_6_2: (zombie1 *8 + zombie2 *5 + zombie3 *3) *7波
- Path_7-Path_10: (zombie1 *8 + zombie2 *5 + zombie3 *3) *7波
- Path_0-Path_4: (zombie1 *5 + zombie2 *2 + zombie3 *1) *7波
- 第四關: Boss關(未調整參數)

### Fixed
- 無

### Note
- Boss可能會卡牆
- 長程砲臺建議射程*2、爆炸半徑*2


## - 2026-12-18(by張晨煥)
### Added
- 大地圖固定顯示整張地圖、北方朝上，玩家圖示改成箭頭(完成)
- 地圖畫出殭屍路線（只顯示正在生成或路上還有殭屍的路線），殭屍生成前路線會先閃爍預告(完成，未實測)
- 地圖新增基地（藍色）與出生點（紅色，只顯示使用中的）標記，大地圖上圖示維持最小畫面大小(完成)
- Mapu 跳躍攻擊（mutant jump attack）落地時才扣血，落地前開始畫面震動並揚起塵土(完成)
- Mapu 死亡時召喚的殭屍一起倒下（不給錢、自爆殭屍不爆炸）(完成，未實測)
- ZombieWaypointPatrol 新增 Hit Delay（出手延遲）與 AttackStarted / AttackLanded 事件，一般殭屍預設不變(完成)

### Changed
- 所有 Canvas 縮放改成 Expand，任何螢幕比例都能看到完整 UI(完成)
- Mapu 動畫改用新的 Creature Pack（取代 Creature NPC Pack），怒吼改 mutant roaring，狼牙棒改到左手(完成)
- 開大地圖、商店時隱藏 Mapu 血條(完成)
- PlayerHitEffect 新增 Shake()，畫面震動統一由這裡處理(完成)
- MapuBossBuilder 換動畫來源時會重新複製動畫檔，怒吼停頓與攻擊間隔跟著動畫長度(完成)

### Fixed
- HintText 被移到畫面外看不到(完成)
- Mapu 怒吼、震地、落地的畫面震動沒有效果（場景沒有 MainCamera 標籤）(完成)
- Mapu 狂暴後移動速度沒有變快(完成)
- Mapu 召喚的殭屍還沒清完就顯示過關(完成，未實測)
- 召喚的殭屍會先往回走、Mapu 死後每幀重複開協程(完成)
- 重建 Mapu 後還是舊動畫(完成)

### Note
- 換 Mapu 動畫後要執行 Tools > Mapu Boss > 建立 Mapu，會覆蓋 Mapu.prefab 上手動調過的設定（例如 Log Status）
- player/Camera 沒有 MainCamera 標籤，用 Camera.main 的腳本（基地警報聲、自爆殭屍警告）可能抓不到攝影機，建議補上標籤
- 大地圖範圍約 1000×1000 公尺，太細的道路建築還是看不清楚，之後可考慮加縮放與拖曳
## - 2026-12-18(by陳耘笙)
### Added
- 新增所有槍械的後座力與開鏡（右鍵／LT），M82 維持狙擊鏡(完成)
- 新增最終 Boss「Mapu」：走路、跑步、攻擊、怒吼、倒地動畫，血量 5000，已加到最後一關(完成)
- Mapu 血量 66%、33% 時怒吼並召喚殭屍，33% 後狂暴，畫面上方有 Boss 血條(完成)
- 商店新增防彈衣（藍色護甲條，先扣護甲再扣血）與背包（增加備用彈夾上限）(完成)

### Changed
- 更新 PlayerController.cs，新增 AddRecoil 供後座力使用(完成)
- 更新 PlayerHealth.cs，受傷時先扣防彈衣護甲(完成)

### Fixed
- 無

### Note
- 測試 Mapu：Play 後點 Tools > Mapu Boss > 生成 Mapu（Play 中測試）
- Mapu 打基地、防彈衣、背包還需要多測試
- 
## - 2026-12-18(by張晨煥)
### Added
- ZombieDirector 每一關新增 Group Repeat Count，整串 Groups 依序跑完後可重複指定次數（1 = 只跑一次）(完成，未實測)
- 每一關新增 Delay Between Repeats（每輪之間額外等待秒數）與 Wait For Clear Between Repeats（等上一輪殭屍全滅才開始下一輪）(完成，未實測)

### Changed
- 關卡畫面文字改成英文：`Level 1   Zombies Left: 12`、`Level 1 Cleared!  Next level in 5s`、`All Levels Cleared!`(完成，未實測)
- Level Name 留空時自動顯示 Level 1、Level 2…；新關卡與「填入範例關卡」的預設名稱改為 Level N(完成)
- s1 場景第 4 關名稱「第 4 關」改為 Level 4(完成)

### Fixed
- 修復 Level Name 留空時，畫面只顯示「殭屍剩餘 N」、前面沒有關卡名稱的問題(完成)

### Note
- 剩餘殭屍數會把所有輪數一起算進去；Loop Count Multiplier 的數量加成每一輪都會套用
- 平行出場（Run In Parallel）的組在下一輪開始時可能還在生成，想要每輪分開就勾 Wait For Clear Between Repeats
- Inspector 的 Tooltip 與 Console 警告訊息仍是中文（只有開發時看得到）
## - 2026-12-16(by張晨煥)
### Added
- 新增殭屍導演腳本（ZombieDirector.cs），用「關卡 → 組」決定每一關要生成的殭屍種類、數量、路線與出場時機(完成，未實測)
- 一組裡可以放多種殭屍並各自設定數量，出場順序可選照順序 / 輪流 / 隨機打散(完成，未實測)
- 每組可設定路線分配方式（輪流 / 隨機 / 每條路線同時各出一隻）、每隻間隔、開始前延遲、等清場才出、與下一組同時出場(完成，未實測)
- 路線欄位在 Inspector 變成下拉選單，選項來自 ZombieSpawnManager 的 Spawn Routes（ZombieRouteNameDrawer.cs）(完成)
- 加入 ZombieDirector 元件時自動填入範例「第 1 關」（4 組、共 28 隻，含近戰 / 遠程 / 自爆），也可從元件 ⋮ 選單「填入範例關卡」再加一關(完成，未實測)
- 可顯示關卡與剩餘殭屍數的文字、關卡開始 / 過關 / 全破事件、全破後從頭循環並增加數量(完成，未實測)
- 新增 ReleaseLogDisabler.cs，正式版 build 自動關閉 Debug.Log，減少手機效能負擔(完成)

### Changed
- ZombieSpawnManager 新增 SpawnZombieOnRoute / FindRouteIndex 給導演使用；場景有導演時會自動關掉原本的隨機自動生成(完成)
- 殭屍效能優化：追擊玩家改成每 0.25 秒重算路徑（原本每幀）、與基地距離改為每 0.25 秒計算一次、移除每次攻擊的 Debug.Log(完成，未實機測試)
- 新增 ZombieHealth.All 殭屍清單，砲塔（機槍 / 噴火 / 榴彈）與生成器改用清單，不再每次 FindObjectsByType 掃整個場景(完成，未實機測試)
- 殭屍 Prefab（zombie1/2/3）：Animator Culling Mode 改為 Cull Update Transforms（畫面外不跑動畫）、NavMeshAgent 避障品質 High → Medium(完成)
- 手機畫質：Mobile 品質等級的 Anisotropic Textures 改為 Forced On，改善地板斜看模糊(完成，未實機測試)
- 手機影子：Shadow Distance 50 → 30、Cascade 1 → 2、Depth / Normal Bias 1 → 0.5，改善地板影子鋸齒與影子脫離(完成，未實機測試)

### Fixed
- 手機版地板貼圖在遠處 / 斜看時模糊(待實機確認)
- 殭屍數量多時手機卡頓(待實機確認)

### Note
- 以上修改都還沒在 Unity 編譯過，也還沒在手機上實測，開 Unity 先看 Console 有沒有錯誤
- 導演會忽略路線的 Is Enabled 勾選，要走哪條路線完全由導演設定決定
- 殭屍在畫面外時骨架不會更新，遠程殭屍若從身上的骨頭開槍，畫面外的射擊起點可能略有偏差
- 若手機還是卡：可把殭屍 SkinnedMeshRenderer 的 Cast Shadows 關掉、調低 Max Alive At Once，之後可考慮做物件池（Object Pooling）
## - 2026-12-15(by張晨煥)
### Added
- 無

### Changed
- 砲台底座高度
- 整理檔案結構

### Fixed
- 無

### Note
- 無
## - 2026-12-15(by張博鈞)
### Added
- 新增武器商店模型(完成)
- 新增醫療室模型及治療區域(完成)

### Changed
- 更改基地碰裝箱，現在可以走進去(完成)
- 將武器購買UI觸發點移到武器商店處(完成)
- 修改回血機制，關閉自動回血，必須走到治療處才能回血(完成)

### Fixed
- 無

### Note
- 記得把重生點放到基地內
- 治療區域無法在地圖上呈現
- 武器商店觸發機制維持原樣，看要不要改成互動觸發

## - 2026-12-14(by張博鈞)
### Added
- 新增兩種新的砲塔:噴火塔、榴彈砲塔(完成)
- 新增砲塔粒子效果(完成)
- 砲塔購買UI介面(可選擇機槍塔200塊、噴火塔300塊、榴彈砲塔400塊)，砲塔金額可再修改(完成) 

### Changed
- 砲塔購買改成有UI選擇介面，玩家靠近地基後按下Y後開啟UI介面(完成)

### Fixed
- 無

### Note
- 機槍塔射擊動作不太自然，之後有時間可以改一下
- 砲塔購買UI介面由手把移動鍵控制選擇按鈕

## - 2026-12-14(by張晨煥)
### Added
- 新增補給區（SupplyZone.cs），地上顯示半透明藍色範圍圈，小地圖上也看得到；場景裡可以放多個(完成)
- 新增 Tools > 建立補給區，自動在基地旁放置補給區，並在升級面板加入 Spare Mag 按鈕(完成)
- 新增備用彈夾系統：每把槍各自有備用彈夾（開局 4 個、上限 10 個），換彈用掉一個，用完不能換彈；右下角子彈顯示改成「25 / 30  x3」，沒彈夾時 x0 變紅(完成)
- 升級面板新增 Spare Mag，幫目前手上的槍買 1 個彈夾（預設 $50，每把槍可在 Magazine Price 調整）(完成)
- 新增沒彈夾提示：畫面下方顯示 NO SPARE MAGAZINES / OUT OF AMMO，提醒到補給區購買(完成)
- 站在補給區裡、槍完全沒子彈也沒彈夾且錢不夠時，免費送 1 個彈夾，避免卡關（WeaponUpgradeManager 的 Free Magazine When Empty 可關閉）(完成)

### Changed
- 商店改成只能在補給區裡開啟，站進補給區會顯示 [Tab / Select] Open Shop，在外面按會提示去補給區；場景裡沒放補給區時到哪都能開(完成)
- 大地圖改成小地圖的放大版本：圖示不放大、解析度跟小地圖一樣、以玩家為中心，只增加可視範圍，可用 Full Map Zoom Out 調整拉遠倍率（預設 1.5）(完成)
- 升級面板按鈕位置往上調整，空出 Spare Mag 按鈕的位置(完成)

### Fixed
- 修復商店項目升滿級（或錢不夠、換槍後）按鈕變灰，手把無法移動到其他項目的問題(完成)
- 修復開啟商店時按十字鍵 ↑ / M 會同時開啟大地圖的問題，商店開啟時會自動關閉大地圖(完成)
- 修復補給區等小地圖圖示會出現在主鏡頭畫面的問題（非小地圖攝影機自動排除 Minimap 圖層）(完成)
- 修復沒拿在手上的槍會蓋掉右下角子彈數字的問題(完成)

### Note
- 拉取後請執行 Tools > 建立補給區，把補給區拖到想要的位置後 Ctrl + S 存檔
- 換彈不再是無限的，平衡（開局彈夾數、彈夾價格）之後再依實際遊玩調整
- 大地圖因為比例尺固定，不一定看得到整張地圖，看不到就把 Full Map Zoom Out 調大

## - 2026-12-13(by張晨煥)
### Added
- 新增自爆殭屍 zombie3（ZombieExploder.cs），使用 Zombies 的 character (3) 模型，移動速度快、血量低（30），衝到玩家或基地旁邊後閃紅光膨脹 0.8 秒再爆炸，範圍傷害玩家、基地與附近殭屍，被打死也會爆炸(完成，動畫未完成)
- 新增 Tools > 建立自爆殭屍（ZombieExploderBuilder.cs），自動產生 zombie3.prefab、zombie3.controller 並加進殭屍生成（20%）(完成)
- 新增程式產生的預設爆炸特效（火球、火花、煙、閃光）(完成)
- 自爆殭屍身上常駐閃爍（身體閃紅、胸前紅色警示燈、紅光），越靠近玩家閃越快(完成)
- 新增自爆殭屍畫面提示（ExploderWarningUI.cs）：接近時畫面上方閃爍 EXPLODER INCOMING 與距離、快爆炸時顯示 TAKE COVER!，畫面內頭上有 ▼ 標記，畫面外有方向箭頭(目前效果有點奇怪需修改)
- 玩家新增跑步：手把按住 L3 跑、放開就停；鍵盤左 Shift 按一下開始跑、再按一下取消（停下或不往前也會取消），速度 1.8 倍、腳步聲變快(完成)
- 小地圖按 M（手把十字鍵 ↑）切換大地圖，放大到畫面中央並顯示整張遊戲地圖（自動抓 Terrain 範圍），圖示自動放大(需修改)

### Changed
- 玩家死亡的鏡頭跟活著時區分：先播一段鏡頭往後上方飄起、看著倒下位置的開場，畫面變灰白、四周暗紅，開場結束可以移動後畫面再變亮變白一點（FreeSpectatorCamera.cs）(完成)

### Fixed
- 無

### Note
- zombie3 目前借用 Scary Zombie Pack 的動畫（引爆前用 zombie scream），之後可在 zombie3.controller 替換
- 爆炸音效暫用 Gun_M82.wav，有爆炸音檔再換到 Zombie Exploder 的 Explosion Sound
- 自己引爆不給錢，在爆炸前打掉才有 Money Reward

## - 2026-12-11(by張晨煥)
### Added
- 新增遠程殭屍 zombie2（ZombieGunner.cs），使用 Zombies 的 character (4) 模型，看得到玩家才會開槍連射，也會在基地外圍開槍打基地(完成，動畫未完成)
- 新增 Tools > 建立遠程殭屍（ZombieGunnerBuilder.cs），自動產生 zombie2.prefab、zombie2.controller 並加進殭屍生成(完成)
- ZombieSpawnManager 新增 Extra Zombie Types，可設定多種殭屍與各自的生成機率（zombie2 目前 25%）(完成)
- 玩家死亡等待復活時改成自由移動攝影機（FreeSpectatorCamera.cs），可以觀看戰場，取代原本的黑畫面(完成)
- 新增玩家受攻擊特效（PlayerHitEffect.cs）：畫面紅框、低血量紅框心跳、鏡頭晃動、手把震動、受攻擊方向指示(完成)
- 新增基地受攻擊提示（BaseAttackAlert.cs）：基地血條下方閃爍 BASE UNDER ATTACK! 與剩餘血量%，血條閃紅(完成)

### Changed
- 遊戲中的鍵盤按鍵提示改成手把按鍵（砲台 Press Y、武器清單拿掉數字鍵、WEAPONS (LB / RB)、Close (B)）(完成)
- ZombieWaypointPatrol.cs 部分方法改成 virtual / protected 給遠程殭屍繼承，zombie1 行為不變(完成)
- PlayerHealth.cs、BaseHealth.cs 新增受傷事件；PlayerHealth 新增可帶入攻擊者位置的 TakeDamage(完成)
- GameOverManager.cs 串接自由攝影機，You Died 面板背景改成半透明(完成)

### Fixed
- 無

### Note
- zombie2 目前借用 Scary Zombie Pack 的動畫，需要拿槍的待機、走路、跑步、開槍、死亡動畫（Mixamo 下載時走路跑步要勾 In Place），放在 Zombies/Gunner Zombie Pack 後替換 zombie2.controller
- zombie2 手上的槍是方塊做的暫用模型，換好動畫後要再調整槍的位置角度
- 受傷音效、基地警告音欄位預設是空的，有適合的音檔再放進去

## - 2026-12-10(by陳耘笙)
### Added
- 新增槍械升級系統與升級面板 UI（UpgradePanel），按 Tab 或手把 Select 開啟，可升級傷害、射速、彈匣(完成)
- 新增換槍系統，可購買 M4A1、M60、M82，用數字鍵 1~4 或手把 LB / RB 切換(完成)
- 新增 M82 狙擊鏡，按住滑鼠右鍵或手把 LT 開鏡(完成)
- 新增槍口火光、彈道線、命中特效，以及各槍的射擊與換彈音效(完成)

### Changed
- 調整 UI 位置（基地血條、小地圖、提示文字、金錢、子彈數）(完成)
- 更新 ShootingController.cs，新增 IsReloading 與 Fired 供換槍和特效使用，原本射擊功能不變(完成)台北順起來

### Fixed
- 修復小地圖蓋住結算與死亡畫面的問題(完成)

### Note
- 修改 s1.unity 前請先 pull，避免衝突
- 測試時還沒打開過的槍或功能，有問題再跟我說，我愛趙恆

## - 2026-12-9(by張晨煥)
### Added
- 新增砲塔射擊

### Changed
- 刪除殭屍動畫

### Fixed
- 修復砲塔彈道朝下問題

### Note
- 有一側殭屍不會攻擊基地
## - 2026-12-8(by張晨煥)
### Added
- 新增購買並建置砲塔功能
- 砲塔射擊殭屍
- 新增所有殭屍路徑
- 新增小地圖

### Changed
- 無

### Fixed
- 無

### Note
- ui位置需調整

## - 2026-12-2(by張晨煥)
### Added
- 加入殭屍動畫(待機、走路、跑步、攻擊、死亡)(需調整)
- 加入鍵盤滑鼠輸入(測試用，可刪可不刪)

### Changed
- 無

### Fixed
- 無

### Note
- 之後會整理專案架構並刪除沒用到的檔案
## - 2026-12-1(by張晨煥)
### Added
- 玩家死亡後傳送到出生點(完成)

### Changed
- 無

### Fixed
- 修復殭屍打死玩家後停著不動

### Note
- 要將樹、房子等物體加入 Collider，不然子彈會穿過去

## - 2026-12-1(by張博鈞)
### Added
- 新增背景圖片(完成)
- 新增血霧特效與光照(完成)

### Changed
- 完善地圖場景村莊與樹林(完成)

### Fixed
- 修復UI腳本腳色死亡與遊戲結束判定(完成)
- 修復UI介面按鈕(完成)

### Note
- 打開專案顏色會怪怪的，但實機畫面正常
## - 2026-11-30(by 陳耘笙)
### Added
- 基地血量系統（BaseHealth.cs）與畫面上方置中的基地血條 UI（BaseHealthBar，無自動回血機制）(完成)
-遊戲結束結算畫面 UI（GameOverPanel，含重新開始、復活再繼續、離開遊戲三個選項按鈕）與 GameOverManager.cs 管理腳本 (完成)
-槍械升級系統與升級面板 UI（UpgradePanel）(未完成)

### Changed
- 更新 ZombieWaypointPatrol.cs，新增 AttackBase 狀態，讓殭屍走完巡邏路線終點後自動前往基地圍牆並持續攻擊扣血 (完成)
- 更新 PlayerHealth.cs，串接玩家血量歸零時觸發 GameOverManager 結算畫面，並新增 RevivePlayer() 支援復活回滿血量 (完成)
- 
### Fixed
- 修復開槍時右下角子彈數量未同步扣減的問題（移除 player 外層多餘的 ShootingController，將 AmmoText 正確綁定至子物件 G36 By BillyTheKid）(完成)
- 修復建立基地血條時誤複製整個畫布（CrosshairDot）及階層位置錯誤導致縮放異常的問題 (完成)
- 修正結算畫面按鈕點擊無反應的問題（補齊 RestartBtn、ReviveBtn、QuitBtn 的 On Click () 對應函式綁定）(完成)

### Note
- 無

> ## - 2026-11-30(by張晨煥)
### Added
- 加入地圖並設定好其中一條路線
- 加入紅色準星

### Changed
- 

### Fixed
- 修復子彈不在正中間

### Note
- 無
>## - 2026-11-28(by張博鈞)
### Added
- 新增場景物件模型(完成)
- 新增terrain地形並製作路線地圖(未完成)

### Changed
- 無

### Fixed
- 無

### Note
- 無 
## - 2026-11-27(by張晨煥)
### Added
- 新增的功能(完成 or 未完成)

### Changed
- Contributing**本地更新了但還沒pull最新版本做法**

### Fixed
- 無

### Note
- 看一下，真的很重要
## - 2026-11-26(by張晨煥)
### Added
- 按 V 切換測試 Camara(要記得刪掉)
- 殭屍移動模式(Prefab > zombie1 > Patrol Mode 右側可以選擇)
- 玩家射擊殭屍

### Changed
- 無

### Fixed
- 無

### Note
- 子彈不在正中央發射
- 需加入準心
## - 2026-11-25(by張晨煥)
### Added
- 新增射擊、換彈音效
- 生成殭屍並按照規劃好的路線(未完成)

### Changed
- 無

### Fixed
- 無

### Note
- 備註
## - 2026-11-24(by張晨煥)
### Added
- 在 contributing 新增 clone 用法
- 角色射擊、換子彈動畫(還需調整時間)

### Changed
- 無

### Fixed
- 無

### Note
- 初始化是用在自己新增專案用的，所以這次不需要裡他。

## - 2026-11-23(by張晨煥)
### Added
- 角色移動跟視角移動

### Changed
- 無

### Fixed
- 無

### Note
- 遊戲是由手把輸入，鍵盤滑鼠可能無法使用，執行時滑鼠不見是正常的，按ESC可以使滑鼠出現。

## - 2026-11-19(By 張晨煥)
### Added
- 加入素材(未完成)
- 加入貢獻指南(完成)
- 加入開發日誌(完成)

### Changed
無

### Fixed
無

### Note
無
