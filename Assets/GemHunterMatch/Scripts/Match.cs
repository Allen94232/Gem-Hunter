using System.Collections.Generic;
using UnityEngine;

namespace Match3
{
    public class Match
    {
        public List<Vector3Int> MatchingGem = new();
        
        public Vector3Int OriginPoint;
        public int GemType = -1;
        public float DeletionTimer = 0.0f;

        public BonusGem SpawnedBonus = null;

        //this is forced deletion, usually from a bonus. Used to remove obstacle
        public bool ForcedDeletion = false;

        //will be incremented with each gem deleted in that match, will allow to spawn coins when reaching 4+
        public int DeletedCount = 0;
        
        // 組級消除支援
        public bool IsGroupDeleted = false; // 標記這一組是否已經被刪除
        public float GroupDeletionDelay = 0.5f; // 每組之間的刪除間隔
        public bool IsFirstGroup = false; // 標記是否為第一組（無延遲）

        public void AddGem(Gem gem)
        {
            if(gem.CurrentMatch != null)
                return;
        
            MatchingGem.Add(gem.CurrentIndex);
            gem.CurrentMatch = this;
        }
    }
}