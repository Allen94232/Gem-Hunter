using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.VFX;

namespace Match3
{
    /// <summary>
    /// Contains all the settings for the game so they can be found in a single place. This is stored on the GameManager
    /// in the Resource folder if you need to edit it.
    /// </summary>
    [System.Serializable]
    public class GameSettings
    {
        public float InactivityBeforeHint = 2.0f;
    
        public VisualSetting VisualSettings;
        public BonusSetting BonusSettings;
        public ShopSetting ShopSettings;
        public SoundSetting SoundSettings;
    }

    /// <summary>
    /// Visual Settings are all the parameters used in the Visual effect of the game like fall speed, bounce curve and vfx
    /// </summary>
    [System.Serializable]
    public class VisualSetting
    {
        public float FallSpeed = 10.0f;
        public AnimationCurve FallAccelerationCurve;
        public AnimationCurve BounceCurve;
        public AnimationCurve SquishCurve;

        public AnimationCurve MatchFlyCurve;
        public AnimationCurve CoinFlyCurve;

        public GameObject BonusModePrefab;
        
        public GameObject HintPrefab;

        public VisualEffect CoinVFX;

        public VisualEffect WinEffect;
        public VisualEffect LoseEffect;

        public GameObject PlayerAttackEffect;
        public GameObject EnemyAttackEffect;
    }

    /// <summary>
    /// Setting related to bonus gem, list all the existing bonus gems. 
    /// </summary>
    [System.Serializable]
    public class BonusSetting
    {
        public BonusGem[] Bonuses;
    }

    /// <summary>
    /// Settings related to the Shop, list all ShopItems.
    /// </summary>
    [System.Serializable]
    public class ShopSetting
    {
        public abstract class ShopItem : ScriptableObject
        { 
            public Sprite ItemSprite;
            
            // 改為虛擬屬性，讓子類可以覆寫
            public virtual string ItemName { get; set; } = "Unknown Item";
            public virtual int Price { get; set; } = 0;

            public virtual bool CanBeBought()
            {
                return PersistentUpgrades.Data.Coins >= Price; 
            }
        
            public abstract void Buy();
        }

        public ShopItem[] Items;
    }

    [System.Serializable]
    public class SoundSetting
    {
        public AudioMixer Mixer;
        
        public AudioSource SFXSourcePrefab;
        public AudioSource MusicSourcePrefab;

        public AudioClip MenuSound;
        
        public AudioClip SwipSound;
        public AudioClip FallSound;
        public AudioClip CoinSound;

        public AudioClip WinVoice;
        public AudioClip LooseVoice;

        public AudioClip WinSound;
        public AudioClip LooseSound;

        public AudioClip PlayerAttackSound;
        public AudioClip EnemyAttackSound;

        // 新增消除寶石音效
        public AudioClip MatchSound;

        [Header("Match Sound Settings")]
        [Range(0.5f, 2.0f)]
        public float MatchSoundBasePitch = 1.0f;

        [Range(0.0f, 1.0f)]
        public float MatchSoundBaseVolume = 0.8f;

        [Range(0.0f, 0.5f)]
        public float MatchSoundPitchVariation = 0.1f;

        [Range(0.0f, 0.2f)]
        public float MatchSoundVolumeVariation = 0.05f;

        // **新增：攻擊輪次音效調整**
        [Header("Attack Round Sound Settings")]
        [Range(0.0f, 0.3f)]
        public float AttackRoundPitchIncrement = 0.1f;  // 每組消除增加的 pitch

        [Range(1.5f, 3.0f)]
        public float AttackRoundMaxPitch = 2.0f;        // 最大 pitch 限制

        [Range(0.0f, 0.2f)]
        public float AttackRoundVolumeIncrement = 0.05f; // 每組消除增加的 volume
    }
}