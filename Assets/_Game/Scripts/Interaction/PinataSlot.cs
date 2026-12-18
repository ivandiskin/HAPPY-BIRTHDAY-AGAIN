using UnityEngine;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Фигурка пиньяты на полке. E — повесить её на крюк.</summary>
    public class PinataSlot : Interactable
    {
        public int index;
        public PinataHanger hanger;
        public GameObject lockedCover;   // бумажный пакет со знаком вопроса
        public GameObject figurine;
        public Text label;

        Game G => Game.I;
        bool Unlocked => G.IsUnlocked(index);

        public override string Prompt
        {
            get
            {
                if (!Unlocked) return "Сначала разбей ту, что перед ней";
                if (hanger.Current != null && hanger.Current.Index == index && hanger.Current.gameObject.activeSelf && !hanger.Current.Broken) return "";
                if (hanger.IsBusy) return "Подожди, ещё не убрали";
                return $"E – повесить: {G.balance.pinatas[index].displayName}";
            }
        }

        public override bool CanInteract => Unlocked && !hanger.IsBusy;

        void Start()
        {
            G.PinataDefeated += (_, _) => Refresh();
            Refresh();
        }

        void Refresh()
        {
            bool u = Unlocked;
            if (lockedCover) lockedCover.SetActive(!u);
            if (figurine) figurine.SetActive(u);
            if (label)
            {
                var d = G.balance.pinatas[index];
                label.text = u ? d.displayName + (G.IsDefeated(index) && !d.isFinale ? $"\n<size=70%>{d.candyReward}+</size>" : "") : "???";
            }
        }

        public override void Interact(PlayerController player)
        {
            if (!CanInteract) return;
            hanger.Hang(index);
            Sfx.Play(G.style.pickup, transform.position, 0.6f, 0.8f);
        }
    }
}
