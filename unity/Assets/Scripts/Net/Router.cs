using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DeadSix
{
    /// <summary>
    /// Asks the router at home to let friends in from the internet (UPnP, which most home routers have).
    /// All of it runs in the background: a router can take seconds to answer.
    /// </summary>
    public class Router
    {
        const int Patience = 2500;              // milliseconds to wait for a router to say something

        public string Address { get; private set; } = "";       // yours, as the internet sees it

        string control, service;
        int port;

        /// <summary>Opens the port. Returns null if there's no router that will.</summary>
        public static async Task<Router> Open(int port, string title)
        {
            foreach (var mine in MyAddresses())
                foreach (var where in await Find(mine))
                {
                    try
                    {
                        var r = new Router { port = port };
                        if (!await r.Learn(where))
                            continue;
                        if (await r.Ask("AddPortMapping", "<NewRemoteHost></NewRemoteHost>" + $"<NewExternalPort>{port}</NewExternalPort>" +
                                "<NewProtocol>UDP</NewProtocol>" + $"<NewInternalPort>{port}</NewInternalPort><NewInternalClient>{mine}</NewInternalClient>" +
                                $"<NewEnabled>1</NewEnabled><NewPortMappingDescription>{title}</NewPortMappingDescription>" +
                                "<NewLeaseDuration>0</NewLeaseDuration>") == null)
                            continue;
                        var said = await r.Ask("GetExternalIPAddress", "");
                        r.Address = Between(said ?? "", "NewExternalIPAddress");
                        if (OnInternet(r.Address))
                            return r;
                        await r.Close();        // a router behind another router: opening this one doesn't help
                    }
                    catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is UriFormatException || e is InvalidOperationException)
                    {
                        // not one that talks to us
                    }
                }
            return null;
        }

        public Task Close() => Quietly(Ask("DeletePortMapping",
            $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{port}</NewExternalPort><NewProtocol>UDP</NewProtocol>"));

        static async Task Quietly(Task t)
        {
            try
            {
                await t;
            }
            catch (Exception)
            {
                // the router forgets by itself, or doesn't; there's nothing more to do about it
            }
        }

        // ================================================================= finding it
        /// <summary>This computer's own addresses at home, the one that leads to the internet first.</summary>
        public static List<string> MyAddresses()
        {
            var all = new List<string>();
            try
            {
                // nothing is sent; this only asks Windows which way it would go
                using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                s.Connect("8.8.8.8", 53);
                all.Add(((IPEndPoint)s.LocalEndPoint).Address.ToString());
            }
            catch (SocketException)
            {
                // no internet: play at home still works
            }
            try
            {
                foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                    if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                        foreach (var a in n.GetIPProperties().UnicastAddresses)
                        {
                            var ip = a.Address.ToString();
                            if (a.Address.AddressFamily == AddressFamily.InterNetwork && !ip.StartsWith("169.254.") && !all.Contains(ip))
                                all.Add(ip);
                        }
            }
            catch (NetworkInformationException)
            {
            }
            if (all.Count == 0)
                all.Add("127.0.0.1");
            return all;
        }

        /// <summary>Calls out "is there a router here?" and collects the answers.</summary>
        static async Task<List<Uri>> Find(string mine)
        {
            var found = new List<Uri>();
            try
            {
                using var udp = new UdpClient(new IPEndPoint(IPAddress.Parse(mine), 0));
                var to = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
                for (var again = 0; again < 2; again++)
                    foreach (var what in new[] { "device:InternetGatewayDevice:1", "device:InternetGatewayDevice:2", "service:WANIPConnection:1" })
                    {
                        var ask = Encoding.ASCII.GetBytes("M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 1\r\n" +
                            $"ST: urn:schemas-upnp-org:{what}\r\n\r\n");
                        await udp.SendAsync(ask, ask.Length, to);
                    }
                var stop = Task.Delay(Patience);
                while (true)
                {
                    var answer = udp.ReceiveAsync();
                    if (await Task.WhenAny(answer, stop) == stop)
                    {
                        _ = Quietly(answer);            // closing the socket ends it
                        break;
                    }
                    var m = Regex.Match(Encoding.ASCII.GetString(answer.Result.Buffer), @"^location:\s*(\S+)", RegexOptions.IgnoreCase | RegexOptions.Multiline);
                    // it has to be the very thing that answered, not some other address it names
                    if (m.Success && Uri.TryCreate(m.Groups[1].Value, UriKind.Absolute, out var u) && u.Scheme == "http"
                        && u.Host == answer.Result.RemoteEndPoint.Address.ToString() && !found.Contains(u))
                    {
                        found.Add(u);
                        stop = Task.Delay(300);         // that's most likely the only one
                    }
                }
            }
            catch (Exception e) when (e is SocketException || e is ObjectDisposedException || e is AggregateException)
            {
            }
            return found;
        }

        // ================================================================= talking to it
        static HttpClient Http() => new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromMilliseconds(Patience), MaxResponseContentBufferSize = 1 << 20 };

        /// <summary>Reads what the router can do, and where to ask for it.</summary>
        async Task<bool> Learn(Uri where)
        {
            using var http = Http();
            var text = await http.GetStringAsync(where);
            foreach (Match m in Regex.Matches(text, @"<service>(.*?)</service>", RegexOptions.Singleline))
            {
                var type = Between(m.Value, "serviceType");
                if (!type.Contains(":WANIPConnection:") && !type.Contains(":WANPPPConnection:"))
                    continue;
                var root = Between(text, "URLBase");
                var url = new Uri(root == "" ? where : new Uri(root), Between(m.Value, "controlURL"));
                if (url.Host != where.Host)
                    continue;
                service = type;
                control = url.ToString();
                return true;
            }
            return false;
        }

        /// <summary>What it answered, or null if it said no.</summary>
        async Task<string> Ask(string action, string what)
        {
            using var http = Http();
            var body = new StringContent("<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" " +
                "s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body>" +
                $"<u:{action} xmlns:u=\"{service}\">{what}</u:{action}></s:Body></s:Envelope>", Encoding.UTF8, "text/xml");
            body.Headers.Add("SOAPACTION", $"\"{service}#{action}\"");
            using var answer = await http.PostAsync(control, body);
            return answer.IsSuccessStatusCode ? await answer.Content.ReadAsStringAsync() : null;
        }

        static string Between(string text, string tag)
        {
            var m = Regex.Match(text, $"<{tag}[^>]*>(.*?)</{tag}>", RegexOptions.Singleline);
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        /// <summary>Not an address that only means something inside a home or inside the internet company's own network.</summary>
        public static bool OnInternet(string ip)
        {
            if (!IPAddress.TryParse(ip, out var a) || a.AddressFamily != AddressFamily.InterNetwork)
                return false;
            var b = a.GetAddressBytes();
            return !(b[0] == 0 || b[0] == 10 || b[0] == 127 || b[0] >= 224 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32
                || b[0] == 100 && b[1] >= 64 && b[1] < 128 || b[0] == 169 && b[1] == 254);
        }
    }
}
