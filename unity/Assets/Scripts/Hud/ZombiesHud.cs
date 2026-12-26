using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>What zombies mode adds to the screen: round, points, perks, power-ups, Big Weld's health and game over.</summary>
    public class ZombiesHud : MonoBehaviour
    {
        const float BossWide = 700f;
        static readonly Color blood = new Color(0.72f, 0.07f, 0.05f), gold = new Color(1f, 0.8f, 0.35f), blue = new Color(0.55f, 0.85f, 1f);

        Hud hud;
        Player player;
        ZombiesGame game;
        NameTags names;
        readonly System.Text.StringBuilder teamWords = new System.Text.StringBuilder();
        Text round, team, points, best, bossName, bossTip, over, overMore;
        Image bossBack, bossGhost, bossHealth, overBack;
        readonly Dictionary<string, RawImage> perks = new Dictionary<string, RawImage>();
        readonly Dictionary<string, (RawImage icon, Text left)> powers = new Dictionary<string, (RawImage, Text)>();
        readonly Text[] paid = new Text[6];
        readonly float[] paidAge = new float[6];
        int nextPaid;
        float ghost = 1f;

        public void Build(Hud hud, Player player, ZombiesGame game)
        {
            this.hud = hud;
            this.player = player;
            this.game = game;
            var low = Vector2.zero;
            var middle = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            round = hud.Words("Round", 96, TextAnchor.LowerLeft, low, new Vector2(38, 76), new Vector2(300, 110));
            round.color = blood;
            best = hud.Words("Best", 22, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -30), new Vector2(600, 30));
            team = hud.Words("Team", 26, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -70), new Vector2(600, 110));
            team.color = blue;
            names = new NameTags(hud);
            points = hud.Words("Points", 44, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(-40, 140), new Vector2(400, 56));
            points.color = gold;
            for (var i = 0; i < paid.Length; i++)
            {
                paid[i] = hud.Words("Paid", 30, TextAnchor.LowerRight, new Vector2(1, 0), Vector2.zero, new Vector2(300, 40));
                paidAge[i] = 9f;
            }
            foreach (var p in Perks.All)
                perks[p.id] = hud.Icon("Things/icon_" + p.id, low, Vector2.zero, 56);
            foreach (var kind in new[] { "double", "skull" })
                powers[kind] = (hud.Icon($"Things/{kind}_icon", new Vector2(0.5f, 0), Vector2.zero, 72),
                    hud.Words("Power left", 24, TextAnchor.UpperCenter, new Vector2(0.5f, 0), Vector2.zero, new Vector2(100, 30)));

            bossName = hud.Words("Boss", 38, TextAnchor.MiddleCenter, top, new Vector2(0, -40), new Vector2(800, 46));
            bossName.text = Boss.Name;
            bossName.color = blood;
            bossBack = hud.Box("Boss back", new Color(0.03f, 0.03f, 0.03f, 0.75f), top, top, new Vector2(0, -100), new Vector2(BossWide + 6, 20));
            bossGhost = Bar(new Color(1f, 0.62f, 0.35f, 0.6f));
            bossHealth = Bar(blood);
            bossTip = hud.Words("Boss tip", 20, TextAnchor.MiddleCenter, top, new Vector2(0, -116), new Vector2(800, 28));

            overBack = hud.Box("Over back", Color.clear, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            over = hud.Words("Over", 96, TextAnchor.MiddleCenter, middle, new Vector2(0, 130), new Vector2(1500, 120));
            over.color = blood;
            overMore = hud.Words("Over more", 34, TextAnchor.MiddleCenter, middle, new Vector2(0, -60), new Vector2(1500, 260));

            player.Paid += Pop;
            game.PowerUps.Taken += kind =>
            {
                if (kind != "perk")
                    hud.Big(Drops.Name(kind), "", 2.5f, gold);
            };
        }

        void LateUpdate()
        {
            teamWords.Clear();
            foreach (var m in game.mates)
            {
                teamWords.Append(m.title).Append("   ").Append(m.Points).Append(m.Down ? "   DOWN" : m.Up ? "" : m is Friend f && !f.Here ? "   LOADING" : "   OUT").Append('\n');
                if (m.Up || m.Down)
                    names.Show(m.title + (m.Down ? "  (DOWN)" : ""), m.Down ? m.Feet + Vector3.up * 1.35f : m.Above, m.Down ? new Color(1f, 0.4f, 0.3f) : blue);
            }
            names.Done();
            team.text = teamWords.ToString();
        }

        Image Bar(Color color)
        {
            var top = new Vector2(0.5f, 1f);
            var b = hud.Box("Boss health", color, top, top, Vector2.zero, new Vector2(BossWide, 14));
            b.rectTransform.pivot = new Vector2(0, 0.5f);
            b.rectTransform.anchoredPosition = new Vector2(-BossWide * 0.5f, -100);
            return b;
        }

        void Pop(int by)
        {
            var t = paid[nextPaid];
            t.text = by > 0 ? $"+{by}" : by.ToString();
            t.color = by > 0 ? gold : new Color(1f, 0.35f, 0.25f);
            paidAge[nextPaid] = 0f;
            nextPaid = (nextPaid + 1) % paid.Length;
        }

        public void GameOver(bool record)
        {
            over.text = "GAME OVER";
            overMore.text = $"You survived {Count(game.Rounds.Now, "round")} and killed {Count(game.Kills, "zombie")}.\n" +
                (record ? "That's your best round ever!" : $"Your best: round {game.BestRound}, {Count(game.BestKills, "kill")} in one game.") +
                (Net.IsHost ? "\n\nPress R to play again" : "\n\nThe host can start another game");
        }

        static string Count(int n, string what) => $"{n} {what}{(n == 1 ? "" : "s")}";

        void Update()
        {
            if (!player)
                return;
            var dt = Time.deltaTime;
            round.text = game.Rounds.Now > 0 ? game.Rounds.Now.ToString() : "";
            var breathe = game.Rounds.Fighting ? 1f : 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 2.5f));
            round.color = new Color(blood.r, blood.g, blood.b, breathe);
            points.text = player.vitals.points.ToString();
            best.text = game.BestRound > 0 ? $"Best: round {game.BestRound}, {Count(game.BestKills, "kill")}" : "";

            for (var i = 0; i < paid.Length; i++)
            {
                paidAge[i] += dt;
                var k = Mathf.Clamp01(paidAge[i] / 0.9f);
                paid[i].rectTransform.anchoredPosition = new Vector2(-40 - 60f * k, 192 + 50f * k);
                var c = paid[i].color;
                c.a = 1f - k * k;
                paid[i].color = c;
            }

            var at = 0;
            foreach (var p in perks)
            {
                var has = player.vitals.Has(p.Key);
                p.Value.enabled = has;
                if (has)
                    p.Value.rectTransform.anchoredPosition = new Vector2(190 + 62 * at++, 92);
            }

            at = 0;
            foreach (var p in powers)
            {
                var left = game.PowerUps.Left(p.Key);
                var on = left > 0f && (left > 5f || Mathf.Repeat(left * 3f, 1f) > 0.35f);
                p.Value.icon.enabled = on;
                p.Value.left.text = left > 0f ? Mathf.CeilToInt(left).ToString() : "";
                if (left <= 0f)
                    continue;
                p.Value.icon.rectTransform.anchoredPosition = new Vector2(-45 + 90 * at, 126);
                p.Value.left.rectTransform.anchoredPosition = new Vector2(-45 + 90 * at++, 98);
            }

            var boss = game.Boss;
            var fight = boss && boss.Alive;
            bossName.enabled = bossBack.enabled = bossGhost.enabled = bossHealth.enabled = bossTip.enabled = fight;
            if (fight)
            {
                ghost = Mathf.Max(boss.Share, Mathf.MoveTowards(ghost, boss.Share, dt * 0.25f));
                bossHealth.rectTransform.sizeDelta = new Vector2(BossWide * boss.Share, 14);
                bossGhost.rectTransform.sizeDelta = new Vector2(BossWide * ghost, 14);
                bossTip.text = boss.Burning ? "His blowtorch! Run around him, or get behind a wall" : boss.Masked ? "His mask stops bullets. Shoot it off, or aim for the body" : "The mask is off: aim for the head!";
            }
            else
                ghost = 1f;

            if (over.text != "")
                overBack.color = Color.Lerp(overBack.color, new Color(0.02f, 0, 0, 0.75f), Mathf.Clamp01(dt * 2f));
        }
    }
}
