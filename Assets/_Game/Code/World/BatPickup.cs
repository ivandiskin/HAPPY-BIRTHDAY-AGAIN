using UnityEngine;

namespace HBA
{
    /// <summary>Бита в сарае. Подобранная, она сразу заменяет кулаки.</summary>
    public sealed class BatPickup : Interactable
    {
        public override string Prompt => "Взять биту";
        public override bool CanInteract => Progress.Level(WishKind.Bat) == 0;
        Renderer[] _renderers;

        void OnEnable() => Refresh();

        public override void Interact()
        {
            if (!CanInteract) return;
            var g = Game.I;
            Progress.D.wish[(int)WishKind.Bat] = 1;
            Progress.Save();
            Refresh();
            Sfx.Play2D(g.sfx.pickup, 0.55f, 0.8f);
            Sfx.Play(g.sfx.thud, transform.position, 0.5f, 1.2f);
            g.Hud.Subtitle("", "Вся липкая. Наверное, от конфет.", 3.5f);
        }

        void Refresh()
        {
            _renderers ??= GetComponentsInChildren<Renderer>(true);
            foreach (var r in _renderers) r.enabled = CanInteract;
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = CanInteract;
        }
    }
}
