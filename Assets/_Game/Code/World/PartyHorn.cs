using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Праздничная дуделка-язычок. Лежит во дворе с барбекю; подобранную игрок держит при себе
    /// и дудит на [E], когда перед ним нет ничего другого. На гудки отвечает тот, кто сидит в сарае.</summary>
    public class PartyHorn : Interactable
    {
        [Tooltip("Модель целиком (дети Body и Roll).")]
        public GameObject model;
        public Transform glint;

        public static PartyHorn I { get; private set; }
        /// <summary>Игрок подудел. Аргумент — где он стоит.</summary>
        public static event System.Action<Vector3> Tooted;

        const float Cooldown = 0.42f;
        static readonly Vector3 Hidden = new(0.1f, -0.42f, 0.2f), Raised = new(0.02f, -0.115f, 0.24f);
        Transform _view, _roll;
        Vector3 _rollScale = Vector3.one;
        float _lift, _blow = 1f, _next, _keep;
        Vector3 _rest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { I = null; Tooted = null; }

        /// <summary>Объект может лежать в ещё закрытом дворе, поэтому игра находит его сама.</summary>
        public static void Create(Game g)
        {
            var horn = FindFirstObjectByType<PartyHorn>(FindObjectsInactive.Include);
            if (!horn) return;
            I = horn;
            horn._rest = horn.model.transform.localPosition;
            horn.Refresh();
            new GameObject("HornDriver").AddComponent<Driver>().Init(g, horn);
        }

        /// <summary>Живёт на камере и работает, даже если двор выключен.</summary>
        sealed class Driver : MonoBehaviour
        {
            PartyHorn _horn;
            public void Init(Game g, PartyHorn h) { _horn = h; transform.SetParent(g.transform, false); }
            void Update() { if (_horn) _horn.Step(); }
        }

        public static bool Owned => Progress.D.horn;
        public override string Prompt => "Взять дуделку";
        public override bool CanInteract => !Owned;

        public override void Interact()
        {
            if (Owned) return;
            var g = Game.I;
            Progress.D.horn = true;
            Progress.Save();
            Refresh();
            Sfx.Play2D(g.sfx.pickup, 0.6f);
            Fx.Sparks(transform.position, 8);
            g.Hud.Subtitle("", "Дуделка! <color=#ffd66b>[E]</color> — подудеть", 4f);
            _next = Time.time + 0.35f;
        }

        public void Refresh()
        {
            model.SetActive(!Owned);
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = !Owned;
        }

        /// <summary>[E] в пустоту. Возвращает false, если дуделки нет или ещё рано.</summary>
        public static bool TryToot()
        {
            var g = Game.I;
            if (!I || !Owned || !g || Time.time < I._next) return false;
            if (!(g.Phase is Phase.Day or Phase.Morning or Phase.Night)) return false;
            I.Toot(g);
            return true;
        }

        void Toot(Game g)
        {
            _next = Time.time + Cooldown;
            _blow = 0f;
            _keep = 0.85f;
            Vector3 at = g.player.cam.transform.position;
            Vector3 f = g.player.cam.transform.forward;
            Sfx.Play(g.sfx.horn, at + f * 0.5f, 0.75f, g.Phase == Phase.Night ? 0.82f : 1f, 0.05f);
            Fx.TearOff(at + f * 0.75f - Vector3.up * 0.1f, -f, 2);
            CameraShake.Kick(-0.7f, 0, 0, -0.8f);
            if (g.echo) g.echo.Emit(at + f, 4f);
            Tooted?.Invoke(g.player.transform.position);
        }

        void BuildView(Game g)
        {
            var copy = Instantiate(model, g.player.cam.transform);
            copy.name = "HornView";
            copy.SetActive(true);
            foreach (var c in copy.GetComponentsInChildren<Collider>(true)) Destroy(c);
            _view = copy.transform;
            _view.localRotation = Quaternion.identity;
            foreach (var t in copy.GetComponentsInChildren<Transform>(true))
                if (t.name == "Roll") { _roll = t; _rollScale = t.localScale; }
        }

        void Step()
        {
            var g = Game.I;
            if (!g || !g.player) return;
            if (!Owned)
            {
                if (_view) _view.gameObject.SetActive(false);
                // На столе дуделка чуть подпрыгивает: мимо не пройдёшь.
                if (model.activeInHierarchy)
                {
                    float hop = Mathf.Max(0f, Mathf.Sin(Time.time * 2.4f));
                    model.transform.localPosition = _rest + Vector3.up * (hop * hop * 0.07f);
                }
                return;
            }
            if (!_view) BuildView(g);
            float dt = Time.deltaTime;
            _keep -= dt;
            _blow = Mathf.Min(1f, _blow + dt / 0.5f);
            _lift = Mathf.MoveTowards(_lift, _keep > 0f && !g.UiBlocksInput ? 1f : 0f, dt * (_keep > 0f ? 9f : 4f));
            bool on = _lift > 0.001f;
            if (_view.gameObject.activeSelf != on) _view.gameObject.SetActive(on);
            if (!on) return;
            float shake = _blow < 0.6f ? Mathf.Sin(Time.time * 70f) * 0.0022f : 0f;
            _view.localPosition = Vector3.Lerp(Hidden, Raised, Ease.OutCubic(_lift)) + new Vector3(0, shake, 0);
            _view.localRotation = Quaternion.Euler(Mathf.Lerp(35f, -4f, _lift), 0, 0);
            if (_roll)
            {
                // Язычок резко разворачивается, держится и сворачивается обратно.
                float open = _blow < 0.14f ? Ease.OutBack(_blow / 0.14f) : _blow < 0.6f ? 1f + Mathf.Sin(Time.time * 60f) * 0.03f : 1f - Ease.InOutCubic((_blow - 0.6f) / 0.4f);
                open = Mathf.Lerp(0.14f, 1.35f, open);
                float curl = Mathf.Lerp(2.1f, 1f, Mathf.Clamp01(open));
                _roll.localScale = RollAxis(_rollScale, open, curl);
            }
        }

        /// <summary>Какая локальная ось язычка смотрит вперёд, зависит от импорта FBX: берём ту, что длиннее всего в меше.</summary>
        int _axis = -1;
        Vector3 RollAxis(Vector3 s, float along, float thick)
        {
            if (_axis < 0)
            {
                var mf = _roll.GetComponentInChildren<MeshFilter>(true);
                Vector3 b = mf ? mf.sharedMesh.bounds.size : Vector3.forward;
                _axis = b.x > b.y && b.x > b.z ? 0 : b.y > b.z ? 1 : 2;
            }
            for (int i = 0; i < 3; i++) s[i] *= i == _axis ? along : 1f;
            // толщина растёт только по самой тонкой оси и только чуть-чуть
            return s * Mathf.Lerp(1f, thick, 0.06f);
        }
    }
}
