using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.VFX;

namespace Match3
{
    /// <summary>
    /// The GameManager is the interface between all the system in the game. It is either instantiated by the Loading scene
    /// which is the first at the start of the game, or Loaded from the Resource Folder dynamically at first access in editor
    /// so we can press play from any point of the game without having to add it to every scene and test if it already exist
    /// </summary>
    [DefaultExecutionOrder(-9999)]
    public class GameManager : MonoBehaviour
    {
        //This is set to true when the manager is deleted. This is useful as the manager can be deleted before other
        //objects 
        private static bool s_IsShuttingDown = false;
        
        public static GameManager Instance
        {
            get
            {
                
                // In Editor, the instance can be crated on the fly so we can play any scene without setup to do.
                // In a build, the first scene will Init all that so we are sure there will already be an instance.
#if UNITY_EDITOR
                if (s_Instance == null && !s_IsShuttingDown)
                {
                    var newInstance = Instantiate(Resources.Load<GameManager>("GameManager"));
                    newInstance.Awake();
                }
#endif
                return s_Instance;
            }

            private set => s_Instance = value;
        }

        public static bool IsShuttingDown()
        {
            return s_IsShuttingDown;
        }

        [Serializable]
        public class SoundData
        {
            public float MainVolume = 1.0f;
            public float MusicVolume = 1.0f;
            public float SFXVolume = 1.0f;
        }

        [System.Serializable]
        public class BonusItemEntry
        {
            public int Amount;
            public BonusItem Item;
        }

        [System.Serializable]
        public class Character
        {
            public string Name;
            public int MaxHP;
            public int CurrentHP;
            public int Attack;
            public int Defense;
            public Sprite Portrait;

            public void TakeDamage(int dmg)
            {
                CurrentHP -= Mathf.Max(dmg, 0);
                if (CurrentHP <= 0)
                {
                    CurrentHP = 0;
                }

                GameManager.Instance.UpdateHealthBar();
            }

            private void Die()
            {
                Debug.Log($"{Name} is defeated!");
            }
        }

        private int EnemyIndex = 0;

        [System.Serializable]
        public class AttackEntry
        {
            public int GemType;
            public int Count;
            public Vector3 Position;
        }

        private Queue<AttackEntry> attackQueue = new();
        private bool isAttacking = false;

        private static GameManager s_Instance;

        public Board Board;
        public Character Player;
        public Character[] Enemy;
        public Slider PlayerHealthBar;
        public Slider EnemyHealthBar;
        public GameObject EnemyGameObject;
        public GameObject PlayerGameObject;
        public Image[] EnemyHealthBarImage;
        public TextMeshProUGUI EnemyNameText;
        public TextMeshProUGUI EnemyHealthText;
        public InputAction ClickAction;
        public InputAction ClickPosition;
        public GameSettings Settings;

        // 修改 Coins 屬性以使用持久化數據
        public int Coins 
        { 
            get => PersistentUpgrades.Data.Coins;
            private set 
            { 
                PersistentUpgrades.Data.Coins = value;
                PersistentUpgrades.SaveData();
            }
        }

        public SoundData Volumes => m_SoundData;

        public List<BonusItemEntry> BonusItems = new();

        public VFXPoolSystem PoolSystem { get; private set; } = new();

        //we use two sources so we can crossfade
        private AudioSource MusicSourceActive;
        private AudioSource MusicSourceBackground;
        private Queue<AudioSource> m_SFXSourceQueue = new();

        private GameObject m_BonusModePrefab;
    
        private VisualEffect m_WinEffect;
        private VisualEffect m_LoseEffect;

        // 玩家和敵人攻擊特效
        private GameObject m_PlayerAttackEffect;
        private GameObject m_EnemyAttackEffect;
        
        private SoundData m_SoundData = new();

        private bool shopDebugger = false;

