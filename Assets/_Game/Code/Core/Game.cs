using System.Collections;
using UnityEngine;

namespace HBA
{
    public enum Phase { Title, Morning, Day, Night, Bedtime, Wishing }

    /// <summary>Бесконечный цикл дня рождения (концепт-док, вкладка «Контент»):
    /// утро перед закрытым домом → удары и конфеты, пока горят свечи на большом торте →
    /// гаснет последняя свеча, темнеет, дверь открывается, за игроком плывёт лама на верёвке →
    /// в спальне мама с маленьким тортом, можно только лечь → «Загадай желание!», герой сам задувает красную свечу →
    /// дерево желаний в виде торта → «Доброе утро» → снова перед домом.</summary>
    public class Game : MonoBehaviour
    {
        public static Game I { get; private set; }
        /// <summary>Бот-тестер пропускает титульный экран.</summary>
        public static bool SkipTitle;

        [Header("Данные")]
        public Balance balance;
        public WorldKit kit;
        public AudioBank sfx;
        public WishData[] wishes;

        [Header("Сцена")]
        public PlayerMotor player;
        public Transform spawn;
        public Fists fists;
        public CandyPool candy;
        public PinataSpots spots;
        public BigCake cake;
        public Mom mom;
        public Transform momDaySpot;
        public House house;
        public NightLlama stalker;
        public Pavilion pavilion;
        public Atmosphere atmosphere;
        public EchoMask echo;
        public Bedtime bedtime;

        public Hud Hud { get; private set; }
        public WishScreen Wishes { get; private set; }
        public Phase Phase { get; private set; } = Phase.Title;
        public bool UiBlocksInput => AdminMenu.BlocksInput || Phase == Phase.Title || (Wishes && Wishes.IsOpen);
        public bool TimerRunning => cake && cake.Burning;

        // ---------- числа из желаний ----------
        public int Candles => balance.startCandles + Progress.Level(WishKind.Candle);
        public int HitsNeeded => Mathf.Max(1, balance.baseHits - Progress.Level(WishKind.Strength));
        /// <summary>Прочность ламы = baseHits; урон подобран так, чтобы ударов было HitsNeeded.</summary>
        public float Damage => (float)balance.baseHits / HitsNeeded;
        public float MagnetRadius => Progress.Level(WishKind.Reach) >= balance.autoPickupLevel
            ? 40f
            : balance.pickupRadius * (1f + balance.reachPerLevel * Progress.Level(WishKind.Reach));
        public float CandyMultiplier => (1f + balance.rewardPerLevel * Progress.Level(WishKind.Reward)) * (echo && echo.On ? balance.maskMultiplier : 1f);
        public int ScaleCandy(int n) => n <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(n * CandyMultiplier));

        // ---------- навыки ----------
        public float PunchTempo => 1f - balance.speedPerLevel * Progress.Level(WishKind.Speed);
        public float HeavyDamage => 1f + balance.heavyPerLevel * Progress.Level(WishKind.Heavy);
        public float CounterDamage => balance.counterDamage + balance.counterPerLevel * Progress.Level(WishKind.Counter);
        public float GoldBonusChance => balance.goldChancePerLevel * Progress.Level(WishKind.GoldWrap);
        public float SecondsPerCandle => balance.secondsPerCandle + balance.waxPerLevel * Progress.Level(WishKind.Wax);
        public float SecondsPerBreak => balance.timePerBreak * Progress.Level(WishKind.ExtraTime);
        /// <summary>Доля обычного ожидания новой ламы: уборка кусков и пауза перед спуском.</summary>
        public float RespawnFactor => Mathf.Max(0.1f, 1f - balance.respawnPerLevel * Progress.Level(WishKind.Respawn));
        public float FestiveChance => balance.festivePerLevel * Progress.Level(WishKind.Festive);

        bool _sleepRequested, _wishesDone, _firstHit;
        int _boughtTonight;

