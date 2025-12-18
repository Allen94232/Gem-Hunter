using UnityEngine;

namespace Match3
{
    [CreateAssetMenu(fileName = "HealthUpgradeItem", menuName = "2D Match/Shop Items/Health Upgrade")]
    public class ShopItemHealthUpgrade : ShopSetting.ShopItem
    {
        public override string ItemName => $"Health +5 (Level {PersistentUpgrades.Data.HealthUpgradeLevel}/10)";
        
        public override int Price => PersistentUpgrades.GetUpgradePrice(PersistentUpgrades.Data.HealthUpgradeLevel);

        public override bool CanBeBought()
        {
            return PersistentUpgrades.Data.HealthUpgradeLevel < 10 && 
                   PersistentUpgrades.Data.Coins >= Price;
        }

        public override void Buy()
        {
            if (!CanBeBought()) return;

            int cost = Price; // 先獲取價格，因為等級提升後價格會變
            
            PersistentUpgrades.Data.HealthUpgradeLevel++;
            PersistentUpgrades.Data.Coins -= cost;
            
            // 只有在遊戲中且玩家存在時才立即應用血量增加
            if (GameManager.Instance != null && GameManager.Instance.Player != null)
            {
                GameManager.Instance.Player.MaxHP += 5;
                // 不立即恢復血量，只增加上限
                // 如果想要恢復血量，可以取消註釋下一行
                // GameManager.Instance.Player.CurrentHP = Mathf.Min(GameManager.Instance.Player.CurrentHP + 5, GameManager.Instance.Player.MaxHP);
                //GameManager.Instance.UpdateHealthBar();
            }
            
            PersistentUpgrades.SaveData();
            
            Debug.Log($"Health upgraded to level {PersistentUpgrades.Data.HealthUpgradeLevel}. Max HP bonus: +{PersistentUpgrades.GetMaxHealthBonus()}");
        }
    }
}