using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
#if UNITY_EDITOR
using UnityEditor;
#endif


namespace Match3
{
    [DefaultExecutionOrder(-9000)]
    public class UIHandler : MonoBehaviour
    {
        class UIAnimationEntry
        {
            public VisualElement UIElement;
            public Vector3 WorldPosition;
            public Vector3 StartPosition;
            public Vector3 StartToEnd;
            public float Time;

            public AnimationCurve Curve;

            public bool HoldAtEnd = false; //if true, the element will not be removed when the animation end, but will stay at the end position

            //this is played when the animation reach its end position;
            public AudioClip EndClip;
        }

        class ShopEntry
        {
            public Button BuyButton;
            public ShopSetting.ShopItem LinkedItem;
            public Label ItemNameLabel;  // 新增：保存商品名稱標籤的引用
            public Label ItemPriceLabel; // 新增：保存商品價格標籤的引用

            public void UpdateButtonState()
            {
                if (BuyButton == null || LinkedItem == null) return;
                BuyButton.SetEnabled(LinkedItem.CanBeBought());
            }

            // 新增：更新顯示內容
            public void UpdateDisplay()
            {
                if (LinkedItem == null) return;
                
                if (ItemNameLabel != null)
                {
                    ItemNameLabel.text = LinkedItem.ItemName;
                }
                
                if (ItemPriceLabel != null)
                {
                    ItemPriceLabel.text = LinkedItem.Price.ToString();
                }
            }
        }

        public enum CharacterAnimation
        {
            Match,
            Win,
            LowMove,
            Lose
        }
    
        public static UIHandler Instance { get; protected set; }
    
        public VisualTreeAsset GemGoalTemplate;
        public Camera PortraitCameraPrefab;

        public Sprite CoinSprite;

        private int damageUIStartX = 100; // 用來控制依序顯示的位置
        private int damageUIStartY = 2200; // 用來控制依序顯示的位置
        private int damageUIOffsetX = 120; // 用來控制依序顯示的位置
        private Vector3 damageUIStartPos = new Vector3(Screen.width / 2, 200, 0); // UI 起始位置

        public VisualTreeAsset ShopItemEntryTemplate;
        public VisualTreeAsset BonusItemTemplate;
    
        private UIDocument m_Document;

        private VisualElement m_CoverElement;
        private Action m_FadeCallback;

        private VisualElement m_GemGoalContent;
        private Label m_MoveCounter;
        private Label m_LevelName;

        private VisualElement m_BottomBarRoot;

        private VisualElement m_SelectedBonusItem;

        private VisualElement m_EndTitleContent;
        private VisualElement m_WinTitle;
        private VisualElement m_LoseTitle;
        
        private Image m_PortraitTarget;
        
        private VisualElement m_EndScreen;

        private VisualElement m_CharacterPortrait;
        private Animator m_CharacterAnimator;
        private int m_WinTriggerID, m_MatchTriggerId, m_LowMoveTriggerId, m_LoseTriggerId;

        private Dictionary<int, Label> m_GoalCountLabelLookup = new();
        private Dictionary<int, VisualElement> m_Checkmarks = new();
        private List<UIAnimationEntry> m_CurrentGemAnimations = new();
        private List<UIAnimationEntry> movingToFixedUI = new();

        private float m_MatchEffectEndTime = 0.0f;

        private Camera mainCamera;
        
        // Setting Menu
        private VisualElement m_SettingMenuRoot;

        private Slider m_MainVolumeSlider;
        private Slider m_MusicVolumeSlider;
        private Slider m_SFXVolumeSlider;
    
        // End Screen
        private Label m_CoinLabel;
    
        // Shop
        private VisualElement m_ShopRoot;
        private ScrollView m_ShopScrollView;

        private List<ShopEntry> m_ShopEntries = new();

        private List<UIAnimationEntry> fixedDamageUI = new();
        private bool fadingFixedUI = false;

        // 在UIHandler類中添加新的成員變數
        private Label m_BaseDamageCounter;

#if UNITY_EDITOR || DEVELOPMENT_BUILD

        private class DebugGemButton
        {
            public Button Button;
            public Gem Gem;
        }
    
        private VisualElement m_DebugMenuRoot;
        private ScrollView m_DebugGemScrollView;

