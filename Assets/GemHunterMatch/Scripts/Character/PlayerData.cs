using UnityEngine;
using UnityEngine.UI;

public class PlayerData : MonoBehaviour
{
    [System.Serializable]
    public struct PlayerStats
    {
        public string Name;
        public int MaxHP;
        public int Attack;
        public int Defense;
        public Sprite Portrait;
    }

    public PlayerStats Player;
}
