using System.Drawing.Drawing2D;
using CatFeeder.Core.Models;

namespace CatFeeder.WinForms.Visualization;

internal static class ScenePainter
{
    internal const float Width = 760;
    internal const float Height = 320;
    internal const float LoginWidth = 500;
    internal const float LoginHeight = 450;
    private static readonly Color Ink = LapkaTheme.Text;
    private static readonly Color Muted = LapkaTheme.Muted;
    private static readonly Color Teal = LapkaTheme.Accent;
    private static readonly Color Deep = LapkaTheme.AccentDark;
    private static readonly Color Mint = LapkaTheme.AccentLight;
    private static readonly Color Orange = LapkaTheme.Honey;
    private static readonly Color Fur = C(0xE6A35F);
    private static readonly Color Stripe = C(0xA85F35);
    private static readonly Color Cream = C(0xFFE5BD);
    private static readonly Color White = LapkaTheme.Surface;
    private static Color C(int rgb) => Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

    internal static void DrawStatic(Graphics g, SceneState state, bool compact, ScenePresentation presentation)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        if (presentation == ScenePresentation.Login)
        {
            DrawRoom(g);
            return;
        }
        if (presentation == ScenePresentation.Standard)
        {
            using var card = Round(1, 1, 758, 318, 20);
            Fill(g, card, LapkaTheme.Background, LapkaTheme.Border, 1);
        }
        if (presentation == ScenePresentation.Hero) DrawKitchen(g);
        DrawRug(g);

        if (!compact)
        {
            string status = !state.HasFeeder ? "Нет кормушки" : state.Paused ? "Пауза"
                : state.Dispensing ? "Подача корма" : state.BowlGrams > 0 ? "Кот ест" : "Ожидание";
            var signal = !state.HasFeeder || state.Paused ? Muted : state.Dispensing ? Orange : Teal;
            using (var badge = Round(20, 15, 151, 26, 13))
                Fill(g, badge, White, LapkaTheme.Border, 1);
            Ellipse(g, signal, 30, 24, 8, 8);
            Label(g, status, 45, 20, 117, 18, 11, Ink, FontStyle.Bold);
        }
        if (!state.HasFeeder)
        {
            if (!compact) Label(g, "Выберите кормушку для просмотра", 190, 130, 380, 40, 17, Muted, FontStyle.Regular, true);
            return;
        }

