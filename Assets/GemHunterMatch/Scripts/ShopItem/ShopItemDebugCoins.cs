using UnityEngine;

namespace Match3
{
    [CreateAssetMenu(fileName = "DebugCoinsItem", menuName = "2D Match/Shop Items/Debug Coins")]
    public class ShopItemDebugCoins : ShopSetting.ShopItem
    {
        public override string ItemName => "Coins +100";
        
        public override int Price => 0; // 免費

        public override bool CanBeBought()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return true;
#else
            return true; // 正式版不可購買
#endif
        }

        public override void Buy()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            PersistentUpgrades.Data.Coins += 100;
            PersistentUpgrades.SaveData();
            
            Debug.Log($"Debug: Added 100 coins. Total: {PersistentUpgrades.Data.Coins}");
#else
            PersistentUpgrades.Data.Coins += 100;
            PersistentUpgrades.SaveData();
#endif
        }
    }
}