        private void Awake()
        {
            if (s_Instance == this)
            {
                return;
            }

            if (s_Instance == null)
            {
                s_Instance = this;
                DontDestroyOnLoad(gameObject);
                
                // 初始化升級數據
                PersistentUpgrades.LoadData();

                PersistentUpgrades.ResetAllUpgrades();

                Application.targetFrameRate = 60;
            
                ClickAction.Enable();
                ClickPosition.Enable();

                MusicSourceActive = Instantiate(Settings.SoundSettings.MusicSourcePrefab, transform);
                MusicSourceBackground = Instantiate(Settings.SoundSettings.MusicSourcePrefab, transform);

                MusicSourceActive.volume = 1.0f;
                MusicSourceBackground.volume = 0.0f;

                for (int i = 0; i < 16; ++i)
                {
                    var sourceInst = Instantiate(Settings.SoundSettings.SFXSourcePrefab, transform);
                    m_SFXSourceQueue.Enqueue(sourceInst);
                }

                if (Settings.VisualSettings.BonusModePrefab != null)
                {
                    m_BonusModePrefab = Instantiate(Settings.VisualSettings.BonusModePrefab);
                    m_BonusModePrefab.SetActive(false);
                }

                m_WinEffect = Instantiate(Settings.VisualSettings.WinEffect, transform);
                m_LoseEffect = Instantiate(Settings.VisualSettings.LoseEffect, transform);

                // 初始化攻擊特效
                if (Settings.VisualSettings.PlayerAttackEffect != null)
                {
                    m_PlayerAttackEffect = Instantiate(Settings.VisualSettings.PlayerAttackEffect, transform);
                    m_PlayerAttackEffect.SetActive(false);
                }

                if (Settings.VisualSettings.EnemyAttackEffect != null)
                {
                    m_EnemyAttackEffect = Instantiate(Settings.VisualSettings.EnemyAttackEffect, transform);
                    m_EnemyAttackEffect.SetActive(false);
                }

                LoadSoundData();
            }
        }

        private void OnDestroy()
        {
            if (s_Instance == this) s_IsShuttingDown = true;
        }

        void GetReferences()
        {
            Board = FindFirstObjectByType<Board>();

            EnemyGameObject = GameObject.Find("Enemy");
            PlayerGameObject = GameObject.Find("Player");

            PlayerHealthBar = GameObject.Find("PlayerHealthBar").GetComponent<Slider>();
            EnemyHealthBar = GameObject.Find("EnemyHealthBar").GetComponent<Slider>();

            EnemyHealthBarImage = new Image[2];
            EnemyHealthBarImage[0] = EnemyHealthBar.gameObject.transform.Find("Health").GetComponent<Image>();
            EnemyHealthBarImage[1] = EnemyHealthBar.gameObject.transform.Find("HealthBar").GetComponent<Image>();

            EnemyNameText = GameObject.Find("EnemyNameText").GetComponent<TextMeshProUGUI>();
            EnemyHealthText = GameObject.Find("EnemyHealthText").GetComponent<TextMeshProUGUI>();

            GameObject PlayerData = FindFirstObjectByType<PlayerData>().gameObject;
            Player = new Character()
            {
                Name = PlayerData.GetComponent<PlayerData>().Player.Name,
                MaxHP = PlayerData.GetComponent<PlayerData>().Player.MaxHP + PersistentUpgrades.GetMaxHealthBonus(), // 應用血量加成
                CurrentHP = PlayerData.GetComponent<PlayerData>().Player.MaxHP + PersistentUpgrades.GetMaxHealthBonus(), // 應用血量加成
                Attack = PlayerData.GetComponent<PlayerData>().Player.Attack, // 基礎攻擊力，傷害加成在計算時應用
                Defense = PlayerData.GetComponent<PlayerData>().Player.Defense,
                Portrait = PlayerData.GetComponent<PlayerData>().Player.Portrait,
            };

            GameObject EnemyData = FindFirstObjectByType<EnemyData>().gameObject;
            Enemy = new Character[EnemyData.GetComponent<EnemyData>().Enemies.Length];
            for (int i = 0; i < Enemy.Length; i++)
            {
                Enemy[i] = new Character()
                {
                    Name = EnemyData.GetComponent<EnemyData>().Enemies[i].Name,
                    MaxHP = EnemyData.GetComponent<EnemyData>().Enemies[i].MaxHP,
                    CurrentHP = EnemyData.GetComponent<EnemyData>().Enemies[i].MaxHP,
                    Attack = EnemyData.GetComponent<EnemyData>().Enemies[i].Attack,
                    Defense = EnemyData.GetComponent<EnemyData>().Enemies[i].Defense,
                    Portrait = EnemyData.GetComponent<EnemyData>().Enemies[i].Portrait,
                };
            }
        }

