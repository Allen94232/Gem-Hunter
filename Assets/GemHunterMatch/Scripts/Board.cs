using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Match3;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using UnityEngine.VFX;
using Random = UnityEngine.Random;

namespace Match3
{
    [DefaultExecutionOrder(-9999)]
    public class Board : MonoBehaviour
    {
        //Board hold a list of BoardAction that get ticked on its Update. Useful for Bonus to add timed effects and the like.
        public interface IBoardAction
        {
            //Return true if should continue, false if the action done 
            bool Tick();
        }

        public class PossibleSwap
        {
            public Vector3Int StartPosition;
            public Vector3Int Direction;
        }

        private static Board s_Instance;

        public List<Vector3Int> SpawnerPosition = new();
        public Dictionary<Vector3Int, BoardCell> CellContent = new();

        public Gem[] ExistingGems;

        public VisualEffect GemHoldPrefab;
        public VisualEffect HoldTrailPrefab;

        public BoundsInt Bounds => m_BoundsInt;
        public Grid Grid => m_Grid;

        public bool ForceSwap = true;

        private bool m_BoardWasInit = false;
        private bool m_InputEnabled = true;
        private bool m_FinalStretch = false;//set when either reach goal or no move left. When board settle, trigger the end
        
        private Grid m_Grid;
        private BoundsInt m_BoundsInt;

        private Dictionary<int, Gem> m_GemLookup;

        private VisualSetting m_VisualSettingReference;

        private List<Vector3Int> m_TickingCells = new();
        private List<Vector3Int> m_NewTickingCells = new();
        private List<Match> m_TickingMatch = new();
        private List<Vector3Int> m_CellToMatchCheck = new();

        private bool m_BoardChanged = false;
        private List<PossibleSwap> m_PossibleSwaps = new();
        private GameObject m_HintIndicator;
        private int m_PickedSwap;
        private float m_SinceLastHint = 0.0f;

        //this is set by some bonus like the rocket to stop gem moving in/out of the rocket path. Once rocket is done
        //it unfreeze to let everything fall again. Increment at each lock, decrement on unlock so multiple lock are
        //possible
        private int m_FreezeMoveLock = 0;

        private List<Vector3Int> m_EmptyCells = new();

        private Dictionary<Vector3Int, Action> m_CellsCallbacks = new();
        private Dictionary<Vector3Int, Action> m_MatchedCallback = new();

        private List<IBoardAction> m_BoardActions = new();

        private bool m_SwipeQueued;
        private Vector3Int m_StartSwipe;
        private Vector3Int m_EndSwipe;
        //private bool m_IsHoldingTouch;

        private float m_LastClickTime = 0.0f;

        private BonusItem m_ActivatedBonus;

        private VisualEffect m_GemHoldVFXInstance;
        private VisualEffect m_HoldTrailInstance;

        private AudioSource m_FallingSoundSource;

        private enum SwapStage
        {
            None,
            Forward,
            Return
        }

        private SwapStage m_SwapStage = SwapStage.None;
        private (Vector3Int, Vector3Int) m_SwappingCells;

        //---- interaction
        public Vector3 m_StartClickPosition;

        // 新增變數：追蹤版面是否穩定
        private bool m_BoardStabilized = true;
        private bool m_FirstMatchGroup = true; // 追蹤是否為第一組Match

        // **新增：攻擊輪次追蹤變數**
        private int m_CurrentAttackRoundGemCount = 0;    // 當前攻擊輪次消除的總寶石數
        private int m_CurrentAttackRoundGroupCount = 0;  // 當前攻擊輪次的消除組數
        private bool m_IsInAttackRound = false;

        // Start is called before the first frame update
        void Awake()
        {
            s_Instance = this;
            GetReference();
        }

        private void Start()
        {
#if !UNITY_EDITOR
        //In a built player, the tilemap data are not refreshed, and the edit time one are the one used. We need to
        //to refresh it as otherwise the edit time preview sprite would still be used.
        var tilemaps = m_Grid.GetComponentsInChildren<Tilemap>();
        foreach (var tilemap in tilemaps)
        {
            tilemap.RefreshAllTiles();
        }
#endif
        }

        private void OnDestroy()
        {
            //order of deletion when quitting the game can make the manager be destroyed first so we make sure it's not
            //shutting down, otherwise in editor, calling GameManager.Instance would create a new game manager.
            if(!GameManager.IsShuttingDown()) GameManager.Instance.PoolSystem.Clean();
        }

        void GetReference()
        {
            m_Grid = GetComponent<Grid>();
        }

        public void ToggleInput(bool input)
        {

            if (m_InputEnabled != input)
            {
                m_InputEnabled = input;
                Debug.Log("Toggle Input " + input); 
            }

            // 新增：當禁用輸入時，清除所有輸入相關狀態
            if (!input)
            {
                ResetInputState();
            }
        }

        public void TriggerFinalStretch()
        {
            m_FinalStretch = true;
        }

        public void LockMovement()
        {
            m_FreezeMoveLock += 1;
        }

        public void UnlockMovement()
        {
            m_FreezeMoveLock -= 1;
        }

        public void Init()
        {
            m_VisualSettingReference = GameManager.Instance.Settings.VisualSettings;
            m_LastClickTime = Time.time;

            UIHandler.Instance.Init();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            foreach (var bonus in GameManager.Instance.Settings.BonusSettings.Bonuses)
            {
                UIHandler.Instance.RegisterGemToDebug(bonus);
            }
        
            foreach (var gem in GameManager.Instance.Board.ExistingGems)
            {
                UIHandler.Instance.RegisterGemToDebug(gem);
            }
#endif
            
            //fill a lookup of gem type to gem
            m_GemLookup = new Dictionary<int, Gem>();
            foreach (var gem in ExistingGems)
            {
                m_GemLookup.Add(gem.GemType, gem);
            }

            GenerateBoard();
            FindAllPossibleMatch();
        
            m_HintIndicator = Instantiate(GameManager.Instance.Settings.VisualSettings.HintPrefab);
            m_HintIndicator.SetActive(false);
        
            m_BoardWasInit = true;

            if (GemHoldPrefab != null)
            {
                m_GemHoldVFXInstance = Instantiate(GemHoldPrefab);
                m_GemHoldVFXInstance.gameObject.SetActive(false);
            }

            if (HoldTrailPrefab != null)
            {
                m_HoldTrailInstance = Instantiate(HoldTrailPrefab);
                m_HoldTrailInstance.gameObject.SetActive(false);
            }

            ToggleInput(false);
            //we wait couple of frames before fading in, as UI was just init yet so animation would not play
            StartCoroutine(WaitToFadeIn());
        }

        IEnumerator WaitToFadeIn()
        {
            yield return null;
            yield return null;
            //UIHandler.Instance.FadeIn(() => { ToggleInput(true); });
            UIHandler.Instance.FadeIn(() => { ToggleInput(false); });
        }

        //Called by Gem Placer to create a placement cell
        public static void RegisterCell(Vector3Int cellPosition, Gem startingGem = null)
        {
            //Not super happy with that, but Startup is called before all Awake....
            if (s_Instance == null)
            {
                s_Instance = GameObject.Find("Grid").GetComponent<Board>();
                s_Instance.GetReference();
            }

            if(!s_Instance.CellContent.ContainsKey(cellPosition))
                s_Instance.CellContent.Add(cellPosition, new BoardCell());

            if (startingGem != null)
            {
                s_Instance.NewGemAt(cellPosition, startingGem);
            }
        }

        public static void AddObstacle(Vector3Int cell, Obstacle obstacle)
        {
            RegisterCell(cell);

            obstacle.transform.position = s_Instance.m_Grid.GetCellCenterWorld(cell);
            s_Instance.CellContent[cell].Obstacle = obstacle;
        }

        public static void ChangeLock(Vector3Int cellPosition, bool lockState)
        {
            //Not super happy with that, but Startup is called before all Awake....
            if (s_Instance == null)
            {
                s_Instance = GameObject.Find("Grid").GetComponent<Board>();
                s_Instance.GetReference();
            }

            s_Instance.CellContent[cellPosition].Locked = lockState;
        }

        public static void RegisterDeletedCallback(Vector3Int cellPosition, System.Action callback)
        {
            if (!s_Instance.m_CellsCallbacks.ContainsKey(cellPosition))
            {
                s_Instance.m_CellsCallbacks[cellPosition] = callback;
            }
            else
            {
                s_Instance.m_CellsCallbacks[cellPosition] += callback;
            }
        }

        public static void UnregisterDeletedCallback(Vector3Int cellPosition, System.Action callback)
        {
            if(!s_Instance.m_CellsCallbacks.ContainsKey(cellPosition))
                return;
        
            s_Instance.m_CellsCallbacks[cellPosition] -= callback;
            if (s_Instance.m_CellsCallbacks[cellPosition] == null)
                s_Instance.m_CellsCallbacks.Remove(cellPosition);
        }
        
        public static void RegisterMatchedCallback(Vector3Int cellPosition, System.Action callback)
        {
            if (!s_Instance.m_MatchedCallback.ContainsKey(cellPosition))
            {
                s_Instance.m_MatchedCallback[cellPosition] = callback;
            }
            else
            {
                s_Instance.m_MatchedCallback[cellPosition] += callback;
            }
        }

        public static void UnregisterMatchedCallback(Vector3Int cellPosition, System.Action callback)
        {
            if(!s_Instance.m_MatchedCallback.ContainsKey(cellPosition))
                return;
        
            s_Instance.m_MatchedCallback[cellPosition] -= callback;
            if (s_Instance.m_MatchedCallback[cellPosition] == null)
                s_Instance.m_MatchedCallback.Remove(cellPosition);
        }

