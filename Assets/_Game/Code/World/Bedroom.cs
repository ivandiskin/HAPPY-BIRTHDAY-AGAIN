using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Детская комната-коробка. Утро: игрок лежит в кровати, встаёт, трёт глаза, смотрит на растяжку
    /// и круглое окно. Потом стены падают наружу, как у раскрытой коробки, и исчезают — вокруг двор.
    /// Каждая стена — шарнир у нижнего края; +Z шарнира смотрит наружу.</summary>
    public class Bedroom : MonoBehaviour
    {
        public Transform[] walls;
        public Transform ceiling;
        [Tooltip("Мебель и игрушки (исчезают после раскрытия).")]
        public Transform contents;
        [Tooltip("Где тело игрока, когда он лежит (голова на подушке). +Z — к ногам.")]
        public Transform lie;
        [Tooltip("Сидит на краю кровати.")]
        public Transform sit;
        [Tooltip("Стоит в центре комнаты, лицом к передней стене.")]
        public Transform stand;
        public Transform banner, window;
        public Light[] lights;

        Quaternion[] _wallRest;
        Vector3 _ceilRest;
        float[] _lightI;

        void Awake()
        {
            _wallRest = new Quaternion[walls.Length];
            for (int i = 0; i < walls.Length; i++) _wallRest[i] = walls[i].localRotation;
            _ceilRest = ceiling.localPosition;
            _lightI = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) _lightI[i] = lights[i].intensity;
            // надписи в комнате — тем же рукописным шрифтом, что и интерфейс
            foreach (var t in GetComponentsInChildren<UnityEngine.UI.Text>(true)) t.font = Ui.Font;
        }

        /// <summary>Собрать коробку обратно (до рассвета, под чёрным экраном).</summary>
        public void Close()
        {
            gameObject.SetActive(true);
            for (int i = 0; i < walls.Length; i++)
            {
                walls[i].gameObject.SetActive(true);
                walls[i].localRotation = _wallRest[i];
                walls[i].localScale = Vector3.one;
            }
            ceiling.gameObject.SetActive(true);
            ceiling.localPosition = _ceilRest;
            ceiling.localScale = Vector3.one;
            contents.gameObject.SetActive(true);
            contents.localScale = Vector3.one;
            for (int i = 0; i < lights.Length; i++) { lights[i].enabled = true; lights[i].intensity = _lightI[i]; }
        }

        public IEnumerator WakeCutscene(PlayerMotor p, Hands hands, Hud hud)
        {
            float yaw0 = stand.eulerAngles.y;
            p.Frozen = true;
            p.HeadHeight = 0.72f;
            p.SetPose(lie.position, yaw0, -78f);
            yield return hud.OpenEyes();
            yield return new WaitForSeconds(0.6f);

            // садится
            yield return Move(p, lie.position, sit.position, 0.72f, 1.05f, -78f, 8f, yaw0, yaw0, 1.5f);
            // трёт глаза
            yield return hands.RubEyes(1.3f);
            // смотрит на растяжку напротив, потом налево — в круглое окно, потом обратно
            yield return LookTo(p, banner.position, 0.9f);
            yield return new WaitForSeconds(0.7f);
            yield return LookTo(p, window.position, 1.1f);
            yield return new WaitForSeconds(0.9f);
            yield return LookTo(p, banner.position + Vector3.down * 0.6f, 0.9f);
            // встаёт
            yield return Move(p, sit.position, stand.position, 1.05f, p.standHeight, p.Pitch, 0f, p.Yaw, yaw0, 1.0f);
        }

        static IEnumerator Move(PlayerMotor p, Vector3 from, Vector3 to, float h0, float h1, float pitch0, float pitch1, float yaw0, float yaw1, float dur)
        {
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float e = Ease.InOutCubic(t / dur);
                p.HeadHeight = Mathf.Lerp(h0, h1, e);
                p.SetPose(Vector3.Lerp(from, to, e), Mathf.LerpAngle(yaw0, yaw1, e), Mathf.Lerp(pitch0, pitch1, e));
                yield return null;
            }
            p.HeadHeight = h1;
            p.SetPose(to, yaw1, pitch1);
        }

        static IEnumerator LookTo(PlayerMotor p, Vector3 point, float dur)
        {
            float yaw0 = p.Yaw, pitch0 = p.Pitch;
            Vector3 d = point - p.cam.transform.position;
            Vector3 flat = Vector3.ProjectOnPlane(d, Vector3.up);
            float yaw1 = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            float pitch1 = Mathf.Clamp(-Mathf.Atan2(d.y, flat.magnitude) * Mathf.Rad2Deg, -80f, 80f);
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float e = Ease.InOutCubic(t / dur);
                p.SetLook(Mathf.LerpAngle(yaw0, yaw1, e), Mathf.Lerp(pitch0, pitch1, e));
                yield return null;
            }
            p.SetLook(yaw1, pitch1);
        }

        /// <summary>Стены падают наружу (одна за другой, с отскоком), потолок улетает, всё исчезает.</summary>
        public IEnumerator Unfold()
        {
            var g = Game.I;
            float[] delay = { 0f, 0.12f, 0.2f, 0.28f };
            const float fall = 0.75f;
            float total = fall + 0.4f;
            bool[] landed = new bool[walls.Length];
            if (g && g.sfx) Sfx.Play(g.sfx.creak, transform.position + Vector3.up * 2f, 0.9f, 0.7f);
            for (float t = 0; t < total; t += Time.deltaTime)
            {
                for (int i = 0; i < walls.Length; i++)
                {
                    float k = Mathf.Clamp01((t - delay[i % delay.Length]) / fall);
                    walls[i].localRotation = _wallRest[i] * Quaternion.Euler(90f * Ease.OutBounce(k), 0, 0);
                    if (k >= 0.36f && !landed[i])
                    {
                        landed[i] = true;
                        if (g && g.sfx) Sfx.Play(g.sfx.thud, walls[i].position, 1f, 0.75f);
                        CameraShake.Add(0.18f);
                        Fx.Smoke(walls[i].position + walls[i].forward * 1.5f, 14, 1.5f);
                    }
                }
                float c = Ease.InCubic(t / total);
                ceiling.localPosition = _ceilRest + Vector3.up * c * 14f;
                for (int i = 0; i < lights.Length; i++) lights[i].intensity = _lightI[i] * (1f - c);
                yield return null;
            }
            ceiling.gameObject.SetActive(false);
            foreach (var l in lights) l.enabled = false;
            yield return new WaitForSeconds(0.5f);
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                float s = 1f - Ease.InCubic(t / 0.6f);
                foreach (var w in walls) w.localScale = new Vector3(s, s, s);
                contents.localScale = Vector3.one * s;
                yield return null;
            }
            foreach (var w in walls) w.gameObject.SetActive(false);
            contents.gameObject.SetActive(false);
        }
    }
}
