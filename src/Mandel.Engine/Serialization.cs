using System.Numerics;
using Mandel.Core;

namespace Mandel.Engine;

/// <summary>Reads and writes positions at full precision. Damaged data causes an <see cref="InvalidDataException"/>.</summary>
public static class Serialization
{
    extension(Viewpoint view)
    {
        public void Write(BinaryWriter w)
        {
            WriteFixed(w, view.Point.Re);
            WriteFixed(w, view.Point.Im);
            w.Write(view.Width);
        }

        public static Viewpoint Read(BinaryReader r)
        {
            var point = new BigComplex(ReadFixed(r), ReadFixed(r), Places.Bits);
            double width = r.ReadDouble();
            return width >= Viewpoint.MinWidth && width <= Viewpoint.MaxWidth
                ? new Viewpoint(point, width) : throw new InvalidDataException("Bad scale");
        }
    }

    private static void WriteFixed(BinaryWriter w, BigInteger v)
    {
        var bytes = v.ToByteArray();
        w.Write((byte)bytes.Length);
        w.Write(bytes);
    }

    private static BigInteger ReadFixed(BinaryReader r)
    {
        int length = r.ReadByte();
        if (length is 0 or > Places.Bits / 8 + 2) throw new InvalidDataException("Bad position");
        var bytes = r.ReadBytes(length);
        return bytes.Length == length ? new BigInteger(bytes) : throw new EndOfStreamException();
    }
}
