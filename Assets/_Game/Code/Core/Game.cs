using System.Collections;
using UnityEngine;

namespace HBA
{
    public enum Phase { Title, Wake, Day, Dusk, Night, Wishing, Sleep }

    /// <summary>Бесконечный цикл дня рождения:
    /// пробуждение в комнате-коробке → день (свечи — таймер) → свечи догорели, темнеет →
    /// ночь (за спиной кровать и мама с тортом; руки связаны; можно только задуть свечи и лечь) →
    /// задул свечи → экран желаний → лёг спать → снова день рождения, тебе на год больше.</summary>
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
        public Bat bat;
        public Hands hands;
        public CandyPool candy;
        public PinataField field;
        public CandleCake cake;
        [Tooltip("Где стоит торт днём (на садовом столе).")]
        public Transform cakeTableSpot;
        public Mom mom;
        public Bedroom bedroom;
        public NightSet night;
        public Stalker stalker;
        public Atmosphere atmosphere;
        public Yard yard;
        public EchoMask echo;
        public AudioSource nightAmbience;

        public Hud Hud { get; private set; }
        public WishScreen Wishes { get; private set; }
        public Phase Phase { get; private set; } = Phase.Title;
        public int Age => balance.firstAge + Progress.D.day - 1;
        public bool UiBlocksInput => Phase == Phase.Title || (Wishes && Wishes.IsOpen);

