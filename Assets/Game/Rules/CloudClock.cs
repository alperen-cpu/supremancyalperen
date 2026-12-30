namespace Game.Rules
{
    /// <summary>
    /// When the match goes up while it is played. A phone stops the game the moment it is put away, too early to send anything
    /// then: what is not up by that time stays behind.
    /// </summary>
    public sealed class CloudClock
    {
        public const double Every = 60, AfterOrder = 3, Apart = 20;
        double last = double.NegativeInfinity, order = double.NegativeInfinity;

        /// <summary>The player has done something they would miss on the other device.</summary>
        public void Ordered(double now) => order = now;

        /// <summary>True when it is time, and counts from there again.</summary>
        public bool Due(double now)
        {
            bool fresh = order > last && now >= order + AfterOrder && now >= last + Apart;
            if (!fresh && now < last + Every) return false;
            last = now;
            return true;
        }
    }
}
