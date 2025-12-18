using UnityEngine;

namespace Match3
{
    [System.Serializable]
    public class PersistentUpgradeData
    {
        public int HealthUpgradeLevel = 0;      // 0-10
        public int MoveUpgradeLevel = 0;        // 0-10
        public int DamageUpgradeLevel = 0;      // 0-10
        public int Coins = 0;
    }

    public static class PersistentUpgrades
    {
        private static PersistentUpgradeData s_Data;
        private static string SavePath => System.IO.Path.Combine(Application.persistentDataPath, "upgrades.json");

        public static PersistentUpgradeData Data
        {
            get
            {
                if (s_Data == null)
                {
                    LoadData();
                }
                return s_Data;
            }
        }

        public static void LoadData()
        {
            if (System.IO.File.Exists(SavePath))
            {
                try
                {
                    string json = System.IO.File.ReadAllText(SavePath);
                    s_Data = JsonUtility.FromJson<PersistentUpgradeData>(json);
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"Failed to load upgrade data: {e.Message}");
                    s_Data = new PersistentUpgradeData();
                }
            }
            else
            {
                s_Data = new PersistentUpgradeData();
            }
        }

        public static void SaveData()
        {
            try
            {
                string json = JsonUtility.ToJson(s_Data, true);
                System.IO.File.WriteAllText(SavePath, json);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Failed to save upgrade data: {e.Message}");
            }
        }

        // 新增：重置所有升級等級
        public static void ResetAllUpgrades()
        {
            if (s_Data == null)
            {
                s_Data = new PersistentUpgradeData();
            }
            else
            {
                s_Data.HealthUpgradeLevel = 0;
                s_Data.MoveUpgradeLevel = 0;
                s_Data.DamageUpgradeLevel = 0;
                // 可以選擇是否重置金幣，根據需求決定
                s_Data.Coins = 0;
            }
            
            // 保存重置後的數據
            SaveData();
            
            Debug.Log("All upgrade levels have been reset to 0");
        }

        // 新增：僅重置升級等級但保留金幣
        public static void ResetUpgradeLevelsOnly()
        {
            if (s_Data == null)
            {
                s_Data = new PersistentUpgradeData();
            }
            else
            {
                s_Data.HealthUpgradeLevel = 0;
                s_Data.MoveUpgradeLevel = 0;
                s_Data.DamageUpgradeLevel = 0;
                // 保留金幣不重置
            }
            
            // 保存重置後的數據
            SaveData();
            
            Debug.Log("Upgrade levels have been reset to 0, coins preserved");
        }

        public static int GetMaxHealthBonus()
        {
            return s_Data.HealthUpgradeLevel * 5; // 每級+5血
        }

        public static int GetMoveBonus()
        {
            return s_Data.MoveUpgradeLevel; // 每級+1步數
        }

        // 新增：獲取基礎傷害加成
        public static int GetBaseDamageBonus()
        {
            return s_Data.DamageUpgradeLevel * 1; // 每級+1基礎傷害
        }

        public static int GetUpgradePrice(int currentLevel)
        {
            // 價格遞增：10, 20, 30, 40, 50, 60, 70, 80, 90, 100
            return (currentLevel + 1) * 10;
        }
    }
}