        private DebugGemButton m_CurrentEnabledDebugButton;

        public bool DebugMenuOpen => m_DebugMenuRoot.style.display == DisplayStyle.Flex;
        public Gem SelectedDebugGem => m_CurrentEnabledDebugButton?.Gem;
    
#endif

        private void Awake()
        {
            Instance = this;
            m_Document = GetComponent<UIDocument>();
        }

        private void Start()
        {
            m_WinTriggerID = Animator.StringToHash("Win");
            m_MatchTriggerId = Animator.StringToHash("Match");
            m_LowMoveTriggerId = Animator.StringToHash("LowMove");
            m_LoseTriggerId = Animator.StringToHash("Lose");

            m_Document.panelSettings.match = Screen.orientation == ScreenOrientation.Portrait ? 1.0f : 0.0f;

            m_LevelName = m_Document.rootVisualElement.Q<Label>("LevelName");
            
            m_GemGoalContent = m_Document.rootVisualElement.Q<VisualElement>("GoalContainer");
            m_MoveCounter = m_Document.rootVisualElement.Q<Label>("MoveCounter");

            // 添加基礎傷害標籤初始化
            m_BaseDamageCounter = m_Document.rootVisualElement.Q<Label>("BaseDamageCounter");


            m_EndTitleContent = m_Document.rootVisualElement.Q<VisualElement>("EndTitleContent");
            m_WinTitle = m_EndTitleContent.Q<VisualElement>("WinTitle");
            m_LoseTitle = m_EndTitleContent.Q<VisualElement>("LoseTitle");
            
            m_EndScreen = m_Document.rootVisualElement.Q<VisualElement>("EndScreen");

            m_CharacterPortrait = m_Document.rootVisualElement.Q<VisualElement>("MiddleTopSection");

            var playAgainButton = m_Document.rootVisualElement.Q<Button>("ReplayButton");
            playAgainButton.clicked += () =>
            {

                FadeOut(() =>
                {
                    GameManager.Instance?.ResetLevelParameters();
                    SceneManager.LoadScene(SceneManager.GetActiveScene().name, LoadSceneMode.Single);
                });
            };

            var exitButton = m_Document.rootVisualElement.Q<Button>("SelectLevelButton");
            exitButton.clicked += () =>
            {

                FadeOut(() =>
                {
                    GameManager.Instance?.ResetLevelParameters();
                    SceneManager.LoadScene(1, LoadSceneMode.Single); 
                });
            };
            
            m_PortraitTarget = m_Document.rootVisualElement.Q<Image>("RenderTarget");
            m_PortraitTarget.scaleMode = ScaleMode.ScaleToFit;
            
            m_CoinLabel = m_Document.rootVisualElement.Q<Label>("CoinLabel");

            m_BottomBarRoot = m_Document.rootVisualElement.Q<VisualElement>("BoosterZone");
            var openSettingButton = m_BottomBarRoot.parent.Q<Button>("ButtonMenu");
            openSettingButton.clicked += () =>
            {
                ToggleSettingMenu(true);
            };
            
            // Setting Menu

            m_SettingMenuRoot = m_Document.rootVisualElement.Q<VisualElement>("Settings");
            m_SettingMenuRoot.style.display = DisplayStyle.None;

            var returnButton = m_SettingMenuRoot.Q<Button>("ReturnButton");
            returnButton.clicked += () =>
            {
                FadeOut(() =>
                {
                    GameManager.Instance?.ResetLevelParameters();

                    ToggleSettingMenu(false);
                    SceneManager.LoadScene(1, LoadSceneMode.Single); 
                });
            };

            var closeButton = m_SettingMenuRoot.Q<Button>("CloseButton");
            closeButton.clicked += () =>
            {
                ToggleSettingMenu(false);
            };

            m_MainVolumeSlider = m_SettingMenuRoot.Q<Slider>("MainVolumeSlider");
            m_MusicVolumeSlider = m_SettingMenuRoot.Q<Slider>("MusicVolumeSlider");
            m_SFXVolumeSlider = m_SettingMenuRoot.Q<Slider>("SFXVolumeSlider");

            var soundData = GameManager.Instance.Volumes;
            m_MainVolumeSlider.value = soundData.MainVolume;
            m_MusicVolumeSlider.value = soundData.MusicVolume;
            m_SFXVolumeSlider.value = soundData.SFXVolume;

            m_MainVolumeSlider.RegisterValueChangedCallback(evt =>
            {
                soundData.MainVolume = evt.newValue;
                GameManager.Instance.UpdateVolumes();
            });
            
            m_MusicVolumeSlider.RegisterValueChangedCallback(evt =>
            {
                soundData.MusicVolume = evt.newValue;
                GameManager.Instance.UpdateVolumes();
            });
            
            m_SFXVolumeSlider.RegisterValueChangedCallback(evt =>
            {
                soundData.SFXVolume = evt.newValue;
                GameManager.Instance.UpdateVolumes();
            });

            // Shop
        
            var shopButton = m_Document.rootVisualElement.Q<Button>("ShopButton");
            shopButton.clicked += () =>
            {
                ShowShop(true);
            };

            m_ShopRoot = m_Document.rootVisualElement.Q<VisualElement>("Shop");
            m_ShopScrollView = m_Document.rootVisualElement.Q<ScrollView>("ShopContentScroll");

            foreach (var shopItem in GameManager.Instance.Settings.ShopSettings.Items)
            {
                var newElem = ShopItemEntryTemplate.Instantiate();
                var itemIcon = newElem.Q<VisualElement>("ItemIcon");
                var itemName = newElem.Q<Label>("ItemName");
                var itemPrice = newElem.Q<Label>("ItemPrice");

                itemIcon.style.backgroundImage = new StyleBackground(shopItem.ItemSprite);
                itemName.text = shopItem.ItemName;
                itemPrice.text = shopItem.Price.ToString();
         
                var newShopEntry = new ShopEntry();
            
                newShopEntry.BuyButton = newElem.Q<Button>("BuyButton");
                newShopEntry.LinkedItem = shopItem;
                newShopEntry.ItemNameLabel = itemName;   // 保存標籤引用
                newShopEntry.ItemPriceLabel = itemPrice; // 保存標籤引用
                newShopEntry.UpdateButtonState();
                
                newShopEntry.BuyButton.clicked += () =>
                {
                    // 修正：讓ShopItem自己處理購買邏輯
                    if (newShopEntry.LinkedItem.CanBeBought())
                    {
                        newShopEntry.LinkedItem.Buy();
                        
                        // 更新UI顯示
                        UpdateTopBarData();
                        UpdateShopEntries(); // 修正：呼叫新的更新方法
                    }
                };
              
                m_ShopEntries.Add(newShopEntry);
                m_ShopScrollView.Add(newElem);
            }

            var exitShop = m_ShopRoot.Q<Button>("ShopExitButton");
            exitShop.clicked += () =>
            {
                ShowShop(false);
            };
            
            var curve = GameManager.Instance.Settings.VisualSettings.MatchFlyCurve;
            m_MatchEffectEndTime = curve.keys[curve.keys.Length-1].time;

            m_CoverElement = m_Document.rootVisualElement.Q<VisualElement>("Cover");
            m_CoverElement.style.opacity = 1.0f;
            m_CoverElement.RegisterCallback<TransitionEndEvent>(evt =>
            {
                m_FadeCallback?.Invoke();
                m_FadeCallback = null;
            });
            
            CreateBottomBar();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            m_DebugMenuRoot = new VisualElement();
            m_DebugMenuRoot.name = "DebugRoot";
        
            m_Document.rootVisualElement.Add(m_DebugMenuRoot);

            m_DebugMenuRoot.style.position = Position.Absolute;
            m_DebugMenuRoot.style.top = Length.Percent(85);
            m_DebugMenuRoot.style.left = 0;
            m_DebugMenuRoot.style.right = 0;
            m_DebugMenuRoot.style.bottom = 0;
            m_DebugMenuRoot.style.backgroundColor = Color.black;

            m_DebugGemScrollView = new ScrollView();
            m_DebugGemScrollView.mode = ScrollViewMode.Horizontal;
            m_DebugGemScrollView.style.flexDirection = FlexDirection.Row;
        
            m_DebugMenuRoot.Add(m_DebugGemScrollView);
        
            ToggleDebugMenu();
#endif
            
            ApplySafeArea(m_Document.rootVisualElement.Q<VisualElement>("FullContent"));
            ApplySafeArea(m_EndScreen);
        }
    
