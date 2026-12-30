using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Сарай под замком. Изнутри стучат несколько раз подряд; если рядом подудеть столько же раз,
    /// замок падает и дверь открывается сама. Внутри — ростовые куклы с чьего-то праздника и бита.
    /// Ссылки расставляет установщик дворов; без них сарай просто стоит запертым и стучит по ночам.</summary>
    public sealed class ShedSecret : Interactable
    {
        [Tooltip("Навесной замок целиком и его дужка.")]
        public Transform padlock, shackle;
        [Tooltip("Куклы, стул, лампа: включаются, когда дверь открывается.")]
        public GameObject tableau;
        public Light bulb;
        public Transform bulbPivot;
        public Renderer bulbGlass;
        public float openAngle = 118f;

        const float HearRange = 5.5f;
        Game _game;
        Collider[] _colliders;
        Quaternion _doorRest, _bulbRest, _lockRest;
        Vector3 _lockPos;
        float _doorAngle, _knockIn, _bulbBase, _lastToot = -10f, _cryIn = 2f, _flickerUntil, _offUntil;
        int _secret, _knocksLeft, _toots;
        bool _opening, _init, _busted;

        bool Open => Progress.D.shedOpen && tableau;

        public static void Create(Game g)
        {
            if (!g) return;
            var shed = GameObject.Find("GardenShed");
            if (!shed) return;
            foreach (var door in shed.GetComponentsInChildren<Transform>(true))
            {
                if (door.name != "Door") continue;
                var secret = door.GetComponent<ShedSecret>();
                if (!secret) secret = door.gameObject.AddComponent<ShedSecret>();
                secret.Init(g);
                return;
            }
        }

        void Init(Game g)
        {
            _game = g;
            if (!_init)
            {
                _init = true;
                _doorRest = transform.rotation;
                if (bulbPivot) _bulbRest = bulbPivot.localRotation;
                if (padlock) { _lockPos = padlock.localPosition; _lockRest = padlock.localRotation; }
                if (bulb) _bulbBase = bulb.intensity;
                PartyHorn.Tooted += OnToot;
            }
            Refresh();
        }

        void OnDestroy()
        {
            PartyHorn.Tooted -= OnToot;
            if (_glass) Destroy(_glass);
            Shader.SetGlobalFloat(RoomOn, 0f);
        }

        static readonly int RoomOn = Shader.PropertyToID("_HBADarkRoomOn"), Room = Shader.PropertyToID("_HBADarkRoom");

        void Refresh()
        {
            _secret = Random.Range(2, 5);
            _knocksLeft = _toots = 0;
            _knockIn = Random.Range(5f, 9f);
            _busted = Open;
            _doorAngle = Open ? openAngle : 0f;
            ApplyDoor();
            if (tableau) tableau.SetActive(Open);
            if (padlock) padlock.gameObject.SetActive(!Open);
            if (bulb) bulb.enabled = Open;
            // Внутри сарая темно даже днём (шейдер StylizedWorld).
            if (tableau) Shader.SetGlobalMatrix(Room, tableau.transform.worldToLocalMatrix);
            Shader.SetGlobalFloat(RoomOn, tableau ? 1f : 0f);
        }

        public override string Prompt => padlock ? "Подёргать замок" : "Сарай закрыт";
        public override bool CanInteract => padlock && !Open && !_opening && _game && _game.Phase is Phase.Day or Phase.Night;

        public override void Interact()
        {
            if (!CanInteract) return;
            Sfx.Play(_game.sfx.rattle, padlock.position, 0.5f, 1.35f);
            StartCoroutine(Rattle());
            _game.Hud.Subtitle("", PartyHorn.Owned ? "Заперто. Изнутри стучат и будто ждут ответа." : "Заперто. Изнутри кто-то постучал.", 3f);
            if (_knocksLeft == 0) { _knocksLeft = _secret; _knockIn = 0.9f; _toots = 0; }
        }

        IEnumerator Rattle()
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.4f)
            {
                padlock.localRotation = _lockRest * Quaternion.Euler(0, 0, Mathf.Sin(t * 34f) * 16f * (1f - t));
                yield return null;
            }
            padlock.localRotation = _lockRest;
        }

        float PlayerDistance => _game && _game.player ? Vector3.Distance(_game.player.transform.position, Vector3.Scale(transform.position, new Vector3(1, 0, 1))) : 99f;

        void OnToot(Vector3 from)
        {
            if (Open || _opening || !padlock || PlayerDistance > HearRange) return;
            _knocksLeft = 0; // замолкает и слушает
            _toots++;
            _lastToot = Time.time;
        }

        void Update()
        {
            if (!_game || !_game.sfx) return;
            if (_busted != Open && !_opening) Refresh(); // начали заново
            if (Open) { Inside(); return; }
            if (_opening || _game.Cinematic) return;
            bool night = _game.Phase == Phase.Night, day = _game.Phase == Phase.Day;
            if (!night && !day) return;

            if (_toots > 0)
            {
                if (Time.time - _lastToot < 1.25f) return;
                bool right = _toots == _secret;
                _toots = 0;
                if (right) { StartCoroutine(OpenUp()); return; }
                Sfx.Play(_game.sfx.thud, transform.position + Vector3.up * 0.7f, 0.85f, 0.55f, 0.02f);
                StartCoroutine(Jolt());
                _knocksLeft = 0;
                _knockIn = 1.7f;
                return;
            }
            // Днём стучит, только когда игрок рядом и может услышать.
            if (day && (!padlock || PlayerDistance > 7f)) return;
            _knockIn -= Time.deltaTime;
            if (_knockIn > 0f) return;
            if (_knocksLeft == 0) _knocksLeft = padlock ? _secret : Random.Range(1, 4);
            Sfx.Play(_game.sfx.thud, transform.position + Vector3.up * 0.7f, day ? 0.6f : 0.42f, 0.74f, 0.02f);
            StartCoroutine(Jolt());
            _knocksLeft--;
            _knockIn = _knocksLeft > 0 ? 0.5f : PartyHorn.Owned ? 5f : night ? Random.Range(24f, 40f) : 13f;
        }

        IEnumerator Jolt()
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.16f)
            {
                _doorAngle = Mathf.Sin(t * Mathf.PI) * 1.6f;
                ApplyDoor();
                yield return null;
            }
            _doorAngle = 0f;
            ApplyDoor();
        }

        void ApplyDoor()
        {
            // Дверь открывается наружу; сторону считаем от середины сарая.
            transform.rotation = Quaternion.AngleAxis(_doorAngle * Side, Vector3.up) * _doorRest;
        }

        float _side;
        float Side
        {
            get
            {
                if (_side != 0f) return _side;
                var r = GetComponentInChildren<Renderer>(true);
                Vector3 arm = r ? r.bounds.center - transform.position : transform.right;
                Vector3 outward = transform.position + arm - transform.root.position;
                arm.y = outward.y = 0;
                return _side = Vector3.Dot(Vector3.Cross(Vector3.up, arm), outward) >= 0f ? 1f : -1f;
            }
        }

        IEnumerator OpenUp()
        {
            _opening = true;
            var bank = _game.sfx;
            yield return new WaitForSeconds(0.5f);
            // Один тихий ответный стук.
            Sfx.Play(bank.thud, transform.position + Vector3.up * 0.7f, 0.4f, 0.9f, 0f);
            yield return new WaitForSeconds(0.75f);

            Vector3 at = padlock.position;
            Sfx.Play(bank.tick, at, 0.9f, 0.7f);
            Sfx.Play(bank.rattle, at, 0.5f, 1.4f);
            Fx.Sparks(at, 6);
            if (shackle)
            {
                Vector3 p = shackle.localPosition;
                Quaternion q = shackle.localRotation;
                for (float t = 0; t < 1f; t += Time.deltaTime / 0.14f)
                {
                    shackle.position = padlock.TransformPoint(p) + Vector3.up * 0.03f * Ease.OutCubic(t);
                    yield return null;
                }
                shackle.localRotation = q;
            }
            // Замок падает в траву.
            Vector3 from = padlock.position, away = Vector3.ProjectOnPlane(at - transform.root.position, Vector3.up).normalized;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.42f)
            {
                Vector3 pos = from + away * 0.35f * t;
                pos.y = Mathf.Lerp(from.y, 0.06f, t * t);
                padlock.SetPositionAndRotation(pos, Quaternion.Euler(200f * t, 90f * t, 40f * t));
                yield return null;
            }
            Sfx.Play(bank.rattle, padlock.position, 0.45f, 1.1f);

            Progress.D.shedOpen = true;
            _busted = true;
            Progress.Save();
            tableau.SetActive(true);
            _offUntil = Time.time + 1.1f;
            _flickerUntil = Time.time + 2.6f;
            yield return new WaitForSeconds(0.35f);
            Sfx.Duck(1f, 3f, 2f);
            Sfx.Play(bank.creak, transform.position + Vector3.up, 0.9f, 0.7f, 0.02f);
            for (float t = 0; t < 1f; t += Time.deltaTime / 2.1f)
            {
                _doorAngle = openAngle * Ease.InOutCubic(t);
                ApplyDoor();
                yield return null;
            }
            _doorAngle = openAngle;
            ApplyDoor();
            _opening = false;
            _cryIn = 0.2f;
        }

        Material _glass;
        /// <summary>Колба светится сама: лампа внутри неё своё стекло осветить не может.</summary>
        void Glass(float k)
        {
            if (!bulbGlass) return;
            if (!_glass)
            {
                _glass = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                var mats = bulbGlass.materials;
                for (int i = 0; i < mats.Length; i++) if (mats[i].name.Contains("BulbGlow")) mats[i] = _glass;
                bulbGlass.materials = mats;
            }
            _glass.color = Color.Lerp(new Color(0.16f, 0.13f, 0.10f), new Color(2.2f, 1.7f, 0.95f), k);
        }

        /// <summary>Открыто: лампочка качается и моргает. Плач слышен, пока игрок не подойдёт вплотную.</summary>
        void Inside()
        {
            if (_opening && _doorAngle <= 0f) return;
            if (bulbPivot) bulbPivot.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.7f) * 5f, 0, Mathf.Sin(Time.time * 1.3f + 1f) * 4f) * _bulbRest;
            if (bulb)
            {
                float k = 1f;
                if (Time.time < _offUntil) k = 0f;
                else if (Time.time < _flickerUntil) k = Random.value < 0.4f ? 0.1f : 1f;
                else if (Mathf.PerlinNoise(Time.time * 1.8f, 3.7f) > 0.77f) k = 0.35f;
                bulb.enabled = k > 0f;
                bulb.intensity = _bulbBase * k;
                Glass(k);
            }
            if (_game.Phase != Phase.Day && _game.Phase != Phase.Night) return;
            _cryIn -= Time.deltaTime;
            if (_cryIn > 0f) return;
            float d = PlayerDistance;
            if (d < 2.1f) { _cryIn = 2.5f; return; }
            _cryIn = Random.Range(1.1f, 1.7f) + (Random.value < 0.3f ? Random.Range(6f, 12f) : 0f);
            if (Soundscape.I) Soundscape.I.Whimper(transform.root.position + Vector3.up * 0.8f, Mathf.Lerp(0.34f, 0.08f, d / 9f));
        }
    }
}