        public static void RegisterSpawner(Vector3Int cell)
        {
            //Not super happy with that, but Startup is called before all Awake....
            if (s_Instance == null)
            {
                s_Instance = GameObject.Find("Grid").GetComponent<Board>();
                s_Instance.GetReference();
            }

            s_Instance.SpawnerPosition.Add(cell);
        }

        //generate a gem in every cell, making sure we don't have any match 
        void GenerateBoard()
        {
            m_BoundsInt = new BoundsInt();
            var listOfCells = CellContent.Keys.ToList();

            m_BoundsInt.xMin = listOfCells[0].x;
            m_BoundsInt.xMax = m_BoundsInt.xMin;
        
            m_BoundsInt.yMin = listOfCells[0].y;
            m_BoundsInt.yMax = m_BoundsInt.yMin;

            foreach (var content in listOfCells)
            {
                if (content.x > m_BoundsInt.xMax)
                    m_BoundsInt.xMax = content.x;
                else if (content.x < m_BoundsInt.xMin)
                    m_BoundsInt.xMin = content.x;

                if (content.y > m_BoundsInt.yMax)
                    m_BoundsInt.yMax = content.y;
                else if (content.y < m_BoundsInt.yMin)
                    m_BoundsInt.yMin = content.y;
            }

            for (int y = m_BoundsInt.yMin; y <= m_BoundsInt.yMax; ++y)
            {
                for (int x = m_BoundsInt.xMin; x <= m_BoundsInt.xMax; ++x)
                {
                    var idx = new Vector3Int(x, y, 0);
                
                    if(!CellContent.TryGetValue(idx, out var current) || current.ContainingGem != null)
                        continue;
                
                    var availableGems = m_GemLookup.Keys.ToList();

                    int leftGemType = -1;
                    int bottomGemType = -1;
                    int rightGemType = -1;
                    int topGemType = -1;

                    //check if there is two gem of the same type of the left
                    if (CellContent.TryGetValue(idx + new Vector3Int(-1, 0, 0), out var leftContent) &&
                        leftContent.ContainingGem != null)
                    {
                        leftGemType = leftContent.ContainingGem.GemType;
                    
                        if (CellContent.TryGetValue(idx + new Vector3Int(-2, 0, 0), out var leftLeftContent) &&
                            leftLeftContent.ContainingGem != null && leftGemType == leftLeftContent.ContainingGem.GemType)
                        {
                            //we have two gem of a given type on the left, so we can't ue that type anymore
                            availableGems.Remove(leftGemType);
                        }
                    }
                
                    //check if there is two gem of the same type below
                    if (CellContent.TryGetValue(idx + new Vector3Int(0, -1, 0), out var bottomContent) &&
                        bottomContent.ContainingGem != null)
                    {
                        bottomGemType = bottomContent.ContainingGem.GemType;
                        
                        if (CellContent.TryGetValue(idx + new Vector3Int(0, -2, 0), out var bottomBottomContent) &&
                            bottomBottomContent.ContainingGem != null && bottomGemType == bottomBottomContent.ContainingGem.GemType)
                        {
                            //we have two gem of a given type on the bottom, so we can't ue that type anymore
                            availableGems.Remove(bottomGemType);
                        }

                        if (leftGemType != -1 && leftGemType == bottomGemType)
                        {
                            //if the left and bottom gem are the same type, we need to check if the bottom left gem is ALSO
                            //of the same type, as placing that type here would create a square, which is a valid match
                            if (CellContent.TryGetValue(idx + new Vector3Int(-1, -1, 0), out var bottomLeftContent) &&
                                bottomLeftContent.ContainingGem != null && bottomGemType == leftGemType)
                            {
                                //we already have a corner of gem on left, bottom left and bottom position, so remove that type
                                availableGems.Remove(leftGemType);
                            }
                        }
                    }
                    
                    //as we fill left to right and bottom to top, we could only test left and bottom, but as we can have
                    //manually placed gems, we still need to test in the other 2 direction to make sure
                    
                    //check right
                    if (CellContent.TryGetValue(idx + new Vector3Int(1, 0, 0), out var rightContent) &&
                        rightContent.ContainingGem != null)
                    {
                        rightGemType = rightContent.ContainingGem.GemType;

                        //we have the same type on left and right, so placing that type here would create a 3 line
                        if (rightGemType != -1 && leftGemType == rightGemType)
                        {
                            availableGems.Remove(rightGemType);
                        }
                    
                        if (CellContent.TryGetValue(idx + new Vector3Int(2, 0, 0), out var rightRightContent) &&
                            rightRightContent.ContainingGem != null && rightGemType == rightRightContent.ContainingGem.GemType)
                        {
                            //we have two gem of a given type on the right, so we can't ue that type anymore
                            availableGems.Remove(rightGemType);
                        }

                        //right and bottom gem are the same, check the bottom right to avoid creating a square
                        if (rightGemType != -1 && rightGemType == bottomGemType)
                        {
                            if (CellContent.TryGetValue(idx + new Vector3Int(1, -1, 0), out var bottomRightContent) &&
                                bottomRightContent.ContainingGem != null && bottomRightContent.ContainingGem.GemType == rightGemType)
                            {
                                availableGems.Remove(rightGemType);
                            }
                        }
                    }
                    
                    //check up
                    if (CellContent.TryGetValue(idx + new Vector3Int(0, 1, 0), out var topContent) &&
                        topContent.ContainingGem != null)
                    {
                        topGemType = topContent.ContainingGem.GemType;

                        //we have the same type on top and bottom, so placing that type here would create a 3 line
                        if (topGemType != -1 && topGemType == bottomGemType)
                        {
                            availableGems.Remove(topGemType);
                        }
                    
                        if (CellContent.TryGetValue(idx + new Vector3Int(0, 1, 0), out var topTopContent) &&
                            topTopContent.ContainingGem != null && topGemType == topTopContent.ContainingGem.GemType)
                        {
                            //we have two gem of a given type on the top, so we can't ue that type anymore
                            availableGems.Remove(topGemType);
                        }

                        //right and top gem are the same, check the top right to avoid creating a square
                        if (topGemType != -1 && topGemType == rightGemType)
                        {
                            if (CellContent.TryGetValue(idx + new Vector3Int(1, 1, 0), out var topRightContent) &&
                                topRightContent.ContainingGem != null && topRightContent.ContainingGem.GemType == topGemType)
                            {
                                availableGems.Remove(topGemType);
                            }
                        }
                        
                        //left and top gem are the same, check the top left to avoid creating a square
                        if (topGemType != -1 && topGemType == leftGemType)
                        {
                            if (CellContent.TryGetValue(idx + new Vector3Int(-1, 1, 0), out var topLeftContent) &&
                                topLeftContent.ContainingGem != null && topLeftContent.ContainingGem.GemType == topGemType)
                            {
                                availableGems.Remove(topGemType);
                            }
                        }
                    }
                    

                    var chosenGem = availableGems[Random.Range(0, availableGems.Count)];
                    NewGemAt(idx, m_GemLookup[chosenGem]);
                }
            }
        }

