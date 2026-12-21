namespace HBA
{
    /// <summary>Кровать — единственное действие в комнате.</summary>
    public class BedSpot : Interactable
    {
        public override string Prompt => Lines.BedPrompt;
        public override bool CanInteract => Game.I && Game.I.Phase == Phase.Night;
        public override string BlockedPrompt => null;
        public override void Interact() => Game.I?.RequestSleep();
    }
}
