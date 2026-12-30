using System.Collections;
using UnityEngine;

namespace HBA
{
    public enum Phase { Title, Morning, Day, Night, Bedtime, Wishing }

    /// <summary>Бесконечный цикл дня рождения (концепт-док, вкладка «Контент»):
    /// утро перед закрытым домом → удары и конфеты, пока горят свечи на большом торте →
    /// гаснет последняя свеча, темнеет, дверь открывается, за игроком плывёт лама на верёвке →
    /// в спальне мама подносит торт, герой садится на кровать и задувает свечу нажатием E →
    /// дерево желаний в виде пиньяты → «Доброе утро» → снова перед домом.</summary>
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
        [Header("Распад")]
        public Unraveling unraveling;
        public Finale finale;

        public Hud Hud { get; private set; }
        public WishScreen Wishes { get; private set; }
        Phase _phase = Phase.Title;
        public Phase Phase
        {
            get => _phase;
            private set
            {
                _phase = value;
                if (candy)
                {
                    if (value == Phase.Night) candy.BeginNight();
                    else if (value == Phase.Morning || value == Phase.Day) candy.EndNight();
                }
            }
        }
        /// <summary>Режиссёрская сцена: игрок не управляет ни ходьбой, ни ударами.</summary>
        public bool Cinematic { get; set; }
        /// <summary>Спрятать интерфейс, не отнимая управления (финал).</summary>
        public bool HudHidden { get; set; }
        public void SetPhase(Phase p) => Phase = p;
        public bool UiBlocksInput => DevConsole.IsOpen || AdminMenu.BlocksInput || Phase == Phase.Title || (Wishes && Wishes.IsOpen) || MemoryView.IsOpen || Cinematic;
        public bool TimerRunning => cake && cake.Burning;

