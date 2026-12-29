using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// PvP on the screen: the score and the clock at the top, who killed who on the right, the names of your team above their
    /// heads, and the scoreboard (hold Tab, or when the match is over).
    /// </summary>
    public class PvpHud : MonoBehaviour
    {
        const int Lines = 5;
        const float LineStays = 6f;
        const float CodeStays = 30f;
        static readonly Color gold = new Color(1f, 0.85f, 0.4f), chalk = new Color(0.93f, 0.92f, 0.88f);
        static readonly Vector2 top = new Vector2(0.5f, 1f), middle = new Vector2(0.5f, 0.5f);

        protected Hud hud;
        protected PvpGame game;
        Text[] scores;
        protected Text clock;
        Text feed, code, head, under;
        GameObject[] table;
        Text[,] columns;                                // for each team: names, kills, deaths
        readonly List<(string words, float until)> news = new List<(string, float)>();
        readonly List<Text> names = new List<Text>();
        Transform nameHolder;
        float codeLeft = CodeStays, finalLeft, backIn;
        string killer = "";
        bool final;

        /// <summary>Whether holding Tab shows the scoreboard.</summary>
        protected virtual bool HasTable => true;

        public virtual void Build(Hud hud, PvpGame game)
        {
            this.hud = hud;
            this.game = game;
            nameHolder = hud.Box("Names", Color.clear, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).transform;
            Scores();
            clock = hud.Words("Clock", 32, TextAnchor.MiddleCenter, top, new Vector2(0, -20), new Vector2(120, 44));
            feed = hud.Words("Kills", 22, TextAnchor.UpperRight, Vector2.one, new Vector2(-40, -Minimap.Bottom - 46f), new Vector2(900, 200));
            feed.supportRichText = true;
            code = hud.Words("Join code", 24, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -30), new Vector2(800, 40));
            code.color = gold;
            Table();
            Net.CodeReady += ShowCode;
        }

        void OnDestroy() => Net.CodeReady -= ShowCode;

        /// <summary>For modes with their own idea of a score.</summary>
        protected virtual void Scores()
        {
            scores = new Text[2];
            for (var t = 0; t < 2; t++)
            {
                var side = t == 0 ? -1f : 1f;
                hud.Box("Score back", Color.Lerp(game.TeamColor(t), Color.black, 0.55f) * new Color(1, 1, 1, 0.8f), top, top, new Vector2(side * 145f, -42), new Vector2(170, 50));
                var name = hud.Words("Team", 26, TextAnchor.MiddleCenter, top, new Vector2(side * 185f, -20), new Vector2(90, 44));
                name.text = game.TeamName(t);
                name.color = Color.Lerp(game.TeamColor(t), Color.white, 0.35f);
                scores[t] = hud.Words("Score", 34, TextAnchor.MiddleCenter, top, new Vector2(side * 100f, -20), new Vector2(70, 44));
            }
        }

        void Table()
        {
            var parts = new List<GameObject>();
            Text Put(string name, int size, TextAnchor side, float x, float y, float wide, float tall)
            {
                var t = hud.Words(name, size, side, middle, new Vector2(x, y), new Vector2(wide, tall));
                parts.Add(t.gameObject);
                return t;
            }
            parts.Add(hud.Box("Table", new Color(0.055f, 0.068f, 0.092f, 0.94f), middle, middle, new Vector2(0, 75), new Vector2(1040, 330)).gameObject);
            head = Put("Head", 52, TextAnchor.MiddleCenter, 0, 190, 1000, 70);
            under = Put("Under", 22, TextAnchor.MiddleCenter, 0, 140, 1000, 40);
            columns = new Text[2, 3];
            for (var t = 0; t < 2; t++)
            {
                var x = t == 0 ? -255f : 255f;
                columns[t, 0] = Put("Names", 24, TextAnchor.UpperLeft, x - 75, -40, 310, 270);
                columns[t, 1] = Put("Kills", 24, TextAnchor.UpperRight, x + 85, -40, 90, 270);
                columns[t, 2] = Put("Deaths", 24, TextAnchor.UpperRight, x + 185, -40, 110, 270);
            }
            table = parts.ToArray();
            Show(false);
        }

        bool Shown => table[0].activeSelf;

        void Show(bool on)
        {
            foreach (var g in table)
                g.SetActive(on);
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
        static string In(Color c, string words) => $"<color=#{Hex(c)}>{words}</color>";

        public virtual void Refresh()
        {
            for (var t = 0; t < 2; t++)
                scores[t].text = game.score[t].ToString();
            if (!Shown)
                return;
            for (var t = 0; t < 2; t++)
            {
                StringBuilder names = new StringBuilder(In(game.TeamColor(t), $"{game.TeamName(t)}   {game.score[t]}")), kills = new StringBuilder(In(chalk, "KILLS")), deaths = new StringBuilder(In(chalk, "DEATHS"));
                foreach (var f in game.fighters.Where(f => f.team == t).OrderByDescending(f => f.kills).ThenBy(f => f.deaths))
                {
                    var color = f == game.Me ? gold : f.bot ? new Color(0.55f, 0.55f, 0.55f) : Color.white;
                    names.Append('\n').Append(In(color, f.name + (f.bot ? "  (bot)" : "")));
                    kills.Append('\n').Append(In(color, f.kills.ToString()));
                    deaths.Append('\n').Append(In(color, f.deaths.ToString()));
                }
                columns[t, 0].text = names.ToString();
                columns[t, 1].text = kills.ToString();
                columns[t, 2].text = deaths.ToString();
            }
        }

        public void ShowFinal(float nextIn)
        {
            final = true;
            finalLeft = nextIn;
            backIn = 0f;
            int a = game.score[0], b = game.score[1];
            head.text = a == b ? "DRAW" : game.TeamName(a > b ? 0 : 1) + " WINS";
            head.color = a == b ? Color.white : game.TeamColor(a > b ? 0 : 1);
            Show(true);
            Refresh();
        }

        public void CloseFinal()
        {
            final = false;
            Show(false);
        }

        // ================================================================= news
        public void Kill(Fighter by, Fighter who, string gun, bool headshot)
        {
            Color Light(Fighter f) => Color.Lerp(game.TeamColor(f.team), Color.white, 0.15f);
            var with = gun == "knife" ? "Knife" : gun == "car" ? "Ran over" : gun == "c4" ? "C4" : WeaponData.Get(PvpGame.Known(gun)).name;
            Line($"{In(Light(by), by.name)}   {In(new Color(0.7f, 0.7f, 0.7f), with + (headshot ? ", headshot" : ""))}   {In(Light(who), who.name)}");
        }

        public void Line(string words)
        {
            news.Add((words, Time.unscaledTime + LineStays));
            if (news.Count > Lines)
                news.RemoveAt(0);
            feed.text = string.Join("\n", news.Select(n => n.words));
        }

        public void WaitToReturn(string killer, float seconds)
        {
            this.killer = killer;
            backIn = seconds;
        }

        /// <summary>The host's join code, in the corner for the first half minute. After that it's with the scoreboard.</summary>
        void ShowCode() => codeLeft = CodeStays;

        string CodeWords => !Net.Online || !Net.IsHost ? "" : Net.PrivateRaid ? "Private raid   /   Esc to copy invite" : Net.Code == "" ? "Getting your join code..."
            : $"Friends can join with  {Net.Code}{(Net.FromOutside ? "" : "  (same Wi-Fi only)")}";

        // ================================================================= every frame
        protected virtual void Update()
        {
            var dt = Time.deltaTime;
            var left = Mathf.CeilToInt(game.timeLeft);
            clock.text = $"{left / 60}:{left % 60:00}";
            clock.color = left <= 30 ? new Color(1f, 0.4f, 0.3f) : Color.white;
            codeLeft -= dt;
            code.text = codeLeft > 0f || Shown ? CodeWords : "";
            if (news.Count > 0 && Time.unscaledTime > news[0].until)
            {
                news.RemoveAt(0);
                feed.text = string.Join("\n", news.Select(n => n.words));
            }
            if (final)
            {
                finalLeft = Mathf.Max(0f, finalLeft - dt);
                under.text = $"Next match in {Mathf.CeilToInt(finalLeft)}";
                return;
            }
            if (backIn > 0f)
            {
                backIn -= dt;
                if (game.Me != null && !game.Me.alive && !Shown)
                    hud.Big(killer == "" ? "YOU FELL OUT OF THE MAP" : "KILLED BY " + killer.ToUpperInvariant(), $"Back in {Mathf.Max(Mathf.CeilToInt(backIn), 1)}", 0.4f);
            }
            if (!HasTable || Controls.Scores == Shown)
                return;
            Show(!Shown);
            hud.Big("");                                // the big words in the middle would show behind it
            head.text = $"{game.TeamName(0)}  {game.score[0]}  :  {game.score[1]}  {game.TeamName(1)}";
            head.color = Color.white;
            under.text = $"First to {PvpGame.KillsToWin} kills";
            Refresh();
        }

        /// <summary>Names float above your own team, through walls. Never above the others: they'd give them away.</summary>
        void LateUpdate()
        {
            var used = 0;
            var eye = hud.player ? hud.player.view : null;
            var size = hud.GetComponent<Canvas>().scaleFactor;
            foreach (var f in game.fighters)
            {
                if (!f.body || f.body.Foe || !eye || Shown)
                    continue;
                var at = eye.WorldToScreenPoint(f.body.Above);
                if (at.z < 0.5f)
                    continue;
                if (used == names.Count)
                {
                    var t = hud.Words("Name", 22, TextAnchor.LowerCenter, Vector2.zero, Vector2.zero, new Vector2(300, 30));
                    t.rectTransform.pivot = new Vector2(0.5f, 0f);
                    t.transform.SetParent(nameHolder, false);
                    names.Add(t);
                }
                var name = names[used++];
                name.enabled = true;
                name.text = f.name;
                name.color = game.NameColor(f);
                name.rectTransform.anchoredPosition = new Vector2(at.x, at.y) / size;
            }
            for (var i = used; i < names.Count; i++)
                names[i].enabled = false;
        }
    }
}
