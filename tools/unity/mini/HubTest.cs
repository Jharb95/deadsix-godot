// The motel, played as a person would: from home through the door, to every table, and back. Every hand is checked against the money.
using System;
using System.Collections.Generic;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

static partial class Program
{
    static UnityEngine.UI.Button[] CanPress => UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude).Where(b => b.interactable).ToArray();
    static bool Has(string start) => CanPress.Any(b => b.name.StartsWith(start));
    static bool Says(string words) => UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude).Any(t => t.enabled && t.text.Contains(words));

    static void Tap(string start)
    {
        var b = CanPress.FirstOrDefault(b => b.name.StartsWith(start)) ?? throw new Exception($"There is no button {start} to press, only: {string.Join(", ", CanPress.Select(b => b.name))}");
        b.onClick.Invoke();
        Mini.Frame(Frame);
    }

    static void ToTheMotel(int cash)
    {
        FreshHome("hub");
        Profile.Me.cash = cash;
        Profile.Me.kit.worn[0] = Stack.Loaded("m4");
        Profile.Me.Save();
        StartHome();
        if (!Controls.enabled)
            Click("Got it");
        Wait(0.2f);
        Home.Use(HomeSpot.What.Door);
        Wait(0.1f);
        Tap("GO TO THE MOTEL");
        Until("the motel", () => HubGame.Now && Controls.enabled && Only<Player>());
        Wait(0.5f);
    }

    static T SitAt<T>() where T : CasinoTable
    {
        var t = Only<T>();
        var p = Only<Player>();
        var spot = SpotOf(t);
        p.move.Teleport(new Vector3(spot.x, 0.05f, spot.z - 1.1f), 0f);
        Wait(0.3f);
        Turn(spot);
        Wait(0.1f);
        Expect(Usable.InReach(p) == t, $"you can sit down at {t.name}");
        Press(Key.E);
        Expect(CasinoTable.Mine == t && !Controls.enabled, $"you sit at {t.name}");
        Wait(1.5f);
        return t;
    }

    static void StandUp()
    {
        Press(Key.Escape);
        Expect(!CasinoTable.Mine && Controls.enabled, "you can walk again");
        Wait(0.2f);
        Expect(Mathf.Abs(Only<Player>().view.fieldOfView - 52f) > 0.5f, "your eyes are your own again");
    }

    static int Cash => Profile.Me.cash;

    /// <param name="game">one game each, so they can run at the same time</param>
    static void Hub(string game)
    {
        ToTheMotel(10000);
        // from outside you see the outside: the pictures here draw both sides, Unity doesn't. Faces the wrong way round would take room away
        Mesh Of(Transform t) => t.GetComponent<MeshFilter>().sharedMesh;
        foreach (var (m, room) in new[] { (Felt.Card(7), 0.0635f * 0.0889f * 0.0004f / 3f /* it has no sides */), (Felt.Chips(8740, true), Felt.Break(8740, true).Sum() * Mathf.PI * 0.0195f * 0.0195f * 0.0033f), (Felt.Chips(175, false), 4 * Mathf.PI * 0.0195f * 0.0195f * 0.0033f),
            (Of(Felt.Marble("m", null, 0.01f)), Mathf.PI * 4f / 3f * 1e-6f), (Of(Felt.Disc("d", null, 0.02f, 0.01f, Color.white)), Mathf.PI * 4e-6f) })
        {
            var (at, all, sum) = (m.vertices, m.triangles, 0f);
            for (var i = 0; i < all.Length; i += 3)
                sum += Vector3.Dot(at[all[i]], Vector3.Cross(at[all[i + 1]], at[all[i + 2]])) / 6f;
            Expect(Mathf.Abs(sum / room - 1f) < 0.08f, $"{m.name} faces out: {sum} of {room}");
        }
        var p = Only<Player>();
        // safe: the gun is away, and nothing hurts
        Expect(p.guns.stowed, "your gun is put away");
        var health = p.vitals.health;
        p.SetHealth(health, 0f);
        Mouse.current.leftButton.Set(true);
        Wait(0.5f);
        Mouse.current.leftButton.Set(false);
        Expect(p.vitals.god, "nobody can hurt you");
        Expect(UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Count(t => t.name.StartsWith("Trader spot")) == 4, "room for four traders");
        Expect(UnityEngine.Object.FindObjectsByType<Guest>(FindObjectsInactive.Exclude).Length == 3 + 5 + 2 + 2, "the guests are there");
        Wait(10f);
        foreach (var g in UnityEngine.Object.FindObjectsByType<Guest>(FindObjectsInactive.Exclude))
            g.enabled = false;                                      // they have moved enough: hundreds of hands go faster without
        if (game == "blackjack")
            PlayBlackjack();
        else if (game == "poker")
            PlayPoker();
        else
        {
            PlayRoulette();
            CloseAndLeave(p);
        }
    }

    static void CloseAndLeave(Player p)
    {
        // closing the game with chips on the table
        Profile.Me.cash = 5000;
        SitAt<RouletteTable>();
        Until("time to bet", () => Has("SPIN NOW"), 90f);
        Tap("Chip 100");
        Only<RouletteTable>().Click(Roulette.spots[0], false);
        Expect(Cash == 4900 && Profile.Me.atTable == 100, "a chip on the cloth");
        Profile.Forget();
        Expect(Cash == 5000 && Profile.Me.atTable == 0 && Profile.Me.news != null, $"comes back when the game was closed: {Cash}");
        StandUp();
        // home again
        var t = Only<ParkingTerminal>();
        p.move.Teleport(t.transform.position + new Vector3(0, 0.05f, -1.1f), 0f);
        Wait(0.3f);
        Turn(SpotOf(t));
        Wait(0.1f);
        Expect(Usable.InReach(p) == t, "you can use the parking terminal");
        Press(Key.E);
        Until("home again", () => Home && Controls.enabled && Only<Player>());
        Expect(Profile.Me.kit.worn[0]?.id == "m4", "with your gun");
        // Play a second time in the editor: what was made in code before is gone
        Mini.PlayAgain(typeof(Program).Assembly);
        UnityEngine.SceneManagement.SceneManager.LoadScene("Hub");
        Until("the motel", () => HubGame.Now && Controls.enabled && Only<Player>());
        Expect(!CasinoTable.Mine, "you sit nowhere");
        SitAt<BlackjackTable>();
        Until("your bet", () => Has("Chip 100"), 60f);
        Tap("Chip 100");
        Tap("DEAL");
        Wait(5f);
        var old = Mini.Stale().ToArray();
        Expect(old.Length == 0, $"everything is new: {string.Join(", ", old.Distinct().Take(8))}");
    }

    static void PlayBlackjack()
    {
        var t = SitAt<BlackjackTable>();
        var g = Inside<Blackjack>(t, "game");
        int doubles = 0, splits = 0, insured = 0, hands = 0, most = 0;
        // the others stand on theirs; you get eights again and again, against a six
        var eights = "Tc Td 8c Th 6d 9c 8d 8h 7c Ts 8s 3c 5d 8c 2h 9d Kc";
        var dice = new System.Random(3);
        while (hands < 40 || doubles < 2 || splits < 2 || insured < 1)
        {
            Expect(hands < 600, "it all happens sooner or later");
            Until("your bet", () => Has("Chip 100"), 60f);
            Expect(Profile.Me.atTable == 0, "nothing is left on the table");
            var before = Cash;
            if (before < 3000)
                before = Profile.Me.cash = 10000;
            Expect(!Has("DEAL"), "no cards without a bet");
            Tap("Chip 100");
            Tap("Chip 25");
            Tap("Take back");
            Expect(Cash == before && !Has("DEAL"), "and back");
            Tap(hands % 2 == 1 && Has("Same bet") ? "Same bet" : "Chip 100");
            Expect(Cash == before - 100 && Profile.Me.atTable == 100, "your bet is on the table");
            if (hands % 10 == 0)
            {
                g.shoe.Shuffle();
                g.shoe.Stack(eights);
            }
            Tap("DEAL");
            hands++;
            int stake = 100, insuredNow = 0;
            var played = new Blackjack.Hand[0];
            var safe = 0;
            while (true)
            {
                Until("your turn, or the end", () =>
                {
                    if (g.seats[2].hands.Count > 0)
                        (played, safe) = (g.seats[2].hands.ToArray(), g.SettleInsurance(2));
                    return Has("HIT") || Has("YES") || Has("Chip 100");
                }, 90f);
                if (Has("Chip 100"))
                    break;
                if (Has("YES"))
                {
                    Expect(g.dealer[0].rank == 14, "insurance only against an ace");
                    var yes = dice.Next(2) == 0;
                    Tap(yes ? "YES" : "NO");
                    if (yes)
                    {
                        insured++;
                        stake += insuredNow = 50;
                    }
                    continue;
                }
                Expect(Cash == before - stake, $"what's in play is out of your cash: {Cash}, {before}, {stake}");
                foreach (var m in new[] { Blackjack.Move.Split, Blackjack.Move.Double })
                    Expect(UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include).Any(b => b.name.StartsWith(m.ToString().ToUpperInvariant())) == g.Can(2, m, Cash),
                        $"{m} is only there when you can");
                var move = g.Advice(2, Cash);
                if (move is Blackjack.Move.Double or Blackjack.Move.Split)
                    stake += 100;
                doubles += move == Blackjack.Move.Double ? 1 : 0;
                splits += move == Blackjack.Move.Split ? 1 : 0;
                Tap(move.ToString().ToUpperInvariant());
            }
            most = Math.Max(most, played.Length);
            var back = safe + played.Sum(h => h.end switch { Blackjack.End.Blackjack => h.bet * 5 / 2, Blackjack.End.Won => h.bet * 2, Blackjack.End.Push => h.bet, _ => 0 });
            Expect(played.Sum(h => h.bet) + insuredNow == stake && Cash == before - stake + back, $"{string.Join(", ", played.Select(h => $"{h.end} {h.bet}"))}: {Cash - before} for {stake}");
            Expect(UnityEngine.Object.FindObjectsByType<ChipPile>(FindObjectsInactive.Exclude).Count(c => c.transform.parent == t.transform) <= 3, "the cloth is cleared");
        }
        Console.WriteLine($"blackjack: {hands} hands, {doubles} doubles, {splits} splits, at most {most} hands at once, {insured} insured");
        Expect(most == 4, "split up to four hands");
        // leaving in the middle: the hand stands, and is paid all the same
        Until("your bet", () => Has("Chip 100"), 60f);
        for (var tries = 0; tries < 20; tries++)
        {
            Until("your bet", () => Has("Chip 100"), 60f);
            var cash = Cash;
            Tap("Chip 500");
            Tap("DEAL");
            Until("your turn", () => Has("HIT") || Has("NO") || Has("Chip 100"), 90f);
            if (Has("NO"))
            {
                Tap("NO");
                Until("your turn", () => Has("HIT") || Has("Chip 100"), 90f);
            }
            if (!Has("HIT"))
                continue;
            StandUp();
            Expect(Cash == cash - 500 && Profile.Me.atTable == 0, "the bet stays in play");
            Wait(25f);
            Expect(Cash == cash - 500 || Cash == cash || Cash == cash + 500, $"and is settled without you: {Cash - cash}");
            break;
        }
        Expect(!CasinoTable.Mine, "you left in the middle of a hand");
        // betting, and then leaving
        SitAt<BlackjackTable>();
        Until("your bet", () => Has("Chip 100"), 60f);
        var had = Cash;
        Tap("Chip 100");
        StandUp();
        Expect(Cash == had && Profile.Me.atTable == 0, "a bet before the cards is still yours");
    }

    static void PlayRoulette()
    {
        var t = SitAt<RouletteTable>();
        Until("time to bet", () => Has("SPIN NOW"), 90f);
        var cam = Only<Player>().view;
        Wait(2f);
        // the mouse finds every spot on the cloth, seen from your seat
        foreach (var s in Roulette.spots)
        {
            Until("time to bet", () => Has("SPIN NOW"), 90f);
            Wait(watchingWait(t));
            var at = cam.WorldToScreenPoint(t.transform.TransformPoint(new Vector3(-0.03f + s.x, 0.92f, 0.28f - s.y)));
            Expect(at.x > 20 && at.x < 1900 && at.y > 165 && at.y < 1050, $"{s.name} is on the screen: {at.x:0}, {at.y:0}");
            Mouse.current.position.v = new Vector2(at.x, at.y);
            Mini.Frame(Frame);
            Mini.Frame(Frame);
            Expect(Inside<Roulette.Spot>(t, "over") == s, $"you point at {s.name}: {Inside<Roulette.Spot>(t, "over")?.name}");
        }
        Profile.Me.cash = 20000;
        for (var spin = 0; spin < 6; spin++)
        {
            Until("time to bet", () => Has("SPIN NOW"), 90f);
            Wait(2f);
            var before = Cash;
            var mine = new List<(Roulette.Spot spot, int money)>();
            if (spin == 3)
            {
                mine.AddRange(Inside<List<(Roulette.Spot, int)>>(t, "before"));
                Tap("Same bets");
            }
            else
            {
                Tap("Chip 100");
                foreach (var name in new[] { "17", "red", "1 to 12", "the column of 2", "17 and 20" })
                {
                    var s = Roulette.spots.First(s => s.name == name);
                    var at = cam.WorldToScreenPoint(t.transform.TransformPoint(new Vector3(-0.03f + s.x, 0.92f, 0.28f - s.y)));
                    Mouse.current.position.v = new Vector2(at.x, at.y);
                    Mini.Frame(Frame);
                    Mouse.current.leftButton.Set(true);
                    Mini.Frame(Frame);
                    Mouse.current.leftButton.Set(false);
                    Mini.Frame(Frame);
                    mine.Add((s, 100));
                }
                Mouse.current.rightButton.Set(true);                // the last one back
                Mini.Frame(Frame);
                Mouse.current.rightButton.Set(false);
                Mini.Frame(Frame);
                mine.RemoveAt(mine.Count - 1);
            }
            Expect(Cash == before - 400 && Profile.Me.atTable == 400, $"four chips on the cloth: {before - Cash}");
            Tap("SPIN NOW");
            Mini.Frame(Frame);
            Expect(Profile.Me.atTable == 0, "no more bets");
            // your eyes go down to the ball when it finds its number
            Until("the ball lies in a pocket", () => Inside<RouletteBall>(t, "ball").pocket >= 0 && t.Close, 90f);
            Wait(0.9f);
            var marble = Inside<Transform>(t, "marble").position;
            var seen = cam.WorldToScreenPoint(marble);
            var far = Vector3.Distance(cam.transform.position, marble);
            Expect(far < 0.75f && cam.fieldOfView < 24f, $"you see the ball from close by: {far:0.00} m, {cam.fieldOfView:0}");
            Expect(Mathf.Abs(seen.x - 960) < 330 && Mathf.Abs(seen.y - 540) < 190 && seen.z > 0, $"and it's in the middle of the screen: {seen.x:0}, {seen.y:0}");
            Until("the next spin", () => Has("SPIN NOW"), 90f);
            var number = Inside<List<int>>(t, "last")[0];
            var back = mine.Sum(b => Roulette.Pays(b.spot, b.money, number));
            Expect(Cash == before - 400 + back, $"{number} pays {back}: {Cash - before + 400}");
            Console.WriteLine($"roulette: {number} {Roulette.Color(number)}, {back} back for 400");
        }
        Tap("Chip 100");
        t.Click(Roulette.spots[5], false);
        var had = Cash;
        StandUp();
        Expect(Cash == had + 100, "a bet before the spin is still yours");
        static float watchingWait(RouletteTable t) => Inside<bool>(t, "watching") ? 1.5f : 0f;
    }

    static void PlayPoker()
    {
        var t = SitAt<PokerTable>();
        var g = Inside<Holdem>(t, "game");
        Profile.Me.cash = 6000;
        Tap("$2,500");
        Expect(Cash == 3500 && Profile.Me.atTable == 2500, "chips for your cash");
        var dice = new System.Random(8);
        int hands = 0, bought = 2500, raises = 0, shows = 0;
        var last = -1;
        for (var turns = 0; turns < 400 && hands < 40; turns++)
        {
            Until("your turn", () => Has("FOLD") || Has("$1,000") || Says("You need at least"), 240f);
            if (Says("You need at least"))                          // broke, and no cash either
            {
                Expect(Cash < 1000 && Profile.Me.atTable == 0, "all of it is gone");
                Profile.Me.cash = 5000;
                StandUp();
                SitAt<PokerTable>();
            }
            if (Has("$1,000"))                                      // broke
            {
                Expect(Profile.Me.atTable == 0, "no chips left");
                Tap("$1,000");
                bought += 1000;
                continue;
            }
            if (g.button != last)
            {
                last = g.button;
                hands++;
            }
            var me = g.Turn;
            Expect(me == g.seats[0], "it's you");
            Expect(Profile.Me.atTable == me.stack, $"your chips are counted: {Profile.Me.atTable}, {me.stack}");
            var roll = dice.Next(10);
            if (roll < 2 && Has("HALF POT"))
            {
                Tap(roll == 0 ? "HALF POT" : "MIN");
                Tap("+");
                Tap(Has("BET") ? "BET" : Has("RAISE TO") ? "RAISE TO" : "ALL IN");
                raises++;
            }
            else if (roll < 3 && g.ToPay > 0)
                Tap("FOLD");
            else if (roll == 9 && turns % 5 == 0 && Has("ALL IN $"))
                CanPress.Last(b => b.name.StartsWith("ALL IN")).onClick.Invoke();
            else
                Tap(Has("CHECK") ? "CHECK" : Has("CALL") ? "CALL" : "ALL IN $");
            if (Inside<bool>(t, "shown"))
                shows++;
        }
        Console.WriteLine($"poker: {hands} hands, {raises} raises, bought {bought}");
        // saying it before your turn: a check or call is played by itself, unless somebody raised in between
        int played = 0, checked_ = 0, taken = 0, folded = 0;
        bool Early() => Has("PRE-FOLD") && g.seats[0] != null && !g.seats[0].acted;
        for (var tries = 0; tries < 400 && (played < 4 || checked_ < 1 || taken < 1 || folded < 2); tries++)
        {
            Until("something to choose", () => Early() || Has("FOLD") || Has("$1,000"), 240f);
            if (Has("$1,000"))
            {
                Profile.Me.cash += 1000;
                Tap("$1,000");
                continue;
            }
            if (Has("FOLD"))
            {
                Tap(Has("CHECK") ? "CHECK" : Has("CALL") ? "CALL" : "ALL IN $");
                continue;
            }
            var mine = g.seats[0];
            var (owed, chips) = (g.Owes(0), mine.stack);
            Expect(!Has("RAISE") && !Has("FOLD") && Has(owed == 0 ? "PRE-CHECK" : "PRE-CALL " + Ui.Money(owed)), "fold, and check or call what it costs now; no raise");
            if (tries % 3 == 2)
            {
                Tap("PRE-FOLD");
                Expect(Says("You fold when it's your turn"), "it says what you chose");
                Tap("PRE-FOLD");
                Expect(!Says("when it's your turn") && Inside<object>(t, "early").ToString() == "Nothing", "pressing it again takes it back");
                Tap("PRE-FOLD");
                Until("your turn, or the end", () => mine.folded || g.turn < 0 || g.over, 240f);
                if (!mine.folded)
                    continue;                                       // everybody else folded first
                Expect(mine.stack == chips && !Has("FOLD") && !Has("PRE-FOLD"), "folded without asking, whatever the others did");
                folded++;
                continue;
            }
            Tap("PRE-C");
            Expect(Says(owed == 0 ? "You check when it's your turn" : $"You call {Ui.Money(owed)} when it's your turn"), "it says what you chose");
            Until("your turn, or the end", () => mine.acted || Has("FOLD") || g.turn < 0 || g.over, 240f);
            if (mine.acted)
            {
                Expect(!mine.folded && mine.stack == chips - owed && !Has("FOLD"), $"played without asking: {chips - mine.stack} of {owed}");
                played++;
                checked_ += owed == 0 ? 1 : 0;
            }
            else if (Has("FOLD"))
            {
                Expect(g.Turn == mine && g.ToPay != owed && mine.stack == chips, $"somebody raised: you're asked, and nothing was paid ({g.ToPay} for {owed})");
                Expect(!Says("when it's your turn"), "and it's forgotten");
                taken++;
                Tap(Has("CALL") ? "CALL" : "ALL IN $");
            }
        }
        Console.WriteLine($"poker: before your turn {played} checks and calls ({checked_} checks), {taken} forgotten after a raise, {folded} folds");
        Expect(played >= 4 && checked_ >= 1 && taken >= 1 && folded >= 2, "all of it happened");
        // leaving in the middle of a hand folds it
        Profile.Me.cash += 5000;
        for (var tries = 0; !Has("FOLD") && tries < 5; tries++)
        {
            Until("your turn", () => Has("FOLD") || Has("$1,000"), 240f);
            if (Has("$1,000"))
            {
                Profile.Me.cash += 1000;
                Tap("$1,000");
                Until("your turn", () => Has("FOLD"), 240f);
            }
        }
        var (stack, cash) = (g.Turn.stack, Cash);
        StandUp();
        Expect(Cash == cash + stack && Profile.Me.atTable == 0, "your chips are cash again");
        Wait(120f);                                                 // they play on without you
        Expect(g.seats[0] == null && Cash == cash + stack, "and your seat is free");
        SitAt<PokerTable>();
        Tap("$1,000");
        StandUp();
        Expect(Cash == cash + stack, "chips you didn't play with come back");
        // all in, and then away: the hand is played to its end
        for (var tries = 0; tries < 8; tries++)
        {
            Profile.Me.cash = 5000;
            SitAt<PokerTable>();
            Tap("$1,000");
            Until("your turn", () => Has("FOLD"), 240f);
            if (!Has("ALL IN $"))
                Tap("ALL IN");
            CanPress.Last(b => b.name.StartsWith("ALL IN $")).onClick.Invoke();
            Wait(0.1f);
            Expect(Profile.Me.atTable == 0 && Cash == 4000, "all in");
            StandUp();
            Until("the hand is over", () => g.seats[0] == null || !g.seats[0].dealt || g.over, 240f);
            Wait(12f);
            Expect(Profile.Me.atTable == 0 && Cash >= 4000 && Cash < 11000, $"and you get what you won: {Cash - 4000}");
            Console.WriteLine($"poker: all in and away brought {Cash - 4000}");
        }
    }

    static void HubPictures(string folder)
    {
        ToTheMotel(8400);
        void At(string name, Vector3 from, Vector3 to, float fov = 62f) => Picture.Write($"{folder}/{name}.json", from, to, fov);
        At("01-front", new Vector3(-2f, 1.6f, -15f), new Vector3(2f, 2.4f, 0f));
        At("02-saloon", new Vector3(0.4f, 1.75f, 0.6f), new Vector3(-0.4f, 1.25f, 9f), 74f);
        At("03-tables", new Vector3(8.2f, 1.75f, 1.2f), new Vector3(-3f, 0.9f, 7f), 66f);
        At("04-bar", new Vector3(0.4f, 1.65f, 7.4f), new Vector3(5f, 1.35f, 12.5f), 64f);
        At("05-hall", new Vector3(9.7f, 1.7f, 6.2f), new Vector3(16f, 1.2f, 8.5f), 72f);
        At("08-way-to-the-hall", new Vector3(3.5f, 1.7f, 6.25f), new Vector3(9f, 1.6f, 6.25f), 62f);
        At("06-poker-guests", new Vector3(0.2f, 1.6f, 7.0f), new Vector3(-3f, 0.8f, 9.4f), 52f);
        At("07-blackjack-guests", new Vector3(1.9f, 1.6f, 3.0f), new Vector3(4.8f, 0.85f, 4.6f), 56f);
        var b = SitAt<BlackjackTable>();
        Until("your bet", () => Has("Chip 100"), 60f);
        Tap("Chip 100");
        Tap("Chip 25");
        Wait(1.5f);
        Picture.Write($"{folder}/10-blackjack-bet.json");
        Tap("DEAL");
        Until("your turn", () => Has("HIT") || Has("NO"), 60f);
        if (Has("NO"))
            Tap("NO");
        Until("your turn", () => Has("HIT") || Has("Chip 100"), 60f);
        Wait(0.5f);
        Picture.Write($"{folder}/11-blackjack-play.json");
        for (var i = 0; i < 80 && !Has("SPLIT"); i++)               // until there's a pair
        {
            if (Has("Chip 100") && !Has("DEAL"))
                Tap("Chip 100");
            else if (Has("DEAL"))
                Tap("DEAL");
            else if (Has("NO"))
                Tap("NO");
            else if (Has("STAND"))
                Tap("STAND");
            Until("something to do", () => Has("Chip 100") || Has("NO") || Has("HIT"), 90f);
        }
        if (Has("SPLIT"))
        {
            Tap("SPLIT");
            Wait(2f);
            Picture.Write($"{folder}/12-blackjack-split.json");
        }
        StandUp();
        var r = SitAt<RouletteTable>();
        Until("time to bet", () => Has("SPIN NOW"), 90f);
        Wait(2.5f);
        Tap("Chip 100");
        foreach (var name in new[] { "17", "red", "1 to 12", "8 and 11", "25 to 30" })
            r.Click(Roulette.spots.First(s => s.name == name), false);
        var at = Only<Player>().view.WorldToScreenPoint(r.transform.TransformPoint(new Vector3(-0.03f + 9.5f * Roulette.Wide, 0.92f, 0.28f - Roulette.Tall)));
        Mouse.current.position.v = new Vector2(at.x, at.y);
        Wait(0.1f);
        Picture.Write($"{folder}/20-roulette-bet.json");
        Tap("SPIN NOW");
        Wait(5f);
        Picture.Write($"{folder}/21-roulette-spin.json");
        Until("it lies", () => Says("odd,") || Says("even,") || Says("Zero"), 60f);
        Wait(0.5f);
        Picture.Write($"{folder}/22-roulette-number.json");
        Wait(3.4f);
        Picture.Write($"{folder}/23-roulette-paid.json");
        StandUp();
        var p = SitAt<PokerTable>();
        Picture.Write($"{folder}/30-poker-buy.json");
        Tap("$2,500");
        Until("your turn", () => Has("FOLD"), 240f);
        Wait(0.4f);
        Picture.Write($"{folder}/31-poker-turn.json");
        var g = Inside<Holdem>(p, "game");
        for (var i = 0; i < 60 && !Inside<bool>(p, "shown"); i++)
        {
            Tap(Has("CHECK") ? "CHECK" : Has("CALL") ? "CALL" : "ALL IN $");
            Until("your turn", () => Has("FOLD") || Inside<bool>(p, "shown") || Has("$1,000"), 240f);
            if (i == 2 || g.board.Count == 4)
                Picture.Write($"{folder}/32-poker-later.json");
        }
        Until("they win", () => Says("the pot,") || Says("pot, $"), 60f);
        Wait(0.3f);
        Picture.Write($"{folder}/33-poker-shown.json");
    }

}
