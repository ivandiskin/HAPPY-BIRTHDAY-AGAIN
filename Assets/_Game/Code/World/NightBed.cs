namespace HBA
{
    /// <summary>Кровать ночью. Лечь можно только после того, как задул свечи и загадал желание.</summary>
    public class NightBed : Interactable
    {
        public override string Prompt => "Лечь спать";
        public override bool CanInteract
        {
            get
            {
                var g = Game.I;
                return g && g.Phase == Phase.Night && g.cake.Blown && !g.UiBlocksInput;
            }
        }
        public override string BlockedPrompt => Game.I && Game.I.Phase == Phase.Night ? "Сначала задуй свечи" : null;
        public override void Interact() => Game.I.RequestSleep();
    }
}
