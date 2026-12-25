using System.Net;
using System.Net.Sockets;

namespace DeadSix
{
    /// <summary>
    /// The host's address and port, written as 10 letters and numbers: "4KX9P-2M7QD". So no server is needed to look
    /// a code up. The same codes as the Godot version.
    /// </summary>
    public static class JoinCode
    {
        const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";       // no I, L, O, U (easy to read out)

        public static string Make(string ip, int port)
        {
            if (!IPAddress.TryParse(ip ?? "", out var a) || a.AddressFamily != AddressFamily.InterNetwork)
                return "";
            ulong n = 0;
            foreach (var b in a.GetAddressBytes())
                n = n << 8 | b;
            n = n << 16 | (ushort)port;
            var s = "";
            for (var i = 0; i < 10; i++)
            {
                s = Alphabet[(int)(n & 31)] + s;
                n >>= 5;
            }
            return s.Substring(0, 5) + "-" + s.Substring(5);
        }

        /// <summary>
        /// Accepts a code, however it's typed, or a plain address like 192.168.1.20 (or 1.2.3.4:24567).
        /// Returns null if it can't be one.
        /// </summary>
        public static IPEndPoint Read(string code, int usualPort)
        {
            var c = (code ?? "").Trim().ToUpperInvariant();
            if (c.Split('.').Length == 4)
            {
                var parts = c.Split(':');
                var port = usualPort;
                if (parts.Length > 2 || parts.Length == 2 && !int.TryParse(parts[1], out port) || port < 1 || port > 65535)
                    return null;
                return IPAddress.TryParse(parts[0], out var ip) ? new IPEndPoint(ip, port) : null;
            }
            c = c.Replace("-", "").Replace(" ", "").Replace('O', '0').Replace('I', '1').Replace('L', '1');
            if (c.Length != 10)
                return null;
            ulong n = 0;
            foreach (var ch in c)
            {
                var v = Alphabet.IndexOf(ch);
                if (v < 0)
                    return null;
                n = n << 5 | (uint)v;
            }
            var at = (int)(n & 0xFFFF);
            n >>= 16;
            if (n >> 32 != 0 || at == 0)
                return null;
            return new IPEndPoint(new IPAddress(new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n }), at);
        }
    }
}