        SoftSpot(g, 78, 258, 284, 28, Color.FromArgb(75, 67, 55, 37));
        SoftSpot(g, 323, 260, 149, 23, Color.FromArgb(85, 67, 55, 37));
        DrawFeeder(g, state, compact);
        DrawBowl(g, state.BowlGrams);
    }

    internal static void DrawMotion(Graphics g, SceneState state, double ambient, double mechanism,
        double approach, double attention, double walkingTime, ScenePresentation presentation)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        if (presentation == ScenePresentation.Login)
        {
            var pose = g.Save();
            g.TranslateTransform(-675, -5);
            g.ScaleTransform(1.55f, 1.55f);
            DrawCat(g, ambient, 0, 0, 0);
            g.Restore(pose);
            return;
        }
        if (!state.HasFeeder) return;
        DrawMechanism(g, state.Type, mechanism);
        if (state.Dispensing) DrawStream(g, mechanism);
        float progress = (float)(approach * approach * (3 - 2 * approach));
        float stride = approach > 0 && approach < 1 ? (float)Math.Sin(walkingTime * 12) : 0;
        var transform = g.Save();
        g.TranslateTransform(-7 - 58 * progress, 0);
        g.TranslateTransform(451, 270);
        g.ScaleTransform(1.12f, 1.27f);
        g.TranslateTransform(-451, -270);
        SoftSpot(g, 485, 260, 248, 22, Color.FromArgb(75, 67, 55, 37));
        SoftSpot(g, 536, 264, 42, 12, Color.FromArgb(68, 67, 55, 37));
        SoftSpot(g, 628, 263, 49, 13, Color.FromArgb(68, 67, 55, 37));
        float rest = progress == 0 && attention <= 0
            ? (float)Math.Pow(Math.Max(0, Math.Sin(ambient * .34 - 1.9)), 6) : 0;
        DrawCat(g, ambient, progress, stride, attention, rest);
        g.Restore(transform);
    }

    private static void DrawRug(Graphics g)
    {
        // A woven oval gives the equipment and the animal a common ground plane.
        using var rug = new GraphicsPath();
        rug.AddEllipse(83, 242, 664, 56);
        Gradient(g, rug, C(0xEFE0C8), C(0xDCC9AB), C(0xCDB99B), 1.1f);
        using var edge = new Pen(Color.FromArgb(125, 169, 145, 110), 0.8f);
        g.DrawEllipse(edge, 91, 246, 648, 47);
        g.DrawEllipse(edge, 98, 249, 634, 40);
        var clip = g.Save();
        g.SetClip(rug, CombineMode.Intersect);
        using var threads = new GraphicsPath();
        var random = new Random(135);
        for (int i = 0; i < 1800; i++)
        {
            float x = 82 + random.NextSingle() * 666, y = 242 + random.NextSingle() * 56;
            threads.StartFigure();
            threads.AddLine(x, y, x + 1.5f + random.NextSingle() * 3, y + .35f);
        }
        Stroke(g, threads, Color.FromArgb(43, 130, 103, 70), .55f);
        g.Restore(clip);
    }

    private static void DrawKitchen(Graphics g)
    {
        // Pale window light and a small herb pot sit behind the subjects.
        using var arch = new Shape().M(389, 171).L(389, 86).C(389, 22, 609, 22, 609, 86)
            .L(609, 171).Close();
        Fill(g, arch.Path, Color.FromArgb(55, 255, 254, 250), Color.FromArgb(95, 119, 148, 115), 1.4f);
        var clip = g.Save();
        g.SetClip(arch.Path, CombineMode.Intersect);
        Ellipse(g, Color.FromArgb(95, 230, 183, 90), 550, 68, 23, 23);
        using (var hill = new Shape().M(387, 136).C(426, 106, 452, 116, 491, 135)
                   .C(527, 151, 557, 112, 612, 124).L(612, 173).L(387, 173).Close())
            Fill(g, hill.Path, Color.FromArgb(48, 113, 145, 105), Color.Empty, 0);
        using (var hill = new Shape().M(387, 152).C(434, 131, 469, 151, 508, 144)
                   .Q(564, 128, 612, 147).L(612, 173).L(387, 173).Close())
            Fill(g, hill.Path, Color.FromArgb(45, 93, 127, 91), Color.Empty, 0);
        using (var light = new Shape().M(397, 79).L(426, 42).L(466, 36).L(413, 171).L(391, 171).Close())
            Fill(g, light.Path, Color.FromArgb(48, 255, 254, 250), Color.Empty, 0);
        Line(g, Color.FromArgb(85, 119, 148, 115), 1.5f, 498, 40, 498, 169);
        Line(g, Color.FromArgb(75, 119, 148, 115), 1.5f, 390, 106, 609, 106);
        g.Restore(clip);
        Line(g, Color.FromArgb(115, 119, 148, 115), 2, 382, 172, 616, 172);
        using (var shelf = Round(626, 154, 82, 5, 2))
            Fill(g, shelf, Color.FromArgb(105, 149, 126, 87), Color.Empty, 0);
        var plantPose = g.Save();
        g.TranslateTransform(0, -40);
        SoftSpot(g, 632, 188, 78, 13, Color.FromArgb(55, 70, 81, 50));
        for (int i = 0; i < 5; i++)
        {
            float x = 640 + i * 10, y = 140 - (i % 3) * 9;
            using var stem = new Shape().M(668, 177).Q(668, 153, x, y);
            Stroke(g, stem.Path, Color.FromArgb(165, 88, 120, 90), 1.3f);
            using var leaf = new Shape().M(x + 2, y + 5).Q(x - 9, y + 2, x - 8, y - 5)
                .Q(x + 1, y - 3, x + 2, y + 5).Close();
            Fill(g, leaf.Path, Color.FromArgb(155, 112, 145, 105), Color.Empty, 0);
        }
        using var pot = new Shape().M(653, 173).L(656, 192).Q(668, 198, 682, 192).L(685, 173).Close();
        Gradient(g, pot.Path, C(0xE7B58E), C(0xC98968), C(0xB67E60), .8f);
        Ellipse(g, C(0xB67E60), 652, 170, 34, 7);
        g.Restore(plantPose);
    }

    private static void DrawRoom(Graphics g)
    {
        // The portrait uses a tall window and a low, woven floor.
        using var frame = new Shape().M(102, 260).L(102, 132)
            .C(102, -7, 344, -7, 344, 132).L(344, 260).Close();
        Gradient(g, frame.Path, C(0xE8BC88), C(0xCB9C68), C(0xA7784D), 2);
        using var glass = new Shape().M(114, 248).L(114, 132)
            .C(114, 11, 332, 11, 332, 132).L(332, 248).Close();
        Gradient(g, glass.Path, C(0xF9E8CB), C(0xDCE8D3), C(0xAA845C), 1.4f);
        var clip = g.Save();
        g.SetClip(glass.Path, CombineMode.Intersect);
        Ellipse(g, C(0xE6B75A), 249, 66, 39, 39);
        using (var hill = new Shape().M(105, 190).C(150, 135, 192, 154, 222, 179)
                   .C(260, 203, 289, 148, 340, 167).L(340, 260).L(105, 260).Close())
            Fill(g, hill.Path, C(0xB6C9AC), C(0xB6C9AC), 0);
        using (var hill = new Shape().M(105, 216).C(152, 187, 190, 210, 230, 202)
                   .Q(293, 180, 341, 203).L(341, 260).L(105, 260).Close())
            Fill(g, hill.Path, C(0x94AE91), C(0x94AE91), 0);
        using (var glint = new Shape().M(125, 108).L(134, 84).L(148, 80).L(128, 147).Close())
            Fill(g, glint.Path, Color.FromArgb(90, 255, 254, 250), White, 0);
        g.Restore(clip);
        Line(g, C(0xB99063), 4, 223, 40, 223, 251);
        Line(g, C(0xB99063), 4, 113, 143, 333, 143);
        using (var sill = Round(91, 254, 264, 13, 4))
            Gradient(g, sill, C(0xE5B882), C(0xBF8C57), C(0xA7784D), 1.3f);

        using var floor = new Shape().M(7, 342).Q(74, 302, 249, 303)
            .Q(420, 304, 493, 341).L(493, 399)
            .Q(419, 445, 247, 444).Q(72, 443, 7, 399).Close();
        Gradient(g, floor.Path, C(0xEAD3B3), C(0xE0C29C), C(0xD7B990), 1);
        var floorClip = g.Save();
        g.SetClip(floor.Path, CombineMode.Intersect);
        for (int x = -50; x < 560; x += 65)
            Line(g, Color.FromArgb(65, 160, 122, 76), 1, x, 303, x - 28, 445);
        g.Restore(floorClip);
        using (var rug = new GraphicsPath())
        {
            rug.AddEllipse(13, 362, 473, 72);
            Gradient(g, rug, C(0xF2E0C5), C(0xD7BC95), C(0xC2A57C), 1.1f);
            using var line = new Pen(Color.FromArgb(115, 163, 128, 85), .9f);
            g.DrawEllipse(line, 22, 368, 455, 59);
            g.DrawEllipse(line, 29, 373, 441, 49);
        }
        Ellipse(g, Color.FromArgb(42, 67, 55, 37), 25, 400, 433, 24);

        // A terracotta pot and a few paired leaves sit on a shelf beside the window.
        using (var shelf = Round(354, 255, 104, 7, 3))
            Gradient(g, shelf, C(0xE5B882), C(0xBF8C57), C(0xA7784D), 1);
        var plantPose = g.Save();
        g.TranslateTransform(-10, -75);
        Ellipse(g, Color.FromArgb(35, 67, 55, 37), 377, 321, 78, 13);
        for (int i = 0; i < 5; i++)
        {
            float x = 373 + i * 18, y = 201 - (i % 3) * 17;
            using var stem = new Shape().M(412, 288).Q(412, 242, x, y);
            Stroke(g, stem.Path, C(0x58785A), 2.2f);
            for (int j = 0; j < 2; j++)
            {
                float sy = y + 9 + j * 17;
                float sx = x + (412 - x) * j * .23f;
                using var leaf = new Shape().M(sx, sy + 5).Q(sx - 19, sy + 2, sx - 16, sy - 9)
                    .Q(sx - 2, sy - 6, sx, sy + 5).Close();
                Fill(g, leaf.Path, i % 2 == 0 ? C(0x71916F) : C(0x88A27B), C(0x58785A), .8f);
            }
        }
        using (var pot = new Shape().M(384, 280).L(392, 322).Q(411, 330, 433, 322).L(441, 280).Close())
            Gradient(g, pot.Path, LapkaTheme.Warm, C(0xA95436), C(0x935436), 1.4f);
        Ellipse(g, C(0xA95436), 383, 275, 59, 12);
        Line(g, C(0xE9A381), 2, 390, 297, 435, 297);
        g.Restore(plantPose);
    }

    private static void DrawFeeder(Graphics g, SceneState state, bool compact)
    {
        // Rear housing and feet.
        using (var foot = Round(116, 255, 35, 16, 5)) Fill(g, foot, Ink, Ink, 1);
        using (var foot = Round(275, 255, 35, 16, 5)) Fill(g, foot, Ink, Ink, 1);
        using (var housing = new Shape().M(113, 185).Q(113, 173, 130, 172)
                   .L(278, 172).Q(300, 172, 312, 192).L(333, 213)
                   .L(333, 240).L(308, 242).L(301, 260)
                   .Q(299, 264, 288, 264).L(119, 264).Q(105, 263, 105, 251).L(105, 202).Q(105, 190, 113, 185).Close())
        {
            Gradient(g, housing.Path, C(0xFFFEFA), C(0xD9D9C9), Ink, 1.6f);
            var housingClip = g.Save();
            g.SetClip(housing.Path, CombineMode.Intersect);
            SoftSpot(g, 106, 170, 180, 39, Color.FromArgb(150, 255, 254, 250));
            SoftSpot(g, 108, 244, 205, 27, Color.FromArgb(45, 80, 90, 67));
            SurfaceGrain(g, new RectangleF(106, 173, 226, 91), 73, 700);
            g.Restore(housingClip);
        }
        using (var side = new Shape().M(278, 178).Q(296, 177, 308, 195).L(333, 215)
                   .L(333, 239).L(306, 242).L(299, 258).L(280, 259).Close())
            Gradient(g, side.Path, C(0xB9C9B6), C(0x829A82), Deep, 1.2f);
        using (var outlet = Round(315, 215, 27, 24, 5))
            Gradient(g, outlet, C(0x47705B), C(0x193B2D), Ink, 1.4f);
        using (var opening = Round(322, 222, 17, 12, 3))
            Fill(g, opening, C(0x1C3228), C(0x55755E), .7f);
        Line(g, C(0x79B7A9), 2, 320, 219, 337, 219);

        // Transparent hopper with a sloping bed of kibble.
        using var hopper = new Shape().M(105, 65).Q(105, 56, 115, 55).L(268, 55)
            .Q(277, 56, 276, 66).L(269, 135).Q(267, 149, 252, 163)
            .L(242, 178).L(141, 178).L(119, 151).Q(113, 144, 112, 132).Close();
        Gradient(g, hopper.Path, C(0xFFFEFA), C(0xD9E5D2), Muted, 1.5f);
        var save = g.Save();
        g.SetClip(hopper.Path, CombineMode.Intersect);
        SoftSpot(g, 106, 52, 94, 139, Color.FromArgb(120, 255, 254, 250));
        float surface = 175 - (float)state.HopperFraction * 105;
        if (state.HopperFraction > 0)
        {
            using var food = new Shape().M(101, surface + 3).Q(138, surface - 5, 177, surface + 1)
                .Q(223, surface + 7, 282, surface - 2).L(282, 185).L(101, 185).Close();
            Gradient(g, food.Path, C(0xF8C288), C(0xC77D45), C(0xA65F35), 1);
            // Stable positions avoid flicker between frames.
            var random = new Random(41);
            for (int i = 0; i < 145; i++)
            {
                float x = 109 + random.NextSingle() * 165;
                float y = 69 + random.NextSingle() * 110;
                if (y < surface + 5) continue;
                Grain(g, x, y, 2.5f + random.NextSingle() * 1.8f, random.NextSingle() * 160, i % 3);
            }
        }
        using (var sheen = new SolidBrush(Color.FromArgb(100, 255, 255, 255)))
            g.FillPolygon(sheen, new PointF[] { new(117, 61), new(130, 61), new(143, 148), new(135, 140) });
        Line(g, Color.FromArgb(140, 255, 254, 250), 2, 257, 65, 252, 127);
        for (int i = 0; i < 4; i++)
            Line(g, Color.FromArgb(110, 98, 115, 106), 1, 262 - i * .5f, 85 + i * 15, 268 - i * .5f, 85 + i * 15);
        g.Restore(save);
        using (var rim = Round(100, 48, 181, 15, 7))
            Gradient(g, rim, C(0x368E81), Deep, Ink, 1.5f);
        Line(g, Color.FromArgb(140, 255, 255, 255), 1.3f, 113, 52, 267, 52);
        Line(g, Color.FromArgb(100, 24, 60, 41), .8f, 115, 60, 270, 60);

        // Service window shows the mechanism.
        using (var window = Round(132, 188, 138, 50, 9))
            Gradient(g, window, C(0x304B3F), C(0x20352D), Deep, 1.5f);
        Ellipse(g, C(0x829B79), 279, 192, 16, 16);
        Ellipse(g, state.Dispensing ? Orange : Teal, 282, 195, 10, 10);
        Ellipse(g, Color.FromArgb(165, 255, 254, 250), 284, 196, 4, 3);
        Line(g, Color.FromArgb(180, 255, 254, 250), 1.4f, 115, 181, 270, 181);
        Line(g, C(0xB6BCA7), 1, 116, 255, 271, 255);
        for (int i = 0; i < 3; i++)
            Line(g, C(0x657D65), 1.2f, 309 + i * 5, 224, 309 + i * 5, 232);
        if (!compact) Label(g, state.Type == FeederType.Auger ? "ШНЕК" : "ПОРЦИЯ", 136, 242, 105, 16, 9, Muted, FontStyle.Bold);
    }

    private static void DrawMechanism(Graphics g, FeederType type, double time)
    {
        if (type == FeederType.Auger)
        {
            Line(g, C(0x81A69F), 3, 144, 213, 258, 213);
            for (int i = 0; i < 6; i++)
            {
                float x = 148 + i * 18;
                float angle = (float)(time * 7 + i * 0.12);
                float bend = 9 * (float)Math.Cos(angle);
                using var helix = new Shape().M(x - 4, 201).C(x + 13, 204, x + bend, 216, x + 7, 225);
                Stroke(g, helix.Path, C(0xA8DCD0), 3.2f);
            }
        }
        else
        {
            var rotation = g.Save();
            g.TranslateTransform(199, 213);
            g.RotateTransform((float)(time * 110 % 360));
            Ellipse(g, Teal, -17, -17, 34, 34);
            for (int i = 0; i < 4; i++)
            {
                using var spoke = Round(-2, -15, 4, 11, 2);
                Fill(g, spoke, Mint, Mint, 0);
                g.RotateTransform(90);
            }
            Ellipse(g, Orange, -4, -4, 8, 8);
            g.Restore(rotation);
        }
    }

    private static void DrawStream(Graphics g, double time)
    {
        for (int i = 0; i < 10; i++)
        {
            double t = (time * 1.65 + i / 10.0) % 1;
            float x = 336 + (float)t * 54;
            float y = 233 + (float)(22 * t * t);
            Grain(g, x, y, 3.2f, (float)(time * 180 + i * 43), i % 3);
        }
    }

    private static void DrawBowl(Graphics g, double grams)
    {
        using (var bowl = new Shape().M(333, 249).Q(338, 268, 353, 272)
                   .Q(395, 282, 437, 272).Q(451, 267, 459, 249).Close())
        {
            Gradient(g, bowl.Path, C(0x70977D), Deep, Ink, 1.2f);
            var glaze = g.Save();
            g.SetClip(bowl.Path, CombineMode.Intersect);
            SoftSpot(g, 337, 247, 66, 38, Color.FromArgb(105, 229, 237, 223));
            g.Restore(glaze);
        }
        using (var lip = new GraphicsPath())
        {
            lip.AddEllipse(333, 238, 126, 23);
            Fill(g, lip, Mint, Deep, 1.8f);
        }
        Ellipse(g, C(0xA7B99E), 340, 241, 112, 16);
        if (grams > 0)
        {
            int count = (int)Math.Clamp(Math.Ceiling(grams * 1.7), 3, 36);
            var random = new Random(77);
            for (int i = 0; i < count; i++)
            {
                double angle = random.NextDouble() * Math.PI * 2;
                double radius = Math.Sqrt(random.NextDouble());
                float x = 395 + (float)(Math.Cos(angle) * radius * 49);
                float y = 249 + (float)(Math.Sin(angle) * radius * 5);
                Grain(g, x, y, 2.7f, random.NextSingle() * 180, i % 3);
            }
        }
        Line(g, Color.FromArgb(125, 255, 255, 255), 2, 353, 263, 432, 263);
    }

    private static void DrawCat(Graphics g, double time, float eating, float stride, double attention, float rest = 0)
    {
        float breath = (float)Math.Sin(time * 2.2) * 1.4f;
        float nibble = (float)(Math.Sin(time * 7) * 1.8) * eating;
        float alert = (float)Math.Min(1, attention * 3);
        var tailTransform = g.Save();
        g.TranslateTransform(663, 246);
        g.RotateTransform((float)Math.Sin(time * 1.8) * 5);
        g.TranslateTransform(-663, -246);
        using (var tail = new Shape().M(653, 245).C(690, 262, 728, 247, 730, 216)
                   .C(733, 195, 718, 180, 705, 182).C(693, 183, 691, 194, 700, 200)
                   .C(713, 205, 710, 215, 701, 224).C(688, 236, 675, 231, 661, 226).Close())
        {
            Gradient(g, tail.Path, C(0xEDB875), Stripe, C(0x84583A), 1.2f);
            var clip = g.Save();
            g.SetClip(tail.Path, CombineMode.Intersect);
            SoftSpot(g, 684, 180, 53, 46, Color.FromArgb(110, 255, 219, 152));
            for (int i = 0; i < 4; i++)
                Line(g, Stripe, 5, 676 + i * 14, 228 - i * 7, 688 + i * 14, 247 - i * 7);
            FurTexture(g, new RectangleF(655, 181, 78, 80), 12, 155);
            g.Restore(clip);
        }
        g.Restore(tailTransform);

        // Far foreleg and far hind paw sit behind the torso.
        var farFrontPose = LegPose(g, 563, 228, -stride * 9);
        using (var farLeg = new Shape().M(552, 221).Q(552, 239, 539, 254)
                   .Q(533, 259, 538, 265).Q(548, 270, 566, 264).L(582, 237).Close())
            Fill(g, farLeg.Path, C(0xC7854E), Ink, 1.5f);
        g.Restore(farFrontPose);
        var farRearPose = LegPose(g, 642, 230, stride * 8);
        using (var farHind = new Shape().M(625, 229).Q(618, 253, 628, 262)
                   .Q(641, 268, 661, 263).Q(665, 260, 657, 252).L(660, 234).Close())
            Fill(g, farHind.Path, C(0xC7854E), Ink, 1.5f);
        g.Restore(farRearPose);

        using var body = new Shape().M(526, 210 + breath).C(543, 193, 556, 190, 578, 184 + breath)
            .C(607, 174 + breath, 632, 180 + breath, 651, 196)
            .C(674, 211, 682, 237, 669, 252)
            .Q(657, 264, 638, 261).L(583, 258)
            .Q(563, 259, 553, 246).Q(538, 240, 526, 226).Close();
        Gradient(g, body.Path, C(0xF5C987), C(0xD8904D), C(0x84583A), 1.2f);
        var bodyClip = g.Save();
        g.SetClip(body.Path, CombineMode.Intersect);
        SoftSpot(g, 536, 174 + breath, 126, 54, Color.FromArgb(145, 255, 225, 169));
        SoftSpot(g, 546, 238, 140, 39, Color.FromArgb(90, 140, 75, 38));
        // Tapered tabby markings follow the curve of the back.
        for (int i = 0; i < 5; i++)
        {
            float x = 562 + i * 21;
            float y = 179 + Math.Abs(i - 2) * 2;
            using var stripe = new Shape().M(x, y).Q(x + 1, y + 18, x + 12, y + 29)
                .Q(x + 8, y + 17, x + 9, y).Close();
            Fill(g, stripe.Path, Stripe, Stripe, 0);
        }
        FurTexture(g, new RectangleF(528, 176, 150, 86), 312, 420);
        g.Restore(bodyClip);

        // Short, tapered strokes suggest a soft coat along the shoulder and flank.
        using (var furLines = new Shape().M(548, 210).Q(552, 205, 558, 203)
                   .M(550, 216).Q(555, 211, 561, 210)
                   .M(588, 236).Q(594, 239, 599, 239)
                   .M(596, 231).Q(601, 234, 607, 234)
                   .M(649, 204).Q(655, 209, 657, 214))
            Stroke(g, furLines.Path, C(0xD39756), 1.1f);

        // Rounded thigh, folded hock, and the near rear paw.
        var rearPose = LegPose(g, 641, 225, -stride * 8);
        using (var haunch = new Shape().M(625, 218).C(607, 223, 609, 244, 625, 250)
                   .Q(636, 255, 646, 251).Q(638, 256, 634, 259)
                   .Q(629, 265, 638, 268).L(665, 268)
                   .Q(674, 267, 670, 261).Q(667, 257, 660, 255)
                   .C(679, 237, 665, 219, 652, 216))
        {
            Gradient(g, haunch.Path, C(0xF1BB75), C(0xD99A57), C(0x93633F), 1.1f);
            var clip = g.Save();
            g.SetClip(haunch.Path, CombineMode.Intersect);
            SoftSpot(g, 611, 210, 56, 42, Color.FromArgb(110, 255, 218, 151));
            FurTexture(g, new RectangleF(607, 216, 67, 54), 84, 100);
            g.Restore(clip);
        }
        using (var thighMark = new Shape().M(626, 223).Q(639, 227, 649, 238)
                   .Q(637, 234, 624, 229).Close())
            Fill(g, thighMark.Path, Stripe, Stripe, 0);
        g.Restore(rearPose);

        // Near front leg reaches the floor; pale sock and toe divisions.
        var frontPose = LegPose(g, 559, 225, stride * 9);
        using (var leg = new Shape().M(559, 222).Q(572, 227, 571, 242)
                   .L(564, 259).Q(573, 260, 573, 266)
                   .Q(570, 271, 553, 270).L(542, 269)
                   .Q(537, 267, 541, 262).L(548, 242).Q(550, 227, 559, 222).Close())
        {
            Gradient(g, leg.Path, Fur, Cream, C(0x93633F), 1.1f);
            var clip = g.Save();
            g.SetClip(leg.Path, CombineMode.Intersect);
            FurTexture(g, new RectangleF(539, 222, 35, 48), 93, 75);
            g.Restore(clip);
        }
        for (int i = 0; i < 2; i++)
        {
            using var toe = new Shape().M(548 + i * 7, 264).Q(546 + i * 7, 267, 549 + i * 7, 269);
            Stroke(g, toe.Path, Stripe, 1);
            using var rearToe = new Shape().M(649 + i * 8, 262).Q(647 + i * 8, 265, 650 + i * 8, 268);
            Stroke(g, rearToe.Path, Stripe, 1);
        }
        g.Restore(frontPose);

        var headTransform = g.Save();
        g.TranslateTransform(-3 * eating - 2 * alert, nibble + 12 * eating - 3 * alert + 4 * rest);
        g.TranslateTransform(527, 213);
        g.RotateTransform(-14 * eating + 5 * alert - 3 * rest + (float)Math.Sin(time * 1.2) * 1.1f);
        g.TranslateTransform(-527, -213);
        // Ears are drawn first so their bases disappear into the skull.
        float earFlick = (float)Math.Pow(Math.Max(0, Math.Sin(time * 0.83)), 24) * 5;
        var earPose = g.Save();
        g.TranslateTransform(486, 195);
        g.RotateTransform(-earFlick - alert * 3);
        g.TranslateTransform(-486, -195);
        using (var ear = new Shape().M(477, 201).Q(470, 184, 469, 161)
                   .Q(483, 166, 495, 183).L(500, 198).Close())
            Gradient(g, ear.Path, Fur, Stripe, Ink, 1.7f);
        using (var inner = new Shape().M(476, 170).Q(478, 183, 484, 191).L(490, 185).Close())
            Fill(g, inner.Path, C(0xD78877), Stripe, 0.8f);
        g.Restore(earPose);
        earPose = g.Save();
        g.TranslateTransform(516, 195);
        g.RotateTransform(earFlick + alert * 3);
        g.TranslateTransform(-516, -195);
        using (var ear = new Shape().M(503, 191).Q(510, 171, 523, 158)
                   .Q(529, 172, 528, 196).L(520, 208).Close())
            Gradient(g, ear.Path, Fur, Stripe, Ink, 1.7f);
        using (var inner = new Shape().M(511, 190).Q(515, 177, 522, 168)
                   .Q(525, 182, 522, 195).Close())
            Fill(g, inner.Path, C(0xD78877), Stripe, 0.8f);
        g.Restore(earPose);

        using var head = new Shape().M(478, 190).C(489, 181, 509, 183, 522, 193)
            .C(536, 201, 541, 215, 532, 229)
            .Q(523, 244, 504, 247).Q(491, 250, 481, 240)
            .Q(470, 241, 463, 233).Q(458, 229, 463, 222)
            .Q(469, 217, 468, 208).Q(468, 198, 478, 190).Close();
        Gradient(g, head.Path, C(0xF7CE91), C(0xDF9B58), C(0x84583A), 1.2f);
        var faceClip = g.Save();
        g.SetClip(head.Path, CombineMode.Intersect);
        SoftSpot(g, 468, 184, 60, 43, Color.FromArgb(140, 255, 226, 171));
        SoftSpot(g, 488, 231, 51, 24, Color.FromArgb(65, 155, 87, 43));
        FurTexture(g, new RectangleF(465, 186, 72, 62), 98, 155);
        g.Restore(faceClip);
        using (var cheek = new Shape().M(464, 224).Q(474, 220, 485, 225)
                   .Q(502, 224, 506, 234).Q(501, 246, 486, 241)
                   .Q(471, 242, 464, 233).Close())
            Fill(g, cheek.Path, Cream, Cream, 0);
        using (var marking = new Shape().M(481, 190).Q(481, 201, 486, 206)
                   .Q(485, 196, 489, 187).Close())
            Fill(g, marking.Path, Stripe, Stripe, 0);
        using (var marking = new Shape().M(495, 185).Q(491, 198, 493, 203)
                   .Q(497, 193, 503, 186).Close())
            Fill(g, marking.Path, Stripe, Stripe, 0);
        using (var marking = new Shape().M(522, 210).Q(514, 211, 509, 217)
                   .Q(518, 216, 529, 216).Close())
            Fill(g, marking.Path, Stripe, Stripe, 0);

        // Almond eye with iris, vertical pupil and catchlight.
        double blinkCycle = time % 4.9;
        float blink = blinkCycle > 4.67 ? (float)Math.Sin((blinkCycle - 4.67) / .23 * Math.PI) : 0;
        var eyePose = g.Save();
        g.TranslateTransform(0, 211);
        g.ScaleTransform(1, Math.Max(.07f, (1 - blink) * (1 - .87f * rest)));
        g.TranslateTransform(0, -211);
        using (var eye = new Shape().M(472, 209).Q(481, 201, 492, 209)
                   .Q(485, 219, 475, 215).Close())
            Gradient(g, eye.Path, C(0xD6DBA3), C(0x86A66F), C(0x5C603C), 1.15f);
        Ellipse(g, Ink, 480, 205, 3.2f, 10);
        Ellipse(g, White, 482, 206, 2.5f, 2.5f);
        g.Restore(eyePose);
        using (var nose = new Shape().M(460, 224).Q(466, 221, 471, 225)
                   .L(465, 230).Close())
            Fill(g, nose.Path, C(0xA65F59), Ink, 1);
        using (var mouth = new Shape().M(465, 230).Q(467, 236, 475, 235))
            Stroke(g, mouth.Path, Ink, 1.1f);
        using (var whisker = new Shape().M(478, 230).Q(462, 225, 451, 225)
                   .M(480, 233).Q(465, 232, 451, 237)
                   .M(480, 235).Q(469, 240, 458, 245))
            Stroke(g, whisker.Path, Muted, 0.95f);
        Ellipse(g, Stripe, 480, 227, 1.4f, 1.4f);
        Ellipse(g, Stripe, 484, 231, 1.5f, 1.5f);
        Ellipse(g, Color.FromArgb(155, 151, 94, 55), 488, 227, 1.5f, 1.5f);
        using (var whisker = new Shape().M(487, 230).Q(500, 224, 510, 225)
                   .M(488, 233).Q(502, 230, 513, 232)
                   .M(487, 236).Q(500, 236, 509, 241))
            Stroke(g, whisker.Path, Color.FromArgb(125, 103, 78, 51), .65f);
        g.Restore(headTransform);
    }

    private static void SoftSpot(Graphics g, float x, float y, float width, float height, Color color)
    {
        using var shape = new GraphicsPath();
        shape.AddEllipse(x, y, width, height);
        using var brush = new PathGradientBrush(shape)
        {
            CenterPoint = new PointF(x + width / 2, y + height / 2),
            CenterColor = color,
            SurroundColors = new[] { Color.FromArgb(0, color.R, color.G, color.B) }
        };
        g.FillPath(brush, shape);
    }

    private static void FurTexture(Graphics g, RectangleF area, int seed, int count)
    {
        var random = new Random(seed);
        using var light = new GraphicsPath();
        using var dark = new GraphicsPath();
        for (int i = 0; i < count; i++)
        {
            float x = area.X + random.NextSingle() * area.Width;
            float y = area.Y + random.NextSingle() * area.Height;
            float length = 1.8f + random.NextSingle() * 3.2f;
            var path = i % 3 == 0 ? dark : light;
            path.StartFigure();
            path.AddBezier(x, y, x + length * .35f, y - .5f, x + length * .7f, y - .3f, x + length, y + .55f);
        }
        Stroke(g, light, Color.FromArgb(62, 255, 225, 175), .55f);
        Stroke(g, dark, Color.FromArgb(35, 122, 67, 36), .55f);
    }

    private static void SurfaceGrain(Graphics g, RectangleF area, int seed, int count)
    {
        var random = new Random(seed);
        using var grain = new GraphicsPath();
        for (int i = 0; i < count; i++)
        {
            float x = area.X + random.NextSingle() * area.Width;
            float y = area.Y + random.NextSingle() * area.Height;
            grain.StartFigure();
            grain.AddLine(x, y, x + .65f, y + .1f);
        }
        Stroke(g, grain, Color.FromArgb(36, 98, 115, 106), .55f);
    }

    private static GraphicsState LegPose(Graphics g, float x, float y, float angle)
    {
        var pose = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angle);
        g.TranslateTransform(-x, -y);
        return pose;
    }

    private static void Grain(Graphics g, float x, float y, float size, float angle, int variant)
    {
        var save = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angle);
        using var brush = new SolidBrush(variant == 0 ? Orange : variant == 1 ? C(0xC77D45) : C(0xE2A065));
        using var pen = new Pen(C(0x9E633B), 0.65f);
        g.FillEllipse(brush, -size, -size * 0.65f, size * 2, size * 1.3f);
        g.DrawEllipse(pen, -size, -size * 0.65f, size * 2, size * 1.3f);
        g.Restore(save);
    }

    private static void Label(Graphics g, string value, float x, float y, float width, float height,
        float size, Color color, FontStyle style, bool centered = false)
    {
        using var font = new Font("Segoe UI", size, style, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        using var format = new StringFormat { Alignment = centered ? StringAlignment.Center : StringAlignment.Near, LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(value, font, brush, new RectangleF(x, y, width, height), format);
    }

    private static void Ellipse(Graphics g, Color color, float x, float y, float w, float h)
    {
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, x, y, w, h);
    }

    private static void Line(Graphics g, Color color, float width, float x1, float y1, float x2, float y2)
    {
        using var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(pen, x1, y1, x2, y2);
    }

    private static void Fill(Graphics g, GraphicsPath path, Color fill, Color outline, float width)
    {
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (width > 0) Stroke(g, path, outline, width);
    }

    private static void Stroke(Graphics g, GraphicsPath path, Color color, float width)
    {
        using var pen = new Pen(color, width) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawPath(pen, path);
    }

    private static void Gradient(Graphics g, GraphicsPath path, Color top, Color bottom, Color outline, float width)
    {
        var bounds = path.GetBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        using var brush = new LinearGradientBrush(bounds, top, bottom, 90);
        g.FillPath(brush, path);
        if (width > 0) Stroke(g, path, outline, width);
    }

    internal static GraphicsPath Round(float x, float y, float w, float h, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(w, h));
        var p = new GraphicsPath();
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    private sealed class Shape : IDisposable
    {
        internal GraphicsPath Path { get; } = new();
        private PointF _point;
        internal Shape M(float x, float y) { Path.StartFigure(); _point = new(x, y); return this; }
        internal Shape L(float x, float y)
        {
            var end = new PointF(x, y);
            Path.AddLine(_point, end);
            _point = end;
            return this;
        }
        internal Shape C(float x1, float y1, float x2, float y2, float x, float y)
        {
            var end = new PointF(x, y);
            Path.AddBezier(_point, new PointF(x1, y1), new PointF(x2, y2), end);
            _point = end;
            return this;
        }
        internal Shape Q(float cx, float cy, float x, float y)
        {
            return C(_point.X + (cx - _point.X) * 2 / 3, _point.Y + (cy - _point.Y) * 2 / 3,
                x + (cx - x) * 2 / 3, y + (cy - y) * 2 / 3, x, y);
        }
        internal Shape Close() { Path.CloseFigure(); return this; }
        public void Dispose() => Path.Dispose();
    }
}