        void Awake()
        {
            I = this;
            if (!balance || wishes == null || wishes.Length == 0 || !kit)
                Debug.LogError("[HBA] Сцена устарела (нет данных баланса/желаний). Выполни HBA → Собрать всё.");
            // каждый запуск игры — с чистого листа (сохранение живёт только внутри одной сессии)
            if (!SkipTitle) Progress.Reset();
            Progress.Load();
            Hud = Hud.Create(this);
            Wishes = WishScreen.Create(this);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void Start() => StartCoroutine(Run());

        IEnumerator Run()
        {
            PrepareMorning();
            yield return null; // бот-тестер успевает выставить SkipTitle
            if (!SkipTitle)
            {
                Phase = Phase.Title;
                bool reset = false;
                yield return Hud.Title(Progress.HasSave && Progress.D.day > 1, r => reset = r);
                if (reset) { Progress.Reset(); PrepareMorning(); }
            }
            while (true)
            {
                yield return Morning();
                yield return Day();
                yield return Night();
                yield return BedtimeAndWishes();
                Progress.D.day++;
                Progress.Save();
                PrepareMorning();
            }
        }

        /// <summary>Всё расставить к утру (под чёрным экраном): та же точка, тот же взгляд на дерево.</summary>
        void PrepareMorning()
        {
            Hud.SetFade(1);
            echo.SetOn(false);
            atmosphere.Set(0);
            pavilion.Apply();
            house.CloseInstant();
            house.SetNight(false);
            stalker.Hide();
            bedtime.End();
            mom.DayMode(momDaySpot);
            cake.Setup(Candles, Progress.D.balloonGiven || Progress.Level(WishKind.Candle) > 0);
            if (Progress.Level(WishKind.Candle) > 0) Progress.D.balloonGiven = true;
            spots.Prepare();
            fists.SetFringe(Progress.FringeStage);
            fists.Show(true);
            player.SpeedMul = 1f;
            player.Frozen = true;
            player.SetPose(spawn.position, spawn.eulerAngles.y, 4f);
        }

        IEnumerator Morning()
        {
            Phase = Phase.Morning;
            spots.HangAll();
            if (Progress.D.day > 1)
            {
                Hud.BigText(Lines.GoodMorning);
                yield return new WaitForSeconds(1.4f);
                Hud.BigText("");
            }
            yield return Hud.FadeTo(0f, 1.1f);
            player.Frozen = false;
            PlayerMotor.LockCursor(true);
            mom.Waving = true;
            mom.Say(Progress.D.day == 1 ? Lines.Tutorial : Lines.Morning, 4f);
        }

        IEnumerator Day()
        {
            Phase = Phase.Day;
            _firstHit = false;
            // отсчёт — с первого попадания (или сам, если игрок долго не бьёт)
            float wait = 0;
            while (!_firstHit && wait < balance.startTimerAfter) { wait += Time.deltaTime; yield return null; }
            cake.StartBurning(SecondsPerCandle);
            bool dimmed = false;
            while (!cake.BurnedOut)
            {
                if (!dimmed && cake.OnLastCandle)
                {
                    dimmed = true;
                    StartCoroutine(atmosphere.Fade(0.14f, 2f)); // перед концом дня свет чуть слабеет
                }
                yield return null;
            }
        }

        IEnumerator Night()
        {
            Phase = Phase.Night;
            echo.SetOn(false);
            spots.EndDay();
            candy.CollectAll();
            mom.Waving = false;
            StartCoroutine(atmosphere.Fade(1f, 2.6f));
            yield return new WaitForSeconds(1.2f);
            // мама уже внутри, дверь открывается сама, на траву ложится тёплый свет
            mom.BedMode(house.momSpot, house.momLookAt);
            house.SetNight(true);
            yield return house.OpenDoor();
            stalker.Show(player, spots.NightStart);
            _sleepRequested = false;
            while (!_sleepRequested) yield return null;
        }

        IEnumerator BedtimeAndWishes()
        {
            Phase = Phase.Bedtime;
            player.Frozen = true;
            PlayerMotor.LockCursor(false);
            yield return Hud.FadeTo(1f, 0.6f);
            stalker.Hide();
            fists.Show(false);
            bedtime.Begin(Progress.FringeStage);
            yield return Hud.FadeTo(0f, 0.7f);
            yield return new WaitForSeconds(0.5f);
            mom.Say(Lines.Wish, 2.6f);
            yield return new WaitForSeconds(1.6f);
            yield return bedtime.Blow();
            yield return new WaitForSeconds(0.9f);
            yield return Hud.FadeTo(1f, 0.9f);

            Phase = Phase.Wishing;
            _wishesDone = false;
            _boughtTonight = 0;
            Wishes.Open();
            while (!_wishesDone) yield return null;
            if (_boughtTonight > 0) Progress.D.wishNights++;
            bedtime.End();
        }

        // ---------- события от мира ----------

        public void RequestSleep()
        {
            if (Phase == Phase.Night) _sleepRequested = true;
        }

        // ---------- админ-режим (F1) ----------
        public void AdminEndDay()
        {
            if (Phase == Phase.Day && cake) cake.Extinguish();
        }

        public void AdminSleepNow()
        {
            if (Phase == Phase.Night) _sleepRequested = true;
        }

        public void AdminRestart()
        {
            Progress.Reset();
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.buildIndex >= 0 ? gameObject.scene.buildIndex : 0);
        }

        public void OnWishesClosed() => _wishesDone = true;
        public void OnWishBought(WishData w) => _boughtTonight++;

        public void ToggleMask()
        {
            if (Phase != Phase.Day || !EchoMask.Unlocked) return;
            echo.SetOn(!echo.On);
        }

        public void ToggleMaskForce()
        {
            if (!echo) return;
            if (!EchoMask.Unlocked) Progress.D.wish[(int)WishKind.SleepMask] = 1;
            echo.SetOn(!echo.On);
        }

        public void OnPinataHit(Pinata p) => _firstHit = true;
        public void OnCandyCollected(int value) { }
        public void OnPinataBroken(Pinata p, Vector3 at)
        {
            Progress.D.broken++;
            if (cake) cake.AddTime(SecondsPerBreak);
        }
    }
}
