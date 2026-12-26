namespace RTN;
static class Chime
{
    // Two short impacts and a decaying bell, generated locally on demand.
    public static void Play() => _ = Task.Run(() =>
    {
        const int rate = 22050, count = rate * 3 / 4;
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write("RIFF"u8); writer.Write(36+count*2);
        writer.Write("WAVEfmt "u8); writer.Write(16); writer.Write((short)1);
        writer.Write((short)1); writer.Write(rate); writer.Write(rate*2);
        writer.Write((short)2); writer.Write((short)16);
        writer.Write("data"u8); writer.Write(count*2);
        for(int i=0;i<count;i++)
        {
            double t = (double)i/rate;
            double Strike(double delay,double hz,double decay) =>
                t<delay ? 0 : Math.Sin((t-delay)*Math.Tau*hz)*Math.Exp(-decay*(t-delay));
            writer.Write((short)(6500*(Strike(0,225,75)+Strike(.08,385,65)
                +Strike(.14,1320,7)+.4*Strike(.14,2016,9))));
        }
        buffer.Position=0;
        using var player = new System.Media.SoundPlayer(buffer);
        player.PlaySync();
    });
}