        public void Init()
        {
            GameManager.Instance.UpdateLevelInfo();
            m_LevelName.text = LevelData.Instance.LevelInfo;
            
            m_WinTitle.style.scale = Vector2.zero;
            m_LoseTitle.style.scale = Vector2.zero;

            m_EndTitleContent.style.display = DisplayStyle.None;
            m_EndScreen.style.display = DisplayStyle.None;

            //we clear the goal container as when we reload a level, there 
            //m_GemGoalContent.Clear();
            /*
            foreach (var goal in LevelData.Instance.Goals)
            {
                var newInstance = GemGoalTemplate.Instantiate();
                m_GemGoalContent.Add(newInstance);

                var label = newInstance.Q<Label>("GemGoalCount");
                label.text = goal.Count.ToString();

                var checkmark = newInstance.Q<VisualElement>("Checkmark");
                checkmark.style.display = DisplayStyle.None;

                var background = newInstance.Q<VisualElement>("GoalGemTemplate");
                background.style.backgroundImage =
                    new StyleBackground(goal.Gem.UISprite);

                m_GoalCountLabelLookup[goal.Gem.GemType] = label;
                m_Checkmarks[goal.Gem.GemType] = checkmark;
            }
            

            LevelData.Instance.OnGoalChanged += (type, amount) =>
            {
                if (amount == 0)
                {
                    m_GoalCountLabelLookup[type].style.display = DisplayStyle.None;
                    m_Checkmarks[type].style.display = DisplayStyle.Flex;
                }
                else
                {
                    m_GoalCountLabelLookup[type].style.display = DisplayStyle.Flex;
                    m_Checkmarks[type].style.display = DisplayStyle.None;
                    
                    m_GoalCountLabelLookup[type].text = amount.ToString();
                }
            };

            */

            m_MoveCounter.text = LevelData.Instance.RemainingMove.ToString();
            LevelData.Instance.OnMoveHappened += remaining =>
            {
                m_MoveCounter.text = remaining.ToString();
            };

            UpdateBaseDamageDisplay();

            var charInst = Instantiate(PortraitCameraPrefab, new Vector3(-100, -100, 0), Quaternion.identity);

            m_CharacterAnimator = charInst.GetComponentInChildren<Animator>();

            m_PortraitTarget.image = charInst.targetTexture;

            mainCamera = Camera.main;

            m_ShopRoot.style.display = DisplayStyle.None;
        }