        private void Update()
        {
            if(!m_BoardWasInit)
                return;
            
            GameManager.Instance.PoolSystem.Update();

            for (int i = 0; i < m_BoardActions.Count; ++i)
            {
                if (!m_BoardActions[i].Tick())
                {
                    m_BoardActions.RemoveAt(i);
                    i--;
                }
            }
        
            CheckInput();

            if (m_SwapStage != SwapStage.None)
            {
                TickSwap();
            }

            bool incrementHintTimer = m_ActivatedBonus == null;

            // **神魔之塔連續重力系統：移動和重力同時處理**
            
            // 優先級1：處理Match消除
            if (m_TickingMatch.Count > 0)
            {
                MatchTicking();
                incrementHintTimer = false;
                m_BoardChanged = true;
            }
            // 優先級2：同時處理寶石移動和重力檢查（加入凍結檢查）
            else if (m_TickingCells.Count > 0 || (m_EmptyCells.Count > 0 && m_FreezeMoveLock <= 0))
            {
                // **關鍵修正：加入凍結狀態檢查**
                bool hadMovingGems = m_TickingCells.Count > 0;
                bool hadEmptyCells = m_EmptyCells.Count > 0 && m_FreezeMoveLock <= 0;
                
                // 處理正在移動的寶石（即使凍結也要處理正在移動的寶石）
                if (hadMovingGems)
                {
                    MoveGems();
                }
                
                // **神魔之塔關鍵：只有在未凍結時才檢查新的掉落機會**
                if (hadEmptyCells)
                {
                    EmptyCheckContinuous();
                }
                
                // 音效處理
                if (hadMovingGems && m_TickingCells.Count == 0 && (m_FallingSoundSource == null || !m_FallingSoundSource.isPlaying))
                {
                    m_FallingSoundSource = GameManager.Instance.PlaySFX(GameManager.Instance.Settings.SoundSettings.FallSound);
                }

                incrementHintTimer = false;
                m_BoardChanged = true;
            }
            // 優先級3：版面穩定後檢查Match（只有步數為0時）
            else if (m_CellToMatchCheck.Count > 0)
            {
                DoMatchCheck();
                incrementHintTimer = false;
                m_BoardChanged = true;
            }
            else
            {
                // **版面完全穩定，檢查是否需要結束攻擊輪次**
                if (m_IsInAttackRound && LevelData.Instance.RemainingMove <= 0)
                {
                    // 重置攻擊輪次追蹤
                    ResetAttackRound();
                }

                // 版面完全穩定，重置第一組標記
                m_FirstMatchGroup = true;

                // **神魔之塔關鍵邏輯：只有步數為0時才進行全版面檢查**
                if (LevelData.Instance.RemainingMove <= 0)
                {
                    bool foundNewMatches = false;
                    
                    int originalMatchCount = m_TickingMatch.Count;
                    DoAllGemMatchCheck();
                    
                    if (m_TickingMatch.Count > originalMatchCount)
                    {
                        foundNewMatches = true;
                        incrementHintTimer = false;
                        m_BoardChanged = true;
                    }
                    
                    if (!foundNewMatches && !GameManager.Instance.GetIsAttacking())
                    {
                        GameManager.Instance.ProcessAttackQueue();
                    }
                }
            }

            // ... 其餘現有邏輯 ...

            if (m_SwipeQueued)
            {
                // **開始新的攻擊輪次**
                StartNewAttackRound();

                CellContent[m_StartSwipe].IncomingGem = CellContent[m_EndSwipe].ContainingGem;
                CellContent[m_EndSwipe].IncomingGem = CellContent[m_StartSwipe].ContainingGem;

                CellContent[m_StartSwipe].ContainingGem = null;
                CellContent[m_EndSwipe].ContainingGem = null;

                m_SwapStage = SwapStage.Forward;
                m_SwappingCells = (m_StartSwipe, m_EndSwipe);
                
                GameManager.Instance.PlaySFX(GameManager.Instance.Settings.SoundSettings.SwipSound);

                m_SwipeQueued = false;
                incrementHintTimer = false;
                m_FirstMatchGroup = true;
            }

            if (m_NewTickingCells.Count > 0)
            {
                m_TickingCells.AddRange(m_NewTickingCells);
                m_NewTickingCells.Clear();
                incrementHintTimer = false;
            }
            
            if (incrementHintTimer)
            {
                if (m_FinalStretch)
                {
                    m_FinalStretch = false;
                    UIHandler.Instance.ShowEnd();
                    return;
                }
                
                if (m_BoardChanged)
                {
                    this.ToggleInput(false);
                    FindAllPossibleMatch();
                    m_BoardChanged = false;
                }
                else
                {
                    if (LevelData.Instance.RemainingMove > 0)
                    {
                        if (!GameManager.Instance.GetIsAttacking())
                        {
                            this.ToggleInput(true);
                        }
                    }
                }

                // 提示系統邏輯...
                if (m_PossibleSwaps.Count > 0)
                {
                    var match = m_PossibleSwaps[m_PickedSwap];
                    if (m_HintIndicator.activeSelf)
                    {
                        var startPos = m_Grid.GetCellCenterWorld(match.StartPosition);
                        var endPos = m_Grid.GetCellCenterWorld(match.StartPosition + match.Direction);

                        var current = m_HintIndicator.transform.position;
                        current = Vector3.MoveTowards(current, endPos, 1.0f * Time.deltaTime);

                        m_HintIndicator.transform.position = current == endPos ? startPos : current;
                    }
                    else
                    {
                        m_SinceLastHint += Time.deltaTime;
                        if (m_SinceLastHint >= GameManager.Instance.Settings.InactivityBeforeHint && m_InputEnabled)
                        {
                            m_HintIndicator.transform.position = m_Grid.GetCellCenterWorld(match.StartPosition);
                        }
                    }
                }
            }
            else
            {
                m_HintIndicator.SetActive(false);
                m_SinceLastHint = 0.0f;
            }

#if UNITY_EDITOR
            if (Input.GetKeyDown(KeyCode.V)) // 按V鍵檢查版面狀態
            {
                ValidateBoardState();
            }
#endif
        }

        void MoveGems()
        {
            // **神魔之塔式同步移動：所有寶石同時移動**
            
            //sort bottom left to top right, so we minimize timing issue
            m_TickingCells.Sort((a, b) =>
            {
                int yCmp = a.y.CompareTo(b.y);
                if (yCmp == 0)
                {
                    return a.x.CompareTo(b.x);
                }
                return yCmp;
            });

            // **修正1：使用更安全的列表處理方式**
            List<Vector3Int> completedMoveCells = new();
            List<Vector3Int> completedBounceCells = new();
            List<Vector3Int> invalidCells = new();

            // **修正2：分離檢測和執行階段**
            for (int i = 0; i < m_TickingCells.Count; i++)
            {
                var cellIdx = m_TickingCells[i];
                
                // 驗證格子是否存在
                if (!CellContent.TryGetValue(cellIdx, out var currentCell))
                {
                    Debug.LogError($"Invalid cell {cellIdx} in ticking cells list!");
                    invalidCells.Add(cellIdx);
                    continue;
                }
                
                var targetPosition = m_Grid.GetCellCenterWorld(cellIdx);
                
                // **修正3：更嚴格的錯誤檢查和自動修復**
                if (currentCell.IncomingGem != null && currentCell.ContainingGem != null)
                {
                    Debug.LogError($"CRITICAL ERROR: Cell {cellIdx} has both incoming and containing gems! " +
                                   $"Incoming: {currentCell.IncomingGem.name}, Containing: {currentCell.ContainingGem.name}");
                    
                    // 智能修復：保留狀態更合理的寶石
                    if (currentCell.IncomingGem.CurrentState == Gem.State.Falling)
                    {
                        // 保留正在掉落的寶石
                        if (currentCell.ContainingGem.CurrentState == Gem.State.Still)
                        {
                            Destroy(currentCell.ContainingGem.gameObject);
                            currentCell.ContainingGem = null;
                        }
                        else
                        {
                            // 兩個都在移動，保留IncomingGem
                            Destroy(currentCell.ContainingGem.gameObject);
                            currentCell.ContainingGem = null;
                        }
                    }
                    else if (currentCell.ContainingGem.CurrentState == Gem.State.Still)
                    {
                        // IncomingGem狀態異常，移除它
                        Destroy(currentCell.IncomingGem.gameObject);
                        currentCell.IncomingGem = null;
                    }
                    else
                    {
                        // 都不正常，保留ContainingGem
                        Destroy(currentCell.IncomingGem.gameObject);
                        currentCell.IncomingGem = null;
                    }
                }
                
                // 處理正在下落的寶石
                if (currentCell.IncomingGem != null && currentCell.IncomingGem.CurrentState == Gem.State.Falling)
                {
                    var gem = currentCell.IncomingGem;
                    gem.TickMoveTimer(Time.deltaTime);

                    var maxDistance = m_VisualSettingReference.FallAccelerationCurve.Evaluate(gem.FallTime) *
                                      Time.deltaTime * m_VisualSettingReference.FallSpeed * gem.SpeedMultiplier;
                    
                    var oldPosition = gem.transform.position;
                    gem.transform.position = Vector3.MoveTowards(oldPosition, targetPosition, maxDistance);

                    // **修正4：更精確和更寬容的到達檢測**
                    float distanceToTarget = Vector3.Distance(gem.transform.position, targetPosition);
                    bool hasReachedTarget = distanceToTarget <= 0.02f || // 稍微放寬容差
                                           (Vector3.Distance(oldPosition, gem.transform.position) < 0.001f && distanceToTarget < 0.5f); // 防止卡住
                    
                    if (hasReachedTarget)
                    {
                        // **強制精確對齊**
                        gem.transform.position = targetPosition;
                        completedMoveCells.Add(cellIdx);
                        
                        Debug.Log($"Gem {gem.name} reached target at {cellIdx}, distance was {distanceToTarget}");
                    }
                }
                // 處理正在彈跳的寶石
                else if (currentCell.ContainingGem != null && currentCell.ContainingGem.CurrentState == Gem.State.Bouncing)
                {
                    var gem = currentCell.ContainingGem;
                    gem.TickMoveTimer(Time.deltaTime);
                    Vector3 center = m_Grid.GetCellCenterWorld(cellIdx);

                    float maxTime = m_VisualSettingReference.BounceCurve.keys[m_VisualSettingReference.BounceCurve.length - 1].time;
                    
                    if (gem.FallTime >= maxTime)
                    {
                        completedBounceCells.Add(cellIdx);
                    }
                    else
                    {
                        gem.transform.position = center + Vector3.up * m_VisualSettingReference.BounceCurve.Evaluate(gem.FallTime);
                        //gem.transform.localScale = new Vector3(1, m_VisualSettingReference.SquishCurve.Evaluate(gem.FallTime), 1);
                    }
                }
                // 處理靜止但位置錯誤的寶石
                else if (currentCell.ContainingGem != null && currentCell.ContainingGem.CurrentState == Gem.State.Still)
                {
                    var gem = currentCell.ContainingGem;
                    var expectedPosition = m_Grid.GetCellCenterWorld(cellIdx);
                    float positionError = Vector3.Distance(gem.transform.position, expectedPosition);
                    
                    if (positionError > 0.05f) // 容忍更小的誤差
                    {
                        Debug.LogWarning($"Correcting mispositioned still gem {gem.name} at {cellIdx}! " +
                                         $"Error: {positionError}, Expected: {expectedPosition}, Actual: {gem.transform.position}");
                        
                        // **強制修正位置和比例**
                        gem.transform.position = expectedPosition;
                        //gem.transform.localScale = Vector3.one;
                    }
                    
                    // 標記為完成（從tick列表中移除）
                    completedMoveCells.Add(cellIdx);
                }
                // 處理其他異常狀態
                else if (currentCell.IncomingGem != null || currentCell.ContainingGem != null)
                {
                    var problematicGem = currentCell.IncomingGem ?? currentCell.ContainingGem;
                    Debug.LogWarning($"Gem {problematicGem.name} at {cellIdx} in unexpected state: {problematicGem.CurrentState}");
                    
                    // 強制修正到正確位置和狀態
                    problematicGem.transform.position = targetPosition;
                    //problematicGem.transform.localScale = Vector3.one;
                    
                    // 如果是IncomingGem，轉換為ContainingGem
                    if (currentCell.IncomingGem != null)
                    {
                        currentCell.ContainingGem = currentCell.IncomingGem;
                        currentCell.IncomingGem = null;
                        currentCell.ContainingGem.MoveTo(cellIdx);
                    }
                    
                    completedMoveCells.Add(cellIdx);
                }
                else
                {
                    // 空格子不應該在tick列表中
                    Debug.LogWarning($"Empty cell {cellIdx} found in ticking cells list!");
                    invalidCells.Add(cellIdx);
                }
            }

            // **修正5：安全地移除完成的格子**
            // 先移除無效格子
            foreach (var invalidCell in invalidCells)
            {
                m_TickingCells.Remove(invalidCell);
            }
            
            // 處理完成移動的格子
            foreach (var cellIdx in completedMoveCells)
            {
                // 安全移除（可能已經被無效格子移除步驟移除了）
                m_TickingCells.Remove(cellIdx);
                
                var currentCell = CellContent[cellIdx];
                
                // 如果有IncomingGem，轉換為ContainingGem
                if (currentCell.IncomingGem != null)
                {
                    var gem = currentCell.IncomingGem;
                    
                    // **修正6：原子性狀態轉換**
                    currentCell.IncomingGem = null;
                    currentCell.ContainingGem = gem;
                    gem.MoveTo(cellIdx);
                    
                    // **強制確保位置完全同步**
                    gem.transform.position = m_Grid.GetCellCenterWorld(cellIdx);
                    //gem.transform.localScale = Vector3.one;
                    
                    Debug.Log($"Gem {gem.name} settled at {cellIdx}, checking for continuous fall");
        
                    // 檢查是否需要繼續下落
                    CheckContinuousFall(cellIdx, gem);
                }
            }
            
            // 處理完成彈跳的格子
            foreach (var cellIdx in completedBounceCells)
            {
                // 安全移除
                m_TickingCells.Remove(cellIdx);
                
                var currentCell = CellContent[cellIdx];
                if (currentCell.ContainingGem != null)
                {
                    var gem = currentCell.ContainingGem;
                    
                    // **修正7：確保彈跳結束後完全對齊**
                    var exactPosition = m_Grid.GetCellCenterWorld(cellIdx);
                    gem.transform.position = exactPosition;
                    //gem.transform.localScale = Vector3.one;
                    gem.StopBouncing();
                    m_CellToMatchCheck.Add(cellIdx);
                    
                    Debug.Log($"Gem {gem.name} finished bouncing at {cellIdx}");
                }
            }
        }