        public float Damage => balance.baseDamage + balance.damagePerLevel * Progress.Level(WishKind.Damage);
        public float SwingInterval => balance.swingInterval * Mathf.Pow(1f - balance.swingSpeedPerLevel, Progress.Level(WishKind.SwingSpeed));
        public float MagnetRadius => balance.pickupRadius + balance.magnetPerLevel * Progress.Level(WishKind.Magnet);
        public float CandyMultiplier => (1f + balance.candyBonusPerLevel * Progress.Level(WishKind.CandyMore)) * (echo && echo.On ? balance.maskMultiplier : 1f);
        public int ScaleCandy(int n) => n <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(n * CandyMultiplier));

        bool _blowRequested, _sleepRequested, _wishesDone;
        bool _firstBreakToday, _halfSaid, _lastSaid;
        bool _tutorial;

        void Awake()
        {
            I = this;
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
                yield return WakeUp();
                yield return Day();
                yield return Dusk();
                yield return NightPhase();
                Progress.D.day++;
                Progress.Save();
                PrepareMorning();
            }
        }

        /// <summary>Всё расставить к утру (под чёрным экраном).</summary>
        void PrepareMorning()
        {
            Hud.SetFade(1);
            atmosphere.Set(0);
            echo.SetOn(false);
            float radius = Mathf.Min(balance.yardMaxRadius, balance.yardRadius + balance.yardGrowthPerDay * (Progress.D.day - 1));
            yard.ApplyDay(Progress.D.day, radius);
            night.Hide();
            stalker.Hide();
            mom.HoldCake(cake, false);
            mom.GoTo(mom.dayPoint);
            mom.Waving = false;
            cake.PlaceOn(cakeTableSpot);
            cake.Setup(Age);
            field.Prepare(Progress.D.day, yard);
            bat.HideInstant();
            hands.Set(Hands.Mode.Hidden, true);
            player.SpeedMul = 1f;
            player.Frozen = true;
            bedroom.Close();
            player.HeadHeight = 0.72f;
            player.SetPose(bedroom.lie.position, bedroom.stand.eulerAngles.y, -78f);
            if (nightAmbience) nightAmbience.volume = 0;
        }

        IEnumerator WakeUp()
        {
            Phase = Phase.Wake;
            yield return bedroom.WakeCutscene(player, hands, Hud);
            mom.Waving = true;
            yield return bedroom.Unfold();
            bat.Raise();
            hands.Set(Hands.Mode.HoldBat);
            player.Frozen = false;
            PlayerMotor.LockCursor(true);
            field.Begin();
            mom.Say(Lines.Morning, 3.5f);
            yield return new WaitForSeconds(3.6f);
            _tutorial = Progress.D.day == 1;
            if (_tutorial) mom.ShowTutorial(true);
            else mom.Say(Lines.Tutorial, 3.5f);
        }

        IEnumerator Day()
        {
            Phase = Phase.Day;
            _firstBreakToday = _halfSaid = _lastSaid = false;
            float secondsEach = balance.secondsPerCandle + balance.longerCandlesBonus * Progress.Level(WishKind.LongerCandles);
            cake.StartBurning(secondsEach);
            while (!cake.BurnedOut) yield return null;
        }

        IEnumerator Dusk()
        {
            Phase = Phase.Dusk;
            if (_tutorial) { mom.TutorialStepDone(2); yield return new WaitForSeconds(0.8f); mom.ShowTutorial(false); _tutorial = false; }
            echo.SetOn(false);
            field.EndDay();
            candy.SinkAll();
            mom.Waving = false;
            bat.Drop();
            hands.Set(Hands.Mode.Tied);
            player.SpeedMul = balance.nightSpeedMul;
            if (sfx) Sfx.Play2D(sfx.horn, 0.35f, 0.5f);
            StartCoroutine(FadeAmbience(0.5f, 3f));
            yield return atmosphere.Fade(1f, 3f);

            // за спиной: кровать, мама с тортом, осколки
            Vector3 back = -player.transform.forward;
            back.y = 0;
            back.Normalize();
            Vector3 pos = player.transform.position + back * 3.4f;
            pos = ClampInYard(pos, 3f);
            pos.y = 0;
            Vector3 toPlayer = player.transform.position - pos;
            toPlayer.y = 0;
            night.Show(pos, Quaternion.LookRotation(toPlayer.normalized));
            mom.GoTo(night.momSpot);
            mom.HoldCake(cake, true);
            cake.Relight();
            stalker.Show(player);
            if (sfx) Sfx.Play(sfx.creak, pos, 0.9f, 0.6f);
            yield return new WaitForSeconds(0.6f);
            mom.Say(Lines.Night, 5f);
        }

        Vector3 ClampInYard(Vector3 p, float margin)
        {
            Vector3 c = yard.center.position;
            Vector3 d = p - c;
            d.y = 0;
            float max = yard.Radius - margin;
            if (d.magnitude > max) p = c + d.normalized * max;
            return p;
        }

        IEnumerator NightPhase()
        {
            Phase = Phase.Night;
            _blowRequested = _sleepRequested = _wishesDone = false;
            while (!_blowRequested) yield return null;

            // задуть свечи → желания
            player.Frozen = true;
            yield return LookAtSmooth(cake.top.position, 0.5f);
            yield return cake.BlowOut();
            Phase = Phase.Wishing;
            Wishes.Open();
            while (!_wishesDone) yield return null;
            Phase = Phase.Night;
            player.Frozen = false;
            mom.Say(Lines.AfterWish, 4f);
            while (!_sleepRequested) yield return null;

            // лечь
            Phase = Phase.Sleep;
            player.Frozen = true;
            stalker.Hide();
            Vector3 from = player.transform.position;
            float yaw0 = player.Yaw, pitch0 = player.Pitch, h0 = player.HeadHeight;
            float yaw1 = night.lie.eulerAngles.y;
            for (float t = 0; t < 1.4f; t += Time.deltaTime)
            {
                float e = Ease.InOutCubic(t / 1.4f);
                player.HeadHeight = Mathf.Lerp(h0, 0.72f, e);
                player.SetPose(Vector3.Lerp(from, night.lie.position, e), Mathf.LerpAngle(yaw0, yaw1, e), Mathf.Lerp(pitch0, -78f, e));
                yield return null;
            }
            mom.Say(Lines.Sleep, 4f);
            yield return new WaitForSeconds(1.2f);
            yield return Hud.FadeTo(1f, 1.8f);
            StartCoroutine(FadeAmbience(0f, 1f));
            yield return new WaitForSeconds(1.2f);
        }

        IEnumerator LookAtSmooth(Vector3 point, float dur)
        {
            float yaw0 = player.Yaw, pitch0 = player.Pitch;
            Vector3 d = point - player.cam.transform.position;
            Vector3 flat = Vector3.ProjectOnPlane(d, Vector3.up);
            float yaw1 = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            float pitch1 = Mathf.Clamp(-Mathf.Atan2(d.y, flat.magnitude) * Mathf.Rad2Deg, -80f, 80f);
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float e = Ease.InOutCubic(t / dur);
                player.SetLook(Mathf.LerpAngle(yaw0, yaw1, e), Mathf.Lerp(pitch0, pitch1, e));
                yield return null;
            }
        }

        IEnumerator FadeAmbience(float to, float dur)
        {
            if (!nightAmbience) yield break;
            if (to > 0 && !nightAmbience.isPlaying) nightAmbience.Play();
            float from = nightAmbience.volume;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                nightAmbience.volume = Mathf.Lerp(from, to, t / dur);
                yield return null;
            }
            nightAmbience.volume = to;
            if (to <= 0) nightAmbience.Stop();
        }

        // ---------- события от мира ----------

        public void RequestBlow()
        {
            if (Phase == Phase.Night && !cake.Blown) _blowRequested = true;
        }

        public void RequestSleep()
        {
            if (Phase == Phase.Night && cake.Blown && _wishesDone) _sleepRequested = true;
        }

        public void OnWishesClosed() => _wishesDone = true;

        public void ToggleMask()
        {
            if (Phase != Phase.Day || !EchoMask.Unlocked) return;
            echo.SetOn(!echo.On);
            if (sfx) Sfx.Play2D(sfx.nudge, 0.6f, echo.On ? 0.7f : 1.1f);
        }

        public void OnPinataHit(Pinata p)
        {
            if (_tutorial) mom.TutorialStepDone(0);
        }

        public void OnCandyCollected(int value)
        {
            if (_tutorial) mom.TutorialStepDone(1);
        }

        public void OnPinataBroken(Pinata p, Vector3 at)
        {
            Progress.D.broken++;
            if (!_firstBreakToday)
            {
                _firstBreakToday = true;
                if (!_tutorial) mom.Say(Lines.FirstBreak, 3.5f);
            }
            int day = Progress.D.day;
            if (day >= balance.oddItemsFromDay && kit.oddItems != null && kit.oddItems.Length > 0
                && (Random.value < balance.oddItemChance || Progress.D.broken % 7 == 0))
                SpawnOddItem(at, p.Guest);
        }

        public void OnCandleOut(int burned, int total)
        {
            if (Phase != Phase.Day) return;
            if (!_halfSaid && burned >= total / 2 && burned < total - 1)
            {
                _halfSaid = true;
                if (!_tutorial) mom.Say(Lines.HalfCandles, 3f);
            }
            if (!_lastSaid && burned == total - 1)
            {
                _lastSaid = true;
                if (!_tutorial) mom.Say(Lines.LastCandle, 3f);
            }
        }

        void SpawnOddItem(Vector3 at, string guest)
        {
            var model = kit.oddItems[Random.Range(0, kit.oddItems.Length)];
            var go = Instantiate(model, at, Random.rotation);
            go.name = "Odd_" + model.name;
            var col = go.AddComponent<BoxCollider>();
            col.size = Vector3.one * 0.25f;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.3f;
            rb.linearVelocity = Vector3.up * 3f + Random.insideUnitSphere;
            var odd = go.AddComponent<OddItem>();
            odd.caption = OddItem.CaptionFor(model.name, Age, guest);
            Fx.Sparks(at, 12);
        }
    }
}
