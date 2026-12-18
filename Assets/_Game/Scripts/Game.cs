using System;
using UnityEngine;

namespace HBA
{
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public int candy;
        public int batLevel = -1;
        public int fillingLevel;
        public int guestLevel;
        public bool[] defeated = new bool[0];
        public bool stickTaken;
        public bool hitHintDone;
        public bool everHadCandy;
        public bool everBought;
        public int hits;
        public float playTime;
        public int year = 33;
    }

    /// <summary>Прогресс игрока, сохранение и события. Единственный "общий" объект в сцене.</summary>
    public class Game : MonoBehaviour
    {
        const string SaveKey = "hba_save_v1";

        public static Game I { get; private set; }

        public GameBalance balance;
        public StyleKit style;

        public SaveData Data { get; private set; }

        public event Action CandyChanged;
        public event Action<UpgradeKind> UpgradeBought;
        /// <summary>индекс пиньяты, первая ли это победа над ней</summary>
        public event Action<int, bool> PinataDefeated;
        public event Action<int> CandleLit;
        public event Action StickTaken;
        public event Action Hit;

        public bool Finished { get; set; }

        float _saveTimer;

        void Awake()
        {
            I = this;
            Load();
            // шрифт из StyleKit на все тексты сцены: сменил шрифт в одном месте — поменялся везде
            if (style && style.font)
                foreach (var t in FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.font = style.font;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void Update()
        {
            if (!Finished && Data.stickTaken) Data.playTime += Time.unscaledDeltaTime;
            _saveTimer += Time.unscaledDeltaTime;
            if (_saveTimer > 5f) Save();
        }

        void OnApplicationQuit() => Save();
        void OnApplicationPause(bool paused) { if (paused) Save(); }

        // ---- прогресс ----

        public int Level(UpgradeKind kind) => kind switch
        {
            UpgradeKind.Bat => Data.batLevel,
            UpgradeKind.Filling => Data.fillingLevel,
            _ => Data.guestLevel
        };

        public UpgradeData Upgrade(UpgradeKind kind) => kind switch
        {
            UpgradeKind.Bat => balance.bat,
            UpgradeKind.Filling => balance.filling,
            _ => balance.guest
        };

        public float Damage => balance.baseDamage * Mathf.Pow(balance.bat.valuePerLevel, Data.batLevel - balance.bat.startLevel);
        public float CandyMultiplier => Mathf.Pow(balance.filling.valuePerLevel, Data.fillingLevel);
        public float GuestHitsPerSecond => Data.guestLevel * balance.guest.valuePerLevel;
        public int CandlesLit
        {
            get { int n = 0; foreach (var d in Data.defeated) if (d) n++; return n; }
        }
        public bool IsDefeated(int i) => i >= 0 && i < Data.defeated.Length && Data.defeated[i];
        public bool IsUnlocked(int i) => i == 0 || IsDefeated(i - 1);

        public void AddCandy(int amount)
        {
            if (amount <= 0) return;
            Data.candy += amount;
            Data.everHadCandy = true;
            CandyChanged?.Invoke();
        }

        public bool CanBuy(UpgradeKind kind)
        {
            var u = Upgrade(kind);
            int lvl = Level(kind);
            return !u.IsMaxed(lvl) && Data.candy >= u.CostForNext(lvl);
        }

        public bool TryBuy(UpgradeKind kind)
        {
            if (!CanBuy(kind)) return false;
            var u = Upgrade(kind);
            Data.candy -= u.CostForNext(Level(kind));
            switch (kind)
            {
                case UpgradeKind.Bat: Data.batLevel++; break;
                case UpgradeKind.Filling: Data.fillingLevel++; break;
                default: Data.guestLevel++; break;
            }
            Data.everBought = true;
            CandyChanged?.Invoke();
            UpgradeBought?.Invoke(kind);
            Save();
            return true;
        }

        public void RegisterHit()
        {
            Data.hits++;
            Hit?.Invoke();
        }

        public void TakeStick()
        {
            if (Data.stickTaken) return;
            Data.stickTaken = true;
            StickTaken?.Invoke();
            Save();
        }

        public void MarkDefeated(int index)
        {
            bool first = !IsDefeated(index);
            if (first) Data.defeated[index] = true;
            PinataDefeated?.Invoke(index, first);
            if (first) CandleLit?.Invoke(CandlesLit);
            Save();
        }

        // ---- сохранение ----

        public void Save()
        {
            _saveTimer = 0;
            if (Data == null) return;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        public void Load()
        {
            Data = null;
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { Data = JsonUtility.FromJson<SaveData>(json); }
                catch (Exception e) { Debug.LogWarning("Сохранение не прочиталось, начинаем заново: " + e.Message); }
            }
            Data ??= new SaveData();
            if (Data.batLevel < balance.bat.startLevel) Data.batLevel = balance.bat.startLevel;
            if (Data.defeated == null || Data.defeated.Length != balance.pinatas.Length)
            {
                var d = new bool[balance.pinatas.Length];
                if (Data.defeated != null) Array.Copy(Data.defeated, d, Mathf.Min(d.Length, Data.defeated.Length));
                Data.defeated = d;
            }
        }

        /// <summary>Стереть прогресс (кнопка "Ещё раз"). Год на открытке сохраняется — так задумано.</summary>
        public void ResetProgress(int keepYear)
        {
            Data = new SaveData { year = keepYear, batLevel = balance.bat.startLevel, defeated = new bool[balance.pinatas.Length] };
            Save();
        }
    }
}