        /// <summary>
        /// 增強版的持續掉落檢查方法 - 包含凍結檢查和神魔之塔連續掉落邏輯
        /// </summary>
        void CheckContinuousFall(Vector3Int cellIdx, Gem gem)
        {
            // **關鍵修正：加入凍結狀態檢查**
            if (m_FreezeMoveLock > 0)
            {
                // 如果被凍結，寶石應該停止並開始彈跳
                gem.transform.position = m_Grid.GetCellCenterWorld(cellIdx); // 確保位置精確
                m_NewTickingCells.Add(cellIdx);
                gem.StopFalling();
                return;
            }

            var currentCell = CellContent[cellIdx];

            // **修正：驗證和修正寶石狀態一致性**
            if (currentCell.ContainingGem != gem)
            {
                Debug.LogError($"CRITICAL: Gem {gem.name} at {cellIdx} not properly registered in cell! " +
                               $"Cell contains: {currentCell.ContainingGem?.name ?? "null"}");

                // 強制修正狀態
                currentCell.ContainingGem = gem;
                currentCell.IncomingGem = null;
                gem.MoveTo(cellIdx);
            }

            // **確保寶石位置精確**
            var expectedPosition = m_Grid.GetCellCenterWorld(cellIdx);
            if (Vector3.Distance(gem.transform.position, expectedPosition) > 0.01f)
            {
                Debug.LogWarning($"Correcting gem position before fall check: {gem.transform.position} -> {expectedPosition}");
                gem.transform.position = expectedPosition;
            }

            Vector3Int targetCell = Vector3Int.zero;
            float speedMultiplier = 1.0f;
            bool canContinueFall = false;

            // 檢查直接下落
            var belowCell = cellIdx + Vector3Int.down;
            if (CellContent.TryGetValue(belowCell, out var belowContent) && belowContent.IsEmpty())
            {
                targetCell = belowCell;
                speedMultiplier = 1.0f;
                canContinueFall = true;
            }
            // 檢查斜向下落
            else
            {
                // 檢查左下
                var belowLeftCell = cellIdx + Vector3Int.down + Vector3Int.left;
                if ((!CellContent.TryGetValue(cellIdx + Vector3Int.left, out var leftCell) || leftCell.BlockFall) &&
                    CellContent.TryGetValue(belowLeftCell, out var belowLeftContent) && belowLeftContent.IsEmpty())
                {
                    targetCell = belowLeftCell;
                    speedMultiplier = 1.41421356237f;
                    canContinueFall = true;
                }
                // 檢查右下
                else
                {
                    var belowRightCell = cellIdx + Vector3Int.down + Vector3Int.right;
                    if ((!CellContent.TryGetValue(cellIdx + Vector3Int.right, out var rightCell) || rightCell.BlockFall) &&
                        CellContent.TryGetValue(belowRightCell, out var belowRightContent) && belowRightContent.IsEmpty())
                    {
                        targetCell = belowRightCell;
                        speedMultiplier = 1.41421356237f;
                        canContinueFall = true;
                    }
                }
            }

            if (canContinueFall)
            {
                Debug.Log($"Gem {gem.name} continues falling from {cellIdx} to {targetCell}");

                // **原子性狀態轉換**
                currentCell.ContainingGem = null;
                CellContent[targetCell].IncomingGem = gem;

                // 重新開始掉落計時
                gem.StartMoveTimer();
                gem.SpeedMultiplier = speedMultiplier;

                m_NewTickingCells.Add(targetCell);

                // 立即更新空格狀態
                if (!m_EmptyCells.Contains(cellIdx))
                {
                    m_EmptyCells.Add(cellIdx);
                }

                // 檢查生成器
                if (SpawnerPosition.Contains(cellIdx + Vector3Int.up))
                {
                    ActivateSpawnerAt(cellIdx);
                }
            }
            else
            {
                Debug.Log($"Gem {gem.name} stops falling at {cellIdx}, starting bounce");

                // **確保停止位置完全精確**
                gem.transform.position = expectedPosition;
                //gem.transform.localScale = Vector3.one;

                // 停止下落，開始彈跳
                m_NewTickingCells.Add(cellIdx);
                gem.StopFalling();
            }
        }

        void MatchTicking()
        {
            // 按創建順序處理 Match，確保順序消除
            if (m_TickingMatch.Count > 0)
            {
                var currentMatch = m_TickingMatch[0]; // 只處理第一個Match
                
                if (!currentMatch.ForcedDeletion)
                {
                    ProcessGroupDeletion(currentMatch);
                }
                else
                {
                    // 強制刪除保持原有邏輯
                    ProcessForcedDeletion(currentMatch, 0);
                }
            }
        }

        /// <summary>
        /// 處理組級刪除（神魔之塔模式 - 一組一組消除）
        /// </summary>
        void ProcessGroupDeletion(Match match)
        {
            // 第一組無延遲，後續組有延遲
            float actualDelay = m_FirstMatchGroup ? 0.0f : match.GroupDeletionDelay;

            match.DeletionTimer += Time.deltaTime;

            if (!match.IsGroupDeleted && match.DeletionTimer >= actualDelay)
            {
                Debug.Log($"Deleting group of {match.MatchingGem.Count} gems of type {match.GemType} (First group: {m_FirstMatchGroup})");

                // **新增：播放消除音效**
                if (GameManager.Instance.Settings.SoundSettings.MatchSound != null)
                {
                    var soundSettings = GameManager.Instance.Settings.SoundSettings;

                    // 根據消除數量計算變化
                    float pitchVariation = match.DeletedCount * soundSettings.MatchSoundPitchVariation;
                    float volumeVariation = match.DeletedCount * soundSettings.MatchSoundVolumeVariation;

                    float finalPitch = soundSettings.MatchSoundBasePitch + pitchVariation;
                    float finalVolume = Mathf.Clamp01(soundSettings.MatchSoundBaseVolume + volumeVariation);

                    GameManager.Instance.PlaySFX(soundSettings.MatchSound, finalPitch, finalVolume);
                }

                // 同時刪除這一組的所有寶石
                for (int j = match.MatchingGem.Count - 1; j >= 0; j--)
                {
                    var gemIdx = match.MatchingGem[j];

                    if (CellContent.TryGetValue(gemIdx, out var cell) && cell.ContainingGem != null)
                    {
                        var gem = cell.ContainingGem;

                        // 停止跳躍動畫
                        if (gem.CurrentState == Gem.State.Bouncing)
                        {
                            if (m_TickingCells.Contains(gemIdx)) m_TickingCells.Remove(gemIdx);
                            if (m_NewTickingCells.Contains(gemIdx)) m_NewTickingCells.Remove(gemIdx);

                            gem.transform.position = m_Grid.GetCellCenterWorld(gemIdx);
                            //gem.transform.localScale = Vector3.one;
                            gem.StopBouncing();
                        }

                        // 播放消除特效
                        if (gem.CurrentState != Gem.State.Disappearing)
                        {
                            foreach (var matchEffectPrefab in gem.MatchEffectPrefabs)
                            {
                                GameManager.Instance.PoolSystem.PlayInstanceAt(matchEffectPrefab, m_Grid.GetCellCenterWorld(gem.CurrentIndex));
                            }

                            gem.gameObject.SetActive(false);
                            gem.Destroyed();
                        }

                        // 刪除寶石
                        Destroy(gem.gameObject);
                        cell.ContainingGem = null;

                        // 處理回調
                        if (m_CellsCallbacks.TryGetValue(gemIdx, out var clbk))
                        {
                            clbk.Invoke();
                        }

                        match.DeletedCount++;

                        // 處理獎勵寶石生成
                        if (match.SpawnedBonus != null && match.OriginPoint == gemIdx)
                        {
                            NewGemAt(match.OriginPoint, match.SpawnedBonus);
                        }
                        else
                        {
                            m_EmptyCells.Add(gemIdx);
                        }
                    }

                    // 從列表中移除已刪除的寶石
                    match.MatchingGem.RemoveAt(j);
                }

                // 生成金幣（4個以上）
                /*
                if (match.DeletedCount >= 4)
                {
                    GameManager.Instance.ChangeCoins(1);
                    GameManager.Instance.PoolSystem.PlayInstanceAt(GameManager.Instance.Settings.VisualSettings.CoinVFX,
                        m_Grid.GetCellCenterWorld(match.OriginPoint));
                }
                */

                // 標記這一組已刪除
                match.IsGroupDeleted = true;

                // 加入攻擊隊列
                if (match.GemType >=0 && match.GemType <=5)
                {
                    GameManager.Instance.QueueAttack(match.GemType, match.DeletedCount, m_Grid.GetCellCenterWorld(match.OriginPoint));
                    UIHandler.Instance.ShowDamageText(match.GemType, match.DeletedCount, m_Grid.GetCellCenterWorld(match.OriginPoint));
                }

                // 從列表中移除這個Match
                m_TickingMatch.RemoveAt(0);

                // 標記已經不是第一組了
                if (m_FirstMatchGroup)
                {
                    m_FirstMatchGroup = false;
                }

                // 消除後版面變得不穩定，需要重新檢查掉落
                m_BoardStabilized = false;
            }
        }