        /// <summary>
        /// Called by the LevelData when it awake, notify the GameManager we started a new level.
        /// </summary>
        public void StartLevel()
        {
            GetReferences();
            UIHandler.Instance.Display(true);

            m_WinEffect.gameObject.SetActive(false);
            m_LoseEffect.gameObject.SetActive(false);
            
            LevelData.Instance.OnAllGoalFinished += () =>
            {
                Instance.Board.ToggleInput(false);
                Instance.Board.TriggerFinalStretch();
            };

            LevelData.Instance.OnNoMoveLeft += () =>
            {
                Instance.Board.ToggleInput(false);
                Instance.Board.TriggerFinalStretch();
            };

            if (LevelData.Instance.Music != null)
            {
                SwitchMusic(LevelData.Instance.Music);
                MusicSourceBackground.volume = LevelData.Instance.MusicVolume;
            }

            PoolSystem.AddNewInstance(Settings.VisualSettings.CoinVFX, 12);

            EnemyIndex = 0;

            if (Enemy != null && Enemy.Length > 0)
            {
                Debug.Log($"Starting level with enemy {EnemyIndex}: {Enemy[EnemyIndex].Name} (HP: {Enemy[EnemyIndex].CurrentHP}/{Enemy[EnemyIndex].MaxHP})");
            }

            InitNewEnemy();

            //we delay the board init to leave enough time for all the tile to init
            StartCoroutine(DelayedInit());

            StartCoroutine(FadeInEnemy());
        }

        IEnumerator DelayedInit()
        {
            yield return null;

            Board.Init();
            ComputeCamera();
        }

        IEnumerator FadeInEnemy()
        {
            // 確保輸入在整個淡入過程中都是禁用的
            Board.ToggleInput(false);

            // 新增：清除任何待處理的輸入狀態
            ClickAction.Reset();
            ClickPosition.Reset(); // 也要重置位置輸入

            yield return new WaitForSeconds(1.0f);

            EnablePlayerHealthBar();

            UpdateEnemy();
            UpdateHealthBar();

            yield return null;

            // Fade in the enemy and enemy health bar over 1 second
            float duration = 2.0f;
            float elapsed = 0.0f;

            Color[] originalColors = new Color[EnemyHealthBarImage.Length];
            for (int i = 0; i < EnemyHealthBarImage.Length; i++)
            {
                originalColors[i] = EnemyHealthBarImage[i].color;
                EnemyHealthBarImage[i].color = new Color(originalColors[i].r, originalColors[i].g, originalColors[i].b, 0);
            }

            SpriteRenderer enemySpriteRenderer = EnemyGameObject.GetComponent<SpriteRenderer>();
            Color originalEnemyColor = enemySpriteRenderer.color;
            enemySpriteRenderer.color = new Color(originalEnemyColor.r, originalEnemyColor.g, originalEnemyColor.b, 0);

            Color enemyHealthTextColor = EnemyHealthText.color;
            Color enemyNameTextColor = EnemyNameText.color;
            EnemyHealthText.color = new Color(enemyHealthTextColor.r, enemyHealthTextColor.g, enemyHealthTextColor.b, 0);
            EnemyNameText.color = new Color(enemyNameTextColor.r, enemyNameTextColor.g, enemyNameTextColor.b, 0);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float alpha = Mathf.Clamp01(elapsed / duration);
                for (int i = 0; i < EnemyHealthBarImage.Length; i++)
                {
                    EnemyHealthBarImage[i].color = new Color(originalColors[i].r, originalColors[i].g, originalColors[i].b, alpha);
                }
                enemySpriteRenderer.color = new Color(originalEnemyColor.r, originalEnemyColor.g, originalEnemyColor.b, alpha);
                EnemyHealthText.color = new Color(enemyHealthTextColor.r, enemyHealthTextColor.g, enemyHealthTextColor.b, alpha);
                EnemyNameText.color = new Color(enemyNameTextColor.r, enemyNameTextColor.g, enemyNameTextColor.b, alpha);
                yield return null;
            }

            // 新增：在重新啟用輸入前再次確保清除輸入狀態
            ClickAction.Reset();
            ClickPosition.Reset(); // 確保位置也被重置
            yield return new WaitForSeconds(0.1f);

            // 只有在敵人完全淡入後才啟用輸入
            Board.ToggleInput(true);
        }

