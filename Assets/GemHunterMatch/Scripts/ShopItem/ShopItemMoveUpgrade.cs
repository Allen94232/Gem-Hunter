using UnityEngine;

namespace Match3
{
    [CreateAssetMenu(fileName = "MoveUpgradeItem", menuName = "2D Match/Shop Items/Move Upgrade")]
    public class ShopItemMoveUpgrade : ShopSetting.ShopItem
    {
        public override string ItemName => $"Moves +1 (Level {PersistentUpgrades.Data.MoveUpgradeLevel}/10)";
        
        public override int Price => PersistentUpgrades.GetUpgradePrice(PersistentUpgrades.Data.MoveUpgradeLevel);

        public override bool CanBeBought()
        {
            return PersistentUpgrades.Data.MoveUpgradeLevel < 10 && 
                   PersistentUpgrades.Data.Coins >= Price;
        }

        public override void Buy()
        {
            if (!CanBeBought()) return;

            int cost = Price; // 莉基单矗ど基穦跑
            
            PersistentUpgrades.Data.MoveUpgradeLevel++;
            PersistentUpgrades.Data.Coins -= cost;
            
            // Τ笴栏いミ糤˙计
            if (LevelData.Instance != null && GameManager.Instance != null && GameManager.Instance.Player != null)
            {
                LevelData.Instance.AddBonusMoves(1);
            }
            
            PersistentUpgrades.SaveData();
            
            Debug.Log($"Move upgraded to level {PersistentUpgrades.Data.MoveUpgradeLevel}. Move bonus: +{PersistentUpgrades.GetMoveBonus()}");
        }
    }
}