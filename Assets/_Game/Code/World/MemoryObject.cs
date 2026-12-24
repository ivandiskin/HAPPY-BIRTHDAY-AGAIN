using System.Collections;
using UnityEngine;

namespace HBA
{
    public enum MemoryKind { Photo, Drawing, Card, Gift, MusicBox }

    /// <summary>Вещь из детства во дворе. Появляется на своей стадии, каждый цикл немного другая.
    /// [E] — посмотреть вблизи (MemoryView) / открыть подарок / завести шкатулку. Найденное — слоты в HUD.</summary>
    public class MemoryObject : Interactable
    {
        public MemoryKind kind;
        [Tooltip("С какой стадии ужаса вещь появляется во дворе.")]
        public int minStage = 1;
        [Tooltip("Поверхность с картинкой (Image у Polaroid, Paper у Drawing): на неё кладётся текстура стадии.")]
        public Renderer picture;
        [Tooltip("Шкатулка: крутящаяся фигурка и ручка.")]
        public Transform spinner, crank;
        [Tooltip("Подарок: крышка, которая слетает.")]
        public Transform lid;
        [Tooltip("Позиции по стадиям: вещь сдвигается между циклами (знакомое не там, где было).")]
        public Vector3[] stagePositions;
        public float[] stageYaw;
        [Tooltip("Наклон поверх поворота (фото прислонено).")]
        public Vector3 tiltEuler;

        int _stage;
        bool _opened;
        float _spin;
        Vector3 _lidRest;
        Quaternion _lidRot;
        MaterialPropertyBlock _mpb;

        public static int Found => Progress.D.fragments;
        public static bool Has(MemoryKind k) => (Progress.D.fragments & (1 << (int)k)) != 0;

        public override string Prompt => kind switch
        {
            MemoryKind.Photo => "посмотреть фотографию",
            MemoryKind.Drawing => "посмотреть рисунок",
            MemoryKind.Card => "прочитать открытку",
            MemoryKind.Gift => _opened ? "заглянуть внутрь" : "открыть подарок",
            MemoryKind.MusicBox => "завести шкатулку",
            _ => "",
        };

        public override bool CanInteract
        {
            get
            {
                var g = Game.I;
                return g && (g.Phase == Phase.Day || g.Phase == Phase.Morning) && !(kind == MemoryKind.MusicBox && Soundscape.I && Soundscape.I.BoxPlaying);
            }
        }

        void Awake()
        {
            if (lid) { _lidRest = lid.localPosition; _lidRot = lid.localRotation; }
        }

        /// <summary>Утро: показать или спрятать, переложить на место этой стадии, обновить картинку.</summary>
        public void Prepare(int stage)
        {
            _stage = stage;
            bool on = stage >= minStage;
            gameObject.SetActive(on);
            if (!on) return;
            int i = Mathf.Min(stage - minStage, (stagePositions?.Length ?? 0) - 1);
            if (stagePositions != null && stagePositions.Length > 0 && i >= 0)
            {
                transform.position = stagePositions[i];
                if (stageYaw != null && i < stageYaw.Length) transform.rotation = Quaternion.Euler(0, stageYaw[i], 0) * Quaternion.Euler(tiltEuler);
            }
            _opened = false;
            if (lid) { lid.localPosition = _lidRest; lid.localRotation = _lidRot; lid.gameObject.SetActive(true); }
            if (picture)
            {
                var tex = Picture(stage);
                if (tex)
                {
                    _mpb ??= new MaterialPropertyBlock();
                    picture.GetPropertyBlock(_mpb);
                    _mpb.SetTexture("_BaseMap", tex);
                    _mpb.SetTexture("_MainTex", tex);
                    _mpb.SetColor("_BaseColor", Color.white);
                    picture.SetPropertyBlock(_mpb);
                }
            }
        }

        Texture2D Picture(int stage) => kind switch
        {
            MemoryKind.Photo => MemoryArt.Photo(stage),
            MemoryKind.Drawing => MemoryArt.Drawing(stage),
            MemoryKind.Card => MemoryArt.Card(stage),
            _ => null,
        };

        public override void Interact()
        {
            var g = Game.I;
            if (!g) return;
            Progress.FindMemory(kind);
            if (g.sfx) Sfx.Play(g.sfx.nudge, transform.position, 0.6f);
            switch (kind)
            {
                case MemoryKind.Photo:
                    MemoryView.Show(MemoryArt.Photo(_stage), _stage >= 4 ? "На обороте: «мой день рождения»." : "");
                    break;
                case MemoryKind.Drawing:
                    MemoryView.Show(MemoryArt.Drawing(_stage), "");
                    break;
                case MemoryKind.Card:
                    MemoryView.Show(MemoryArt.Card(_stage), MemoryArt.CardLine(_stage));
                    break;
                case MemoryKind.Gift:
                    StartCoroutine(OpenGift());
                    break;
                case MemoryKind.MusicBox:
                    var box = _stage <= 1 ? Soundscape.Box.Clean : _stage <= 3 ? Soundscape.Box.Warped : Soundscape.Box.Reversed;
                    Soundscape.I?.PlayBox(box, transform.position, 0.85f, _stage >= 5 ? 0.8f : 1f);
                    break;
            }
            if (g.unraveling) g.unraveling.OnMemoryTouched(this);
        }

        IEnumerator OpenGift()
        {
            if (!_opened)
            {
                _opened = true;
                var g = Game.I;
                if (g && g.sfx) Sfx.Play(g.sfx.pop, transform.position, 0.5f, 0.8f);
                // у нынешней модели крышка не отделяется: тогда только хлопок и короткая пауза
                if (!lid) yield return new WaitForSeconds(0.3f);
                Vector3 p0 = lid ? lid.localPosition : default;
                for (float t = 0; lid && t < 0.5f; t += Time.deltaTime)
                {
                    lid.localPosition = p0 + new Vector3(0.15f * t, Mathf.Sin(t / 0.5f * Mathf.PI) * 0.25f + t * 0.1f, 0);
                    lid.localRotation = _lidRot * Quaternion.Euler(0, 0, -100f * t / 0.5f);
                    yield return null;
                }
            }
            string line = _stage switch { <= 1 => "", <= 3 => "Обрывки бумажной бахромы.", 4 => "", _ => "" };
            MemoryView.Show(MemoryArt.Gift(_stage), line);
        }

        void Update()
        {
            if (kind != MemoryKind.MusicBox) return;
            bool playing = Soundscape.I && Soundscape.I.BoxPlaying;
            _spin = Mathf.MoveTowards(_spin, playing ? 1f : 0f, Time.deltaTime * 2f);
            float dir = _stage >= 4 ? -1f : 1f; // играет задом наперёд — и крутится назад
            if (spinner) spinner.Rotate(0, 90f * _spin * dir * Time.deltaTime, 0, Space.Self);
            if (crank) crank.Rotate(120f * _spin * dir * Time.deltaTime, 0, 0, Space.Self);
        }
    }
}
