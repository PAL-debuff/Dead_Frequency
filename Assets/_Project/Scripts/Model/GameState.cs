namespace DeadFrequency.Model
{
    public enum GameState : byte
    {
        WaitingToStart = 0,
        Countdown = 1,
        Playing = 2,
        GameOver = 3,
    }
}
