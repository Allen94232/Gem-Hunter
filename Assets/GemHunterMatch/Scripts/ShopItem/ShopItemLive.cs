using UnityEngine;

namespace Match3
{
    [CreateAssetMenu(fileName = "LiveItem", menuName = "2D Match/Shop Items/Live Item")]
    public class ShopItemLive : ShopSetting.ShopItem
    {
        public override void Buy()
        {

        }
    }
}

// 這個檔案可能需要移除或修改，因為不再有生命系統