        /// <summary>
        /// 處理強制刪除（保持原有邏輯）
        /// </summary>
        void ProcessForcedDeletion(Match match, int matchIndex)
        {
            const float deletionSpeed = 1.0f / 0.3f;
            match.DeletionTimer += Time.deltaTime * deletionSpeed;
            
            for(int j = 0; j < match.MatchingGem.Count; j++)
            {
                var gemIdx = match.MatchingGem[j];
                
                if (!CellContent.TryGetValue(gemIdx, out var cell) || cell.ContainingGem == null)
                {
                    match.MatchingGem.RemoveAt(j);
                    j--;
                    continue;
                }
                
                var gem = cell.ContainingGem;

                if (gem.CurrentState == Gem.State.Bouncing)
                {
                    if(m_TickingCells.Contains(gemIdx)) m_TickingCells.Remove(gemIdx);
                    if(m_NewTickingCells.Contains(gemIdx)) m_NewTickingCells.Remove(gemIdx);
                    
                    gem.transform.position = m_Grid.GetCellCenterWorld(gemIdx);
                    //gem.transform.localScale = Vector3.one;
                    gem.StopBouncing();
                }

                // 強制刪除或計時器結束
                if (match.DeletionTimer > 1.0f)
                {
                    Destroy(cell.ContainingGem.gameObject);
                    cell.ContainingGem = null;
                
                    if (cell.Obstacle != null)
                    {
                        cell.Obstacle.Clear();
                    }
                
                    match.MatchingGem.RemoveAt(j);
                    j--;

                    match.DeletedCount += 1;

                    /*
                    if (match.DeletedCount >= 4)
                    {
                        GameManager.Instance.ChangeCoins(1);
                        GameManager.Instance.PoolSystem.PlayInstanceAt(GameManager.Instance.Settings.VisualSettings.CoinVFX,
                            gem.transform.position);
                    }
                    */

                    if (match.SpawnedBonus != null && match.OriginPoint == gemIdx)
                    {
                        NewGemAt(match.OriginPoint, match.SpawnedBonus);
                    }
                    else
                    {
                        m_EmptyCells.Add(gemIdx);
                    }

                    if (gem.CurrentState != Gem.State.Disappearing)
                    {
                        foreach (var matchEffectPrefab in gem.MatchEffectPrefabs)
                        {
                            GameManager.Instance.PoolSystem.PlayInstanceAt(matchEffectPrefab, m_Grid.GetCellCenterWorld(gem.CurrentIndex));
                        }

                        gem.gameObject.SetActive(false);
                        gem.Destroyed();
                    }
                }
                else if(gem.CurrentState != Gem.State.Disappearing)
                {
                    foreach (var matchEffectPrefab in gem.MatchEffectPrefabs)
                    {
                        GameManager.Instance.PoolSystem.PlayInstanceAt(matchEffectPrefab, m_Grid.GetCellCenterWorld(gem.CurrentIndex));
                    }

                    gem.gameObject.SetActive(false);
                    gem.Destroyed();
                }
            }

            if (match.MatchingGem.Count == 0)
            {
                if (match.GemType >= 0 && match.GemType <= 5)
                {
                    GameManager.Instance.QueueAttack(match.GemType, match.DeletedCount, m_Grid.GetCellCenterWorld(match.OriginPoint));
                    UIHandler.Instance.ShowDamageText(match.GemType, match.DeletedCount, m_Grid.GetCellCenterWorld(match.OriginPoint));
                }

                m_TickingMatch.RemoveAt(matchIndex);
            }
        }

        public void DestroyGem(Vector3Int cell, bool forcedDeletion = false)
        {
            if(CellContent[cell].ContainingGem?.CurrentMatch != null)
                return;

            var match = new Match()
            {
                DeletionTimer = 0.0f,
                MatchingGem = new List<Vector3Int> { cell },
                OriginPoint = cell,
                GemType = CellContent[cell].ContainingGem.GemType,
                SpawnedBonus = null,
                ForcedDeletion = forcedDeletion
            };

            CellContent[cell].ContainingGem.CurrentMatch = match;
        
            m_TickingMatch.Add(match);
        }

        public Vector3 GetCellCenter(Vector3Int cell)
        {
            return m_Grid.GetCellCenterWorld(cell);
        }

        public Vector3Int WorldToCell(Vector3 pos)
        {
            return m_Grid.WorldToCell(pos);
        }

        public void AddNewBoardAction(IBoardAction action)
        {
            m_BoardActions.Add(action);
        }

        //useful for bonus, this will create a new match and you can add anything you want to it.
        public Match CreateCustomMatch(Vector3Int newCell)
        {
            var gem = CellContent[newCell].ContainingGem;

            var newMatch = new Match()
            {
                DeletionTimer = 0.0f,
                MatchingGem = new(),
                OriginPoint = newCell,
                GemType = gem != null ? gem.GemType : -1,
                SpawnedBonus = null
            };
        
            m_TickingMatch.Add(newMatch);

            return newMatch;
        }

        void EmptyCheck()
        {
            if (m_FreezeMoveLock > 0)
                return;
    
            // **完全重新設計的同步掉落系統**
    
            // 步驟1：找到所有真正空的格子
            List<Vector3Int> actualEmptyCells = new();
            for (int i = m_EmptyCells.Count - 1; i >= 0; i--)
            {
                var emptyCell = m_EmptyCells[i];
                if (!CellContent[emptyCell].IsEmpty())
                {
                    m_EmptyCells.RemoveAt(i);
                }
                else
                {
                    actualEmptyCells.Add(emptyCell);
                }
            }
            
            if (actualEmptyCells.Count == 0)
                return;
            
            // 步驟2：為每個空格找到最佳的寶石來源，並計算所有掉落路徑
            Dictionary<Vector3Int, (Vector3Int source, Gem gem, float speed)> fallPlan = new();
            HashSet<Vector3Int> usedSources = new(); // 防止一個寶石被多個空格使用
    
            // 按照從下到上、從左到右的順序處理空格（重力優先）
            actualEmptyCells.Sort((a, b) => 
            {
                int yCompare = a.y.CompareTo(b.y); // 下面的優先
                return yCompare != 0 ? yCompare : a.x.CompareTo(b.x); // 左邊的優先
            });
            
            foreach (var emptyCell in actualEmptyCells)
            {
                Vector3Int bestSource = Vector3Int.zero;
                Gem bestGem = null;
                float bestSpeed = 1.0f;
                int bestPriority = int.MaxValue;
                
                // 檢查所有可能的來源（直上、右上、左上、生成器）
                var candidates = new[]
                {
                    (emptyCell + Vector3Int.up, 1.0f, 1), // 直上：優先級最高
                    (emptyCell + Vector3Int.up + Vector3Int.right, 1.41421356237f, 2), // 右上
                    (emptyCell + Vector3Int.up + Vector3Int.left, 1.41421356237f, 3)    // 左上
                };
                
                foreach (var (sourcePos, speed, priority) in candidates)
                {
                    // 跳過已經被使用的來源
                    if (usedSources.Contains(sourcePos))
                        continue;
                        
                    if (!CellContent.TryGetValue(sourcePos, out var sourceCell))
                        continue;
                    
                    // 檢查直接掉落
                    if (priority == 1 && sourceCell.ContainingGem != null && sourceCell.CanFall)
                    {
                        if (priority < bestPriority)
                        {
                            bestSource = sourcePos;
                            bestGem = sourceCell.ContainingGem;
                            bestSpeed = speed;
                            bestPriority = priority;
                        }
                    }
                    // 檢查斜向掉落（需要確認阻擋條件）
                    else if (priority > 1 && sourceCell.ContainingGem != null && sourceCell.CanFall)
                    {
                        // 檢查斜向掉落的條件
                        Vector3Int blockingPos = emptyCell + Vector3Int.up;
                        bool canDiagonalFall = false;
                        
                        if (CellContent.TryGetValue(blockingPos, out var blockingCell))
                        {
                            canDiagonalFall = blockingCell.BlockFall || blockingCell.ContainingGem != null;
                        }
                        else
                        {
                            canDiagonalFall = true; // 沒有直上格子，可以斜向掉落
                        }
                        
                        if (canDiagonalFall && priority < bestPriority)
                        {
                            bestSource = sourcePos;
                            bestGem = sourceCell.ContainingGem;
                            bestSpeed = speed;
                            bestPriority = priority;
                        }
                    }
                }
                
                // 如果找到了寶石來源，記錄掉落計劃
                if (bestGem != null)
                {
                    fallPlan[emptyCell] = (bestSource, bestGem, bestSpeed);
                    usedSources.Add(bestSource);
                }
                // 檢查是否需要從生成器生成
                else if (SpawnerPosition.Contains(emptyCell + Vector3Int.up))
                {
                    // 直接生成，不加入掉落計劃
                    ActivateSpawnerAt(emptyCell);
                }
            }
            
            // 步驟3：同時執行所有掉落計劃
            foreach (var kvp in fallPlan)
            {
                var emptyCell = kvp.Key;
                var (sourceCell, gem, speed) = kvp.Value;
                
                // 設定寶石開始掉落
                CellContent[emptyCell].IncomingGem = gem;
                CellContent[sourceCell].ContainingGem = null;
                
                gem.StartMoveTimer();
                gem.SpeedMultiplier = speed;
                
                // 添加到移動列表
                m_NewTickingCells.Add(emptyCell);
                
                // 更新空格狀態
                m_EmptyCells.Remove(emptyCell);
                if (!m_EmptyCells.Contains(sourceCell) && !fallPlan.ContainsKey(sourceCell))
                {
                    m_EmptyCells.Add(sourceCell);
                }
            }
        }

