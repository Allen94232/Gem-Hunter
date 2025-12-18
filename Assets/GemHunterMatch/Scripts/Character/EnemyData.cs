using UnityEngine;
using UnityEngine.UI;

public class EnemyData : MonoBehaviour
{
    [System.Serializable]
    public struct EnemyStats
    {
        public string Name;
        public int MaxHP;
        public int Attack;
        public int Defense;
        public Sprite Portrait;
    }
    public EnemyStats[] Enemies;
}
