// Hosting and joining, with real connections between several copies of this program.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using DeadSix;
using UnityEngine;

static partial class Program
{
    static readonly Stopwatch real = Stopwatch.StartNew();
    static double shown;

    /// <summary>One frame at the speed of a real game, for when others are waiting for us.</summary>
    static void RealFrame()
    {
        var wait = shown + Frame - real.Elapsed.TotalSeconds;
        if (wait > 0)
            Thread.Sleep((int)(wait * 1000));
        var now = real.Elapsed.TotalSeconds;
        Mini.Frame((float)Math.Min(now - shown, 0.1));
        shown = now;
    }

    static void Meanwhile(string what, Func<bool> done, float most = 20f)
    {
        shown = Math.Max(shown, real.Elapsed.TotalSeconds - 0.02);
        for (var end = real.Elapsed.TotalSeconds + most; real.Elapsed.TotalSeconds < end;)
        {
            RealFrame();
            if (done())
                return;
        }
        throw new Exception("This never happened: " + what);
    }

    static void Rest(float seconds)
    {
        var end = real.Elapsed.TotalSeconds + seconds;
        while (real.Elapsed.TotalSeconds < end)
            RealFrame();
    }

    /// <summary>Another copy of this program, whose words appear here with its name in front.</summary>
    static Process Another(params string[] args)
    {
        var how = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true };
        how.ArgumentList.Add(typeof(Program).Assembly.Location);
        foreach (var a in args)
            how.ArgumentList.Add(a);
        var p = Process.Start(how);
        p.OutputDataReceived += (_, line) => { if (line.Data != null) Console.WriteLine($"    [{args.Last()}] {line.Data}"); };
        p.BeginOutputReadLine();
        return p;
    }

    static void Ends(Process p, string who)
    {
        Meanwhile(who + " is done", () => p.HasExited, 30f);           // we have to go on in the meantime, or nobody answers them
        p.WaitForExit();
        Expect(p.ExitCode == 0, who + " had no trouble");
    }

    static readonly List<string> heard = new List<string>();

    static void ListenToWords()
    {
        Net.FromAnyone("say", (by, m) => heard.Add($"{by}:{m.Text()}"));
        Net.FromHost("order", (by, m) => heard.Add($"{by}!{m.Text()}"));
    }

    static void NetHost()
    {
        Codes();
        Net.MyName = "Hanna";
        ListenToWords();
        var gone = new List<int>();
        var loaded = new List<int>();
        Net.PersonLeft += gone.Add;
        Net.PersonLoaded += loaded.Add;
        Expect(Net.Host(3), "hosting works");
        Meanwhile("the router answers, or doesn't", () => Net.Code != "");
        Console.WriteLine($"code {Net.Code}, for people outside: {Net.FromOutside}");
        Process ann = Another("net-join", Net.Code, "Ann"), ben = Another("net-join", Net.Code.ToLower().Replace("-", " "), "Ben");
        Meanwhile("two people come in", () => Net.People.Count == 3);
        Process cat = Another("net-full", Net.Code, "Cat"), old = Another("net-old", Net.Code, "Old");
        Ends(cat, "Cat");
        Ends(old, "Old");
        Net.StartGame("Downtown", "pvp");
        Meanwhile("both are ready", () => loaded.Count == 2);
        Net.Send(new Msg("say").Put("hello all"));
        Net.Send(new Msg("order").Put(new string('x', 5000)), Net.Everyone, Way.Latest);         // too big for one piece
        Meanwhile("both say something", () => heard.Count(h => h.EndsWith(":hi")) == 2);
        Expect(!heard.Any(h => h.Contains('!')), "nobody but the host can give orders");
        Net.Send(new Msg("order").Put("bye"));
        Meanwhile("they leave", () => gone.Count == 2, 15f);
        Expect(Net.People.Count == 1, "only the host is left");
        Ends(ann, "Ann");
        Ends(ben, "Ben");
        // and the other way round: the host goes away
        var dan = Another("net-left", Net.Code, "Dan");
        Meanwhile("Dan comes in", () => Net.People.Count == 2);
        Rest(0.5f);
        Net.Leave();
        Ends(dan, "Dan");
        Ends(Another("net-nobody", "127.0.0.1", "Eve"), "Eve");
        Expect(!Net.Online && Net.IsHost && Net.MyId == Net.Host1, "it's as if nothing happened");
    }

    static void NetJoin(string code, string name)
    {
        Net.MyName = name;
        ListenToWords();
        var started = false;
        Net.Started += (map, mode) => started = map == "Downtown" && mode == "pvp";
        Net.Failed += why => UnityEngine.Debug.LogError(why);
        Expect(Net.Join(code), "the code is a code");
        Meanwhile("the game starts", () => started);
        Expect(!Net.IsHost && Net.MyId > 1 && Net.People[Net.MyId].name == name && Net.People[1].name == "Hanna", "everybody is who they are");
        Rest(0.3f);
        Net.ReportLoaded();
        Meanwhile("the host says hello", () => heard.Contains("1:hello all"));
        Meanwhile("a big message arrives", () => heard.Any(h => h.Length == 5002));
        Net.Send(new Msg("order").Put("I'm the boss now"));
        Net.Send(new Msg("say").Put("hi"));
        var other = Net.MyId == 2 ? 3 : 2;
        Net.Send(new Msg("say").Put("psst " + name), other);
        Meanwhile("the other one says hi, and something just to you", () => heard.Contains(other + ":hi") && heard.Any(h => h.StartsWith(other + ":psst")));
        Meanwhile("the host says bye", () => heard.Contains("1!bye"));
        Rest(0.5f);
        Net.Leave();
        Rest(0.2f);
    }

    static void NetFull(string code)
    {
        string why = null;
        Net.Failed += w => why = w;
        Net.Join(code);
        Meanwhile("you hear why not", () => why != null);
        Expect(why == "That game is full.", "the reason is right, not: " + why);
    }

    static void NetLeft(string code)
    {
        string why = null;
        Net.Left += w => why = w;
        Net.Join(code);
        Meanwhile("the host goes away", () => why != null);
        Expect(why == "The host left the game.", "the reason is right, not: " + why);
        Expect(!Net.Online, "you're not online any more");
    }

    static void NetNobody()
    {
        string why = null;
        Net.Failed += w => why = w;
        Net.Join("127.0.0.1");
        Meanwhile("you hear that nobody is there", () => why != null, 15f);
        Expect(why.StartsWith("Couldn't reach"), "the reason is right, not: " + why);
        why = null;
        Net.Join("hello");
        Expect(why != null && why.StartsWith("That code"), "a wrong code is noticed at once");
    }

    static void Codes()
    {
        foreach (var ip in new[] { "1.2.3.4", "255.254.253.252", "192.168.1.20", "0.0.0.1" })
        {
            var to = JoinCode.Read(JoinCode.Make(ip, 24567), 1);
            Expect(to != null && to.ToString() == ip + ":24567", "the code of " + ip + " leads back to it");
        }
        Expect(JoinCode.Read("1.2.3.4:99", 5).Port == 99 && JoinCode.Read("1.2.3.4", 5).Port == 5, "plain addresses work");
        Expect(JoinCode.Read("ABC", 5) == null && JoinCode.Read("", 5) == null && JoinCode.Read("1.2.3.4:x", 5) == null, "nonsense doesn't");
        var broken = new Msg("x").Put(float.NaN).Again();
        try
        {
            broken.Float();
            Expect(false, "a broken number is noticed");
        }
        catch (FormatException)
        {
        }
    }
}

