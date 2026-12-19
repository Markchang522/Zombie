============================================================
《毀滅倒數》Unity 殭屍塔防 音效與音樂資產包 (ZombieTD_Audio)
============================================================
格式：44.1kHz / 16-bit PCM WAV（Unity 原生支援，可直接拖進 Assets/Audio/）
聲道規範：
  - 01_Zombie / 02_Turret / 03_Player / 04_Base(警報)：單聲道 (Mono)，方便在 Unity 設為 3D Spatial Blend 做出距離感。
  - 04_Base(爆炸) / 05_UI_Shop / 06_GameFlow / 07_Music：立體聲 (Stereo)，適合 2D 全域播放。

檔案命名對照表：
------------------------------------------------------------
[01_Zombie/SFX_Zombie_Groan_01.wav] (1.35s | Mono | 循環: 否)
  用途：殭屍呻吟（低沉版，隨機輪播用）
[01_Zombie/SFX_Zombie_Groan_02.wav] (1.15s | Mono | 循環: 否)
  用途：殭屍呻吟（沙啞版，隨機輪播用）
[01_Zombie/SFX_Zombie_Attack.wav] (0.58s | Mono | 循環: 否)
  用途：殭屍近戰嘶吼＋揮擊攻擊
[01_Zombie/SFX_Zombie_Hurt.wav] (0.42s | Mono | 循環: 否)
  用途：殭屍中彈／受傷受擊聲
[01_Zombie/SFX_Zombie_Death.wav] (1.15s | Mono | 循環: 否)
  用途：殭屍死亡哀嚎＋倒地悶響
[01_Zombie/SFX_Zombie_ThrowRock.wav] (0.45s | Mono | 循環: 否)
  用途：遠程殭屍（波波）丟出石頭破風聲
[01_Zombie/SFX_Rock_Break.wav] (0.75s | Mono | 循環: 否)
  用途：石頭撞擊碎裂＋碎石滾落聲
[01_Zombie/SFX_Zombie_Bomber_Fuse_Loop.wav] (2.00s | Mono | 循環: 是（Loop）)
  用途：自爆殭屍引信燃燒嘶嘶聲（可無縫循環）
[01_Zombie/SFX_Zombie_Bomber_Beep.wav] (0.24s | Mono | 循環: 否)
  用途：自爆殭屍倒數警示嗶嗶聲（可隨倒數加快播放頻率）
[01_Zombie/SFX_Zombie_Bomber_Explode.wav] (1.65s | Mono | 循環: 否)
  用途：自爆殭屍引爆爆炸聲（附贈搭配用）
[02_Turret/SFX_Turret_01_MachineGun_Fire.wav] (0.22s | Mono | 循環: 否)
  用途：砲台1：重機槍塔單發射擊聲
[02_Turret/SFX_Turret_02_Flamethrower_Loop.wav] (2.40s | Mono | 循環: 是（Loop）)
  用途：砲台2：噴火塔持續噴火聲（可無縫循環）
[02_Turret/SFX_Turret_03_Grenade_Fire.wav] (0.52s | Mono | 循環: 否)
  用途：砲台3：榴彈砲塔發射聲
[02_Turret/SFX_Turret_03_Grenade_Explode.wav] (1.35s | Mono | 循環: 否)
  用途：砲台3：榴彈砲彈落地爆炸聲
[02_Turret/SFX_Turret_04_Cannon_Fire.wav] (0.95s | Mono | 循環: 否)
  用途：砲台4：重型加農砲／高能砲塔射擊聲
[02_Turret/SFX_Turret_Build.wav] (0.78s | Mono | 循環: 否)
  用途：建造／部署砲台機械組裝鎖定聲
[03_Player/SFX_Player_Hurt.wav] (0.46s | Mono | 循環: 否)
  用途：玩家受傷受擊聲
[03_Player/SFX_Player_Death.wav] (1.60s | Mono | 循環: 否)
  用途：玩家死亡倒地＋耳鳴聲
[03_Player/SFX_Weapon_DryFire.wav] (0.14s | Mono | 循環: 否)
  用途：槍枝沒子彈空膛「喀噠」聲
[04_Base/SFX_Base_Alarm_Loop.wav] (2.00s | Mono | 循環: 是（Loop）)
  用途：基地受襲／低血量軍事警報聲（可無縫循環）
[04_Base/SFX_Base_Explosion.wav] (2.80s | Stereo | 循環: 否)
  用途：基地血量歸零大型連環爆炸聲
[05_UI_Shop/SFX_Shop_Buy.wav] (0.55s | Stereo | 循環: 否)
  用途：商店購買成功確認聲
[05_UI_Shop/SFX_Shop_NotEnoughMoney.wav] (0.42s | Stereo | 循環: 否)
  用途：金幣不足錯誤提示雙音
[05_UI_Shop/SFX_Money_Collect.wav] (0.38s | Stereo | 循環: 否)
  用途：擊殺殭屍獲得金幣入帳聲
[05_UI_Shop/SFX_UI_MenuOpen.wav] (0.28s | Stereo | 循環: 否)
  用途：選單／商店介面開啟聲
[05_UI_Shop/SFX_UI_MenuClose.wav] (0.24s | Stereo | 循環: 否)
  用途：選單／商店介面關閉聲
[05_UI_Shop/SFX_UI_Navigate.wav] (0.09s | Stereo | 循環: 否)
  用途：選單項目移動／切換游標聲
[05_UI_Shop/SFX_UI_TutorialStep.wav] (0.48s | Stereo | 循環: 否)
  用途：教學步驟切換提示音
[06_GameFlow/SFX_Stage_Start.wav] (2.60s | Stereo | 循環: 否)
  用途：關卡／波次開始戰鼓號角聲
[06_GameFlow/SFX_Stage_Clear.wav] (2.40s | Stereo | 循環: 否)
  用途：單一關卡過關勝利短樂
[06_GameFlow/SFX_Game_Victory.wav] (4.60s | Stereo | 循環: 否)
  用途：全破／成功撤離史詩勝利音樂
[06_GameFlow/SFX_Game_Over.wav] (3.60s | Stereo | 循環: 否)
  用途：Game Over 末日失敗悲壯音樂
[07_Music/BGM_Main_Apocalypse_Loop.wav] (20.00s | Stereo | 循環: 是（Loop）)
  用途：一般關卡末日暗黑背景音樂（96 BPM 無縫循環）
[07_Music/BGM_Boss_Battle_Loop.wav] (13.71s | Stereo | 循環: 是（Loop）)
  用途：最終 Boss 戰高張力重拍音樂（140 BPM 無縫循環）