        IEnumerator FadeOutEnemy()
        {
            Board.ToggleInput(false);
            yield return new WaitForSeconds(1.0f);
            // Fade out the enemy and enemy health bar over 1 second
            float duration = 1.0f;
            float elapsed = 0.0f;
            Color[] originalColors = new Color[EnemyHealthBarImage.Length];
            for (int i = 0; i < EnemyHealthBarImage.Length; i++)
            {
                originalColors[i] = EnemyHealthBarImage[i].color;
            }
            SpriteRenderer enemySpriteRenderer = EnemyGameObject.GetComponent<SpriteRenderer>();
            Color originalEnemyColor = enemySpriteRenderer.color;
            Color enemyHealthTextColor = EnemyHealthText.color;
            Color enemyNameTextColor = EnemyNameText.color;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float alpha = 1.0f - Mathf.Clamp01(elapsed / duration);
                for (int i = 0; i < EnemyHealthBarImage.Length; i++)
                {
                    EnemyHealthBarImage[i].color = new Color(originalColors[i].r, originalColors[i].g, originalColors[i].b, alpha);
                }
                enemySpriteRenderer.color = new Color(originalEnemyColor.r, originalEnemyColor.g, originalEnemyColor.b, alpha);
                EnemyHealthText.color = new Color(enemyHealthTextColor.r, enemyHealthTextColor.g, enemyHealthTextColor.b, alpha);
                EnemyNameText.color = new Color(enemyNameTextColor.r, enemyNameTextColor.g, enemyNameTextColor.b, alpha);
                yield return null;
            }
        }

        public void ComputeCamera()
        {
            GameObject background = LevelData.Instance.Background?.gameObject;

            //setup the camera so it look at the center of the play area, and change its ortho setting so it perfectly frame
            var bounds = Board.Bounds;
            Vector3 center = Board.Grid.CellToLocalInterpolated(bounds.center) + new Vector3(0.5f, 0.5f, 0.0f);
            center = Board.transform.TransformPoint(center);
            center.x = 0.5f;

            //we offset of 1 up as the top bar is thicker, so this center it better between the top & bottom bar
            Camera.main.transform.position = center + Vector3.back * 10.0f + Vector3.up * 0.75f;

            float halfSize = 0.0f;
            
            if (Screen.height > Screen.width)
            {
                float screenRatio = Screen.height / (float)Screen.width;
                halfSize = ((bounds.size.x + 1) * 0.5f + LevelData.Instance.BorderMargin) * screenRatio;
            }
            else
            {
                //On Wide screen, we fit vertically
                halfSize = (bounds.size.y + 3) * 0.5f + LevelData.Instance.BorderMargin;
            }

            halfSize += LevelData.Instance.BorderMargin;
        
            //Camera.main.orthographicSize = halfSize;
        }

        /// <summary>
        /// Called by the Main Menu when it open, notify the GameManager we are back in the menu so need to hide the Game UI.
        /// </summary>
        public void MainMenuOpened()
        {
            ResetLevelParameters();

            PoolSystem.Clean();
            m_WinEffect.gameObject.SetActive(false);
            m_LoseEffect.gameObject.SetActive(false);
            
            SwitchMusic(Instance.Settings.SoundSettings.MenuSound);
            MusicSourceBackground.volume = 1.0f;

            UIHandler.Instance.Display(false);
        }

        private void Update()
        {
            //In the editor or a development build, F12 can open a debug menu to add any gem anywhere, but in final build
            //we do not need to test for that.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Keyboard.current.f12Key.wasPressedThisFrame)
            {
                UIHandler.Instance.ToggleDebugMenu();
            }

            // if press z, show shop debugger
            if (Keyboard.current.zKey.wasPressedThisFrame)
            {
                shopDebugger = !shopDebugger;

                UIHandler.Instance.ShowShop(shopDebugger);
            }
#endif

            if (MusicSourceActive.volume < 1.0f)
            {
                MusicSourceActive.volume = Mathf.MoveTowards(MusicSourceActive.volume, 1.0f, Time.deltaTime * 0.5f);
                MusicSourceBackground.volume = Mathf.MoveTowards(MusicSourceBackground.volume, 0.0f, Time.deltaTime * 0.5f);
            }

            if (!isAttacking && attackQueue.Count > 0)
            {
                //ProcessAttackQueue();
            }
        }

        public void ChangeCoins(int amount)
        {
            Coins += amount;
            if (Coins < 0)
                Coins = 0;
        
            UIHandler.Instance.UpdateTopBarData();
        }

        public void UpdateVolumes()
        {
            Settings.SoundSettings.Mixer.SetFloat("MainVolume", Mathf.Log10(Mathf.Max(0.0001f, m_SoundData.MainVolume)) * 30.0f);
            Settings.SoundSettings.Mixer.SetFloat("SFXVolume", Mathf.Log10(Mathf.Max(0.0001f, m_SoundData.SFXVolume)) * 30.0f);
            Settings.SoundSettings.Mixer.SetFloat("MusicVolume", Mathf.Log10(Mathf.Max(0.0001f, m_SoundData.MusicVolume)) * 30.0f);
        }

        public void SaveSoundData()
        {
            System.IO.File.WriteAllText(Application.persistentDataPath + "/sounds.json", JsonUtility.ToJson(m_SoundData));
        }

        void LoadSoundData()
        {
            if (System.IO.File.Exists(Application.persistentDataPath + "/sounds.json"))
            {
                JsonUtility.FromJsonOverwrite(System.IO.File.ReadAllText(Application.persistentDataPath+"/sounds.json"), m_SoundData);
            }
            
            UpdateVolumes();
        }

        public void AddBonusItem(BonusItem item)
        {
            /*
            var existingItem = BonusItems.Find(entry => entry.Item == item);

            if (existingItem != null)
            {
                existingItem.Amount += 1;
            }
            else
            {
                BonusItems.Add(new BonusItemEntry()
                {
                    Amount = 1,
                    Item = item
                });
            }
            
            UIHandler.Instance.UpdateBottomBar();
            */
        }

        public void ActivateBonusItem(BonusItem item)
        {
            /*
            LevelData.Instance.DarkenBackground(item != null);
            m_BonusModePrefab?.SetActive(item != null);
            Board.ActivateBonusItem(item);
            */
        }

        public void UseBonusItem(BonusItem item, Vector3Int cell)
        {
            /*
            var existingItem = BonusItems.Find(entry => entry.Item == item);
            if(existingItem == null) return;
        
            existingItem.Item.Use(cell);
            existingItem.Amount -= 1;
            
            m_BonusModePrefab?.SetActive(false);
            UIHandler.Instance.UpdateBottomBar();
            UIHandler.Instance.DeselectBonusItem();
            */
        }

        public AudioSource PlaySFX(AudioClip clip)
        {
            var source = m_SFXSourceQueue.Dequeue();
            m_SFXSourceQueue.Enqueue(source);

            source.pitch = 1.0f;
            source.volume = 1.0f;
            source.clip = clip;
            source.Play();

            return source;
        }

        public void WinTriggered()
        {
            PlaySFX(Settings.SoundSettings.WinVoice);
            m_WinEffect.gameObject.SetActive(true);
        }

        public void LooseTriggered()
        {
            PlaySFX(Settings.SoundSettings.LooseVoice);
            m_LoseEffect.gameObject.SetActive(true);
        }

        void SwitchMusic(AudioClip music)
        {
            MusicSourceBackground.clip = music;
            MusicSourceBackground.Play();
            (MusicSourceActive, MusicSourceBackground) = (MusicSourceBackground, MusicSourceActive);
        }

        public void InitNewEnemy()
        {
            EnemyGameObject.GetComponent<SpriteRenderer>().sprite = Enemy[EnemyIndex].Portrait;
            EnemyHealthBar.maxValue = Enemy[EnemyIndex].MaxHP;
            EnemyHealthBar.value = Enemy[EnemyIndex].CurrentHP;
        }

        public void UpdateEnemy()
        {
            EnemyGameObject.GetComponent<SpriteRenderer>().sprite = Enemy[EnemyIndex].Portrait;
            EnemyNameText.text = Enemy[EnemyIndex].Name;

            UpdateLevelInfo();
        }

        public void UpdateHealthBar()
        {
            PlayerHealthBar.maxValue = Player.MaxHP;
            EnemyHealthBar.maxValue = Enemy[EnemyIndex].MaxHP;

            PlayerHealthBar.value = Player.CurrentHP;
            EnemyHealthBar.value = Enemy[EnemyIndex].CurrentHP;

            GameObject.Find("PlayerHealthText").GetComponent<TextMeshProUGUI>().text = $"{Player.CurrentHP} / {Player.MaxHP}";
            EnemyHealthText.text = $"{Enemy[EnemyIndex].CurrentHP} / {Enemy[EnemyIndex].MaxHP}";
        }

        public void QueueAttack(int gemType, int count, Vector3 position)
        {
            attackQueue.Enqueue(new AttackEntry() { GemType = gemType, Count = count, Position = position });
            Debug.Log($"Queued attack: GemType={gemType}, Count={count}");
        }

        public void ResolveMatch(int gemType, int count)
        {
            // 新的傷害計算邏輯：(基礎攻擊力 + 基礎傷害加成) * 消除的寶石數量
            int baseDamage = Player.Attack + PersistentUpgrades.GetBaseDamageBonus();
            int finalDamage = baseDamage * count;
            
            Debug.Log($"Damage calculation: ({Player.Attack} + {PersistentUpgrades.GetBaseDamageBonus()}) * {count} = {finalDamage}");

            Enemy[EnemyIndex].TakeDamage(finalDamage);

            //UIHandler.Instance.UpdateBattleHUD(Player, Enemy);
        }

        public void ProcessAttackQueue()
        {
            // 確保攻擊開始時立即禁用輸入
            Board.ToggleInput(false);
            StartCoroutine(processAttackQueue());
        }

        IEnumerator processAttackQueue()
        {
            isAttacking = true;
            
            // 確保在攻擊期間完全禁用輸入
            Board.ToggleInput(false);

            // 新增：清除輸入系統中的任何待處理狀態
            ClickAction.Reset();
            ClickPosition.Reset(); // 確保位置也被重置

            yield return new WaitForSeconds(1.0f);

            Debug.Log($"Processing attack queue with {attackQueue.Count} attacks.");

            while (attackQueue.Count > 0)
            {
                var attack = attackQueue.Dequeue();

                // 播放玩家攻擊特效，傳入寶石類型以同步顏色
                yield return StartCoroutine(PlayPlayerAttackEffect(attack.GemType));

                // 執行實際攻擊邏輯
                ResolveMatch(attack.GemType, attack.Count);

                // 讓一個數字消失
                UIHandler.Instance.PopDamageText();

                // 等待UI消失的時間
                yield return new WaitForSeconds(0.2f);
            }

            if (Enemy[EnemyIndex].CurrentHP <= 0)
            {
                yield return StartCoroutine(FadeOutEnemy());

                yield return new WaitForSeconds(1.0f);

                EnemyIndex += 1;
                if (EnemyIndex >= Enemy.Length)
                {
                    Board.ToggleInput(false);

                    if (LevelData.Instance != null && LevelData.Instance.CoinReward > 0)
                    {
                        ChangeCoins(LevelData.Instance.CoinReward);

                        // 播放金幣獲得特效和音效
                        if (Settings.VisualSettings.CoinVFX != null)
                        {
                            PoolSystem.PlayInstanceAt(Settings.VisualSettings.CoinVFX, EnemyGameObject.transform.position);
                        }

                        if (Settings.SoundSettings.CoinSound != null)
                        {
                            PlaySFX(Settings.SoundSettings.CoinSound);
                        }

                        // 顯示金幣動畫
                        UIHandler.Instance.AddCoin(EnemyGameObject.transform.position);

                        Debug.Log($"Level completed! Awarded {LevelData.Instance.CoinReward} coins.");
                    }

                    LevelData.Instance.OnAllGoalFinished?.Invoke();

                    Debug.Log("All enemies defeated! You win!");
                    yield break;
                }
                else
                {
                    Debug.Log($"Enemy defeated! Next enemy: {Enemy[EnemyIndex].Name}");
                    
                    // 重置步数但保持輸入禁用
                    LevelData.Instance.ResetMoves();
                    
                    // 等待敵人完全淡入後才啟用輸入
                    yield return StartCoroutine(FadeInEnemy());
                }
            }
            else
            {
                Debug.Log("Enemy attacks back!");

                yield return new WaitForSeconds(1.0f);

                yield return StartCoroutine(EnemyAttack());

                if (Player.CurrentHP <= 0)
                {
                    Board.ToggleInput(false);
                    LevelData.Instance.OnNoMoveLeft?.Invoke();
                    Debug.Log("Player defeated! Game Over!");
                    yield break;
                }
                
                // 攻擊完成後，等待一下再重置步數並啟用輸入
                yield return new WaitForSeconds(0.5f);
                LevelData.Instance.ResetMoves();

                // 新增：在重新啟用輸入前清除輸入狀態
                yield return new WaitForSeconds(0.2f);
                ClickAction.Reset();
                ClickPosition.Reset(); // 確保位置也被重置
                yield return new WaitForSeconds(0.3f);

                Board.ToggleInput(true);
            }

            isAttacking = false;
        }

        /// <summary>
        /// 播放玩家攻擊特效
        /// </summary>
        /// <param name="gemType">寶石類型，用於設定特效顏色</param>
        IEnumerator PlayPlayerAttackEffect(int gemType = -1)
        {
            if (m_PlayerAttackEffect != null && EnemyGameObject != null && PlayerGameObject != null)
            {
                // 播放攻擊音效
                if (Settings.SoundSettings.PlayerAttackSound != null)
                {
                    PlaySFX(Settings.SoundSettings.PlayerAttackSound);
                }

                // 計算起點和終點
                Vector3 startPos = PlayerGameObject.transform.position;
                Vector3 endPos = EnemyGameObject.transform.position;
                
                // 設置光球起始位置
                m_PlayerAttackEffect.transform.position = startPos;
                
                var particleSystem = m_PlayerAttackEffect.GetComponent<ParticleSystem>();
                if (particleSystem != null)
                {
                    // 設定 Sorting Layer
                    var renderer = particleSystem.GetComponent<ParticleSystemRenderer>();
                    if (renderer != null)
                    {
                        renderer.sortingLayerName = "Effect";
                        renderer.sortingOrder = 1000;
                    }
                    
                    // 設定粒子顏色與傷害數字顏色一致
                    if (gemType >= 0)
                    {
                        var main = particleSystem.main;
                        main.startColor = GetGemColor(gemType);
                    }
                }

                m_PlayerAttackEffect.SetActive(true);
                particleSystem?.Play();

                // 光球飛行動畫，時間與UI動畫同步
                yield return StartCoroutine(MoveLightBall(m_PlayerAttackEffect, startPos, endPos, 0.2f)); // 與UI消失時間同步

                m_PlayerAttackEffect.SetActive(false);
            }
            else
            {
                yield return null;
            }
        }

        /// <summary>
        /// 播放敵人攻擊特效
        /// </summary>
        IEnumerator PlayEnemyAttackEffect()
        {
            if (m_EnemyAttackEffect != null && PlayerGameObject != null && EnemyGameObject != null)
            {
                // 播放攻擊音效
                if (Settings.SoundSettings.EnemyAttackSound != null)
                {
                    PlaySFX(Settings.SoundSettings.EnemyAttackSound);
                }

                // 計算起點和終點
                Vector3 startPos = EnemyGameObject.transform.position;
                Vector3 endPos = PlayerGameObject.transform.position;
                
                // 設置光球起始位置
                m_EnemyAttackEffect.transform.position = startPos;
                
                var particleSystem = m_EnemyAttackEffect.GetComponent<ParticleSystem>();
                if (particleSystem != null)
                {
                    var renderer = particleSystem.GetComponent<ParticleSystemRenderer>();
                    if (renderer != null)
                    {
                        renderer.sortingLayerName = "Effect";
                        renderer.sortingOrder = 1000;
                    }
                    
                    // 敵人攻擊使用紅色
                    var main = particleSystem.main;
                    main.startColor = Color.red;
                }

                m_EnemyAttackEffect.SetActive(true);
                particleSystem?.Play();

                // 光球飛行動畫
                yield return StartCoroutine(MoveLightBall(m_EnemyAttackEffect, startPos, endPos, 0.6f));

                m_EnemyAttackEffect.SetActive(false);
            }
            else
            {
                yield return null;
            }
        }

        /// <summary>
        /// 光球飛行動畫
        /// </summary>
        /// <param name="lightBall">光球特效物件</param>
        /// <param name="startPos">起始位置</param>
        /// <param name="endPos">目標位置</param>
        /// <param name="duration">飛行時間</param>
        IEnumerator MoveLightBall(GameObject lightBall, Vector3 startPos, Vector3 endPos, float duration)
        {
            float elapsed = 0f;
            
            // 添加一些弧度讓軌跡更有趣
            Vector3 midPoint = Vector3.Lerp(startPos, endPos, 0.5f);
            midPoint += Vector3.up * 1.0f; // 向上偏移創造弧形軌跡
            
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                
                // 使用貝茲曲線創造弧形飛行軌跡
                Vector3 currentPos = CalculateBezierPoint(t, startPos, midPoint, endPos);
                lightBall.transform.position = currentPos;
                
                // 讓光球面向飛行方向
                if (t < 0.95f) // 避免在終點附近出現旋轉抖動
                {
                    Vector3 nextPos = CalculateBezierPoint(t + 0.01f, startPos, midPoint, endPos);
                    Vector3 direction = (nextPos - currentPos).normalized;
                    if (direction != Vector3.zero)
                    {
                        lightBall.transform.rotation = Quaternion.LookRotation(direction);
                    }
                }
                
                yield return null;
            }
            
            // 確保到達終點
            lightBall.transform.position = endPos;
            
            // 播放撞擊特效（可選）
            yield return new WaitForSeconds(0.2f);
        }

        /// <summary>
        /// 計算貝茲曲線上的點
        /// </summary>
        Vector3 CalculateBezierPoint(float t, Vector3 p0, Vector3 p1, Vector3 p2)
        {
            float u = 1 - t;
            float tt = t * t;
            float uu = u * u;
            
            Vector3 point = uu * p0; // (1-t)^2 * P0
            point += 2 * u * t * p1; // 2(1-t)t * P1
            point += tt * p2; // t^2 * P2
            
            return point;
        }

        public int GetEnemyIndex()
        {
            return EnemyIndex;
        }

        public bool GetIsAttacking()
        {
            return isAttacking;
        }

        public void SetIsAttacking(bool value)
        {
            isAttacking = value;
        }

        public void EnablePlayerHealthBar()
        {
            foreach (var child in PlayerHealthBar.gameObject.transform)
            {
                if (child is Transform t)
                    t.gameObject.SetActive(true);
            }
        }

        public void DisablePlayerHealthBar()
        {
            foreach (var child in PlayerHealthBar.gameObject.transform)
            {
                if (child is Transform t)
                    t.gameObject.SetActive(false);
            }
        }

        public void UpdateLevelInfo()
        {
            String LevelInfo = $"{EnemyIndex + 1} / {Enemy.Length}";
            LevelData.Instance.LevelInfo = LevelData.Instance.LevelName + "   " + LevelInfo;
            UIHandler.Instance.UpdateLevelName();
        }

        IEnumerator EnemyAttack()
        {
            // 播放敵人攻擊特效
            yield return StartCoroutine(PlayEnemyAttackEffect());

            Player.TakeDamage(Enemy[EnemyIndex].Attack);

            yield return null;
        }

        /// <summary>
        /// 根據寶石類型獲取對應顏色
        /// </summary>
        Color GetGemColor(int gemType)
        {
            switch (gemType)
            {
                case 0: return Color.blue;
                case 1: return Color.yellow;
                case 2: return Color.white;
                case 3: return new Color(0.5f, 0f, 0.5f); // 紫色
                case 4: return Color.green;
                case 5: return Color.red;
                default: return Color.white;
            }
        }

        // 新增：支持 pitch 和 volume 的重載方法
        public AudioSource PlaySFX(AudioClip clip, float pitch = 1.0f, float volume = 1.0f)
        {
            var source = m_SFXSourceQueue.Dequeue();
            m_SFXSourceQueue.Enqueue(source);

            source.clip = clip;
            source.pitch = pitch;
            source.volume = volume;
            source.Play();

            return source;
        }

        /// <summary>
        /// 重置關卡相關的所有參數，在離開關卡時呼叫
        /// </summary>
        public void ResetLevelParameters()
        {
            Debug.Log("Resetting level parameters...");

            // 重置攻擊系統
            isAttacking = false;
            attackQueue.Clear();

            // 重置敵人索引
            EnemyIndex = 0;

            // 清空傷害UI
            UIHandler.Instance?.ClearDamageUI();

            // 停止所有進行中的協程（如果有的話）
            StopAllCoroutines();

            Debug.Log("Level parameters reset complete.");
        }
    }
}