        public void Display(bool displayed)
        {
            m_Document.rootVisualElement.style.display = displayed ? DisplayStyle.Flex : DisplayStyle.None;
        }
        
        public static void ApplySafeArea(VisualElement root)
        {
            Rect safeArea = Screen.safeArea;

            // Calculate borders based on safe area rect
            var left = safeArea.x;
            var right = Screen.width - safeArea.xMax;
            var top = Screen.height - safeArea.yMax;
            var bottom = safeArea.y;
            
            // Set border widths regardless of orientation
            root.style.top = top;
            root.style.bottom = bottom;
            root.style.left = left;
            root.style.right = right;
        }

        public void ShowEnd()
        {
            UpdateTopBarData();

            GameManager.Instance.DisablePlayerHealthBar();

            if (GameManager.Instance.Player.CurrentHP > 0)
            {
                ShowWin();
            }
            else
            {
                ShowLose();
            }
        }

        void ShowWin()
        {
            GameManager.Instance.WinTriggered();
            TriggerCharacterAnimation(CharacterAnimation.Win);
            
            m_EndTitleContent.style.display = DisplayStyle.Flex;
            m_LoseTitle.style.display = DisplayStyle.None;
            m_WinTitle.style.display = DisplayStyle.Flex;
            m_WinTitle.style.scale = Vector2.one;

            StartCoroutine(ShowEndControl(GameManager.Instance.Settings.SoundSettings.WinSound));
        }

        void ShowLose()
        {
            GameManager.Instance.LooseTriggered();
            TriggerCharacterAnimation(CharacterAnimation.Lose);
            
            m_EndTitleContent.style.display = DisplayStyle.Flex;
            m_WinTitle.style.display = DisplayStyle.None;
            m_LoseTitle.style.display = DisplayStyle.Flex;
            m_LoseTitle.style.scale = Vector2.one;

            StartCoroutine(ShowEndControl(GameManager.Instance.Settings.SoundSettings.LooseSound));
        }