        /// <summary>
        /// 神魔之塔式連續重力檢查：每幀都檢查新的掉落機會
        /// </summary>
        void EmptyCheckContinuous()
        {
            // 找到所有真正空的格子
            List<Vector3Int> actualEmptyCells = new();
            for (int i = m_EmptyCells.Count - 1; i >= 0; i--)
            {
                var emptyCell = m_EmptyCells[i];
                if (!CellContent[emptyCell].IsEmpty())
                {
                    m_EmptyCells.RemoveAt(i);
                }
                else
                {
                    actualEmptyCells.Add(emptyCell);
                }
            }

            if (actualEmptyCells.Count == 0)
                return;

            // **神魔之塔關鍵：即時處理每個空格**
            // 不需要等待所有寶石停止，立即處理可用的掉落
            foreach (var emptyCell in actualEmptyCells)
            {
                Vector3Int bestSource = Vector3Int.zero;
                Gem bestGem = null;
                float bestSpeed = 1.0f;
                int bestPriority = int.MaxValue;

                // 檢查所有可能的來源
                var candidates = new[]
                {
                    (emptyCell + Vector3Int.up, 1.0f, 1), // 直上：優先級最高
                    (emptyCell + Vector3Int.up + Vector3Int.right, 1.41421356237f, 2), // 右上
                    (emptyCell + Vector3Int.up + Vector3Int.left, 1.41421356237f, 3)    // 左上
                };

                foreach (var (sourcePos, speed, priority) in candidates)
                {
                    if (!CellContent.TryGetValue(sourcePos, out var sourceCell))
                        continue;

                    // **關鍵改進：檢查寶石是否可以立即掉落**
                    // 不等待移動完成，直接檢查靜止的寶石
                    if (sourceCell.ContainingGem != null &&
                        sourceCell.CanFall &&
                        sourceCell.ContainingGem.CurrentState == Gem.State.Still &&
                        !m_TickingCells.Contains(sourcePos))
                    {
                        if (priority == 1) // 直接掉落
                        {
                            if (priority < bestPriority)
                            {
                                bestSource = sourcePos;
                                bestGem = sourceCell.ContainingGem;
                                bestSpeed = speed;
                                bestPriority = priority;
                            }
                        }
                        else // 斜向掉落
                        {
                            Vector3Int blockingPos = emptyCell + Vector3Int.up;
                            bool canDiagonalFall = false;

                            if (CellContent.TryGetValue(blockingPos, out var blockingCell))
                            {
                                canDiagonalFall = blockingCell.BlockFall || blockingCell.ContainingGem != null;
                            }
                            else
                            {
                                canDiagonalFall = true;
                            }

                            if (canDiagonalFall && priority < bestPriority)
                            {
                                bestSource = sourcePos;
                                bestGem = sourceCell.ContainingGem;
                                bestSpeed = speed;
                                bestPriority = priority;
                            }
                        }
                    }
                }

                // 立即開始掉落
                if (bestGem != null)
                {
                    CellContent[emptyCell].IncomingGem = bestGem;
                    CellContent[bestSource].ContainingGem = null;

                    bestGem.StartMoveTimer();
                    bestGem.SpeedMultiplier = bestSpeed;

                    m_NewTickingCells.Add(emptyCell);

                    m_EmptyCells.Remove(emptyCell);
                    if (!m_EmptyCells.Contains(bestSource))
                    {
                        m_EmptyCells.Add(bestSource);
                    }
                }
                // 檢查生成器
                else if (SpawnerPosition.Contains(emptyCell + Vector3Int.up))
                {
                    ActivateSpawnerAt(emptyCell);
                }
            }
        }

        bool DoCheck(Vector3Int startCell, bool createMatch = true)
        {
            // in the case we call this with an empty cell. Shouldn't happen, but let's be safe
            if (!CellContent.TryGetValue(startCell, out var centerGem) || centerGem.ContainingGem == null)
                return false;

            //we ignore that gem if it's already part of another match.
            if (centerGem.ContainingGem.CurrentMatch != null)
                return false;

            Vector3Int[] offsets = new[]        {
                Vector3Int.up, Vector3Int.right, Vector3Int.down, Vector3Int.left
            };

            //First find all the connected gem of the same type
            List<Vector3Int> gemList = new List<Vector3Int>();
            List<Vector3Int> checkedCells = new();

            Queue<Vector3Int> toCheck = new();
            toCheck.Enqueue(startCell);

            while (toCheck.Count > 0)
            {
                var current = toCheck.Dequeue();

                gemList.Add(current);
                checkedCells.Add(current);

                foreach (var dir in offsets)
                {
                    var nextCell = current + dir;

                    if (checkedCells.Contains(nextCell))
                        continue;

                    if (CellContent.TryGetValue(current + dir, out var content)
                        && content.CanMatch()
                        && content.ContainingGem.CurrentMatch == null
                        && content.ContainingGem.GemType == centerGem.ContainingGem.GemType)
                    {
                        toCheck.Enqueue(nextCell);
                    }
                }
            }

            //we try to fit any bonus shapes in
            List<Vector3Int> temporaryShapeMatch = new();
            MatchShape matchedShape = null;
            List<BonusGem> matchedBonusGem = new();
            foreach (var bonusGem in GameManager.Instance.Settings.BonusSettings.Bonuses)
            {
                foreach (var shape in bonusGem.Shapes)
                {
                    if (shape.FitIn(gemList, ref temporaryShapeMatch))
                    {
                        if (matchedShape == null || matchedShape.Cells.Count < shape.Cells.Count)
                        {
                            matchedShape = shape;
                            //we have a new shape that have more gem, so we clear our existing list of bonus
                            matchedBonusGem.Clear();
                            matchedBonusGem.Add(bonusGem);
                        }
                        else if (matchedShape.Cells.Count == shape.Cells.Count)
                        {
                            //this new bonus have exactly the same number of the existing bonus, so become a new possible bonus
                            matchedBonusGem.Add(bonusGem);
                        }
                    }
                }
            }

            //-- now we build a list of all line of 3+ gems
            List<Vector3Int> lineList = new();

            foreach (var idx in gemList)
            {
                //for each dir (up/down/left/right) if there is no gem in that dir, that mean this could be the start of
                //a matching line, so we check in the opposite direction till we have no more gem
                foreach (var dir in offsets)
                {
                    if (!gemList.Contains(idx + dir))
                    {
                        var currentList = new List<Vector3Int>() { idx };
                        var next = idx - dir;
                        while (gemList.Contains(next))
                        {
                            currentList.Add(next);
                            next -= dir;
                        }

                        if (currentList.Count >= 3)
                        {
                            lineList = currentList;
                        }
                    }
                }
            }

            //no lines and no bonus match, so there is no match in that.
            if (lineList.Count == 0 && temporaryShapeMatch.Count == 0)
                return false;

            // **關鍵修正：只有在步數為0時創建Match**
            if (createMatch && LevelData.Instance.RemainingMove <= 0)
            {
                var finalMatch = CreateCustomMatch(startCell);
                finalMatch.SpawnedBonus = matchedBonusGem.Count == 0 ? null : matchedBonusGem[Random.Range(0, matchedBonusGem.Count)];

                foreach (var cell in lineList)
                {
                    if (m_MatchedCallback.TryGetValue(cell, out var clbk))
                        clbk.Invoke();

                    if(CellContent[cell].CanDelete())
                        finalMatch.AddGem(CellContent[cell].ContainingGem);
                }

                foreach (var cell in temporaryShapeMatch)
                {
                    if (m_MatchedCallback.TryGetValue(cell, out var clbk))
                        clbk.Invoke();
                    
                    if(CellContent[cell].CanDelete())
                        finalMatch.AddGem(CellContent[cell].ContainingGem);
                }

                UIHandler.Instance.TriggerCharacterAnimation(UIHandler.CharacterAnimation.Match);
            }

            return true;
        }

