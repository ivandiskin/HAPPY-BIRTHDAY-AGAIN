using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Картинки воспоминаний, нарисованные кодом в 128×128 (точечная фильтрация, как всё остальное).
    /// У каждой картинки есть версия для каждой стадии: фото, детский рисунок, открытка, содержимое подарка, этикетка коробки.</summary>
    public static class MemoryArt
    {
        const int N = 128;
        static readonly Dictionary<string, Texture2D> _cache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => _cache.Clear();

        // ---------- маленький холст ----------
        sealed class Px
        {
            public readonly Color32[] c = new Color32[N * N];
            public readonly System.Random rnd;
            public Px(int seed) { rnd = new System.Random(seed); }
            public float R => (float)rnd.NextDouble();
            public void Set(int x, int y, Color col, float a = 1f)
            {
                if (x < 0 || y < 0 || x >= N || y >= N || a <= 0) return;
                int i = y * N + x;
                Color d = c[i];
                c[i] = Color.Lerp(d, col, Mathf.Clamp01(a));
            }
            public void Fill(Color col) { for (int i = 0; i < c.Length; i++) c[i] = col; }
            public void Rect(int x0, int y0, int x1, int y1, Color col, float a = 1f)
            { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Set(x, y, col, a); }
            public void Disc(float cx, float cy, float r, Color col, float a = 1f)
            {
                for (int y = (int)(cy - r - 1); y <= cy + r + 1; y++)
                    for (int x = (int)(cx - r - 1); x <= cx + r + 1; x++)
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) Set(x, y, col, a);
            }
            public void Ellipse(float cx, float cy, float rx, float ry, Color col, float a = 1f)
            {
                for (int y = (int)(cy - ry - 1); y <= cy + ry + 1; y++)
                    for (int x = (int)(cx - rx - 1); x <= cx + rx + 1; x++)
                    {
                        float u = (x - cx) / rx, v = (y - cy) / ry;
                        if (u * u + v * v <= 1) Set(x, y, col, a);
                    }
            }
            /// <summary>Линия восковым мелком: толщина и неровное давление.</summary>
            public void Crayon(float x0, float y0, float x1, float y1, Color col, float w = 1.4f, float a = 0.9f)
            {
                float len = Mathf.Max(1, Vector2.Distance(new Vector2(x0, y0), new Vector2(x1, y1)));
                for (float t = 0; t <= 1; t += 0.5f / len)
                {
                    float x = Mathf.Lerp(x0, x1, t) + (R - 0.5f) * 0.8f, y = Mathf.Lerp(y0, y1, t) + (R - 0.5f) * 0.8f;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            if (dx * dx + dy * dy <= w * w && R < 0.8f) Set(Mathf.RoundToInt(x + dx), Mathf.RoundToInt(y + dy), col, a);
                }
            }
            public void Scribble(float cx, float cy, float rx, float ry, Color col, int strokes)
            {
                float px = cx, py = cy;
                for (int i = 0; i < strokes; i++)
                {
                    float nx = cx + (R * 2 - 1) * rx, ny = cy + (R * 2 - 1) * ry;
                    Crayon(px, py, nx, ny, col, 1.2f, 0.95f);
                    px = nx; py = ny;
                }
            }
            public void Grain(float amount)
            {
                for (int i = 0; i < c.Length; i++)
                {
                    float n = (R - 0.5f) * amount;
                    Color d = c[i];
                    c[i] = new Color(d.r + n, d.g + n, d.b + n, d.a);
                }
            }
            public Texture2D Bake(string name)
            {
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                t.SetPixels32(c);
                t.Apply(false);
                return t;
            }

            // 5×7 буквы для подписей мелком (только те, что нужны)
            static readonly Dictionary<char, string[]> Glyph = new()
            {
                ['А'] = new[] { " ### ", "#   #", "#   #", "#####", "#   #", "#   #", "#   #" },
                ['Д'] = new[] { "  ## ", " #  #", " #  #", " #  #", " #  #", "#####", "#   #" },
                ['Е'] = new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#####" },
                ['Ё'] = new[] { " # # ", "#####", "#    ", "#### ", "#    ", "#    ", "#####" },
                ['Ж'] = new[] { "# # #", "# # #", " ### ", "  #  ", " ### ", "# # #", "# # #" },
                ['И'] = new[] { "#   #", "#   #", "#  ##", "# # #", "##  #", "#   #", "#   #" },
                ['Й'] = new[] { " # # ", "#   #", "#  ##", "# # #", "##  #", "#   #", "#   #" },
                ['М'] = new[] { "#   #", "## ##", "# # #", "#   #", "#   #", "#   #", "#   #" },
                ['Н'] = new[] { "#   #", "#   #", "#   #", "#####", "#   #", "#   #", "#   #" },
                ['О'] = new[] { " ### ", "#   #", "#   #", "#   #", "#   #", "#   #", " ### " },
                ['П'] = new[] { "#####", "#   #", "#   #", "#   #", "#   #", "#   #", "#   #" },
                ['Р'] = new[] { "#### ", "#   #", "#   #", "#### ", "#    ", "#    ", "#    " },
                ['С'] = new[] { " ### ", "#   #", "#    ", "#    ", "#    ", "#   #", " ### " },
                ['Т'] = new[] { "#####", "  #  ", "  #  ", "  #  ", "  #  ", "  #  ", "  #  " },
                ['Я'] = new[] { " ####", "#   #", "#   #", " ####", "  # #", " #  #", "#   #" },
                ['Ь'] = new[] { "#    ", "#    ", "#    ", "#### ", "#   #", "#   #", "#### " },
                ['!'] = new[] { "  #  ", "  #  ", "  #  ", "  #  ", "  #  ", "     ", "  #  " },
                ['.'] = new[] { "     ", "     ", "     ", "     ", "     ", "     ", "  #  " },
            };

            /// <summary>Печатными буквами, как ребёнок: немного пляшет. x,y — левый верх.</summary>
            public void Text(string s, int x, int y, Color col, int scale = 1, bool wobble = true)
            {
                int cx = x;
                foreach (char ch in s)
                {
                    if (ch == ' ') { cx += 4 * scale; continue; }
                    if (!Glyph.TryGetValue(ch, out var g)) { cx += 6 * scale; continue; }
                    int jy = wobble ? rnd.Next(-1, 2) : 0;
                    for (int gy = 0; gy < 7; gy++)
                        for (int gx = 0; gx < 5; gx++)
                            if (g[gy][gx] == '#')
                                Rect(cx + gx * scale, y - (gy + jy) * scale - scale + 1, cx + gx * scale + scale - 1, y - (gy + jy) * scale, col, 0.95f);
                    cx += 6 * scale;
                }
            }
        }

        static Color H(uint rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        static readonly Color Black = H(0x1C1424), Pink = H(0xFF4FA3), Orange = H(0xFF8A2B), Yellow = H(0xFFD23F),
            Green = H(0x5ED16A), Blue = H(0x3FB8F0), Purple = H(0x9B5DE5), Red = H(0xC8242C), Brown = H(0x8A5A3A), Skin = H(0xF0C2A2);
        static readonly Color[] Fringe = { Pink, Orange, Yellow, Green, Blue, Purple };

        static Texture2D Cached(string key, System.Func<Texture2D> make)
        {
            if (_cache.TryGetValue(key, out var t) && t) return t;
            return _cache[key] = make();
        }

        // ---------- рисунки ----------

        static void Llama(Px p, int cx, int cy, float scale, bool hanging, float sad = 0)
        {
            // тело полосами бахромы, шея, голова, уши
            for (int i = 0; i < 6; i++)
                p.Rect((int)(cx - 12 * scale), (int)(cy + 6 * scale - i * 2.4f * scale), (int)(cx + 10 * scale), (int)(cy + 6 * scale - (i + 1) * 2.4f * scale + 1), Fringe[i]);
            p.Rect((int)(cx + 6 * scale), (int)(cy + 6 * scale), (int)(cx + 10 * scale), (int)(cy + 18 * scale), Pink);
            p.Rect((int)(cx + 4 * scale), (int)(cy + 16 * scale), (int)(cx + 14 * scale), (int)(cy + 22 * scale), Purple);
            p.Set((int)(cx + 11 * scale), (int)(cy + 19 * scale), Black);
            if (sad > 0) p.Crayon(cx + 11 * scale, cy + 18 * scale, cx + 11 * scale, cy + (18 - 6 * sad) * scale, Blue, 0.6f);
            for (int l = 0; l < 4; l++) p.Rect((int)(cx - 10 * scale + l * 6 * scale), (int)(cy - 12 * scale), (int)(cx - 9 * scale + l * 6 * scale), (int)(cy - 9 * scale), Black);
            if (hanging) p.Crayon(cx, cy + 6 * scale, cx, 128, Brown, 0.6f);
        }

        /// <summary>Фото семьи у дома, выцветшее. Ребёнка становится всё меньше.</summary>
        public static Texture2D Photo(int stage) => Cached("photo" + stage, () =>
        {
            var p = new Px(11 + stage);
            p.Fill(H(0xB8D6E6));
            for (int y = 0; y < 52; y++) p.Rect(0, y, 127, y, Color.Lerp(H(0x6FAE5E), H(0x8CC07A), y / 52f));
            // дом за спиной
            p.Rect(70, 40, 120, 80, H(0xF1E4C8)); for (int i = 0; i < 26; i++) p.Rect(68 + i, 80 + i / 2, 122 - i, 80 + i / 2, H(0xE8465B));
            p.Rect(88, 40, 100, 66, H(0x8A5A3A));
            // мама: сиреневое платье, огромная улыбка
            p.Ellipse(36, 44, 9, 22, H(0xBBA6E8)); p.Disc(36, 74, 8, Skin); p.Disc(36, 84, 6, H(0x5A3B2A));
            p.Crayon(31, 71, 41, 71, Red, 0.7f); p.Crayon(31, 71, 36, 68, Red, 0.5f); p.Crayon(36, 68, 41, 71, Red, 0.5f);
            // высокий: голова за кадром уже со второго дня
            int top = stage >= 1 ? 140 : 100;
            p.Rect(54, 20, 64, 92, Black); p.Rect(50, 70, 68, 92, H(0x2A1F33));
            if (top < 128) { p.Disc(59, 100, 6, Black); }
            if (stage >= 4) p.Crayon(66, 40, 78, 10, H(0x7A5230), 2f); // что-то в руке
            // ребёнок
            if (stage <= 2)
            {
                p.Rect(16, 22, 24, 40, H(0x9FC6E0)); p.Disc(20, 46, 5, Skin);
                for (int i = 0; i < 6; i++) p.Rect(17 - i / 3, 51 + i, 23 + i / 3 - 2 + 2, 51 + i, i < 3 ? Pink : H(0xFF7FB8));
                p.Text(".", 16, 50, Black);
                if (stage >= 1) p.Scribble(20, 46, 5, 5, Black, 14); // лицо зацарапано
            }
            else if (stage <= 4) Llama(p, 20, 34, 0.9f, false, stage - 2); // вместо ребёнка — лама
            else { p.Crayon(20, 20, 20, 60, H(0xFFFFFF), 3f, 0.4f); } // пусто, белёсое пятно
            // выцветание и пятно
            p.Grain(0.07f);
            for (int i = 0; i < p.c.Length; i++) { Color d = p.c[i]; p.c[i] = Color.Lerp(d, H(0xE8D8B8), 0.22f + 0.05f * stage); }
            if (stage >= 3) p.Ellipse(96, 26, 14, 9, H(0x6E1F22), 0.35f);
            return p.Bake("Photo" + stage);
        });

        /// <summary>Детский рисунок мелками: дерево, лама на ветке, мама, Я.</summary>
        public static Texture2D Drawing(int stage) => Cached("drawing" + stage, () =>
        {
            var p = new Px(31 + stage);
            p.Fill(H(0xFBF8F1));
            p.Disc(112, 112, 9, Yellow, 0.8f);
            for (int i = 0; i < 8; i++) { float a = i * 0.785f; p.Crayon(112 + Mathf.Cos(a) * 12, 112 + Mathf.Sin(a) * 12, 112 + Mathf.Cos(a) * 17, 112 + Mathf.Sin(a) * 17, Yellow, 0.8f); }
            p.Crayon(0, 18, 127, 16, Green, 1.6f);
            // дерево с веткой
            p.Crayon(86, 18, 88, 80, Brown, 2f); p.Crayon(88, 70, 60, 74, Brown, 1.4f);
            for (int i = 0; i < 26; i++) p.Disc(88 + (p.R - .5f) * 30, 92 + (p.R - .5f) * 20, 6, Green, 0.5f);
            Llama(p, 60, 52, 0.85f, false, stage >= 3 ? 1 : 0);
            p.Crayon(60, 57, 60, 73, Brown, 0.6f);
            // мама
            p.Crayon(22, 20, 30, 50, Purple, 1.4f); p.Crayon(38, 20, 30, 50, Purple, 1.4f); p.Crayon(22, 20, 38, 20, Purple, 1.4f);
            p.Disc(30, 56, 6, Skin, 0.9f); p.Crayon(26, 54, 34, 54, Red, 0.7f);
            p.Text("МАМА", 14, 80, Purple);
            // высокий: просто чёрный штрих с палкой, подписи нет
            if (stage >= 1)
            {
                p.Crayon(46, 18, 46, 74, Black, 1.6f); p.Disc(46, 78, 4, Black);
                p.Crayon(46, 60, 54, 50, Black, 1.0f);
                if (stage >= 2) p.Crayon(54, 50, 58, 34, H(0x7A5230), 1.6f);
            }
            // «Я»: сначала маленький человечек рядом, потом подпись на ламе
            if (stage < 3)
            {
                p.Crayon(10, 18, 10, 32, Blue, 1f); p.Disc(10, 36, 3, Skin);
                p.Text("Я", 6, 48, Blue);
            }
            else
            {
                p.Text("Я", 54, 42, Blue);
                p.Crayon(52, 30, 70, 30, Blue, 0.8f);
            }
            if (stage >= 5)
            {
                // всё зачёркнуто, кроме ламы
                p.Scribble(28, 50, 22, 30, Black, 40);
                p.Scribble(90, 70, 18, 40, Black, 30);
            }
            p.Grain(0.04f);
            return p.Bake("Drawing" + stage);
        });

        /// <summary>Открытка. Лицевая сторона одна и та же, меняется подпись внутри (её даёт MemoryObject).</summary>
        public static Texture2D Card(int stage) => Cached("card" + stage, () =>
        {
            var p = new Px(51 + stage);
            p.Fill(H(0xFFE3EE));
            for (int i = 0; i < 40; i++) p.Disc(p.R * 128, p.R * 128, 1.5f, Fringe[i % 6], 0.7f);
            p.Text("С ДНЁМ", 28, 110, H(0xD6336C), 2);
            p.Text("РОЖДЕНИЯ!", 12, 90, H(0xD6336C), 2);
            Llama(p, 64, 34, 1.3f, stage >= 2);
            if (stage >= 4) p.Ellipse(70, 22, 10, 5, H(0x6E1F22), 0.5f);
            p.Grain(0.05f);
            return p.Bake("Card" + stage);
        });

        public static string CardLine(int stage) => stage switch
        {
            <= 1 => "«С днём рождения, солнышко! Будь умницей». Почерк мамы.",
            2 => "«Будь умницей. Не зли его сегодня».",
            3 => "«Прости. Это было в последний раз».",
            4 => "«Прости». Последнее слово обведено много раз.",
            _ => "Внутри пусто. Только вмятины от ручки.",
        };

        /// <summary>Что лежит в подарке у торта.</summary>
        public static Texture2D Gift(int stage) => Cached("gift" + stage, () =>
        {
            var p = new Px(71 + stage);
            p.Fill(H(0x7A2E4A));
            p.Grain(0.06f);
            if (stage <= 1)
            {
                // праздничный колпак
                for (int y = 30; y < 100; y++) { int w = (100 - y) / 3; p.Rect(64 - w, y, 64 + w, y, ((y / 8) & 1) == 0 ? Pink : Yellow); }
                p.Disc(64, 102, 6, Purple);
            }
            else if (stage <= 3)
            {
                // обрывки бахромы, будто их срезали
                for (int i = 0; i < 26; i++)
                {
                    float x = 20 + p.R * 88, y = 24 + p.R * 80, a = p.R * 3.14f;
                    p.Crayon(x, y, x + Mathf.Cos(a) * 10, y + Mathf.Sin(a) * 10, Fringe[i % 6], 1.6f, 1f);
                }
            }
            else if (stage <= 4)
            {
                // пластырь
                p.Rect(24, 54, 104, 74, H(0xE8B795)); p.Rect(52, 56, 76, 72, H(0xF4E9DD)); p.Ellipse(64, 64, 6, 4, H(0x6E1F22), 0.7f);
            }
            else
            {
                // молочный зуб на вате
                p.Ellipse(64, 50, 40, 18, H(0xF4F1EA)); p.Ellipse(64, 66, 12, 11, H(0xEFE6CF)); p.Rect(56, 48, 60, 58, H(0xD9C3A0)); p.Rect(68, 48, 72, 58, H(0xD9C3A0));
                p.Disc(60, 50, 1.5f, H(0x6E1F22));
            }
            return p.Bake("Gift" + stage);
        });

        /// <summary>Этикетка на крышке обувной коробки (финал): детским почерком.</summary>
        public static Texture2D BoxLabel() => Cached("label", () =>
        {
            var p = new Px(99);
            p.Fill(H(0xF3EEDF));
            p.Text("МОЙ", 6, 100, H(0x2B5FA8), 3);
            p.Text("ДЕНЬ", 6, 72, H(0x2B5FA8), 3);
            p.Text("РОЖДЕНИЯ", 6, 44, H(0x2B5FA8), 2);
            p.Crayon(6, 14, 120, 18, Pink, 1.5f);
            p.Grain(0.05f);
            return p.Bake("BoxLabel");
        });

        /// <summary>Иконки для HUD-слотов (32×32 вписаны в 128, тот же стиль).</summary>
        public static Texture2D Icon(string kind) => Cached("icon_" + kind, () =>
        {
            var p = new Px(5);
            p.Fill(new Color(0, 0, 0, 0));
            switch (kind)
            {
                case "candy":
                    p.Ellipse(64, 64, 26, 22, Pink); p.Ellipse(58, 70, 8, 6, H(0xFFB7DC));
                    for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 18; i++) p.Rect(64 + s * (26 + i), 64 - i / 2 - 4, 64 + s * (26 + i), 64 + i / 2 + 4, Pink);
                    break;
                case "tooth":
                    p.Ellipse(64, 74, 26, 22, H(0xEFE6CF)); p.Rect(44, 30, 56, 70, H(0xD9C3A0)); p.Rect(72, 30, 84, 70, H(0xD9C3A0)); p.Disc(52, 34, 4, H(0x6E1F22));
                    break;
                case "photo": p.Rect(30, 26, 98, 102, H(0xEFEAE0)); p.Rect(36, 46, 92, 96, H(0x8CC07A)); p.Rect(36, 70, 92, 96, H(0xB8D6E6)); break;
                case "drawing": p.Rect(24, 34, 104, 94, H(0xFBF8F1)); p.Crayon(40, 44, 90, 84, Purple, 2f); p.Crayon(40, 84, 90, 44, Green, 2f); break;
                case "card": p.Rect(32, 30, 96, 98, H(0xFFE3EE)); for (int i = 0; i < 6; i++) p.Rect(44, 44 + i * 5, 84, 47 + i * 5, Fringe[i]); break;
                case "gift": p.Rect(34, 34, 94, 84, Pink); p.Rect(60, 34, 68, 96, Yellow); p.Rect(28, 80, 100, 92, H(0xFF7FB8)); break;
                case "box": p.Rect(30, 40, 98, 88, H(0xF7B6C8)); p.Rect(30, 84, 98, 92, H(0xE2B65A)); p.Rect(60, 92, 66, 104, H(0xE2B65A)); break;
            }
            return p.Bake("Icon_" + kind);
        });
    }
}