        IEnumerator ShowEndControl(AudioClip clip)
        {
            yield return new WaitForSeconds(3.0f);
            
            GameManager.Instance.PlaySFX(clip);
            
            UpdateTopBarData();
            m_EndScreen.style.display = DisplayStyle.Flex;
        }

        public void ToggleSettingMenu(bool display)
        {
            m_SettingMenuRoot.style.display = display ? DisplayStyle.Flex : DisplayStyle.None;

            GameManager.Instance.Board.ToggleInput(!display);

            if (!display)
            {
                GameManager.Instance.SaveSoundData();
            }
        }

        public void FadeIn(Action onFadeFinished)
        {
            m_CoverElement.style.opacity = 0.0f;
            m_FadeCallback += onFadeFinished;
        }

        public void FadeOut(Action onFadeFinished)
        {
            m_CoverElement.style.opacity = 1.0f;
            m_FadeCallback += onFadeFinished;
        }

        void SetCoverOpacityNoTransition(float value)
        {
            m_CoverElement.style.opacity = 1.0f;
            m_CoverElement.AddToClassList("no-transition");
        }

        public void AddMatchEffect(Gem gem)
        {
            var elem = new Image();
        
            m_Document.rootVisualElement.Add(elem);
        
            elem.style.position = Position.Absolute;
        
            elem.sprite = gem.UISprite;

            var worldPosition = gem.transform.position;
            var pos = RuntimePanelUtils.CameraTransformWorldToPanel(m_Document.rootVisualElement.panel, 
                worldPosition,
                mainCamera);

            var label = m_GoalCountLabelLookup[gem.GemType];
            var target = (Vector2)label.LocalToWorld(label.transform.position);

            elem.style.left = pos.x;
            elem.style.top = pos.y;
            elem.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
        
            m_CurrentGemAnimations.Add(new UIAnimationEntry()
            {
                Time = 0.0f,
                WorldPosition = worldPosition,
                StartPosition = pos,
                StartToEnd = target - pos,
                UIElement = elem,
                Curve = null
            });
        }

        public void AddCoin(Vector3 startPoint)
        {
            var elem = new Image();
        
            m_Document.rootVisualElement.Add(elem);
        
            elem.style.position = Position.Absolute;
            elem.sprite = CoinSprite;
        
            var pos = RuntimePanelUtils.CameraTransformWorldToPanel(m_Document.rootVisualElement.panel, 
                startPoint,
                mainCamera);

            var target = m_CharacterPortrait.LocalToWorld(
                m_CharacterPortrait.transform.position
                + new Vector3(m_CharacterPortrait.contentRect.width * 0.5f, m_CharacterPortrait.contentRect.height * 0.5f, 0));
        
            elem.style.left = pos.x;
            elem.style.top = pos.y;
            elem.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
        
            m_CurrentGemAnimations.Add(new UIAnimationEntry()
            {
                Time = 0.0f,
                WorldPosition = startPoint,
                StartPosition = pos,
                StartToEnd = target - pos,
                UIElement = elem,
                EndClip = GameManager.Instance.Settings.SoundSettings.CoinSound,
                Curve = GameManager.Instance.Settings.VisualSettings.CoinFlyCurve
            });
        }

        // 🆕 新增：主選單模式控制
        private bool m_IsInMainMenuMode = false;