        // ---------- числа из желаний ----------
        public int Candles => balance.startCandles + Progress.Level(WishKind.Candle);
        public int HitsNeeded => balance.HitsFor(Progress.Level(WishKind.Strength), Progress.Level(WishKind.Bat));
        /// <summary>Прочность ламы = baseHits; урон подобран так, чтобы ударов было HitsNeeded.</summary>
        public float Damage => (float)balance.baseHits / HitsNeeded;
        public float CandyPickupDistance => Progress.Level(WishKind.Reach) >= balance.autoPickupLevel
            ? 40f
            : Mathf.Max(balance.pickupRadius, player ? player.interactDistance : 2.8f) * (1f + balance.reachPerLevel * Progress.Level(WishKind.Reach));
        /// <summary>Круг вокруг игрока, в котором конфеты собираются сами.</summary>
        public float CandyAutoRadius => balance.pickupRadius * (1f + balance.reachPerLevel * Progress.Level(WishKind.Reach));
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

#if UNITY_EDITOR
        int _editorFrameCap;
#endif
        void Awake()
        {
            I = this;
#if UNITY_EDITOR
            // The editor Game view can ignore Player vSync. Pace to the active display
            // while playing; use two samples per display refresh to leave scheduling headroom.
            // Standalone uses the PC quality profile's actual vSync.
            _editorFrameCap = Application.targetFrameRate;
            Application.targetFrameRate = Mathf.Clamp(Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value * 2f), 60, 240);
#endif
            if (!balance || wishes == null || wishes.Length == 0 || !kit)
                Debug.LogError("[HBA] В сцене пустые ссылки на баланс, желания или набор моделей. Проверь объект Game.");
            Progress.Load();
            Hud = Hud.Create(this);
            Wishes = WishScreen.Create(this);
            MemoryView.Create(transform);
            HorrorMode.Create(this);
            PartyHorn.Create(this);
            ShedSecret.Create(this);
            if (!Soundscape.I) new GameObject("Soundscape").AddComponent<Soundscape>().transform.SetParent(transform, false);
        }

        void OnDestroy()
        {
#if UNITY_EDITOR
            Application.targetFrameRate = _editorFrameCap;
#endif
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
                yield return Hud.Title(Progress.HasSave && (Progress.D.day > 1 || Progress.D.loops > 0), r => reset = r);
                if (reset) { Progress.Reset(); PrepareMorning(); }
            }
            yield return Days();
        }

        IEnumerator Days()
        {
            // Open-ended birthday loop; the night mechanics remain active.
            while (true)
            {
                yield return Morning();
                yield return Day();
                yield return Night();
                yield return BedtimeAndWishes();
                Progress.D.day++;
                NextMorning();
            }
        }

        void NextMorning()
        {
            Dread.Advance();
            Progress.Save();
            PrepareMorning();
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
            Cinematic = false;
            if (unraveling) unraveling.Morning(0);
        }

        IEnumerator Morning()
        {
            Phase = Phase.Morning;
            spots.HangAll();
            if (Progress.D.day > 1)
            {
                Hud.BigText(Dread.GoodMorning(Dread.Stage));
                yield return new WaitForSeconds(1.4f);
                Hud.BigText("");
            }
            yield return Hud.FadeTo(0f, 1.1f);
            player.Frozen = false;
            PlayerMotor.LockCursor(true);
            bool firstDay = Progress.D.day == 1 && Progress.D.loops == 0;
            mom.Waving = mom.WavesToday;
            mom.Say(Dread.MomMorning(Dread.Stage, firstDay), 4f);
            if (unraveling) unraveling.BeginDay();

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
            _sleepRequested = false;
            Phase = Phase.Night;
            echo.SetOn(false);
            if (unraveling) unraveling.Night(0);

            spots.EndDay();
            // Night candy remains in the yard, but cannot be collected.
            mom.Waving = false;
            StartCoroutine(atmosphere.Fade(1f, 2.6f));
            yield return new WaitForSeconds(1.2f);
            // мама уже внутри, дверь открывается сама, на траву ложится тёплый свет
            mom.BedMode(house.momSpot, house.momLookAt);
            house.SetNight(true);
            yield return house.OpenDoor();
            stalker.Show(player, spots);
            while (!_sleepRequested) yield return null;
        }

        IEnumerator BedtimeAndWishes()
        {
            Phase = Phase.Bedtime;
            player.Frozen = true;
            // The camera remains first person until the fully dark wish transition.
            PlayerMotor.LockCursor(true);
            stalker.Hide();
            fists.Show(false);
            yield return bedtime.Ritual(this);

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
            if (Phase != Phase.Day || !cake) return;
            _firstHit = true;
            cake.Extinguish();
        }

        public void AdminSleepNow()
        {
            if (Phase == Phase.Night) _sleepRequested = true;
        }

        /// <summary>Начать нужный день с утра. Всё, что шло (день, финал, экран желаний), прерывается.</summary>
        public void AdminGoTo(int day, bool toFinale = false)
        {
            StopAllCoroutines();
            if (finale) finale.Abort();
            if (unraveling) unraveling.Abort();
            if (Wishes.IsOpen) Wishes.Close();
            MemoryView.Close();
            Hud.Abort();
            candy.Clear();
            Progress.D.day = Mathf.Max(1, day);
            Progress.Save();
            PrepareMorning();
            StartCoroutine(Days()); // No finale in this prototype.
        }

        public void OnWishesClosed() => _wishesDone = true;
        public void OnWishBought(WishData w) => _boughtTonight++;

        public void ToggleMask()
        {
            if (Phase != Phase.Day || Cinematic || HudHidden || !EchoMask.Unlocked) return;
            echo.SetOn(!echo.On);
        }

        public void OnPinataHit(Pinata p) { _firstHit = true; }
        /// <summary>Любой удар по декорациям тоже начинает день: свечи загораются.</summary>
        public void OnSceneryHit() { _firstHit = true; }
        public void OnCandyCollected(int value, bool gold) { if (Hud) Hud.CandyGained(value, gold); }
        public void OnPinataBroken(Pinata p, Vector3 at)
        {
            Progress.D.broken++;
            if (cake) cake.AddTime(SecondsPerBreak);
        }
    }
}
