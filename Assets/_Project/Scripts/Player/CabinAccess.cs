namespace PortCrane
{
    /// <summary>The access post at the foot of the crane.</summary>
    public class CabinAccess : Interactable
    {
        public override string Prompt => "Enter crane cabin";
        public override bool Available => Level.Current.player.Mode == PlayerMode.OnFoot;
        protected override void OnUse() => Level.Current.player.RequestEnter();
    }
}
