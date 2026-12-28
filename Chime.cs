namespace RTN;

static class Chime
{
    // Two short impacts and a decaying bell, generated locally on demand.
    public static byte[] Wave(int rarity = -1, int volume = 100)
    {
        const int rate = 22050, count = rate * 3 / 4;
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write("RIFF"u8); writer.Write(36 + count * 2);
        writer.Write("WAVEfmt "u8); writer.Write(16); writer.Write((short)1);
        writer.Write((short)1); writer.Write(rate); writer.Write(rate * 2);
        writer.Write((short)2); writer.Write((short)16);
        writer.Write("data"u8); writer.Write(count * 2);
        for (int i = 0; i < count; i++)
        {
            double t = (double)i / rate;
            double Strike(double delay, double hz, double decay) =>
                t < delay ? 0 : Math.Sin((t - delay) * Math.Tau * hz) * Math.Exp(-decay * (t - delay));
            double hz = 530 + rarity * 147;
            double signal = rarity < 0 ? Strike(0, 225, 75) + Strike(.08, 385, 65) + Strike(.14, 1320, 7) + .4 * Strike(.14, 2016, 9)
                : Strike(0, hz, 12 - rarity) + .42 * Strike(.015, hz * 2.08, 16 - rarity) + .2 * Strike(.03, hz * 3.13, 18);
            writer.Write((short)(signal * 6500 * Math.Clamp(volume, 0, 100) / 100));
        }
        return buffer.ToArray();
    }
    public static void Play(int rarity = -1, int volume = 100) => _ = Task.Run(() =>
    {
        if (volume <= 0) return;
        using var sound = new MemoryStream(Wave(rarity, volume));
        using var player = new System.Media.SoundPlayer(sound);
        player.PlaySync();
    });
}
