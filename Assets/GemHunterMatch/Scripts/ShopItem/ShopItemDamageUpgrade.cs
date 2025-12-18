using UnityEngine;

namespace Match3
{
    [CreateAssetMenu(fileName = "DamageUpgradeItem", menuName = "2D Match/Shop Items/Damage Upgrade")]
    public class ShopItemDamageUpgrade : ShopSetting.ShopItem
    {
        public override string ItemName => $"Damage +1 (Level {PersistentUpgrades.Data.DamageUpgradeLevel}/10)";
        
        public override int Price => PersistentUpgrades.GetUpgradePrice(PersistentUpgrades.Data.DamageUpgradeLevel);

        public override bool CanBeBought()
        {
            return PersistentUpgrades.Data.DamageUpgradeLevel < 10 && 
                   PersistentUpgrades.Data.Coins >= Price;
        }

        public override void Buy()
        {
            if (!CanBeBought()) return;

            int cost = Price; // 先獲取價格，因為等級提升後價格會變
            
            PersistentUpgrades.Data.DamageUpgradeLevel++;
            PersistentUpgrades.Data.Coins -= cost;
            
            PersistentUpgrades.SaveData();
            
            Debug.Log($"Base damage upgraded to level {PersistentUpgrades.Data.DamageUpgradeLevel}. Base damage bonus: +{PersistentUpgrades.GetBaseDamageBonus()}");
        }
    }
}