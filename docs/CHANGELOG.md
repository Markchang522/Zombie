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
