using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>What zombies mode adds to the screen: round, points, perks, power-ups, Big Weld's health and game over.</summary>
    public class ZombiesHud : MonoBehaviour
    {
        const float BossWide = 700f;
        const float DigitWide = 86f, DigitTall = 172f, DigitStep = 68f;      // the lower third of a digit is only blood running down
        const float Beside = 58f, Line = 27f, Stays = 1.3f;                  // points next to the crosshair
        static readonly Color blood = new Color(0.72f, 0.07f, 0.05f), gold = new Color(1f, 0.8f, 0.35f), blue = new Color(0.55f, 0.85f, 1f), got = new Color(1f, 0.95f, 0.3f);

        Hud hud;
        Player player;
        ZombiesGame game;
        NameTags names;
        readonly System.Text.StringBuilder teamWords = new System.Text.StringBuilder();
        Text team, points, bossName, over, overMore;
        Image bossBack, bossGhost, bossHealth, overBack;
        readonly Dictionary<string, RawImage> perks = new Dictionary<string, RawImage>();
        readonly Dictionary<string, (RawImage icon, Text left)> powers = new Dictionary<string, (RawImage, Text)>();
        readonly RawImage[] digits = new RawImage[3];
        readonly Texture2D[] smeared = new Texture2D[20];
        int roundShown;
        float roundAge;
        readonly Gain[] gains = new Gain[6];        // the newest first
        Text spent;
        float spentAge = 9f;
        float ghost = 1f;

        class Gain
        {
            public Text words;
            public int much;
            public float age = 9f, up;
        }

        public void Build(Hud hud, Player player, ZombiesGame game)
        {
            this.hud = hud;
            this.player = player;
            this.game = game;
            var low = Vector2.zero;
            var middle = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            for (var i = 0; i < smeared.Length; i++)
                smeared[i] = Resources.Load<Texture2D>($"Hud/round_{i / 2}{(i % 2 == 0 ? 'a' : 'b')}");
            for (var i = 0; i < digits.Length; i++)
            {
                digits[i] = hud.Icon(null, new Vector2(0, 1), new Vector2(26 + DigitStep * i, -16), DigitWide);
                digits[i].enabled = false;
                // red bricks behind red blood: a dark edge keeps it readable
                var shade = digits[i].gameObject.AddComponent<Shadow>();
                shade.effectColor = new Color(0, 0, 0, 0.6f);
                shade.effectDistance = new Vector2(2, -2);
            }
            team = hud.Words("Team", 26, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -196), new Vector2(600, 110));
            team.color = blue;
            names = new NameTags(hud);
            points = hud.Words("Points", 44, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(-40, 140), new Vector2(400, 56));
            points.color = gold;
            spent = hud.Words("Spent", 30, TextAnchor.LowerRight, new Vector2(1, 0), Vector2.zero, new Vector2(300, 40));
            spent.color = Color.clear;
            for (var i = 0; i < gains.Length; i++)
            {
                gains[i] = new Gain { words = hud.Words("Gain", 25, TextAnchor.MiddleLeft, middle, Vector2.zero, new Vector2(160, 34)) };
                gains[i].words.rectTransform.pivot = new Vector2(0, 0.5f);
                gains[i].words.color = Color.clear;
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

        /// <summary>What you got pops up right of the crosshair and pushes the older ones up. What you spent stays by your points.</summary>
        void Pop(int by, int already)
        {
            if (by <= 0)
            {
                spent.text = by.ToString();
                spentAge = 0f;
                return;
            }
            // a friend's zombies live on the host: you get 10 for the hit at once and the rest when the host says it died
            var same = already > 0 ? System.Array.FindIndex(gains, g => g.much == already && g.age < Stays) : -1;
            var at = same >= 0 ? same : gains.Length - 1;
            var gain = gains[at];
            System.Array.Copy(gains, 0, gains, 1, at);
            gains[0] = gain;
            gain.much = same >= 0 ? by + already : by;
            gain.words.text = $"+{gain.much}";
            gain.age = gain.up = 0f;
        }

        void ShowGains(float dt)
        {
            for (var i = 0; i < gains.Length; i++)
            {
                var g = gains[i];
                g.age += dt;
                g.up = Mathf.MoveTowards(g.up, i * Line, dt * 260f);
                var t = g.words.rectTransform;
                t.anchoredPosition = new Vector2(Beside, g.up);
                t.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, g.age / 0.12f);
                var seen = Mathf.Clamp01((Stays - g.age) / 0.4f) * (1f - 0.12f * i);
                g.words.color = new Color(got.r, got.g, got.b, seen);
            }
            spentAge += dt;
            var k = Mathf.Clamp01(spentAge / 0.9f);
            spent.rectTransform.anchoredPosition = new Vector2(-40 - 60f * k, 192 + 50f * k);
            spent.color = new Color(1f, 0.35f, 0.25f, 1f - k * k);
        }

        /// <summary>The round in the corner, in blood. A new one is smeared on from the top down.</summary>
        void ShowRound(int now, float dt)
        {
            if (now != roundShown)
            {
                roundShown = now;
                roundAge = 0f;
            }
            roundAge += dt;
            var words = now > 0 ? Mathf.Min(now, 999).ToString() : "";
            var breathe = game.Rounds.Fighting ? 1f : 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 2.5f));
            for (var i = 0; i < digits.Length; i++)
            {
                digits[i].enabled = i < words.Length;
                if (i >= words.Length)
                    continue;
                digits[i].texture = smeared[(words[i] - '0') * 2 + i % 2];
                var done = Mathf.SmoothStep(0.02f, 1f, (roundAge - i * 0.25f) / 0.9f);
                digits[i].uvRect = new Rect(0, 1f - done, 1, done);
                digits[i].rectTransform.sizeDelta = new Vector2(DigitWide, DigitTall * done);
                digits[i].color = new Color(1, 1, 1, breathe);
            }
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
            ShowRound(game.Rounds.Now, dt);
            ShowGains(dt);
            points.text = player.vitals.points.ToString();

            var at = 0;
            foreach (var p in perks)
            {
                var has = player.vitals.Has(p.Key);
                p.Value.enabled = has;
                if (has)
                    p.Value.rectTransform.anchoredPosition = new Vector2(38 + 62 * at++, 84);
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
            bossName.enabled = bossBack.enabled = bossGhost.enabled = bossHealth.enabled = fight;
            if (fight)
            {
                ghost = Mathf.Max(boss.Share, Mathf.MoveTowards(ghost, boss.Share, dt * 0.25f));
                bossHealth.rectTransform.sizeDelta = new Vector2(BossWide * boss.Share, 14);
                bossGhost.rectTransform.sizeDelta = new Vector2(BossWide * ghost, 14);
            }
            else
                ghost = 1f;

            if (over.text != "")
                overBack.color = Color.Lerp(overBack.color, new Color(0.02f, 0, 0, 0.75f), Mathf.Clamp01(dt * 2f));
        }
    }
}