        void CheckInput()
        {
            // **關鍵修正：當步數為0時直接返回，不處理任何輸入**
            if (!m_InputEnabled || LevelData.Instance.RemainingMove <= 0)
                return;
            
            var mainCam = Camera.main;
        
            var pressedThisFrame = GameManager.Instance.ClickAction.WasPressedThisFrame();
            var releasedThisFrame = GameManager.Instance.ClickAction.WasReleasedThisFrame();
        
            var clickPos = GameManager.Instance.ClickPosition.ReadValue<Vector2>();
            var worldPos = mainCam.ScreenToWorldPoint(clickPos);
            worldPos.z = 0;
            
            if (m_HoldTrailInstance.gameObject.activeSelf)
            {
                m_HoldTrailInstance.transform.position = worldPos;
            }
        
            if (pressedThisFrame)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                //if the debug menu is open we instantiate the selected gem in the click cell
                if (UIHandler.Instance.DebugMenuOpen)
                {
                    if (UIHandler.Instance.SelectedDebugGem != null)
                    {
                        var clickedCell = m_Grid.WorldToCell(Camera.main.ScreenToWorldPoint(clickPos));
                        if (CellContent.TryGetValue(clickedCell, out var cellContent))
                        {
                            if (cellContent.ContainingGem != null)
                            {
                                Destroy(cellContent.ContainingGem.gameObject);
                            }

                            NewGemAt(clickedCell, UIHandler.Instance.SelectedDebugGem);
                        }
                    }
                
                    return;
                }
#endif
                //if we had an activated bonus, clicking somewhere will use it 
                if (m_ActivatedBonus != null)
                {
                    var clickedCell = m_Grid.WorldToCell(mainCam.ScreenToWorldPoint(clickPos));
                    if (CellContent.TryGetValue(clickedCell, out var content) && content.ContainingGem != null)
                    {
                        GameManager.Instance.UseBonusItem(m_ActivatedBonus, clickedCell);
                        m_ActivatedBonus = null;
                        return;
                    }
                }
            
                m_StartClickPosition = clickPos;
                
                var worldStart = mainCam.ScreenToWorldPoint(m_StartClickPosition);
                var startCell = m_Grid.WorldToCell(worldStart);

                if (CellContent.ContainsKey(startCell))
                {
                    if (m_GemHoldVFXInstance != null)
                    {
                        m_GemHoldVFXInstance.transform.position = m_Grid.GetCellCenterWorld(startCell);
                        m_GemHoldVFXInstance.gameObject.SetActive(true);
                    }

                    if (m_HoldTrailInstance)
                    {
                        m_HoldTrailInstance.transform.position = worldPos;
                        m_HoldTrailInstance.gameObject.SetActive(true);
                    }
                }
            }
            else if (releasedThisFrame)
            {
                //m_IsHoldingTouch = false;
                if(m_GemHoldVFXInstance != null) m_GemHoldVFXInstance.gameObject.SetActive(false);
                if(m_HoldTrailInstance != null) m_HoldTrailInstance.gameObject.SetActive(false);
                
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (UIHandler.Instance.DebugMenuOpen)
                {
                    return;
                }
#endif
                //early exit if we already have a swipe queued or in progress, only one can happen at once
                if (m_SwipeQueued || m_SwapStage != SwapStage.None)
                    return;
                
                float clickDelta = Time.time - m_LastClickTime;
                m_LastClickTime = Time.time;

                var worldStart = mainCam.ScreenToWorldPoint(m_StartClickPosition);
                var startCell = m_Grid.WorldToCell(worldStart);
                startCell.z = 0;
            
                //if last than .3 second since last click, this is a double click, activate the gem if that is a gem.
                if (clickDelta < 0.3f)
                {
                    if (CellContent.TryGetValue(startCell, out var content) 
                        && content.ContainingGem != null 
                        && content.ContainingGem.Usable
                        && content.ContainingGem.CurrentMatch == null)
                    {
                        content.ContainingGem.Use(null);
                        return;
                    }
                }

                var endWorldPos = mainCam.ScreenToWorldPoint(clickPos);
            
                //we compute the swipe in world position as then a swipe of 1 is the distance between 2 cell
                var swipe = endWorldPos - worldStart;
                if (swipe.sqrMagnitude < 0.5f * 0.5f)
                {
                    return;
                }

                //the starting cell isn't a valid cell, so we exit
                if (!CellContent.TryGetValue(startCell, out var startCellContent) 
                    || !startCellContent.CanBeMoved)
                {
                    return;
                }

                var endCell = startCell;
            
                if (Mathf.Abs(swipe.x) > Mathf.Abs(swipe.y))
                {
                    if (swipe.x < 0)
                    {
                        endCell += Vector3Int.left;
                    }
                    else
                    {
                        endCell += Vector3Int.right;
                    }
                }
                else
                {
                    if (swipe.y > 0)
                    {
                        endCell += Vector3Int.up;
                    }
                    else
                    {
                        endCell += Vector3Int.down;
                    }
                }

                //the ending cell isn't a valid cell, exit
                if (!CellContent.TryGetValue(endCell, out var endCellContent) || !endCellContent.CanBeMoved)
                    return;
                
                //both work so we lock them so they cannot be deleted or moved until the swap end
                startCellContent.Locked = true;
                endCellContent.Locked = true;
                
                //we make sure to remove those cell from the ticking cell if they are in (we swipped as it was falling)

                m_SwipeQueued = true;
                m_StartSwipe = startCell;
                m_EndSwipe = endCell;
            }
        }

        public void ActivateBonusItem(BonusItem item)
        {
            m_ActivatedBonus = item;
        }

        void FindAllPossibleMatch()
        {
            //TODO : instead of going over every gems just do it on moved gems for optimization
        
            m_PossibleSwaps.Clear();
        
            //we use a double loop instead of directly querying the cells, so we access them in increasing x then y coordinate
            //this allow to just have to test swapping upward then right, as down and left will have been tested by previous
            //gem already

            for (int y = m_BoundsInt.yMin; y <= m_BoundsInt.yMax; ++y)
            {
                for (int x = m_BoundsInt.xMin; x <= m_BoundsInt.xMax; ++x)
                {
                    var idx = new Vector3Int(x, y, 0);
                    if (CellContent.TryGetValue(idx, out var cell) && cell.CanBeMoved)
                    {
                        var topIdx = idx + Vector3Int.up;
                        var rightIdx = idx + Vector3Int.right;
                    
                        if (CellContent.TryGetValue(topIdx, out var topCell) && topCell.CanBeMoved)
                        {
                            //swap the cell
                            (CellContent[idx].ContainingGem, CellContent[topIdx].ContainingGem) = (
                                CellContent[topIdx].ContainingGem, CellContent[idx].ContainingGem);
                        
                            if (DoCheck(topIdx, false))
                            {
                                m_PossibleSwaps.Add(new PossibleSwap()
                                {
                                    StartPosition = idx,
                                    Direction = Vector3Int.up
                                });
                            }

                            if (DoCheck(idx, false))
                            {
                                m_PossibleSwaps.Add(new PossibleSwap()
                                {
                                    StartPosition = topIdx,
                                    Direction = Vector3Int.down
                                });
                            }
                        
                            //swap back
                            (CellContent[idx].ContainingGem, CellContent[topIdx].ContainingGem) = (
                                CellContent[topIdx].ContainingGem, CellContent[idx].ContainingGem);
                        }
                    
                        if (CellContent.TryGetValue(rightIdx, out var rightCell) && rightCell.CanBeMoved)
                        {
                            //swap the cell
                            (CellContent[idx].ContainingGem, CellContent[rightIdx].ContainingGem) = (
                                CellContent[rightIdx].ContainingGem, CellContent[idx].ContainingGem);
                        
                            if (DoCheck(rightIdx, false))
                            {
                                m_PossibleSwaps.Add(new PossibleSwap()
                                {
                                    StartPosition = idx,
                                    Direction = Vector3Int.right
                                });
                            }

                            if (DoCheck(idx, false))
                            {
                                m_PossibleSwaps.Add(new PossibleSwap()
                                {
                                    StartPosition = rightIdx,
                                    Direction = Vector3Int.left
                                });
                            }
                        
                            //swap back
                            (CellContent[idx].ContainingGem, CellContent[rightIdx].ContainingGem) = (
                                CellContent[rightIdx].ContainingGem, CellContent[idx].ContainingGem);
                        }
                    }
                }
            }


            m_PickedSwap = Random.Range(0, m_PossibleSwaps.Count);
        }

        void DoMatchCheck()
        {
            foreach (var cell in m_CellToMatchCheck)
            {
                DoCheck(cell);
            }

            m_CellToMatchCheck.Clear();
        }

        void DoAllGemMatchCheck()
        {
            foreach (var cell in CellContent.Keys)
            {
                DoCheck(cell);
            }
        }

        void DrawDebugCross(Vector3 center)
        {
            Debug.DrawLine(center + Vector3.left * 0.5f + Vector3.up * 0.5f,
                center + Vector3.right * 0.5f + Vector3.down * 0.5f);
            Debug.DrawLine(center + Vector3.left * 0.5f - Vector3.up * 0.5f,
                center + Vector3.right * 0.5f - Vector3.down * 0.5f);
        }

        //if gemPrefab is null, will pick a random gem from the existing one
        Gem NewGemAt(Vector3Int cell, Gem gemPrefab)
        {
            if (gemPrefab == null)
                gemPrefab = ExistingGems[Random.Range(0, ExistingGems.Length)];

            if (gemPrefab.MatchEffectPrefabs.Length != 0)
            {
                foreach (var matchEffectPrefab in gemPrefab.MatchEffectPrefabs)
                {
                    GameManager.Instance.PoolSystem.AddNewInstance(matchEffectPrefab, 16);
                }
            }

            //New Gem may be called after the board was init (as startup doesn't seem to be reliably called BEFORE init)
            if (CellContent[cell].ContainingGem != null)
            {
                Destroy(CellContent[cell].ContainingGem.gameObject);
            }

            var gem = Instantiate(gemPrefab, m_Grid.GetCellCenterWorld(cell), Quaternion.identity);

            // 🎯 設定 scale 為和原始 prefab 一樣
            gem.transform.localScale = gemPrefab.transform.localScale;

            CellContent[cell].ContainingGem = gem;
            gem.Init(cell);

            return gem;
        }