        public void SetMainMenuMode(bool isMainMenu)
        {
            m_IsInMainMenuMode = isMainMenu;

            if (isMainMenu)
            {
                // 🔧 修復：確保根元素始終可見
                m_Document.rootVisualElement.style.display = DisplayStyle.Flex;

                // 🔧 修復：不要隱藏包含相機的 MiddleTopSection，而是隱藏其他遊戲UI
                if (m_LevelName != null) m_LevelName.style.display = DisplayStyle.None;
                if (m_MoveCounter != null) m_MoveCounter.parent.style.display = DisplayStyle.None;
                if (m_BaseDamageCounter != null) m_BaseDamageCounter.style.display = DisplayStyle.None;
                if (m_EndScreen != null) m_EndScreen.style.display = DisplayStyle.None;
                if (m_BottomBarRoot != null) m_BottomBarRoot.style.display = DisplayStyle.None;

                // 🎥 關鍵修復：確保相機區域（MiddleTopSection）保持可見
                if (m_CharacterPortrait != null)
                {
                    m_CharacterPortrait.style.display = DisplayStyle.Flex;
                    m_CharacterPortrait.style.opacity = 1.0f;
                }

                // 🎥 關鍵修復：確保相機渲染目標保持可見  
                if (m_PortraitTarget != null)
                {
                    m_PortraitTarget.style.display = DisplayStyle.Flex;
                    m_PortraitTarget.style.opacity = 1.0f;
                }

                // 商店預設隱藏，點擊時顯示
                if (m_ShopRoot != null) m_ShopRoot.style.display = DisplayStyle.None;
            }
            else
            {
                // 恢復所有正常UI
                Display(true);

                // 確保所有元素都顯示出來
                if (m_LevelName != null) m_LevelName.style.display = DisplayStyle.Flex;
                if (m_MoveCounter != null) m_MoveCounter.parent.style.display = DisplayStyle.Flex;
                if (m_BaseDamageCounter != null) m_BaseDamageCounter.style.display = DisplayStyle.Flex;
                if (m_BottomBarRoot != null) m_BottomBarRoot.style.display = DisplayStyle.Flex;

                if (m_CharacterPortrait != null) m_CharacterPortrait.style.opacity = 1.0f;
                if (m_PortraitTarget != null) m_PortraitTarget.style.opacity = 1.0f;
            }
        }

        public void ShowShop(bool opened)
        {
            // 🛠️ 修改：確保在主選單模式下也能顯示商店
            if (m_IsInMainMenuMode && opened)
            {
                // 在主選單模式下，需要先確保根元素可見
                m_Document.rootVisualElement.style.display = DisplayStyle.Flex;
            }
            
            m_ShopRoot.style.display = opened ? DisplayStyle.Flex : DisplayStyle.None;
            
            if (opened)
            {
                // 每次打開商店時都刷新顯示
                UpdateShopEntries();
            }
        }

        private void Update()
        {
            var matchCurve = GameManager.Instance.Settings.VisualSettings.MatchFlyCurve;

            // 更新原本寶石消除動畫
            for (int i = 0; i < m_CurrentGemAnimations.Count; ++i)
            {
                var anim = m_CurrentGemAnimations[i];
                anim.Time += Time.deltaTime;

                Vector3 newPos = anim.StartPosition + anim.StartToEnd * matchCurve.Evaluate(anim.Time);

                if (anim.Time >= m_MatchEffectEndTime)
                {
                    if (anim.HoldAtEnd)
                    {
                        // 不瞬移，改成飄向固定位置
                        Vector3 targetPos = GetFixedDamageUIPosition(fixedDamageUI.Count + movingToFixedUI.Count);
                        anim.StartPosition = newPos;
                        anim.StartToEnd = targetPos - newPos; // 飄向固定位置
                        anim.Time = 0;
                        anim.HoldAtEnd = false;
                        movingToFixedUI.Add(anim);
                        m_CurrentGemAnimations.RemoveAt(i);
                        i--;
                    }
                    else
                    {
                        anim.UIElement.RemoveFromHierarchy();
                        m_CurrentGemAnimations.RemoveAt(i);
                        i--;
                    }

                    if (anim.EndClip != null)
                        GameManager.Instance.PlaySFX(anim.EndClip);
                }
                else
                {
                    anim.UIElement.style.left = newPos.x;
                    anim.UIElement.style.top = newPos.y;
                }
            }

            // 更新飄向固定位置的 UI
            for (int i = 0; i < movingToFixedUI.Count; i++)
            {
                var anim = movingToFixedUI[i];
                anim.Time += Time.deltaTime;

                // 簡單用線性插值，也可以加曲線
                float t = Mathf.Clamp01(anim.Time / 0.5f); // 0.5秒到達
                Vector3 newPos = anim.StartPosition + anim.StartToEnd * t;

                anim.UIElement.style.left = newPos.x;
                anim.UIElement.style.top = newPos.y;

                if (t >= 1.0f)
                {
                    // 到達固定位置後加入固定列表
                    fixedDamageUI.Add(anim);
                    movingToFixedUI.RemoveAt(i);
                    i--;
                }
            }

            // 排列固定的傷害數字
            for (int i = 0; i < fixedDamageUI.Count; i++)
            {
                var anim = fixedDamageUI[i];
                Vector3 targetPos = GetFixedDamageUIPosition(i);
                anim.UIElement.style.left = targetPos.x;
                anim.UIElement.style.top = targetPos.y;
            }
        }

