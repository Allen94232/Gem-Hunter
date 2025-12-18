using System;
using UnityEngine;
using UnityEngine.TextCore.Text;

namespace Match3
{
    /// <summary>
    /// Contains all the data for the Level in which this is : Goals and max number of Moves. This will also  notify the
    /// GameManager that we loaded a level
    /// </summary>
    [DefaultExecutionOrder(12000)]
    public class LevelData : MonoBehaviour
    {
        public static LevelData Instance { get; private set; }

        [Serializable]
        public class GemGoal
        {
            public Gem Gem;
            public int Count;
        }

        public string LevelName = "Level";
        public string LevelInfo = "0 / 0";
        public int MaxMove;
        public int LowMoveTrigger = 10;
        public GemGoal[] Goals;

        [Header("Rewards")]
        public int CoinReward = 10; // 🆕 新增：通關金幣獎勵

        [Header("Visuals")]
        public float BorderMargin = 0.3f;
        public SpriteRenderer Background;

        [Header("Audio")]
        public AudioClip Music;
        public float MusicVolume = 0.5f;

        public delegate void GoalChangeDelegate(int gemType, int newAmount);
        public delegate void MoveNotificationDelegate(int moveRemaining);

        public Action OnAllGoalFinished;
        public Action OnNoMoveLeft;

        public GoalChangeDelegate OnGoalChanged;
        public MoveNotificationDelegate OnMoveHappened;

        public int RemainingMove { get; private set; }
        public int GoalLeft { get; private set; }

        private int m_StartingWidth;
        private int m_StartingHeight;

        private void Awake()
        {
            Instance = this;
            
            // 應用步數加成
            RemainingMove = MaxMove + PersistentUpgrades.GetMoveBonus();
            
            GoalLeft = Goals.Length;
            GameManager.Instance.StartLevel();
        }

        void Start()
        {
            m_StartingWidth = Screen.width;
            m_StartingHeight = Screen.height;

            if (Background != null)
                Background.gameObject.SetActive(false);
        }

        void Update()
        {
            //to detect device orientation change or resolution change, we check if the screen change since since init
            //and recompute camera zoom
            if (Screen.width != m_StartingWidth || Screen.height != m_StartingHeight)
            {
                GameManager.Instance.ComputeCamera();
            }
        }

        public bool Matched(Gem gem)
        {
            foreach (var goal in Goals)
            {
                if (goal.Gem.GemType == gem.GemType)
                {
                    if (goal.Count == 0)
                        return false;

                    UIHandler.Instance.AddMatchEffect(gem);

                    goal.Count -= 1;
                    //Debug.Log($"Goal {gem.GemType} left {goal.Count}");
                    OnGoalChanged?.Invoke(gem.GemType, goal.Count);

                    if (goal.Count == 0)
                    {
                        GoalLeft -= 1;
                        if (GoalLeft == 0)
                        {
                            GameManager.Instance.Board.ToggleInput(false);
                            OnAllGoalFinished?.Invoke();
                        }
                    }

                    return true;
                }
            }

            return false;
        }

        public void DarkenBackground(bool darken)
        {
            if (Background == null)
                return;

            Background.gameObject.SetActive(darken);
        }

        public void Moved()
        {
            var prev = RemainingMove;

            RemainingMove = Mathf.Max(0, RemainingMove - 1);
            OnMoveHappened?.Invoke(RemainingMove);

            if (prev > LowMoveTrigger && RemainingMove <= LowMoveTrigger)
            {
                UIHandler.Instance.TriggerCharacterAnimation(UIHandler.CharacterAnimation.LowMove);
            }

            if (RemainingMove <= 0)
            {
                //OnNoMoveLeft();
            }
        }

        public void ResetMoves()
        {
            RemainingMove = MaxMove + PersistentUpgrades.GetMoveBonus();
            OnMoveHappened?.Invoke(RemainingMove);
        }

        // **新增方法：添加額外步數**
        public void AddBonusMoves(int bonusMoves)
        {
            RemainingMove += bonusMoves;
            OnMoveHappened?.Invoke(RemainingMove);
            
            Debug.Log($"Added {bonusMoves} bonus moves. Current moves: {RemainingMove}");
        }

        public void SetLevelInfo(string name)
        {
            LevelInfo = LevelName + " - " + name;
        }
    }
}