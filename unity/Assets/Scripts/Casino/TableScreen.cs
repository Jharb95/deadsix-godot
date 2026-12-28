using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// What's on the screen while you sit at a table in the casino: what the dealer says at the top, and below it a bar with your cash, the chips
    /// you can bet with and whatever you can do right now.
    /// </summary>
    public class TableScreen
    {
        public const float BarTall = 136f, BarWide = 1560f;     // pixels of a 1080 high screen. Clicks on the bar aren't clicks on the table
        const float ButtonWide = 172f, ButtonTall = 72f;

        public static readonly Color green = new Color(0.13f, 0.50f, 0.28f);

        public readonly Transform root;
        readonly Transform bar;
        Transform row, chips;
        readonly Text line, small, cash, stake;
        readonly Image said;                                        // what's behind the dealer's words

        public TableScreen(Transform canvas, string name, string rules, Action leave)
        {
            var r = new GameObject("Table", typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(canvas, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(1920, 1080);
            root = r;
            Ui.Words(root, name, 180, 22, 500, 30, MenuScreen.gold, true);
            Ui.Note(root, rules, 180, 66, 420, 120, 18);
            said = Style.Round(MenuScreen.Box(root, 610, 12, 700, 96, new Color(0.02f, 0.025f, 0.03f, 0.62f)), Style.PanelCorner);
            said.raycastTarget = false;
            said.gameObject.SetActive(false);                       // until there's something to say
            line = Ui.Words(root, "", 560, 22, 800, 34, null, true);
            line.alignment = TextAnchor.MiddleCenter;
            small = Ui.Words(root, "", 560, 72, 800, 22, MenuScreen.dim);
            small.alignment = TextAnchor.MiddleCenter;
            Ui.Button(root, "Leave (Esc)", 1540, 24, 200, 50, Style.plain, leave, 20);
            var back = Style.Rim(Style.Round(MenuScreen.Box(root, 180, 1080 - BarTall - 20, BarWide, BarTall, Style.panel), Style.PanelCorner), Style.PanelCorner);
            bar = back.transform;
            Ui.Words(bar, "Your cash", 24, 12, 200, 18, MenuScreen.dim);
            cash = Ui.Words(bar, "", 24, 38, 220, 32, MenuScreen.gold, true);
            stake = Ui.Words(bar, "", 24, 90, 260, 20);
        }

        public void Say(string words, string more = "")
        {
            line.text = words;
            small.text = more;
            said.gameObject.SetActive(words != "" || more != "");   // no empty box
        }

        Transform asked;

        /// <summary>A question in the middle of the bar, between your cash and the buttons that answer it. null: none.</summary>
        public void Ask(string words, string more = "")
        {
            if (asked)
                UnityEngine.Object.Destroy(asked.gameObject);
            asked = null;
            if (words == null)
                return;
            const float wide = 800f;                                // as much as two buttons leave free on both sides of the middle
            asked = Holder("Question");
            Ui.Words(asked, words, (BarWide - wide) / 2f, 22, wide, 34, null, true).alignment = TextAnchor.MiddleCenter;
            Ui.Words(asked, more, (BarWide - wide) / 2f, 82, wide, 22, MenuScreen.dim).alignment = TextAnchor.MiddleCenter;
        }

        public void Money(int cash, string stake)
        {
            this.cash.text = Ui.Money(cash);
            this.stake.text = stake;
        }

        /// <summary>The chips you can bet with, or none. chosen: gets how much one is worth.</summary>
        public void Chips(int cash, Action<int> chosen, int now = 0)
        {
            if (chips)
                UnityEngine.Object.Destroy(chips.gameObject);
            chips = null;
            if (chosen == null)
                return;
            chips = Holder("Chips to bet");
            for (var k = 2; k < Felt.worth.Length; k++)
            {
                var money = Felt.worth[k];
                var x = 300 + (k - 2) * 98;
                var b = MenuScreen.Box(chips, x, 22, 92, 92, now == money ? MenuScreen.gold : new Color(0, 0, 0, 0.35f));
                b.gameObject.name = "Chip " + money;
                Style.Round(b, 46f);
                var click = b.gameObject.AddComponent<Button>();
                click.navigation = new Navigation { mode = Navigation.Mode.None };
                click.interactable = money <= cash;
                click.onClick.AddListener(() => chosen(money));
                var face = Picture(b.transform, "hub_chips", Felt.ChipOnPicture(k), 5, 5, 82, 82, 41f);
                face.color = money <= cash ? Color.white : new Color(1, 1, 1, 0.25f);
            }
        }

        Transform Holder(string name)
        {
            var r = MenuScreen.Box(bar, 0, 0, BarWide, BarTall, Color.clear);
            r.gameObject.name = name;
            r.raycastTarget = false;
            return r.transform;
        }

        /// <summary>A piece of one of the casino's pictures, with round corners.</summary>
        public static RawImage Picture(Transform on, string picture, Rect part, float x, float y, float wide, float tall, float corner)
        {
            var frame = Style.Round(MenuScreen.Box(on, x, y, wide, tall, Color.white), corner);
            frame.raycastTarget = false;
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            (on, x, y) = (frame.transform, 0f, 0f);
            var box = new GameObject("Picture", typeof(RawImage)).GetComponent<RawImage>();
            box.transform.SetParent(on, false);
            box.texture = Felt.Picture(picture);
            box.uvRect = part;
            box.raycastTarget = false;
            var r = box.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(wide, tall);
            return box;
        }

        /// <summary>The buttons on the right of the bar, in place of the ones before. Those without anything to do are grey.</summary>
        public void Row(params (string words, Color color, Action does)[] all)
        {
            if (row)
                UnityEngine.Object.Destroy(row.gameObject);
            row = Holder("What you can do");
            for (var i = 0; i < all.Length; i++)
            {
                var (words, color, does) = all[i];
                var b = Ui.Button(row, words, BarWide - 24 - kept - (all.Length - i) * (ButtonWide + 12) + 12, 32, ButtonWide, ButtonTall, does == null ? Style.plain : color, () => does?.Invoke(), 24);
                b.GetComponent<Button>().interactable = does != null;
            }
        }

        /// <summary>Cards, big enough to read, with their middle at x.</summary>
        public static Transform Cards(Transform on, IReadOnlyList<Card> cards, float x, float y, float tall)
        {
            var wide = tall * Felt.CardWide / Felt.CardTall;
            var step = cards.Count > 4 ? wide * 0.5f : wide + 8f;
            var all = new GameObject("Cards", typeof(RectTransform)).GetComponent<RectTransform>();
            all.SetParent(on, false);
            all.anchorMin = all.anchorMax = all.pivot = new Vector2(0, 1);
            all.anchoredPosition = new Vector2(x - ((cards.Count - 1) * step + wide) / 2f, -y);
            all.sizeDelta = Vector2.zero;
            for (var i = 0; i < cards.Count; i++)
                Picture(all, "hub_cards", Felt.OnPicture(cards[i].Index), i * step, 0, wide, tall, tall * 0.045f);
            return all;
        }

        Transform side, mine;

        /// <summary>An empty piece of the bar between your cash and the buttons, for a table's own ones.</summary>
        public Transform Side(bool wanted)
        {
            if (side)
                UnityEngine.Object.Destroy(side.gameObject);
            return side = wanted ? Holder("More to choose") : null;
        }

        /// <summary>Your own cards, big above the bar, with what they make.</summary>
        public void Hand(IReadOnlyList<Card> cards, string words)
        {
            if (mine)
                UnityEngine.Object.Destroy(mine.gameObject);
            mine = null;
            if (cards == null || cards.Count == 0)
                return;
            const float tall = 168f;
            mine = MenuScreen.Box(root, 180, 1080 - BarTall - 40 - tall, 10, 10, Color.clear).transform;
            mine.GetComponent<Image>().raycastTarget = false;
            Cards(mine, cards, 125, 0, tall);
            if (words != "")
                Ui.Words(mine, words, 0, -38, 520, 22, MenuScreen.white, true);
        }

        Transform shared;
        float kept;                                                 // pixels at the right end of the bar that the buttons leave alone
        /// <summary>How wide the five cards on the bar are.</summary>
        public static float BoardWide => 5 * (86f * Felt.CardWide / Felt.CardTall + 5f) - 5f;

        /// <summary>The cards in the middle of a poker table, on the bar to the right of your cash: the flop, the turn and the river, with the pot under them. null: none.</summary>
        public void Board(IReadOnlyList<Card> cards, int pot = 0)
        {
            if (shared)
                UnityEngine.Object.Destroy(shared.gameObject);
            shared = null;
            kept = cards == null ? 0f : BoardWide + 12f;
            if (cards == null)
                return;
            const float tall = 86f, top = 12f, gap = 5f;
            var wide = tall * Felt.CardWide / Felt.CardTall;
            var left = BarWide - 24f - (5 * (wide + gap) - gap);    // at the right end of the bar: the buttons are to the left of them
            shared = Holder("Flop, turn and river");
            for (var i = 0; i < 5; i++)
            {
                var x = left + i * (wide + gap);
                if (i < cards.Count)
                    Picture(shared, "hub_cards", Felt.OnPicture(cards[i].Index), x, top, wide, tall, tall * 0.045f);
                else                                                // its place, until it's dealt
                    Style.Round(MenuScreen.Box(shared, x, top, wide, tall, new Color(1, 1, 1, 0.06f)), tall * 0.045f).raycastTarget = false;
            }
            var words = Ui.Words(shared, "Pot " + Ui.Money(pot), left, top + tall + 5f, BoardWide, 22, MenuScreen.gold, true);
            words.alignment = TextAnchor.MiddleCenter;
        }

        /// <summary>The last numbers of the wheel, the newest at the right.</summary>
        public void Numbers(IReadOnlyList<int> last)
        {
            if (mine)
                UnityEngine.Object.Destroy(mine.gameObject);
            mine = MenuScreen.Box(root, 1300, 92, 10, 10, Color.clear).transform;
            for (var i = 0; i < last.Count && i < 10; i++)
            {
                var b = Style.Round(MenuScreen.Box(mine, 400 - i * 44, 0, 40, 40, last[i] == 0 ? new Color(0.05f, 0.42f, 0.20f) : Roulette.Red(last[i]) ? new Color(0.62f, 0.07f, 0.08f) : new Color(0.05f, 0.05f, 0.06f)), 8f);
                b.raycastTarget = false;
                Ui.Words(b.transform, last[i].ToString(), 0, 5, 40, 20, null, true).alignment = TextAnchor.MiddleCenter;
            }
        }

        // ================================================================= words that hang over the table
        class Tag
        {
            public RectTransform at;
            public Image back;
            public Text words;
        }

        readonly List<Tag> tags = new List<Tag>();
        int used;

        /// <summary>For this frame only. A new line in the words makes it taller.</summary>
        public void Hang(Camera cam, Vector3 at, string words, Color? color = null)
        {
            var v = cam.WorldToViewportPoint(at);
            if (v.z <= 0f || words == "")
                return;
            if (used == tags.Count)
            {
                var back = Style.Round(MenuScreen.Box(root.parent, 0, 0, 10, 10, new Color(0.02f, 0.025f, 0.03f, 0.74f)), 8f);
                back.gameObject.name = "Tag";
                back.raycastTarget = false;
                back.transform.SetSiblingIndex(0);              // under the bar
                var t = new Tag { back = back, at = back.rectTransform, words = Ui.Words(back.transform, "", 0, 0, 10, 20, null, true) };
                t.words.alignment = TextAnchor.MiddleCenter;
                t.at.pivot = new Vector2(0.5f, 0.5f);
                tags.Add(t);
            }
            var tag = tags[used++];
            tag.back.gameObject.SetActive(true);
            tag.at.anchorMin = tag.at.anchorMax = new Vector2(v.x, v.y);
            tag.at.anchoredPosition = Vector2.zero;
            tag.words.color = color ?? MenuScreen.white;
            if (tag.words.text == words)
                return;
            tag.words.text = words;
            int longest = 0, lines = 1, now = 0;
            foreach (var c in words)
                if (c == '\n')
                    (lines, now) = (lines + 1, 0);
                else
                    longest = Mathf.Max(longest, ++now);
            tag.at.sizeDelta = tag.words.rectTransform.sizeDelta = new Vector2(longest * 11.5f + 22f, lines * 25f + 8f);
        }

        /// <summary>The ones that weren't hung this frame disappear.</summary>
        public void Hung()
        {
            for (var i = used; i < tags.Count; i++)
                tags[i].back.gameObject.SetActive(false);
            used = 0;
        }

        public void Close()
        {
            if (root)
                UnityEngine.Object.Destroy(root.gameObject);
            foreach (var t in tags)
                if (t.back)
                    UnityEngine.Object.Destroy(t.back.gameObject);
            tags.Clear();
        }
    }
}
