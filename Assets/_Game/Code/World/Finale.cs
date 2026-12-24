using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HBA
{
    /// <summary>Последнее желание исполняется.
    /// I.   Утро без свечей. Двор в тумане, все — мама, он с битой — повернулись к ламе на ветке. Тихо.
    /// II.  Игрок подходит — и оказывается внутри пиньяты. Бахрома висит перед глазами. Он подходит, замахивается.
    ///      Удары, которые игрок сотни раз наносил сам, теперь звучат изнутри. Мама улыбается: «Загадай желание».
    /// III. Чёрное. Камера поднимается из двора — потолка больше нет — и выходит из обувной коробки.
    ///      Коробка стоит на полу тёмной детской. Рядом, обняв колени, сидит ребёнок в радужной бахроме и смотрит в неё.
    ///      Под дверью полоска света. Шаги. Свет перекрывают две тени. «С днём рождения».
    /// IV.  Титры не нужны. Праздник начинается снова — и теперь он уже треснул с первого утра.</summary>
    public class Finale : MonoBehaviour
    {
        [Header("Двор")]
        public TallFigure figure;
        public GameObject[] ceiling;            // весь потолок: в финале его нет
        public Renderer[] hideInRoom;           // плафоны висят в воздухе, газон торчит из коробки — прячем
        public GameObject fringeVeil;           // полоски бахромы перед камерой (ребёнок внутри пиньяты)
        [Header("Комната")]
        public GameObject room;                 // огромная детская вокруг двора-коробки
        public Camera roomCam;
        public Transform boxCenter, childHead, doorStrip;
        public Transform[] feet;                // две тени, которые встают у полоски света
        public Light doorLight;
        [Tooltip("Во сколько раз комната больше двора (масштаб коробки).")]
        public float roomScale = 30f;
        public Renderer boxLabel;

        Game _g;
        float _lookYaw, _lookPitch;

        public bool Running { get; private set; }
        bool _roomOn;
        bool[] _ceilingWas;
        float _doorLight0;
        Pinata _hidden;

        void Awake()
        {
            _g = Game.I ? Game.I : FindFirstObjectByType<Game>();
            if (room) room.SetActive(false);
            if (fringeVeil) fringeVeil.SetActive(false);
            if (doorLight) _doorLight0 = doorLight.intensity;
            if (roomCam) roomCam.enabled = false;
            if (roomCam && roomCam.TryGetComponent<AudioListener>(out var l)) l.enabled = false;
            if (boxLabel)
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetTexture("_BaseMap", MemoryArt.BoxLabel());
                mpb.SetTexture("_MainTex", MemoryArt.BoxLabel());
                mpb.SetColor("_BaseColor", Color.white);
                boxLabel.SetPropertyBlock(mpb);
            }
        }

        public IEnumerator Run()
        {
            Running = true;
            _g = Game.I;
            var g = _g;
            _lookYaw = _lookPitch = 0;
            yield return PartMorning(g);
            yield return PartPinata(g);
            yield return PartBox(g);
            yield return PartAgain(g);
            Running = false;
        }

        // ---------------- I. утро без свечей ----------------

        IEnumerator PartMorning(Game g)
        {
            g.Hud.SetFade(1);
            g.Cinematic = false;
            g.HudHidden = true;
            if (g.unraveling) g.unraveling.Morning(Dread.Max);
            if (figure) figure.Hide();
            g.pavilion.ApplyFinale();
            g.house.CloseInstant();
            g.house.SetNight(false);
            g.stalker.Hide();
            g.cake.Setup(g.Candles, false);
            g.cake.Unlit();
            g.spots.Prepare();
            var p = g.spots.HangFinale();
            g.fists.Show(false);
            g.player.SpeedMul = 0.62f;
            g.player.SetPose(g.spawn.position, g.spawn.eulerAngles.y, 2f);
            if (g.echo) g.echo.SetOn(false);

            // туман гуще, свет как перед грозой
            var a = g.atmosphere;
            a.dayFogColor = new Color(0.42f, 0.33f, 0.47f);
            a.dayFogDensity = 0.085f;
            a.topDayIntensity = 0.4f;
            a.Set(0.18f);

            yield return null;
            if (p) p.SettleNow();
            yield return null;
            Vector3 pin = p ? p.Center : g.cake.transform.position;
            Vector3 pinFloor = new(pin.x, 0, pin.z);

            // мама у торта лицом к ламе, улыбка та же
            g.mom.DayMode(g.momDaySpot);
            g.mom.Waving = false;
            g.mom.Frozen = true;
            g.mom.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(pinFloor - g.mom.transform.position, Vector3.up));
            // он ждёт за ламой, у дерева, бита опущена: с порога его видно, но до него ещё идти
            Vector3 beyond = Vector3.ProjectOnPlane(pinFloor - g.spawn.position, Vector3.up).normalized;
            if (beyond.sqrMagnitude < 0.01f) beyond = Vector3.forward;
            Vector3 figureWait = pinFloor + Quaternion.Euler(0, 25f, 0) * beyond * 2.1f;
            if (figure) figure.Scripted(figureWait, pinFloor, true);

            g.SetPhase(Phase.Day);
            Soundscape.I?.SilenceNow(false);
            Soundscape.I?.Muffle(0.35f);
            Soundscape.I?.PlayBox(Soundscape.Box.Warped, g.mom.transform.position + Vector3.up, 0.45f, 0.82f);
            yield return g.Hud.FadeTo(0, 2.4f);
            g.player.Frozen = false;
            PlayerMotor.LockCursor(true);

            // ничего не происходит, пока игрок сам не подойдёт
            float t = 0;
            while (t < 50f)
            {
                t += Time.deltaTime;
                Vector3 d = g.player.transform.position - pinFloor;
                d.y = 0;
                if (d.magnitude < 2.9f) break;
                yield return null;
            }
            g.Cinematic = true;
            g.player.Frozen = true;
            Soundscape.I?.StopBox();
            Soundscape.I?.Heart(0.9f);
            // взгляд сам находит ламу
            float yaw0 = g.player.Yaw, pitch0 = g.player.Pitch;
            Vector3 to = pin - g.player.cam.transform.position;
            float yaw1 = Quaternion.LookRotation(Vector3.ProjectOnPlane(to, Vector3.up)).eulerAngles.y;
            float pitch1 = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            for (float k = 0; k < 1.6f; k += Time.deltaTime)
            {
                float e = Ease.InOutCubic(k / 1.6f);
                g.player.SetLook(Mathf.LerpAngle(yaw0, yaw1, e), Mathf.Lerp(pitch0, pitch1, e));
                yield return null;
            }
            yield return new WaitForSeconds(0.7f);
            Soundscape.I?.Heart(1f);
            yield return new WaitForSeconds(0.55f);
            Soundscape.I?.SilenceNow(true);
            g.Hud.SetFade(1);
            yield return new WaitForSecondsRealtime(1.4f);
        }

        // ---------------- II. внутри ----------------

        IEnumerator PartPinata(Game g)
        {
            var p = g.spots.spots.Count > 0 ? g.spots.spots[0].pinata : null;
            if (!p) yield break;
            _hidden = p;
            if (p.visual) p.visual.gameObject.SetActive(false);
            if (fringeVeil) fringeVeil.SetActive(true);
            Vector3 pinFloor = new(p.Center.x, 0, p.Center.z);

            // он отходит подальше, чтобы подойти заново — уже к тебе
            Vector3 away = Vector3.ProjectOnPlane(g.mom.transform.position - pinFloor, Vector3.up).normalized;
            Vector3 start = pinFloor + Quaternion.Euler(0, 25f, 0) * away * 5.5f;
            Vector3 strike = pinFloor + Quaternion.Euler(0, 25f, 0) * away * 1.45f;
            if (figure) figure.Scripted(start, pinFloor, true);
            // мама — за его спиной, смотрит прямо на тебя
            g.mom.transform.position = pinFloor + away * 4.2f + Vector3.Cross(Vector3.up, away) * 1.1f;
            g.mom.transform.rotation = Quaternion.LookRotation(-away);

            _lookYaw = _lookPitch = 0;
            float baseYaw = Quaternion.LookRotation(away).eulerAngles.y;
            bool tracking = true;
            IEnumerator Track()
            {
                while (tracking)
                {
                    // голова игрока там, где сердце пиньяты; немного можно повертеть головой, но не больше
                    var m = Mouse.current;
                    if (m != null && !AdminMenu.BlocksInput)
                    {
                        Vector2 d = m.delta.ReadValue() * g.player.lookSensitivity * 0.5f;
                        _lookYaw = Mathf.Clamp(_lookYaw + d.x, -28f, 28f);
                        _lookPitch = Mathf.Clamp(_lookPitch - d.y, -20f, 30f);
                    }
                    var t = p.transform;
                    Vector3 c = p.Center;
                    g.player.SetPose(c - Vector3.up * g.player.HeadHeight, baseYaw + _lookYaw, _lookPitch + 6f);
                    // качание верёвки передаётся взгляду
                    Vector3 tilt = t.up;
                    g.player.cam.transform.localRotation = Quaternion.Euler(Vector3.Angle(Vector3.up, tilt) * 0.5f * Mathf.Sign(tilt.z), 0, -tilt.x * 40f);
                    g.mom.StareAtPlayer(Time.deltaTime);
                    yield return null;
                }
                g.player.cam.transform.localRotation = Quaternion.identity;
            }
            StartCoroutine(Track());

            Soundscape.I?.SilenceNow(false);
            Soundscape.I?.Muffle(0.55f);
            g.Hud.Letterbox(true);
            yield return g.Hud.FadeTo(0, 1.4f);
            StartCoroutine(BreathLoop(g, () => tracking));

            if (figure) yield return figure.WalkTo(strike, 1.1f);
            if (figure) figure.Face(p.Center);
            yield return new WaitForSeconds(1.2f);

            for (int i = 0; i < 4; i++)
            {
                int hit = i;
                if (figure) yield return figure.Swing(() => Impact(g, p, hit), hit == 0 ? 0.9f : 0.55f);
                else Impact(g, p, hit);
                if (hit == 1) g.mom.Say("Загадай желание.", 2.4f);
                if (hit == 3) break;
                yield return new WaitForSeconds(hit == 0 ? 1.1f : 0.75f);
            }
            tracking = false;
            yield return new WaitForSecondsRealtime(0.08f);
            Soundscape.I?.SilenceNow(true);
            g.Hud.SetFade(1);
            g.Hud.Letterbox(false);
            LeavePinata();
            p.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(2.6f);
        }

        IEnumerator BreathLoop(Game g, System.Func<bool> on)
        {
            while (on())
            {
                Soundscape.I?.Breath(g.player.cam.transform.position + g.player.cam.transform.forward * 0.2f, 0.35f);
                yield return new WaitForSeconds(Random.Range(1.1f, 1.6f));
            }
        }

        void Impact(Game g, Pinata p, int i)
        {
            var cam = g.player.cam.transform;
            Vector3 dir = figure ? (p.Center - figure.transform.position) : cam.forward;
            if (g.sfx)
            {
                Sfx.Play(g.sfx.hitHeavy, cam.position, 1f, 0.72f - i * 0.05f, 0.02f);
                Sfx.Play(g.sfx.crunch, cam.position, 0.8f, 0.8f);
            }
            Soundscape.I?.Whimper(cam.position, 0.55f + i * 0.08f);
            CameraShake.Add(1.1f + i * 0.25f);
            g.Hud.Flash(i == 3 ? new Color(0.6f, 0.05f, 0.12f) : Color.white, 0.85f);
            Fx.Scraps(p.Center, -dir.normalized + Vector3.up * 0.3f, 30);
            p.Kick(dir, 0.9f + i * 0.2f);
            HitStop.Do(0.09f);
            PsxLook.Glitch(0.9f);
            if (i == 3)
            {
                Fx.Confetti(p.Center, 60);
                g.candy.Burst(p.Center, 30, g.balance.maxCandyObjects, 3.8f, dir.normalized * 0.3f);
                if (g.sfx) Sfx.Play(g.sfx.breakBurst, cam.position, 1f, 0.7f);
            }
        }

        // ---------------- III. коробка ----------------

        IEnumerator PartBox(Game g)
        {
            g.Hud.SetFade(1);
            if (figure) figure.Scripted(figure.transform.position, figure.transform.position + Vector3.forward, true);
            _roomOn = true;
            _ceilingWas = new bool[ceiling != null ? ceiling.Length : 0];
            for (int i = 0; i < _ceilingWas.Length; i++)
                if (ceiling[i]) { _ceilingWas[i] = ceiling[i].activeSelf; ceiling[i].SetActive(false); }
            Show(hideInRoom, false);
            if (g.unraveling && g.unraveling.eye) g.unraveling.eye.gameObject.SetActive(false);
            if (room) room.SetActive(true);

            // ночь в комнате: луна из окна, синий полумрак; коробка изнутри освещена, как сцена
            var a = g.atmosphere;
            a.Set(1f);
            if (a.panelLights != null) foreach (var l in a.panelLights) if (l) { l.enabled = true; l.intensity = 2.4f; }
            float rk = Mathf.Max(1f, roomScale);
            RenderSettings.fog = true;
            RenderSettings.fogDensity = 0.08f / rk;
            RenderSettings.fogColor = new Color(0.05f, 0.06f, 0.12f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.19f, 0.34f);
            RenderSettings.ambientEquatorColor = new Color(0.1f, 0.11f, 0.2f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.04f, 0.07f);
            if (a.top) { a.top.intensity = 0.25f; a.top.color = new Color(0.45f, 0.5f, 0.95f); }
            if (g.unraveling) g.unraveling.gradeCap = 0.3f;

            SwitchCamera(true);

            Vector3 yard = new(0, 1.6f, 0.6f);
            Vector3 box = boxCenter ? boxCenter.position : Vector3.zero;
            Vector3 child = childHead ? childHead.position : box + new Vector3(-14, 10, 4);
            Vector3 door = doorStrip ? doorStrip.position : box + new Vector3(0, 0.3f, 70);
            Vector3 mid = Vector3.Lerp(box, child, 0.5f);
            // в единицах комнаты: k — во сколько раз комната больше двора
            var keys = new[]
            {
                (t: 0f,  pos: yard,                                         look: new Vector3(0, 6f, 2.4f)),
                (t: 4f,  pos: new Vector3(0, 4.2f, 1.2f),                   look: new Vector3(0, 0, 1.6f)),
                (t: 9f,  pos: new Vector3(0.5f, 0.6f * rk, 2.5f),            look: box),
                // отъезд: коробка на полу, рядом сидит ребёнок и смотрит в неё
                (t: 17f, pos: new Vector3(0.6f * rk, 0.5f * rk, -0.8f * rk),   look: Vector3.Lerp(box, child, 0.55f) + Vector3.down * 0.1f * rk),
                // из-за коробки: ребёнок слева, коробка внизу, прямо — дверь
                (t: 25f, pos: new Vector3(-0.05f * rk, 0.36f * rk, -0.8f * rk), look: door + new Vector3(0, 0.22f * rk, 0)),
            };

            Soundscape.I?.SilenceNow(false);
            Soundscape.I?.Muffle(0.2f);
            Soundscape.I?.PlayBox(Soundscape.Box.Clean, box + Vector3.up * 2f, 0.4f, 0.92f);
            StartCoroutine(g.Hud.FadeTo(0, 2.5f));

            float total = keys[keys.Length - 1].t;
            bool windDown = false;
            for (float t = 0; t <= total; t += Time.deltaTime)
            {
                int k = 0;
                while (k < keys.Length - 2 && t > keys[k + 1].t) k++;
                float u = Mathf.InverseLerp(keys[k].t, keys[k + 1].t, t);
                float e = Ease.InOutCubic(u);
                Vector3 p0 = keys[Mathf.Max(0, k - 1)].pos, p1 = keys[k].pos, p2 = keys[k + 1].pos, p3 = keys[Mathf.Min(keys.Length - 1, k + 2)].pos;
                Vector3 pos = CatmullRom(p0, p1, p2, p3, e);
                Vector3 look = Vector3.Lerp(keys[k].look, keys[k + 1].look, e);
                roomCam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
                if (!windDown && t > 15f) { windDown = true; Soundscape.I?.StopBox(); }
                yield return null;
            }

            // шаги за дверью
            yield return new WaitForSeconds(1.8f);
            for (int s = 0; s < 5; s++)
            {
                if (g.sfx) Sfx.Play(g.sfx.thud, door + Vector3.up * 2, 0.35f + s * 0.13f, 0.5f, 0.03f);
                yield return new WaitForSeconds(0.72f);
            }
            // две тени перекрывают свет под дверью
            if (feet != null)
            {
                for (float t = 0; t < 1f; t += Time.deltaTime)
                {
                    foreach (var f in feet) if (f) f.localScale = new Vector3(Mathf.Lerp(0.01f, 1f, Ease.OutCubic(t)), 1, 1);
                    if (doorLight) doorLight.intensity = Mathf.Lerp(_doorLight0, _doorLight0 * 0.35f, t);
                    yield return null;
                }
            }
            yield return new WaitForSeconds(2.6f);
            if (childHead) Soundscape.I?.Whimper(childHead.position, 0.7f);
            yield return new WaitForSeconds(1.6f);
            g.Hud.Subtitle("", "С днём рождения.", 3.4f);
            yield return new WaitForSeconds(3.6f);
            if (g.sfx) Sfx.Play(g.sfx.creak, door + Vector3.up * 8, 0.7f, 0.45f);
            yield return new WaitForSeconds(0.35f);
            Soundscape.I?.SilenceNow(true);
            g.Hud.SetFade(1);
            yield return new WaitForSecondsRealtime(3f);

            // вернуть мир на место
            LeaveRoom();
        }

        // ---------------- вернуть мир на место ----------------

        void SwitchCamera(bool toRoom)
        {
            // своя камера: игрок остаётся во дворе, смотрим мы
            var pc = _g.player.cam;
            pc.enabled = !toRoom;
            if (pc.TryGetComponent<AudioListener>(out var pl)) pl.enabled = !toRoom;
            roomCam.enabled = toRoom;
            if (roomCam.TryGetComponent<AudioListener>(out var rl)) rl.enabled = toRoom;
        }

        void LeavePinata()
        {
            if (fringeVeil) fringeVeil.SetActive(false);
            if (_hidden && _hidden.visual) _hidden.visual.gameObject.SetActive(true);
            _hidden = null;
            _g.player.cam.transform.localRotation = Quaternion.identity;
        }

        static void Show(Renderer[] list, bool on)
        {
            if (list == null) return;
            foreach (var r in list) if (r) r.enabled = on;
        }

        void LeaveRoom()
        {
            if (!_roomOn) return;
            _roomOn = false;
            SwitchCamera(false);
            if (room) room.SetActive(false);
            if (_g.unraveling) _g.unraveling.gradeCap = 1f;
            for (int i = 0; i < _ceilingWas.Length; i++) if (ceiling[i]) ceiling[i].SetActive(_ceilingWas[i]);
            Show(hideInRoom, true);
            if (feet != null) foreach (var f in feet) if (f) f.localScale = new Vector3(0.01f, 1, 1);
            if (doorLight) doorLight.intensity = _doorLight0;
        }

        /// <summary>Прервать финал на любом месте (F1) и вернуть двор, камеру и звук.</summary>
        public void Abort()
        {
            if (!Running) return;
            StopAllCoroutines();
            Running = false;
            LeavePinata();
            LeaveRoom();
            FreeWorld(_g);
        }

        void FreeWorld(Game g)
        {
            if (figure) figure.Hide();
            g.mom.Frozen = false;
            g.HudHidden = false;
            g.Cinematic = false;
            g.Hud.Letterbox(false);
            g.candy.Clear(); // конфеты из последней ламы не переходят в новый круг
            Soundscape.I?.ResetAll();
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        // ---------------- IV. снова ----------------

        IEnumerator PartAgain(Game g)
        {
            g.Hud.Subtitle("", "", 0);
            yield return new WaitForSecondsRealtime(1.5f);
            // счётчик на нуле, желаний нет. Найденное и увиденное остаётся
            var d = Progress.D;
            d.loops++;
            d.day = 1;
            d.candy = 0;
            d.wish = new int[Progress.WishSlots];
            d.wishNights = 0;
            d.broken = 0;
            d.balloonGiven = false;
            d.finaleQueued = false;
            d.stage = 0;
            Dread.Advance(); // новое утро всё равно начнётся с трещины
            Progress.MarkSeen(Seen.Ending);
            Progress.AddCandy(0);
            FreeWorld(g);
            g.player.Frozen = true;
            g.fists.SetFringe(0);
            Progress.Save(); // на этом титре естественно выйти из игры: финал уже засчитан
            g.SetPhase(Phase.Title);
            yield return g.Hud.Title(false, _ => { });
        }
    }
}
