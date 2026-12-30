namespace SevenDawns
{
    /// <summary>
    /// A minigame. The shell gives it a play area and its settings from story data; it reports back
    /// with shell.Finish(result) when the player wins or loses before the timer.
    /// </summary>
    public interface IMinigame
    {
        /// <summary>Builds the game inside shell.Area, reading difficulty with shell.Setting.</summary>
        void Init(MinigameShell shell);

        void Tick(float seconds);

        /// <summary>The result to use when the shell's timer runs out.</summary>
        MinigameResult TimeUp();
    }

    public static class MinigameFactory
    {
        /// <summary>Returns null for a minigame that is not built yet; the story then shows a stand-in.</summary>
        public static IMinigame Create(string id)
        {
            switch (id)
            {
                case "match3": return new Match3Minigame();
                case "timing_ring": return new TimingRingMinigame();
                case "drag_drop": return new DragDropMinigame();
                case "hotspot": return new HotspotMinigame();
                case "wires": return new WiresMinigame();
                case "whack": return new WhackMinigame();
                case "rapid_tap": return new RapidTapMinigame();
                case "hold_fill": return new HoldFillMinigame();
                case "light_code": return new LightCodeMinigame();
                default: return null;
            }
        }
    }
}
