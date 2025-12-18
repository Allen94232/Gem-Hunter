using UnityEngine;


namespace Match3
{
    /// <summary>
    /// Contains all the data for the Level in which this is : Goals and max number of Moves. This will also  notify the
    /// GameManager that we loaded a level
    /// </summary>
    [DefaultExecutionOrder(12001)]
    public class HealthTextController : MonoBehaviour
    {
        public enum CharacterType
        {
            Player,
            Enemy
        }

        public CharacterType characterType;
        public TMPro.TextMeshProUGUI healthText;

        private int health;
        private int maxHealth;


        public void UpdateHealthText()
        {
            if (GameManager.Instance == null)
            {
                Debug.LogWarning("GameManager or PlayerStats instance is null.");
                return;
            }

            if (characterType == CharacterType.Player)
            {
                health = GameManager.Instance.Player.CurrentHP;
                maxHealth = GameManager.Instance.Player.MaxHP;
            }
            else if (characterType == CharacterType.Enemy)
            {
                health = GameManager.Instance.Enemy[GameManager.Instance.GetEnemyIndex()].CurrentHP;
                maxHealth = GameManager.Instance.Enemy[GameManager.Instance.GetEnemyIndex()].MaxHP;
            }

            healthText.text = $"{health} / {maxHealth}";
        }
    }
}