        // 計算固定位置
        private Vector3 GetFixedDamageUIPosition(int index)
        {
            Vector3 damageUIStartPos = new Vector3(damageUIStartX, damageUIStartY, 0);

            return damageUIStartPos + new Vector3(index * damageUIOffsetX, 0);
        }

        public void UpdateTopBarData()
        {
            m_CoinLabel.text = GameManager.Instance.Coins.ToString();
            UpdateBaseDamageDisplay(); // 添加這行
        }

        public void CreateBottomBar()
        {
            int currentBonus = 0;
            foreach (var child in m_BottomBarRoot.Children())
            {
                var icon = child.Q<VisualElement>("ImageBooster");
                var bonusButton = child.Q<Button>("ButtonBooster");
                
                if (currentBonus < GameManager.Instance.BonusItems.Count)
                {
                    var item = GameManager.Instance.BonusItems[currentBonus];
                    
                    icon.style.display = DisplayStyle.Flex;
                    icon.style.backgroundImage = Background.FromSprite(item.Item.DisplaySprite);
                    
                    bonusButton.clicked += () =>
                    {
                        var currentSelected = m_SelectedBonusItem;
                        DeselectBonusItem();

                        //clicking back on an already selected item just deselect it
                        if (currentSelected == child)
                        {
                            GameManager.Instance.ActivateBonusItem(null);
                            return;
                        }
                        
                        m_SelectedBonusItem = child;
                        m_SelectedBonusItem.AddToClassList("selected");

                        GameManager.Instance.ActivateBonusItem(item.Item);
                    };
                }
                else
                {
                    icon.style.display = DisplayStyle.None;
                }

                currentBonus++;
            }
            
            UpdateBottomBar();
        }

        public void UpdateBottomBar()
        {
            /*
            int currentBonus = 0;
            foreach (var child in m_BottomBarRoot.Children())
            {
                var count = child.Q<Label>("LabelBoosterNumber");
                var bonusButton = child.Q<Button>("ButtonBooster");

                if (currentBonus < GameManager.Instance.BonusItems.Count)
                {
                    var item = GameManager.Instance.BonusItems[currentBonus];
                    count.text = item.Amount.ToString();
                    
                    bonusButton.SetEnabled(item.Amount != 0);
                }

                currentBonus += 1;
            }
            */
        }

        public void DeselectBonusItem()
        {
            if (m_SelectedBonusItem == null) return;
        
            GameManager.Instance.ActivateBonusItem(null);
            m_SelectedBonusItem.RemoveFromClassList("selected");
            m_SelectedBonusItem = null;
        }

        // 修改：舊方法重新命名但保持向後兼容
        public void UpdateShopEntry()
        {
            UpdateShopEntries();
        }

        // 新增：完整的商店條目更新方法
        public void UpdateShopEntries()
        {
            foreach (var shopEntry in m_ShopEntries)
            {
                shopEntry.UpdateButtonState();
                shopEntry.UpdateDisplay(); // 新增：更新顯示內容
            }
        }

        public void TriggerCharacterAnimation(CharacterAnimation animation)
        {
            if (m_CharacterAnimator != null)
            {
                int trigger;
                switch (animation)
                {
                    case CharacterAnimation.Match:
                        trigger = m_MatchTriggerId;
                        break;
                    case CharacterAnimation.Win:
                        trigger = m_WinTriggerID;
                        break;
                    case CharacterAnimation.LowMove:
                        trigger = m_LowMoveTriggerId;
                        break;
                    case CharacterAnimation.Lose:
                        trigger = m_LoseTriggerId;
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(animation), animation, null);
                }
            
                m_CharacterAnimator.SetTrigger(trigger);
            }
        }

