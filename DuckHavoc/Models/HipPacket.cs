using System;
using System.Globalization;
using System.Text;
using Avalonia;

namespace DuckHavoc.Models;

internal static class HipPacket
{
    // Platná zpráva bez polohy znamená minutí. Neznámé nebo poškozené zprávy ignorujeme.
    public static bool TryParse(ReadOnlySpan<byte> bytes, out Point? position)
    {
        position = null;
        if (!bytes.StartsWith("HA-"u8))
            return false;

        string message = Encoding.ASCII.GetString(bytes).TrimEnd('\0', '\r', '\n');
        string[] fields = message.Split('-', 6);
        if (fields[1] == "0199")
            return true;

        if (fields[1] != "0101" || fields.Length < 5 ||
            !TryCoordinate(fields[3], GameSettings.Width, out double x) ||
            !TryCoordinate(fields[4], GameSettings.Height, out double y))
            return false;

        position = new Point(x, y);
        return true;
    }

    private static bool TryCoordinate(string field, int limit, out double value) =>
        double.TryParse(field, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite |
            NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out value)
        && value >= 0 && value < limit;
}
