# Changelog (開發日誌)

本專案的所有重要變更都會記錄在此檔案中。

## - 2026-11-D(by複製格式用)
### Added
- 新增的功能(完成 or 未完成)

### Changed
- 更改的內容(完成 or 未完成)

### Fixed
- 修復的 Bug (完成 or 未完成)

### Note
- 無

> 下一篇開發日誌放這↓
> ## - 2026-11-30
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
## - 2026-11-27(by張晨煥)
### Added
- 新增的功能(完成 or 未完成)

### Changed
- Contributing**本地更新了但還沒pull最新版本做法**

### Fixed
- 無

### Note
- 看一下，真的很重要

> ## - 2026-11-30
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
- 生成殭屍並按照規畫好的路線(未完成)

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
