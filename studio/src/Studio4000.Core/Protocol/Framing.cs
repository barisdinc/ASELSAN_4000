namespace Studio4000.Core.Protocol;

// çerçeve: 16 10 02 <gövde> 10 03 00 00. gövdedeki 0x10 iki kez yazılır
public static class Framing
{
    public const byte SYN = 0x16, DLE = 0x10, STX = 0x02, ETX = 0x03;

    public static byte[] Frame(IEnumerable<byte> body)
    {
        var r = new List<byte> { SYN, DLE, STX };
        foreach (var x in body) { r.Add(x); if (x == DLE) r.Add(DLE); }
        r.AddRange([DLE, ETX, 0, 0]);
        return r.ToArray();
    }
}

// telsizdeki alıcı nasıl okuyorsa öyle
public sealed class FrameParser(Action<byte[]> onFrame)
{
    int _st = 1;
    readonly List<byte> _buf = [];

    public void Push(byte b)
    {
        switch (_st)
        {
            case 1: if (b == Framing.SYN) _st = 2; _buf.Clear(); break;
            case 2: _st = b == Framing.DLE ? 3 : 1; break;
            case 3: _st = b == Framing.STX ? 4 : 1; break;
            case 4: if (b == Framing.DLE) _st = 5; else _buf.Add(b); break;
            case 5:
                if (b == Framing.DLE) { _buf.Add(b); _st = 4; }
                else if (b == Framing.ETX) _st = 6;
                else _st = 1;
                break;
            case 6: _st = 7; break;
            case 7: _st = 1; onFrame(_buf.ToArray()); break;
        }
    }
}