        public void ShowDamageText(int gemType, int amount, Vector3 worldPosition)
        {
            var elem = new Label();
            elem.text = amount.ToString();
            elem.style.position = Position.Absolute;

            switch (gemType)
            {
                case 0: elem.style.color = Color.blue; break;
                case 1: elem.style.color = Color.yellow; break;
                case 2: elem.style.color = Color.white; break;
                case 3: elem.style.color = Color.purple; break;
                case 4: elem.style.color = Color.green; break;
                case 5: elem.style.color = Color.red; break;
            }

            elem.style.fontSize = 120;
            elem.style.unityFontStyleAndWeight = FontStyle.Bold;

            m_Document.rootVisualElement.Add(elem);

            var pos = RuntimePanelUtils.CameraTransformWorldToPanel(
                m_Document.rootVisualElement.panel,
                worldPosition,
                mainCamera
            );

            elem.style.left = pos.x;
            elem.style.top = pos.y;
            elem.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));

            // 飄向左上角
            var animEntry = new UIAnimationEntry()
            {
                Time = 0.0f,
                WorldPosition = worldPosition,
                StartPosition = pos,
                StartToEnd = new Vector3(0, -100, 0), // 往左上飄
                UIElement = elem,
                Curve = GameManager.Instance.Settings.VisualSettings.MatchFlyCurve,
                HoldAtEnd = true // 飄動結束後固定
            };

            m_CurrentGemAnimations.Add(animEntry);
        }

        public void PopDamageText()
        {
            if (fixedDamageUI.Count > 0)
            {
                var anim = fixedDamageUI[0];
                anim.UIElement.RemoveFromHierarchy();
                fixedDamageUI.RemoveAt(0);
            }
        }

        public void UpdateLevelName()
        {
            if (LevelData.Instance == null) return;

            m_LevelName.text = LevelData.Instance.LevelInfo;
        }

        // 新增方法：更新基礎傷害顯示
        public void UpdateBaseDamageDisplay()
        {
            if (m_BaseDamageCounter != null && GameManager.Instance != null && GameManager.Instance.Player != null)
            {
                int baseDamage = GameManager.Instance.Player.Attack + PersistentUpgrades.GetBaseDamageBonus();
                m_BaseDamageCounter.text = $"Base Damage: {baseDamage}";
            }
        }

        /// <summary>
        /// 清空所有傷害UI元素
        /// </summary>
        public void ClearDamageUI()
        {
            Debug.Log("Clearing damage UI...");

            // 清空所有動畫中的傷害數字
            foreach (var anim in m_CurrentGemAnimations)
            {
                if (anim.UIElement != null)
                {
                    anim.UIElement.RemoveFromHierarchy();
                }
            }
            m_CurrentGemAnimations.Clear();

            // 清空移動到固定位置的傷害數字
            foreach (var anim in movingToFixedUI)
            {
                if (anim.UIElement != null)
                {
                    anim.UIElement.RemoveFromHierarchy();
                }
            }
            movingToFixedUI.Clear();

            // 清空固定位置的傷害數字
            foreach (var anim in fixedDamageUI)
            {
                if (anim.UIElement != null)
                {
                    anim.UIElement.RemoveFromHierarchy();
                }
            }
            fixedDamageUI.Clear();

            // 重置淡化狀態
            fadingFixedUI = false;

            Debug.Log("Damage UI cleared.");
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD

        public void RegisterGemToDebug(Gem gem)
        {
            var button = new Button();

            button.clicked += () =>
            {
                if (m_CurrentEnabledDebugButton != null)
                {
                    m_CurrentEnabledDebugButton.Button.SetEnabled(true);
                }

                m_CurrentEnabledDebugButton = button.userData as DebugGemButton;
                button.SetEnabled(false);
            };

            button.userData = new DebugGemButton()
            {
                Button = button,
                Gem = gem
            };

            button.style.width = 100;

            var icone = new Image();
            icone.sprite = gem.GetComponentInChildren<SpriteRenderer>().sprite;
            icone.style.width = Length.Percent(100);
            icone.style.height = Length.Percent(100);
        
            button.Add(icone);
        
            m_DebugGemScrollView.Add(button);
        }

        public void ToggleDebugMenu()
        {
            if (m_DebugMenuRoot.style.display == DisplayStyle.None)
                m_DebugMenuRoot.style.display = DisplayStyle.Flex;
            else
                m_DebugMenuRoot.style.display = DisplayStyle.None;
        }
#endif
    }
}