static partial class Program
{
    /// <summary>A pretend router that opens a port when it's asked nicely. Does the join code become the address outside?</summary>
    static void NetRouter()
    {
        var mine = System.Net.IPAddress.Parse(Router.MyAddresses()[0]);
        var asked = new List<string>();
        var web = new System.Net.Sockets.TcpListener(mine, 0);
        web.Start();
        var port = ((System.Net.IPEndPoint)web.LocalEndpoint).Port;
        var udp = new System.Net.Sockets.UdpClient();
        udp.Client.SetSocketOption(System.Net.Sockets.SocketOptionLevel.Socket, System.Net.Sockets.SocketOptionName.ReuseAddress, true);
        udp.Client.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Any, 1900));
        udp.JoinMulticastGroup(System.Net.IPAddress.Parse("239.255.255.250"), mine);
        new Thread(() =>
        {
            while (true)
            {
                var from = new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0);
                if (!System.Text.Encoding.ASCII.GetString(udp.Receive(ref from)).Contains("InternetGatewayDevice:1"))
                    continue;
                using var back = new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(mine, 0));
                var words = System.Text.Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nLOCATION: http://{mine}:{port}/desc.xml\r\n\r\n");
                back.Send(words, words.Length, from);
            }
        }) { IsBackground = true }.Start();
        new Thread(() =>
        {
            while (true)
            {
                using var c = web.AcceptTcpClient();
                using var s = c.GetStream();
                var all = "";
                var some = new byte[8192];
                while (!all.Contains("\r\n\r\n") || all.StartsWith("POST") && !all.Contains("</s:Envelope>"))
                    all += System.Text.Encoding.UTF8.GetString(some, 0, s.Read(some, 0, some.Length));
                var answer = all.StartsWith("GET") ? "<root><service><serviceType>urn:schemas-upnp-org:service:WANIPConnection:1</serviceType><controlURL>/ctl</controlURL></service></root>"
                    : all.Contains("GetExternalIPAddress") ? "<NewExternalIPAddress>81.2.69.142</NewExternalIPAddress>" : "<ok/>";
                lock (asked)
                    asked.Add(all);
                var words = System.Text.Encoding.UTF8.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {answer.Length}\r\nConnection: close\r\n\r\n{answer}");
                s.Write(words, 0, words.Length);
            }
        }) { IsBackground = true }.Start();
        Net.Host(8);
        Meanwhile("the router answers", () => Net.Code != "");
        Expect(Net.FromOutside && JoinCode.Read(Net.Code, 0).ToString() == "81.2.69.142:24567", "the code is the address outside");
        // somebody in the same house uses that same code: their router may not lead them back in, so it has to find us at home
        Net.MyName = "Hanna";
        var ann = Another("net-left", Net.Code, "Ann");
        Meanwhile("Ann finds us at home", () => Net.People.Count == 2);
        Rest(0.5f);
        Net.Leave();
        Ends(ann, "Ann");
        lock (asked)
            Expect(asked.Any(a => a.Contains("AddPortMapping") && a.Contains("<NewExternalPort>24567<") && a.Contains($"<NewInternalClient>{mine}<")) && asked.Any(a => a.Contains("DeletePortMapping")),
                "the router was asked to open the port, and to close it again");
    }

    /// <summary>A copy of the game from another day.</summary>
    static void NetOld(string code)
    {
        string why = null;
        var on = new LiteNetLib.EventBasedNetListener();
        on.PeerDisconnectedEvent += (_, info) => why = info.AdditionalData.TryGetString(out var w) ? w : "";
        var net = new LiteNetLib.NetManager(on);
        net.Start();
        var hello = new LiteNetLib.Utils.NetDataWriter();
        hello.Put("dead six unity");
        hello.Put(99);
        net.Connect(JoinCode.Read(code, 0), hello);
        Mini.Between = net.PollEvents;
        Meanwhile("the host says no", () => why != null);
        Expect(why.Contains("different versions"), "the reason is right, not: " + why);
    }
}
