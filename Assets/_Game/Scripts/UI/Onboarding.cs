using UnityEngine;

namespace HBA
{
    /// <summary>Обучение без окон: подсказка внизу и мягкие напоминания предметами, если игрок 10 секунд ничего не делает.
    /// Выполненный шаг больше не показывается.</summary>
    public class Onboarding : MonoBehaviour
    {
        public Hud hud;
        public StickPickup stick;
        public PinataHanger hanger;
        public UpgradeStand[] stands;
        public float idleTime = 10f;

        enum Step { TakeStick, Hit, Collect, Buy, Done }
        Step _step;
        int _hitsSinceStick;
        float _idle;
        Game G => Game.I;

        void Start()
        {
            G.StickTaken += () => { _idle = 0; Advance(); };
            G.Hit += OnHit;
            G.CandyChanged += () => _idle = 0;
            G.UpgradeBought += _ => { _idle = 0; Advance(); };
            Advance();
        }

        void OnHit()
        {
            _idle = 0;
            _hitsSinceStick++;
            if (_hitsSinceStick >= 2 && !G.Data.hitHintDone) { G.Data.hitHintDone = true; Advance(); }
        }

        void Advance()
        {
            var d = G.Data;
            if (!d.stickTaken) _step = Step.TakeStick;
            else if (!d.hitHintDone) _step = Step.Hit;
            else if (!d.everBought) _step = d.everHadCandy ? Step.Buy : Step.Collect;
            else _step = Step.Done;

            // "E – взять" показывает сам прицел, когда смотришь на палку; здесь только "бить"
            if (_step == Step.Hit) hud.ShowHint("ЛКМ – бить");
            else hud.HideHint();
        }

        void Update()
        {
            if (_step == Step.Done || hud.Paused || G.Finished) return;
            if (_step == Step.Collect && G.Data.everHadCandy) Advance();
            _idle += Time.deltaTime;
            if (_idle < idleTime) return;
            _idle = 0;
            switch (_step)
            {
                case Step.TakeStick: stick.Nudge(); break;
                case Step.Hit:
                    hud.PulseHint();
                    if (hanger.Current) hanger.Current.Nudge();
                    break;
                case Step.Collect:
                    if (hanger.Current) hanger.Current.Nudge();
                    break;
                case Step.Buy:
                    foreach (var s in stands) if (G.CanBuy(s.kind)) { s.Nudge(); break; }
                    break;
            }
        }
    }
}
