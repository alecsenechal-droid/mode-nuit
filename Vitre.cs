using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModeNuit
{
    // ------------------------------------------------------------------
    //  Une vitre par ecran : chacune montre son morceau de la meme scene.
    // ------------------------------------------------------------------
    class Vitre : FrameworkElement
    {
        // Des flocons... de code (3 x 5).
        public static readonly string[] Signes =
        {
            ".xx" + ".x." + "x.." + ".x." + ".xx",   // {
            "xx." + ".x." + "..x" + ".x." + "xx.",   // }
            "..x" + ".x." + "x.." + ".x." + "..x",   // <
            "x.." + ".x." + "..x" + ".x." + "x..",   // >
            ".x." + "x.x" + "x.x" + "x.x" + ".x.",   // 0
            ".x." + "xx." + ".x." + ".x." + "xxx",   // 1
            "..." + "xxx" + "..." + "xxx" + "...",   // =
            "..." + ".x." + "xxx" + ".x." + "...",   // +
            "x.x" + ".x." + "xxx" + ".x." + "x.x",   // *
            ".x." + "..." + "..." + ".x." + "x..",   // ;
            "..x" + "..x" + ".x." + "x.." + "x..",   // /
            "x.." + "x.." + ".x." + "..x" + "..x",   // \ (pluie)
            ".x." + ".x." + ".x." + ".x." + "...",   // | (pluie)
            "x.x" + "x.x" + ".x." + "..." + "...",   // v (oiseau, ailes hautes)
            "..." + "..." + "xxx" + "..." + "..."    // - (oiseau, ailes plates)
        };
        public const int SignesNeige = 11;           // les onze premiers tombent en flocons
        const int Oblique = 10, ObliqueInverse = 11, Droit = 12, AilesHautes = 13, AilesPlates = 14;
        static readonly int[] Virevolte = { 0, 2, 1, 3 };   // { < } > : une feuille qui tourne

        static readonly string[] Chiffres =
        {
            ".###.#...##...##...##...##...#.###.", "..#...##....#....#....#....#...###.", ".###.#...#....#...#...#...#...#####",
            ".###.#...#....#..##.....##...#.###.", "...#...##..#.#.#..#.#####...#....#.", "######....####.....#....##...#.###.",
            ".###.#....#....####.#...##...#.###.", "#####....#...#...#...#....#....#...", ".###.#...##...#.###.#...##...#.###.",
            ".###.#...##...#.####....#....#.###."
        };
        static readonly string[] AmPm = { ".###.....#.#####...#.####", "####.#...#####.#....#....", "##.#.#.#.##.#.##.#.##.#.#" };   // a, p, m

        static readonly Typeface Fin1 = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Light, FontStretches.Normal);
        static readonly Brush[] Gris = Degrade(125, 125, 125), Chaud = Degrade(201, 111, 82), Miel = Degrade(224, 158, 98), Bleu = Degrade(104, 136, 182);
        const int Clartes = 12;
        static BitmapSource[,,,] flocons;   // signe, clarte, taille, couleur (gris ou terre cuite)
        static BitmapSource imageHeure;
        static string heureDessinee;

        readonly Scene scene;
        readonly Int32Rect ecran;
        readonly ContainerVisual racine = new ContainerVisual();
        readonly DrawingVisual aube = new DrawingVisual(), lune = new DrawingVisual(), etoiles = new DrawingVisual(), nuages = new DrawingVisual(),
            avant = new DrawingVisual(), avantJour = new DrawingVisual(), fond = new DrawingVisual(), fondJour = new DrawingVisual(), brume = new DrawingVisual(),
            lueur = new DrawingVisual(), vie = new DrawingVisual(), vol = new DrawingVisual(), chutes = new DrawingVisual(),
            horloge = new DrawingVisual(), aide = new DrawingVisual(), mascotte = new DrawingVisual(), reves = new DrawingVisual();
        Decor montre;
        string heure;
        bool aideVisible, revesVides = true, mascotteIci;
        double opaciteTout = -1;
        bool eteint;

        // Le ciel de l'aube : la grille de points, recalculee rangee par rangee.
        WriteableBitmap imageAube;
        int[] pixelsAube;
        int rangeeAube;

        static Brush[] Degrade(int r, int v, int b)
        {
            var liste = new Brush[33];
            for (int i = 0; i < 33; i++)
            {
                liste[i] = new SolidColorBrush(Color.FromRgb((byte)(r * i / 32), (byte)(v * i / 32), (byte)(b * i / 32)));
                liste[i].Freeze();
            }
            return liste;
        }

        static Brush Teinte(Brush[] degrade, double k) { return degrade[(int)Points.Borne(k * 32, 0, 32)]; }

        static void PreparerFlocons()
        {
            if (flocons != null) return;
            flocons = new BitmapSource[Signes.Length, Clartes, 2, 2];
            for (int s = 0; s < Signes.Length; s++)
                for (int n = 0; n < Clartes; n++)
                    for (int c = 0; c < 2; c++)
                    {
                        int gris = 14 + n * 10, couleur = c == 0 ? gris * 0x010101 : (int)(gris * 1.6) << 16 | (int)(gris * 0.9) << 8 | (int)(gris * 0.66);
                        var px = new int[15];
                        for (int i = 0; i < 15; i++) if (Signes[s][i] == 'x') px[i] = unchecked((int)0xFF000000) | couleur;
                        for (int k = 2; k <= 3; k++)
                        {
                            var gros = new int[15 * k * k];
                            Points.Agrandir(px, 3, 5, k, gros);
                            flocons[s, n, k - 2, c] = Points.Image(gros, 3 * k, 5 * k);
                        }
                    }
            // Nuages (3 formes) et nappes de brouillard, en trame de points.
            for (int f = 0; f < 4; f++)
                for (int jour = 0; jour < 2; jour++)
                {
                    int l = f == 3 ? 150 : 34 + f * 9, h = f == 3 ? 7 : 9 + f;
                    var px = new int[l * 10 * h * 10];
                    for (int j = 0; j < h; j++)
                        for (int i = 0; i < l; i++)
                        {
                            double x = (i + 0.5) / l * 2 - 1, y = (j + 0.5) / h * 2 - 1, v = 0;
                            if (f == 3) v = (1 - x * x) * (1 - y * y) * (0.6 + 0.4 * Math.Sin(i * 0.17) * Math.Sin(j + i * 0.06));
                            else
                                for (int n = 0; n < 5; n++)
                                {
                                    // Quelques bosses rondes posees sur un fond plat ; plus claires en haut.
                                    double ox = (n - 2) * 0.36 + 0.1 * (Decor.Alea(n, f + 70) - 0.5), r = (1 - Math.Abs(n - 2) * 0.24) * (0.8 + 0.35 * Decor.Alea(n, f + 50));
                                    double dx = (x - ox) * l / (h * 1.15), dy = y - 0.75, d = Math.Sqrt(dx * dx + dy * dy) / (r * 1.6);
                                    if (d < 1 && y < 0.8) v = Math.Max(v, 0.25 + 0.75 * Points.Doux((d - 0.35) / 0.6) * Points.Borne(0.75 - y, 0, 1));
                                }
                            if (v < 0.1) continue;
                            double k = f == 3 ? 2 : v;
                            Points.Poser(px, l * 10, h * 10, i * 10, j * 10, 0.6 + (f == 3 ? 3 : 1.9) * v, jour == 0 ? (int)(30 + 16 * k) : (int)(120 + 25 * k), jour == 0 ? (int)(30 + 16 * k) : (int)(84 + 17 * k), jour == 0 ? (int)(30 + 16 * k) : (int)(66 + 12 * k));
                        }
                    trames[f, jour] = Points.Image(px, l * 10, h * 10);
                }
        }
        static readonly BitmapSource[,] trames = new BitmapSource[4, 2];

        public Vitre(Scene s, Int32Rect e)
        {
            scene = s; ecran = e;
            PreparerFlocons();
            RenderOptions.SetBitmapScalingMode(racine, BitmapScalingMode.NearestNeighbor);
            foreach (var v in new[] { aube, etoiles, nuages, lune, avant, avantJour, fond, fondJour, brume, lueur, vie, vol, chutes, horloge, aide, mascotte, reves })
            {
                RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.NearestNeighbor);
                racine.Children.Add(v);
            }
            using (var dc = lune.RenderOpen()) {
                var cadreLune = Cadre(s.Decor.Lune.X, s.Decor.Lune.Y, 180, 180);
                dc.DrawEllipse(Brushes.Black, null, new Point(cadreLune.X + 90, cadreLune.Y + 90), 84, 84);      // les nuages passent derriere
                dc.DrawImage(Decor.ImageLune(s.Meteo.Lune), cadreLune);
            }
            if (s.Matin)
            {
                pixelsAube = new int[e.Width * 10];
                imageAube = new WriteableBitmap(e.Width, e.Height / 10 * 10, 96, 96, PixelFormats.Pbgra32, null);
                using (var dc = aube.RenderOpen()) dc.DrawImage(imageAube, new Rect(e.X, e.Y, imageAube.PixelWidth, imageAube.PixelHeight));
            }
            Montrer();
            ClipToBounds = true;
            AddVisualChild(racine);
        }

        // Un cadre centre, cale sur la grille de points.
        Rect Cadre(double x, double y, int l, int h)
        {
            var o = scene.Terrain.Tout;
            return new Rect(o.X + Math.Round((x - l / 2 - o.X) / 10) * 10, o.Y + Math.Round((y - h / 2 - o.Y) / 10) * 10, l, h);
        }

        // Pose le decor ; apres un changement de meteo, l'ancien reste dessous le temps du fondu.
        void Montrer()
        {
            var cadre = new Rect(ecran.X, ecran.Y, ecran.Width, ecran.Height);
            using (var dc = avant.RenderOpen()) if (scene.Ancien != null) dc.DrawImage(scene.Ancien.Image(ecran, false), cadre);
            using (var dc = avantJour.RenderOpen()) if (scene.Ancien != null && scene.Matin) dc.DrawImage(scene.Ancien.Image(ecran, true), cadre);
            using (var dc = fond.RenderOpen()) dc.DrawImage(scene.Decor.Image(ecran, false), cadre);
            using (var dc = fondJour.RenderOpen()) if (scene.Matin) dc.DrawImage(scene.Decor.Image(ecran, true), cadre);
            montre = scene.Decor;
        }

        protected override int VisualChildrenCount { get { return 1; } }
        protected override Visual GetVisualChild(int index) { return racine; }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, ActualWidth, ActualHeight));
        }

        // La scene est en pixels du bureau ; chaque ecran a son propre zoom Windows (125 %, 100 %...).
        protected override void OnRenderSizeChanged(SizeChangedInfo info)
        {
            base.OnRenderSizeChanged(info);
            double k = ActualWidth / ecran.Width, l = ActualHeight / ecran.Height;
            if (k > 0 && l > 0) racine.Transform = new MatrixTransform(k, 0, 0, l, -ecran.X * k, -ecran.Y * l);
        }

        bool Ici(double x, double y, double marge)
        {
            return x > ecran.X - marge && y > ecran.Y - marge && x < ecran.X + ecran.Width + marge && y < ecran.Y + ecran.Height + marge;
        }

        // Noir complet : on retire tout.
        public void Eteindre()
        {
            if (eteint) return;
            eteint = true;
            racine.Children.Clear();
        }
        static void Opacite(DrawingVisual v, double o)
        {
            o = Math.Round(o, 2);
            if (v.Opacity != o) v.Opacity = o;
        }

        public void Dessiner(bool tout)
        {
            if (eteint) return;
            double t = scene.Temps, jour = scene.Jour, nuages1 = scene.Meteo.Nuages;
            const double Fin = Reglages.DureeSoir;

            double o = scene.Matin ? Points.Doux(Math.Min(t / 3, 0.02 + 0.98 * scene.MinutesMatin / Reglages.MinutesApparition))
                                   : Points.Doux(t / 2.5) * Points.Doux((Fin - 0.5 - t) / 9);
            o = Math.Round(o, 3);
            if (o != opaciteTout) racine.Opacity = opaciteTout = o;

            // Le paysage s'endort avec elle ; le matin, sa version doree prend la place.
            if (montre != scene.Decor) Montrer();
            double sommeil = scene.Matin ? 1 : 1 - 0.62 * Points.Doux((t - Fin * 0.66) / 24), fondu = Points.Doux((t - scene.DebutFondu) / Scene.DureeFondu);
            if (scene.Ancien != null && fondu >= 1) { scene.Ancien = null; }
            if (fondu >= 1 && avant.Drawing != null) { avant.RenderOpen().Close(); avantJour.RenderOpen().Close(); }
            Opacite(fond, sommeil * fondu * (1 - 0.8 * jour)); Opacite(fondJour, jour * fondu);
            Opacite(avant, sommeil * (1 - fondu) * (1 - 0.8 * jour)); Opacite(avantJour, jour * (1 - fondu));
            Opacite(horloge, 1 - (1 - sommeil) * 0.5);
            double etoile = scene.Matin ? 1 - Points.Doux((scene.Hauteur + 13) / 9) : 1;
            Opacite(etoiles, etoile * (1 - 0.92 * Points.Doux(nuages1)) * (1 - scene.Meteo.Brouillard * 0.7));
            Opacite(lune, sommeil * (1 - 0.8 * nuages1) * (1 - 0.6 * scene.Meteo.Brouillard) * (1 - Points.Doux((scene.Hauteur + 8) / 10)));

            if (scene.Matin) DessinerAube(tout);
            if (tout || scene.Image % 5 == 0) DessinerEtoiles(t);
            if (tout || scene.Image % 4 == 0) { DessinerNuages(t); DessinerVie(t); }
            if (tout || scene.Image % 2 == 1)
            {
                using (var dc = lueur.RenderOpen())
                    if (jour < 0.98 && Ici(scene.LueurX + scene.ImageLueur.PixelWidth / 2, scene.LueurY + scene.ImageLueur.PixelHeight / 2, scene.ImageLueur.PixelWidth / 2))
                        dc.DrawImage(scene.ImageLueur, new Rect(scene.LueurX, scene.LueurY, scene.ImageLueur.PixelWidth, scene.ImageLueur.PixelHeight));
                DessinerVol(t);
            }
            DessinerChutes(t);
            DessinerHeure();

            bool aider = !scene.Matin && t < 8 && Ici(scene.HautHorloge.X, scene.HautHorloge.Y, 0);
            if (aider != aideVisible)
            {
                aideVisible = aider;
                using (var dc = aide.RenderOpen())
                    if (aider)
                    {
                        var texte = new FormattedText("★ pour sortir", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Fin1, 20, Gris[20]);
                        dc.DrawText(texte, new Point(Math.Round(scene.HautHorloge.X - texte.Width / 2), scene.HautHorloge.Y + 130));
                    }
            }
            if (aider) aide.Opacity = 1 - Points.Doux((t - 6) / 2);

            // La mascotte : la meme image sur les deux ecrans, chacun en montre sa partie.
            bool ici = Ici(scene.M.X, scene.M.Y, 230);
            if (ici != mascotteIci)
            {
                mascotteIci = ici;
                using (var dc = mascotte.RenderOpen())
                    if (ici) dc.DrawImage(scene.M.Image, new Rect(0, 0, Mascotte.Largeur * Mascotte.Pixel, Mascotte.Hauteur * Mascotte.Pixel));
            }
            if (ici) mascotte.Offset = new Vector(Math.Round(scene.M.X) - Mascotte.CentreX * Mascotte.Pixel, Math.Round(scene.M.Y) - Mascotte.CentreY * Mascotte.Pixel);

            if (scene.Reves.Count > 0 || !revesVides || scene.Vapeur > 0) DessinerReves(t);
        }

        void Grain(DrawingContext dc, double x, double y, double rayon, Brush b)
        {
            if (Ici(x, y, 10)) dc.DrawEllipse(b, null, new Point(x, y), rayon, rayon);
        }

        // Un petit dessin en points sur la grille ; chaque lettre a sa couleur. Le noir detache du decor.
        void Dessin(DrawingContext dc, double x, double y, string[] lignes, Func<char, int, int, Brush> couleur, double rayon)
        {
            double gx = scene.Terrain.Tout.X + Math.Round((x - scene.Terrain.Tout.X) / 10 - lignes[0].Length / 2.0) * 10 + 5;
            double gy = scene.Terrain.Tout.Y + Math.Round((y - scene.Terrain.Tout.Y) / 10 - lignes.Length) * 10 + 5;
            for (int passe = 0; passe < 2; passe++)
                for (int j = 0; j < lignes.Length; j++)
                    for (int i = 0; i < lignes[j].Length; i++)
                    {
                        if (lignes[j][i] == '.' || !Ici(gx + i * 10, gy + j * 10, 16)) continue;
                        if (passe == 0) dc.DrawRectangle(Brushes.Black, null, new Rect(gx + i * 10 - 15, gy + j * 10 - 15, 30, 30));
                        else { var b = couleur(lignes[j][i], i, j); if (b != null) dc.DrawEllipse(b, null, new Point(gx + i * 10, gy + j * 10), rayon, rayon); }
                    }
        }

        // ------------------------- Le ciel -------------------------
        void DessinerAube(bool tout)
        {
            int rangees = imageAube.PixelHeight / 10, combien = tout ? rangees : 2;
            for (; combien > 0; combien--)
            {
                rangeeAube = (rangeeAube + 1) % rangees;
                Array.Clear(pixelsAube, 0, pixelsAube.Length);
                bool vide = !Rangee(rangeeAube);
                if (vide && rangeeAube * 10 > ecran.Height * 0.9 && !tout) continue;
                imageAube.WritePixels(new Int32Rect(0, 0, ecran.Width, 10), pixelsAube, ecran.Width * 4, 0, rangeeAube * 10);
            }
        }

        // La lumiere monte de l'horizon, autour de l'endroit ou le soleil va sortir.
        bool Rangee(int ligne)
        {
            var d = scene.Decor; var o = scene.Terrain.Tout; var s = scene.Soleil;
            double h = scene.Hauteur, n = scene.Meteo.Nuages, force = Points.Doux((h + 15) / 16), jour = Points.Doux((h - 1) / 12);
            if (force <= 0) return false;
            double etendue = 0.13 + 0.62 * Points.Doux((h + 13) / 20), y = ecran.Y + ligne * 10 + 5;
            int j = (ecran.Y - o.Y) / 10 + ligne, i0 = (ecran.X - o.X) / 10;
            double bas = d.Horizon + 60, q = Math.Max(0, (bas - y) / 950);
            var hh = scene.HautHorloge;
            bool pose = false;
            for (int i = 0; i < ecran.Width / 10; i++)
            {
                if (i0 + i >= d.Colonnes || j >= d.Rangees || !d.EstCiel(i0 + i, j)) continue;
                double x = ecran.X + i * 10 + 5, dx = (x - s.X) / 1700;
                double ds = Math.Sqrt((x - s.X) * (x - s.X) + (y - s.Y) * (y - s.Y));
                double r, v, b, rayon;
                if (ds < 74 && n < 0.85)
                {
                    // Le soleil : un rond plein, d'abord rouge puis miel.
                    double k = Points.Doux(h / 14), voile = 1 - 0.28 * n;
                    rayon = 4.4; r = (226 + 10 * k) * voile; v = (118 + 62 * k) * voile; b = (76 + 38 * k) * voile;
                }
                else
                {
                    double lum = force * Math.Exp(-Math.Pow(q / etendue, 1.4)) * Math.Exp(-dx * dx * (1.5 - 0.9 * jour)) * (0.95 - 0.1 * jour);
                    lum += 0.42 * Points.Doux((h + 5) / 6) * Math.Exp(-Math.Max(0, ds - 74) / 170) * (1 - 0.75 * n);
                    lum = Math.Max(lum, (0.36 - 0.1 * n) * jour);
                    // Rien derriere l'heure : elle reste facile a lire.
                    double ex = (x - hh.X) / 330, ey = (y - hh.Y - 49) / 130;
                    lum *= 0.3 + 0.7 * Points.Doux((ex * ex + ey * ey - 0.3) / 1.6);
                    if (lum < 0.012) continue;
                    lum = Math.Min(1, lum);
                    rayon = 0.55 + 3.1 * Math.Pow(lum, 0.8);
                    double seuil = Points.Doux(lum / 0.09);          // les derniers points s'eteignent sans bord visible
                    r = (62 + 150 * lum + 26 * jour) * seuil; v = (32 + 92 * lum + 30 * jour) * seuil; b = (30 + 48 * lum + 24 * jour) * seuil;
                    double gris = (r + v + b) / 3 * 0.9, m = 0.55 * n;      // sous les nuages, une aube plus pale
                    r += (gris * 1.12 - r) * m; v += (gris - v) * m; b += (gris * 0.92 - b) * m;
                }
                Points.Poser(pixelsAube, ecran.Width, 10, i * 10, 0, rayon, (int)r, (int)v, (int)b);
                pose = true;
            }
            return pose;
        }

        void DessinerNuages(double t)
        {
            var m = scene.Meteo; var o = scene.Terrain.Tout;
            double jour = scene.Jour, derive = t * m.SensVent * (2 + m.Vent * 0.18);
            using (var dc = nuages.RenderOpen())
            {
                int n = (int)Math.Round(m.Nuages * 8 * o.Width / 3840.0 + (m.Nuages > 0.15 ? 1 : 0));
                for (int k = 0; k < n; k++)
                {
                    var image = trames[k % 3, 0];
                    double large = o.Width + 900, x = (k * 0.382 % 1) * large + derive * (0.7 + 0.3 * (k % 3));
                    x = o.X - 800 + (x % large + large) % large;
                    double y = scene.Terrain.Principal.Y + 40 + 10 * Math.Round(26 * Decor.Alea(k, 3));
                    Trame(dc, k % 3, Math.Round(x), y, (0.55 + 0.45 * m.Nuages) * (scene.Matin ? 1 : 1 - 0.6 * Points.Doux((t - 80) / 24)), jour * 0.8);
                }
            }
            using (var dc = brume.RenderOpen())
                if (m.Brouillard > 0.05)
                    for (int k = 0; k < 14; k++)
                    {
                        // Les nappes glissent d'une case a la fois : elles restent sur la grille du paysage.
                        double large = o.Width + 1500, x = (k * 0.382 % 1) * large + t * (k % 2 == 0 ? 5 : -4);
                        x = o.X - 1500 + 10 * Math.Round(((x % large + large) % large) / 10);
                        double y = o.Y + 10 * Math.Round((scene.Terrain.Sol(Points.Borne(x + 750, o.X, o.X + o.Width)) - 400 + 26 * k - o.Y) / 10);
                        Trame(dc, 3, x, y, m.Brouillard, jour * 0.7);
                    }
        }

        void Trame(DrawingContext dc, int forme, double x, double y, double opacite, double jour)
        {
            var image = trames[forme, 0];
            var cadre = new Rect(x, y, image.PixelWidth, image.PixelHeight);
            if (cadre.Right < ecran.X || cadre.X > ecran.X + ecran.Width) return;
            dc.PushOpacity(opacite * (1 - jour)); dc.DrawImage(image, cadre); dc.Pop();
            if (jour > 0.02) { dc.PushOpacity(opacite * jour); dc.DrawImage(trames[forme, 1], cadre); dc.Pop(); }
        }

        void DessinerEtoiles(double t)
        {
            const int P = Points.Pas;
            using (var dc = etoiles.RenderOpen())
            {
                if (etoiles.Opacity < 0.02) return;
                foreach (var e in scene.Etoiles)
                {
                    double vie = scene.Matin ? 1 : 1 - Points.Doux((t - e.Fin) / 2.5);
                    if (vie <= 0 || !Ici(e.X, e.Y, 60)) continue;
                    double s = 0.5 + 0.5 * Math.Sin(t * e.Rythme + e.Phase);
                    if (e.Grande)
                    {
                        // Une etoile en croix qui s'ouvre et se referme.
                        double k = Points.Doux(s) * 3.4 * vie;
                        Grain(dc, e.X, e.Y, 2.6, Teinte(Gris, 0.85 * vie));
                        for (int a = 1; a <= 3; a++)
                        {
                            double q = Points.Borne(k - a + 1, 0, 1);
                            if (q < 0.1) break;
                            var b = Teinte(Gris, (0.75 - 0.17 * a) * q);
                            Grain(dc, e.X + a * P, e.Y, 2.2 - 0.4 * a, b); Grain(dc, e.X - a * P, e.Y, 2.2 - 0.4 * a, b);
                            Grain(dc, e.X, e.Y + a * P, 2.2 - 0.4 * a, b); Grain(dc, e.X, e.Y - a * P, 2.2 - 0.4 * a, b);
                        }
                    }
                    else Grain(dc, e.X, e.Y, 1 + 1.3 * e.Force, Teinte(Gris, (0.25 + 0.6 * e.Force) * (0.45 + 0.55 * s) * vie));
                }
            }
        }

        // ------------------------- Les lumieres et l'element du jour -------------------------
        static readonly string[] Citrouille =
        {
            "....t....",
            ".#######.",
            "#########",
            "##o###o##",
            "#########",
            "#o#o#o#o#",
            "##ooooo##",
            ".#######."
        };
        static readonly string[] Oeuf = { ".###.", "#####", "aaaaa", "#####", "bbbbb", ".###." };
        static readonly string[] But = { "#...........#", "#...........#", "#...........#", "#...........#", "#...........#", "#...........#", "#...........#", "#...........#", "#...........#", "#############", "......#......", "......#......", "......#......", "......#......", "......#......" };
        static readonly string[] Hibou = { "#...#", "#####", "#o#o#", "#####", ".###." };
        static readonly string[] Lys =
        {
            ".....#.....",
            "....###....",
            "....###....",
            ".##.###.##.",
            "####.#.####",
            "##.#.#.#.##",
            "...#.#.#...",
            "..#######..",
            "....#.#....",
            "...#.#.#...",
            ".....#....."
        };

        void DessinerVie(double t)
        {
            var d = scene.Decor; var m = scene.Meteo;
            double jour = scene.Jour, soir = scene.Matin ? 1 - 0.55 * jour : 1 - 0.7 * Points.Doux((t - Reglages.DureeSoir * 0.7) / 20);
            double sol = Decor.Chemin(scene.Terrain, d.Special);
            using (var dc = vie.RenderOpen())
            {
                // La lumiere de la cabane vacille a peine.
                double feu = (0.62 + 0.06 * Math.Sin(t * 2.3) + 0.05 * Math.Sin(t * 5.1)) * scene.Fenetre * (m.Feu ? 1 : 0.5);
                if (feu > 0.02) foreach (var p in d.Fenetre) Grain(dc, p.X, p.Y, 3.6, Teinte(Chaud, feu));

                // Quand il fait froid, une fumee en points monte de la cheminee.
                if (m.Feu)
                    for (int k = 0; k < 15; k++)
                    {
                        double vent = m.SensVent * Math.Min(1.1, m.Vent / 32), a = 1 - k / 15.0;
                        double x = d.Cheminee.X + 10 * Math.Round(vent * k + Math.Sin(k * 0.5 - t * 0.8) * k * 0.13);
                        int large = k < 4 ? 0 : k < 10 ? 1 : 2;
                        for (int c = -large; c <= large; c++)
                        {
                            double s = 0.5 + 0.5 * Math.Sin(k * 0.9 - t * 1.5 + c * 1.7);
                            if (jour > 0.4)
                            {
                                if (s * a > 0.12) Grain(dc, x + c * 10, d.Cheminee.Y - k * 10, 4.1, Teinte(Miel, 0.55 + 0.3 * s * a));
                                continue;
                            }
                            Grain(dc, x + c * 10, d.Cheminee.Y - k * 10, 4.8, Brushes.Black);
                            Grain(dc, x + c * 10, d.Cheminee.Y - k * 10, 1.4 + 2.2 * s * a, Teinte(Gris, (0.3 + 0.42 * s) * Math.Sqrt(a) * soir));
                        }
                    }

                // La lanterne a cote du lit.
                if (!scene.Matin)
                {
                    double l = scene.Lanterne, brille = l * (0.8 + 0.05 * Math.Sin(t * 3.1));
                    Dessin(dc, scene.Lampe.X, scene.Lampe.Y, new[] { ".#.", "###", "#o#", "#o#", "###" },
                        delegate(char c, int i, int j) { return c == 'o' ? Teinte(Chaud, brille) : Teinte(Gris, 0.3 + 0.25 * l); }, 3.4);
                }

                if (m.Fete == Fete.Aucune && m.Saison == Saison.Ete && m.Pluie == 0) NuitEte(dc, t, soir);
                switch (m.Fete)
                {
                    case Fete.Noel:
                        for (int i = 0; i < d.Guirlande.Count; i++)
                        {
                            double s = 0.5 + 0.5 * Math.Sin(t * 0.9 + i * 2.4);
                            Grain(dc, d.Guirlande[i].X, d.Guirlande[i].Y, 3.7, i % 3 == 0 ? Teinte(Gris, (0.6 + 0.35 * s) * soir) : Teinte(Chaud, (0.35 + 0.5 * s) * soir));
                        }
                        double e = (0.75 + 0.15 * Math.Sin(t * 0.7)) * soir;
                        Grain(dc, d.Etoile.X, d.Etoile.Y, 4.4, Teinte(Miel, e));
                        foreach (int c in new[] { -1, 1 })
                        {
                            Grain(dc, d.Etoile.X + c * 10, d.Etoile.Y, 2.8, Teinte(Miel, e * 0.7)); Grain(dc, d.Etoile.X, d.Etoile.Y + c * 10, 2.8, Teinte(Miel, e * 0.7));
                            Grain(dc, d.Etoile.X + c * 20, d.Etoile.Y, 1.5, Teinte(Miel, e * 0.5));
                        }
                        break;
                    case Fete.Halloween:
                        double braise = (0.82 + 0.07 * Math.Sin(t * 2.1) + 0.05 * Math.Sin(t * 5.3)) * soir;
                        Dessin(dc, d.Special, sol + 6, Citrouille, delegate(char c, int i, int j)
                        {
                            return c == 'o' ? Teinte(Miel, braise) : c == 't' ? Teinte(Gris, 0.5 * soir) : Teinte(Chaud, (i % 3 == 0 ? 0.3 : 0.42) * soir);
                        }, 3.7);
                        break;
                    case Fete.Paques:
                        for (int k = 0; k < 3; k++)
                        {
                            int n = k; double x = d.Special + (k - 1) * 90;
                            Dessin(dc, x, Decor.Chemin(scene.Terrain, x) + (k == 1 ? 26 : 8), Oeuf, delegate(char c, int i, int j)
                            {
                                bool motif = c == 'a' ? (n != 1 || i % 2 == 0) : c == 'b' ? (n != 0 || i % 2 == 1) : false;
                                return motif ? Teinte(Chaud, 0.75 * soir) : Teinte(Gris, (0.62 + 0.1 * n) * soir);
                            }, 3.7);
                        }
                        break;
                    case Fete.SuperBowl:
                        Dessin(dc, d.Special, sol + 6, But, delegate { return Teinte(Gris, 0.75 * soir); }, 3.6);
                        break;
                    case Fete.SaintJean:
                        // Le feu de joie, et une fleur de lys parmi les etoiles.
                        for (int c = -4; c <= 4; c++)
                        {
                            double haut = (11 - Math.Abs(c) * 2.5) * (0.8 + 0.25 * Math.Sin(t * 2.6 + c * 1.9) + 0.12 * Math.Sin(t * 4.3 + c));
                            for (int k = 0; k < haut; k++)
                                Grain(dc, d.Special + c * 10, sol - 12 - k * 10, 4 - 2 * k / (haut + 1), Teinte(k < haut * 0.45 ? Miel : Chaud, (0.85 - 0.45 * k / haut) * soir));
                            Grain(dc, d.Special + c * 10, sol - 2, 3.6, Teinte(Gris, 0.45 * soir));
                        }
                        for (int k = 0; k < 6; k++)
                        {
                            double a = (t * 0.16 + k * 0.37) % 1;
                            Grain(dc, d.Special + 26 * Math.Sin(k * 2.2 + a * 4), sol - 110 - 170 * a, 2, Teinte(Chaud, 0.8 * (1 - a) * soir));
                        }
                        Dessin1(dc, d.Lune.X - 480, d.Lune.Y - 30, Lys, Teinte(Bleu, (0.7 + 0.08 * Math.Sin(t * 0.8)) * soir * (1 - jour)));
                        break;
                }
            }
        }

        void Dessin1(DrawingContext dc, double x, double y, string[] lignes, Brush b)
        {
            double gx = scene.Terrain.Tout.X + Math.Round((x - scene.Terrain.Tout.X) / 10) * 10 + 5, gy = scene.Terrain.Tout.Y + Math.Round((y - scene.Terrain.Tout.Y) / 10) * 10 + 5;
            for (int j = 0; j < lignes.Length; j++)
                for (int i = 0; i < lignes[j].Length; i++)
                    if (lignes[j][i] == '#') Grain(dc, gx + i * 10, gy + j * 10, 3.1, b);
        }

        // L'ete : des lucioles, et un hibou qui cligne des yeux a la cime d'un arbre.
        void NuitEte(DrawingContext dc, double t, double soir)
        {
            var o = scene.Terrain.Tout;
            double jour = scene.Jour;
            for (int k = 0; k < 30 * o.Width / 3840 && jour < 0.6; k++)
            {
                double x = o.X + Decor.Alea(k, 41) * o.Width + 60 * Math.Sin(t * 0.11 + k) + 24 * Math.Sin(t * 0.37 + k * 2);
                double y = scene.Terrain.Sol(Points.Borne(x, o.X, o.X + o.Width - 1)) - 90 - 190 * Decor.Alea(k, 43) + 22 * Math.Sin(t * 0.29 + k * 1.7);
                double s = Points.Doux(Math.Sin(t * (0.5 + 0.3 * Decor.Alea(k, 47)) + k * 2.6) * 1.4 - 0.2);
                if (s > 0.02) { Grain(dc, x, y, 5.5 * s, Teinte(Miel, 0.16 * s * soir)); Grain(dc, x, y, 2.6, Teinte(Miel, 0.9 * s * soir * (1 - jour))); }
            }
            double c1 = t % 7.3;
            bool ferme = c1 < 0.22 || c1 > 3 && c1 < 3.2 || jour > 0.5;
            Dessin(dc, scene.Decor.Perchoir.X, scene.Decor.Perchoir.Y + 4, Hibou,
                delegate(char c, int i, int j) { return c == 'o' ? (ferme ? null : Teinte(Miel, 0.8 * soir)) : Teinte(Gris, 0.6 * soir); }, 3.6);
        }

        // ------------------------- Ce qui passe dans le ciel -------------------------
        void Signe(DrawingContext dc, int signe, double x, double y, double clarte, int taille, bool chaud)
        {
            int n = (int)Math.Round(clarte);
            if (n >= 1 && Ici(x, y, 20)) dc.DrawImage(flocons[signe, Math.Min(Clartes - 1, n), taille - 2, chaud ? 1 : 0], new Rect(Math.Round(x), Math.Round(y), 3 * taille, 5 * taille));
        }

        bool volVide = true;
        void DessinerVol(double t)
        {
            var m = scene.Meteo; var o = scene.Terrain.Tout;
            bool calme = m.Pluie < 3 && m.ChuteNeige == 0;
            bool oies = calme && m.Fete == Fete.Aucune && (m.Saison == Saison.Automne || m.Saison == Saison.Printemps);
            if (!oies && m.Fete != Fete.Halloween && m.Fete != Fete.NouvelAn && m.Fete != Fete.SuperBowl) { if (!volVide) vol.RenderOpen().Close(); volVide = true; return; }
            volVide = false;
            using (var dc = vol.RenderOpen())
            {
                double cycle = scene.Matin ? t % 240 : t;
                if (oies)
                {
                    // Un voilier d'oies, en v.
                    double a = (cycle - 12) * 62;
                    int sens = m.Saison == Saison.Automne ? -1 : 1;
                    for (int k = -4; k <= 4; k++)
                    {
                        double x = (sens > 0 ? o.X - 40 : o.X + o.Width + 40) + sens * (a - Math.Abs(k) * 34), y = scene.Terrain.Principal.Y + 190 + k * 17 + 14 * Math.Sin(t * 0.2);
                        if (a > 0) Signe(dc, Math.Sin(t * 5 + k * 0.9) > -0.1 ? AilesHautes : AilesPlates, x, y, 6 + 4 * scene.Jour, 3, false);
                    }
                }
                if (m.Fete == Fete.Halloween && scene.Jour < 0.5)
                    for (int k = 0; k < 5; k++)
                    {
                        // Des chauves-souris au-dessus de la citrouille.
                        double x = scene.Decor.Special + 260 * Math.Sin(t * 0.31 + k * 1.3) + 40 * Math.Sin(t * 1.1 + k * 2), y = Decor.Chemin(scene.Terrain, scene.Decor.Special) - 300 - 34 * k + 34 * Math.Sin(t * 0.77 + k * 2.1);
                        Signe(dc, Math.Sin(t * 13 + k * 2) > 0 ? AilesHautes : AilesPlates, x, y, 7, 3, false);
                    }
                if (m.Fete == Fete.SuperBowl) Ballon(dc, t);
                if (m.Fete == Fete.NouvelAn && scene.Jour < 0.9 && (scene.Matin || t < 88)) Feux(dc, t);
            }
        }

        // Un ballon passe entre les poteaux, lentement, de temps en temps.
        void Ballon(DrawingContext dc, double t)
        {
            double a = (scene.Matin ? t % 60 : t % 200) - 1.2;
            if (a < 0 || a > 3.4) return;
            double cote = scene.Decor.Maison > scene.Decor.Special ? 1 : -1, k = a / 3.4;
            double x = scene.Decor.Special + cote * (150 - 330 * k), y = Decor.Chemin(scene.Terrain, scene.Decor.Special) - 40 - 380 * Math.Sin(Math.PI * (0.08 + 0.72 * k));
            double vu = Points.Doux(a / 0.4) * (1 - Points.Doux((a - 2.7) / 0.7)), angle = -cote * (0.7 - 1.7 * k);
            string[] forme = { "..###..", ".##o##.", "##ooo##", ".##o##.", "..###.." };
            for (int j = 0; j < 5; j++)
                for (int i = 0; i < 7; i++)
                    if (forme[j][i] != '.')
                    {
                        double px = (i - 3) * 7, py = (j - 2) * 7;
                        Grain(dc, x + px * Math.Cos(angle) - py * Math.Sin(angle), y + px * Math.Sin(angle) + py * Math.Cos(angle), 3.4, forme[j][i] == 'o' ? Teinte(Gris, 0.9 * vu) : Teinte(Chaud, 0.75 * vu));
                    }
        }

        // Des feux d'artifice tres doux, un a la fois, en petits signes.
        void Feux(DrawingContext dc, double t)
        {
            var o = scene.Terrain;
            for (int n = Math.Max(0, (int)(t / 5) - 1); n <= (int)(t / 5); n++)
            {
                double a = t - n * 5 - 0.5;
                if (a < 0 || a > 8) continue;
                var e = n % 2 == 0 || o.Autre == o.Principal ? o.Principal : o.Autre;
                double cote = Decor.Alea(n, 7), x = e.X + e.Width * (n % 2 == 0 ? (n % 4 == 0 ? 0.16 + 0.1 * cote : 0.8 + 0.1 * cote) : 0.2 + 0.4 * cote), y = e.Y + e.Height * (0.2 + 0.16 * Decor.Alea(n, 9));
                if (a < 1.4)
                {
                    double m = a / 1.4;
                    for (int k = 0; k < 4; k++) Grain(dc, x, y + (1 - m) * (1.2 - 0.2 * m) * 420 + k * 12, 2.2 - 0.4 * k, Teinte(Gris, (0.5 - 0.1 * k) * Points.Doux(a / 0.4)));
                    continue;
                }
                double b = a - 1.4, ouvre = 1 - Math.Exp(-b * 1.3), vie = Points.Doux(b / 0.7) * (1 - Points.Doux((b - 1.6) / 3));
                for (int anneau = 1; anneau <= 3; anneau++)
                    for (int k = 0; k < 6 * anneau; k++)
                    {
                        double angle = k * Math.PI * 2 / (6 * anneau) + anneau * 0.3 + n, r = 52 * anneau * ouvre;
                        double fx = x + r * Math.Cos(angle), fy = y + r * Math.Sin(angle) + 9 * b * b;
                        double s = vie * (0.75 + 0.25 * Math.Sin(b * 6 + k * 2.3));
                        if (anneau == 3 && k % 3 == 0) Signe(dc, k % 2 == 0 ? 8 : 7, fx - 4, fy - 7, 8 * s, 3, n % 3 != 1);
                        else Grain(dc, fx, fy, 3.1 - 0.4 * anneau, Teinte(n % 3 == 1 ? Gris : anneau == 1 ? Miel : Chaud, 0.72 * s));
                    }
            }
        }

        void DessinerChutes(double t)
        {
            using (var dc = chutes.RenderOpen())
                foreach (var f in scene.Chutes)
                {
                    double x = f.X + f.Ampleur * Math.Sin(t * (f.Genre == Genre.Feuille ? 0.9 : 0.5) + f.Phase), y = f.Y;
                    if (!Ici(x, y, 20) || (Math.Abs(x - scene.HautHorloge.X) < 215 && Math.Abs(y - scene.HautHorloge.Y - 49) < 70)) continue;   // jamais devant l'heure
                    // Apparait en haut, disparait en touchant le sol.
                    double vieHaut = Math.Min(1, (y - scene.Terrain.Tout.Y) / 120), reste = scene.Terrain.Sol(x) - f.Sol - y;
                    double vie = vieHaut * Points.Borne(reste / (f.Genre == Genre.Neige ? 120 : 40), 0, 1);
                    double clarte = (f.Niveau + 2.4) * vie * (1 + 1.3 * scene.Jour);
                    int signe = f.Signe, taille = f.Niveau == 2 ? 3 : 2;
                    if (f.Genre == Genre.Pluie) { signe = scene.Meteo.Vent < 9 ? Droit : scene.Meteo.SensVent > 0 ? ObliqueInverse : Oblique; clarte *= 1.15; }
                    if (f.Genre == Genre.Feuille) { signe = Virevolte[(int)(t * 1.3 + f.Phase * 3) % 4]; clarte = clarte * 1.25 + 1; taille = f.Niveau == 0 ? 2 : 3; }
                    if (f.Genre == Genre.Neige) signe = f.Signe % SignesNeige;
                    Signe(dc, signe, x, y, clarte, taille, f.Chaud);
                }
        }

        // Une seule horloge, sur l'ecran principal ; redessinee une fois par minute.
        void DessinerHeure()
        {
            string h = scene.Heure.ToString("h:mmtt", CultureInfo.InvariantCulture).ToLowerInvariant();
            if (h == heure) return;
            heure = h;
            const int P = 14, Petit = 7, Hauteur = 7 * P;
            if (h != heureDessinee)
            {
                heureDessinee = h;
                int large = 0;
                foreach (char c in h) large += c == ':' ? 3 * P : char.IsDigit(c) ? (c == '1' ? 4 : 6) * P : 6 * Petit;
                var px = new int[large * Hauteur];
                int x = 0;
                foreach (char c in h)
                {
                    if (c == ':')
                    {
                        Points.Rond(px, large, Hauteur, x + 1 * P, 2.5 * P, 5.4, 112);
                        Points.Rond(px, large, Hauteur, x + 1 * P, 4.5 * P, 5.4, 112);
                        x += 3 * P;
                        continue;
                    }
                    bool chiffre = char.IsDigit(c);
                    string m = chiffre ? Chiffres[c - '0'] : AmPm[c == 'a' ? 0 : c == 'p' ? 1 : 2];
                    int pas = chiffre ? P : Petit, haut = chiffre ? 0 : Hauteur - 5 * Petit - 3;
                    if (c == '1') x -= P;                       // le 1 est plus etroit
                    for (int i = 0; i < m.Length; i++)
                        if (m[i] == '#') Points.Rond(px, large, Hauteur, x + (i % 5 + 0.5) * pas, haut + (i / 5 + 0.5) * pas, chiffre ? 5.4 : 2.5, chiffre ? 112 : 84);
                    x += (c == '1' ? 5 : 6) * pas;
                }
                imageHeure = Points.Image(px, large, Hauteur);
            }
            using (var dc = horloge.RenderOpen())
                if (Ici(scene.HautHorloge.X, scene.HautHorloge.Y, 0))
                    dc.DrawImage(imageHeure, new Rect(Math.Round(scene.HautHorloge.X - imageHeure.PixelWidth / 2.0), scene.HautHorloge.Y, imageHeure.PixelWidth, Hauteur));
        }

        // Les z : petits pixels qui montent en ondulant.
        void DessinerReves(double t)
        {
            revesVides = true;
            using (var dc = reves.RenderOpen())
            {
                // La vapeur du cafe.
                if (scene.Vapeur > 0.1)
                {
                    revesVides = false;
                    for (int k = 0; k < 4; k++)
                    {
                        double a = (t * 0.42 + k * 0.25) % 1;
                        Signe(dc, 14, scene.M.TasseX - 5 + 7 * Math.Sin(a * 6 + k), scene.M.TasseY - 14 - 46 * a, 10 * Math.Sin(a * Math.PI) * scene.Vapeur, 3, false);
                    }
                }
                foreach (var r in scene.Reves)
                {
                    double a = t - r.Naissance;
                    if (a > 5.5 || !Ici(r.X, r.Y, 150)) continue;
                    revesVides = false;
                    int n = 4 + r.Taille, p = 4;                         // z de 4, 5 ou 6 pixels
                    double x = Math.Round(r.X + a * 9 + 9 * Math.Sin(a * 1.4)), y = Math.Round(r.Y - a * 21);
                    var b = Teinte(Chaud, 0.72 * Points.Doux(a / 0.6) * (1 - Points.Doux((a - 3) / 2.4)));
                    dc.DrawRectangle(b, null, new Rect(x, y, n * p, p));
                    dc.DrawRectangle(b, null, new Rect(x, y + (n - 1) * p, n * p, p));
                    for (int i = 1; i < n - 1; i++) dc.DrawRectangle(b, null, new Rect(x + (n - 1 - i) * p, y + i * p, p, p));
                }
            }
        }
    }
}
