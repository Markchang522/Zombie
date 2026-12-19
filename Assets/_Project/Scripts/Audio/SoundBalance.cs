using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 音量平衡：遊戲場景載入時，把玩家的槍聲（含換彈匣）和腳步聲調小。
/// 會自動執行，不用掛在物件上。要改大小就改下面兩個數字（1 = 原本的音量）。
/// </summary>
public static class SoundBalance
{
    /// <summary>槍聲音量倍數（1 = 原本大小）</summary>
    public const float GunVolume = 0.5f;
    /// <summary>腳步聲音量倍數（1 = 原本大小）</summary>
    public const float FootstepVolume = 0.25f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Apply();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { Apply(); }

    static void Apply()
    {
        // 換武器的槍可能是關著的，所以連關著的一起找
        foreach (ShootingController gun in Object.FindObjectsByType<ShootingController>(FindObjectsInactive.Include))
        {
            AudioSource a = gun.soundAudioSource;
            if (a != null && !Tagged(a)) a.volume *= GunVolume;
        }
        foreach (PlayerController pc in Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include))
        {
            foreach (AudioSource a in new[] { pc.leftFootAudioSource, pc.rightFootAudioSource })
                if (a != null && !Tagged(a)) a.volume *= FootstepVolume;
        }
    }

    // 同一個 AudioSource 只調一次（兩把槍共用同一個喇叭時不會被調兩次）
    static readonly System.Collections.Generic.HashSet<AudioSource> done = new System.Collections.Generic.HashSet<AudioSource>();
    static bool Tagged(AudioSource a)
    {
        done.RemoveWhere(x => x == null); // 換場景後舊的會變成 null
        return !done.Add(a);
    }
}