        void ActivateSpawnerAt(Vector3Int cell)
        {
            var prefab = ExistingGems[Random.Range(0, ExistingGems.Length)];
            var gem = Instantiate(prefab, m_Grid.GetCellCenterWorld(cell + Vector3Int.up), Quaternion.identity);

            // 🎯 設定 scale 為和原始 prefab 一樣
            gem.transform.localScale = prefab.transform.localScale;

            CellContent[cell].IncomingGem = gem;

            gem.StartMoveTimer();
            gem.SpeedMultiplier = 1.0f;
            m_NewTickingCells.Add(cell);

            // **確保從空格列表中移除**
            m_EmptyCells.Remove(cell);
        }

        void TickSwap()
        {
            var gemToStart = CellContent[m_SwappingCells.Item1].IncomingGem;
            var gemToEnd = CellContent[m_SwappingCells.Item2].IncomingGem;

            var startPosition = m_Grid.GetCellCenterWorld(m_SwappingCells.Item1);
            var endPosition = m_Grid.GetCellCenterWorld(m_SwappingCells.Item2);

            gemToStart.transform.position =
                Vector3.MoveTowards(gemToStart.transform.position, startPosition, Time.deltaTime * m_VisualSettingReference.FallSpeed);
            gemToEnd.transform.position =
                Vector3.MoveTowards(gemToEnd.transform.position, endPosition, Time.deltaTime * m_VisualSettingReference.FallSpeed);

            if (gemToStart.transform.position == startPosition)
            {
                //swap if finished
                if (m_SwapStage == SwapStage.Forward)
                {
                    //temporaly unlock as we need to in order to delete the gems properly if they matched
                    CellContent[m_SwappingCells.Item1].Locked = false;
                    CellContent[m_SwappingCells.Item2].Locked = false;
                    
                    CellContent[m_SwappingCells.Item1].ContainingGem = CellContent[m_SwappingCells.Item1].IncomingGem;
                    CellContent[m_SwappingCells.Item2].ContainingGem = CellContent[m_SwappingCells.Item2].IncomingGem;
        
                    CellContent[m_SwappingCells.Item1].ContainingGem.MoveTo(m_SwappingCells.Item1);
                    CellContent[m_SwappingCells.Item2].ContainingGem.MoveTo(m_SwappingCells.Item2);

                    bool firstCheck = false;
                    bool secondCheck = false;

                    if (CellContent[m_SwappingCells.Item1].ContainingGem.Usable)
                    {
                        CellContent[m_SwappingCells.Item1].ContainingGem.Use(CellContent[m_SwappingCells.Item2].ContainingGem);
                        firstCheck = true;
                    }
                    else
                    {
                        // **修正：交換時不立即檢查Match，只檢查是否可能有Match**
                        firstCheck = DoCheck(m_SwappingCells.Item1, false);
                    }

                    if (CellContent[m_SwappingCells.Item2].ContainingGem.Usable)
                    {
                        CellContent[m_SwappingCells.Item2].ContainingGem.Use(CellContent[m_SwappingCells.Item1].ContainingGem);
                        secondCheck = true;
                    }
                    else
                    {
                        // **修正：交換時不立即檢查Match，只檢查是否可能有Match**
                        secondCheck = DoCheck(m_SwappingCells.Item2, false);
                    }

                    if (firstCheck || secondCheck || ForceSwap)
                    {
                        CellContent[m_SwappingCells.Item1].IncomingGem = null;
                        CellContent[m_SwappingCells.Item2].IncomingGem = null;

                        m_SwapStage = SwapStage.None;

                        // as swap was successful, we count down 1 move from the level
                        LevelData.Instance.Moved();
                    }
                    else
                    {
                        //if there is no match, we revert the swap
                        (CellContent[m_SwappingCells.Item1].IncomingGem, CellContent[m_SwappingCells.Item2].IncomingGem) = (
                            CellContent[m_SwappingCells.Item2].IncomingGem, CellContent[m_SwappingCells.Item1].IncomingGem);
                        (m_SwappingCells.Item1, m_SwappingCells.Item2) = (m_SwappingCells.Item2, m_SwappingCells.Item1);
                        m_SwapStage = SwapStage.Return;
                        
                        //relock the cells as they are swapping bacl
                        CellContent[m_SwappingCells.Item1].Locked = true;
                        CellContent[m_SwappingCells.Item2].Locked = true;
                    }
                }
                else
                {
                    CellContent[m_SwappingCells.Item1].ContainingGem = CellContent[m_SwappingCells.Item1].IncomingGem;
                    CellContent[m_SwappingCells.Item2].ContainingGem = CellContent[m_SwappingCells.Item2].IncomingGem;
        
                    CellContent[m_SwappingCells.Item1].ContainingGem.MoveTo(m_SwappingCells.Item1);
                    CellContent[m_SwappingCells.Item2].ContainingGem.MoveTo(m_SwappingCells.Item2);

                    CellContent[m_SwappingCells.Item1].IncomingGem = null;
                    CellContent[m_SwappingCells.Item2].IncomingGem = null;
                    
                    //they are not locked anymore and can resume falling/being deleted
                    CellContent[m_SwappingCells.Item1].Locked = false;
                    CellContent[m_SwappingCells.Item2].Locked = false;

                    m_SwapStage = SwapStage.None;
                }
            }
        }

        /// <summary>
        /// 開始新的攻擊輪次
        /// </summary>
        void StartNewAttackRound()
        {
            m_IsInAttackRound = true;
            m_CurrentAttackRoundGemCount = 0;
            m_CurrentAttackRoundGroupCount = 0;

            Debug.Log("=== Started new attack round ===");
        }

        /// <summary>
        /// 重置所有輸入相關的狀態，防止回合間的狀態污染
        /// </summary>
        private void ResetInputState()
        {
            // 重置點擊位置相關變數
            m_StartClickPosition = Vector3.zero;

            // 重置交換相關狀態
            m_SwipeQueued = false;
            m_SwapStage = SwapStage.None;
            m_StartSwipe = Vector3Int.zero;
            m_EndSwipe = Vector3Int.zero;

            // 重置時間相關狀態
            m_LastClickTime = Time.time;

            // 關閉視覺效果
            if (m_GemHoldVFXInstance != null)
            {
                m_GemHoldVFXInstance.gameObject.SetActive(false);
            }

            if (m_HoldTrailInstance != null)
            {
                m_HoldTrailInstance.gameObject.SetActive(false);
            }

            // 重置提示系統
            m_SinceLastHint = 0.0f;
            if (m_HintIndicator != null)
            {
                m_HintIndicator.SetActive(false);
            }

            Debug.Log("Input state reset completed");
        }

        /// <summary>
        /// 重置攻擊輪次追蹤
        /// </summary>
        void ResetAttackRound()
        {
            if (m_IsInAttackRound)
            {
                Debug.Log($"=== Attack round ended: {m_CurrentAttackRoundGroupCount} groups, {m_CurrentAttackRoundGemCount} total gems ===");

                m_IsInAttackRound = false;
                m_CurrentAttackRoundGemCount = 0;
                m_CurrentAttackRoundGroupCount = 0;
            }
        }

        /// <summary>
        /// 調試方法：檢查版面狀態一致性
        /// </summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public void ValidateBoardState()
        {
            Debug.Log("=== Board State Validation ===");
            int errorCount = 0;
            int warningCount = 0;
            
            foreach (var kvp in CellContent)
            {
                var cell = kvp.Key;
                var boardCell = kvp.Value;

                // 檢查位置不一致的寶石
                if (boardCell.ContainingGem != null)
                {
                    var expectedPos = m_Grid.GetCellCenterWorld(cell);
                    var actualPos = boardCell.ContainingGem.transform.position;
                    var distance = Vector3.Distance(expectedPos, actualPos);

                    if (distance > 0.05f) // 降低警報門檻
                    {
                        Debug.LogError($"Mispositioned gem at {cell}: Expected {expectedPos}, Actual {actualPos}, Distance: {distance}");
                        errorCount++;
                        
                        // 自動修正
                        boardCell.ContainingGem.transform.position = expectedPos;
                        Debug.Log($"Auto-corrected gem position at {cell}");
                    }
                    else if (distance > 0.01f)
                    {
                        Debug.LogWarning($"Minor position deviation at {cell}: Distance: {distance}");
                        warningCount++;
                    }

                    if (boardCell.ContainingGem.CurrentIndex != cell)
                    {
                        Debug.LogError($"Gem index mismatch at {cell}: Gem thinks it's at {boardCell.ContainingGem.CurrentIndex}");
                        errorCount++;
                        
                        // 自動修正
                        boardCell.ContainingGem.MoveTo(cell);
                        Debug.Log($"Auto-corrected gem index at {cell}");
                    }
                }

                // 檢查雙重佔用
                if (boardCell.ContainingGem != null && boardCell.IncomingGem != null)
                {
                    Debug.LogError($"Double occupancy at {cell}! Containing: {boardCell.ContainingGem.name}, Incoming: {boardCell.IncomingGem.name}");
                    errorCount++;
                }
                
                // 檢查ticking cells的一致性
                if (m_TickingCells.Contains(cell))
                {
                    bool shouldBeTicking = (boardCell.IncomingGem != null && boardCell.IncomingGem.CurrentState == Gem.State.Falling) ||
                                          (boardCell.ContainingGem != null && boardCell.ContainingGem.CurrentState == Gem.State.Bouncing);
                    
                    if (!shouldBeTicking)
                    {
                        Debug.LogWarning($"Cell {cell} is in ticking list but shouldn't be");
                        warningCount++;
                    }
                }
            }
            
            Debug.Log($"=== Validation Complete: {errorCount} errors, {warningCount} warnings ===");
            
            if (errorCount > 0)
            {
                Debug.LogError("Critical errors found and auto-corrected!");
            }
        }
    }
}