using UnityEngine;

/// <summary>
/// 全遊戲的音效設定檔：所有音效集中在這一個檔案指定
/// （Assets/_Project/Resources/GameSounds.asset，點兩下就能在 Inspector 拖音效進去）。
/// 欄位留空就不播。砲台、自爆殭屍等自己有音效欄位的元件，自己的欄位有指定時優先用自己的。
/// </summary>
[CreateAssetMenu(fileName = "GameSounds", menuName = "Zombie/Game Sounds")]
public class GameSounds : ScriptableObject
{
    [Header("Volume（音量）")]
    [Range(0f, 1f)] public float sfxVolume = 1f;
    [Range(0f, 1f)] public float uiVolume = 0.8f;
    [Range(0f, 1f)] public float musicVolume = 0.5f;
    [Tooltip("3D 音效在這個距離內都是最大聲（世界比例很大，所以預設比較大）")]
    public float minDistance = 20f;
    [Tooltip("3D 音效超過這個距離就聽不到")]
    public float maxDistance = 400f;

    [Header("Music（背景音樂，會循環播放）")]
    public AudioClip musicNormal;
    [Tooltip("Boss（Mapu）出場時換這首")]
    public AudioClip musicBoss;

    [Header("Game Flow（遊戲流程）")]
    public AudioClip levelStart;
    public AudioClip levelClear;
    [Tooltip("全部關卡打完")]
    public AudioClip victory;
    [Tooltip("Game Over 畫面出現時")]
    public AudioClip gameOver;
    [Tooltip("教學每完成一步")]
    public AudioClip tutorialStep;

    [Header("UI")]
    [Tooltip("選單裡移動選項")]
    public AudioClip uiMove;
    [Tooltip("打開商店或砲台選單")]
    public AudioClip uiOpen;
    [Tooltip("關閉商店或砲台選單")]
    public AudioClip uiClose;
    [Tooltip("在商店買東西成功")]
    public AudioClip uiBuy;
    [Tooltip("錢不夠、買不了")]
    public AudioClip uiDenied;
    [Tooltip("擊倒殭屍拿到錢")]
    public AudioClip coin;

    [Header("Player（玩家）")]
    public AudioClip playerHurt;
    public AudioClip playerDeath;
    [Tooltip("沒有子彈也沒有備用彈夾時扣板機")]
    public AudioClip emptyAmmo;

    [Header("Base（基地）")]
    [Tooltip("基地被攻擊的警報（同一段時間只響一次）")]
    public AudioClip baseAlert;
    [Tooltip("基地警報最短間隔（秒）")]
    public float baseAlertCooldown = 6f;
    [Tooltip("基地被破壞時的連環小爆炸")]
    public AudioClip baseChainExplosion;
    [Tooltip("基地被破壞時最後的大爆炸")]
    public AudioClip baseExplosion;

    [Header("Zombies（殭屍，陣列會隨機挑一個播）")]
    [Tooltip("平常隨機發出的呻吟、低吼")]
    public AudioClip[] zombieGroans;
    [Tooltip("每隻殭屍大約多久吼一次（秒，隨機範圍）")]
    public Vector2 groanInterval = new Vector2(6f, 15f);
    public AudioClip[] zombieAttack;
    public AudioClip[] zombieHurt;
    public AudioClip[] zombieDeath;

    [Header("Rock Zombie（丟石頭殭屍）")]
    public AudioClip rockThrow;
    public AudioClip rockImpact;

    [Header("Exploder Zombie（自爆殭屍，Prefab 自己有指定時優先用 Prefab 的）")]
    public AudioClip exploderFuse;
    public AudioClip exploderBeep;

    [Header("Turrets（砲台，Prefab 自己有指定時優先用 Prefab 的）")]
    public AudioClip turretBuild;
    public AudioClip turretMachineGun;
    [Tooltip("火焰噴射（會循環播放）")]
    public AudioClip turretFlame;
    public AudioClip turretMortarFire;
    public AudioClip mortarExplosion;
}
