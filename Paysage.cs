using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModeNuit
{
    // ------------------------------------------------------------------
    //  Le decor immobile : montagnes, arbres, sol, cabane. Dessine une seule fois par meteo.
    //  Les formes ne changent jamais ; la saison et la meteo n'y posent que de la neige ou des feuilles.
    // ------------------------------------------------------------------
    class Decor
    {
        struct Case { public float Rayon; public byte Gris, Chaud; }      // Chaud : 0 gris, 255 terre cuite

        static readonly string[] Cabane =
        {
            "..........#..",
            "....###...#..",
            "..#######.#..",
            ".###########.",
            "#############",
            "..#.......#..",
            "..#.o.o...#..",
            "..#.o.o.#.#..",
            "..#.....#.#.."
        };

        readonly Terrain terrain;
        readonly Meteo meteo;
        readonly Case[] cases;
        readonly bool[] ciel;                                      // cases ou l'on voit le ciel
        public readonly int Colonnes, Rangees;
        public readonly List<Point> Fenetre = new List<Point>();   // les carreaux de la cabane
        public readonly List<Point> Ciel = new List<Point>();      // cases libres pour les etoiles
        public readonly List<Point> Guirlande = new List<Point>(); // lumieres du sapin de Noel
        public Point Etoile;                                       // au sommet du sapin de Noel
        public readonly Point Cheminee, Lune;
        public Point Perchoir;                                     // la cime ou dort le hibou
        public const double RayonLune = 78;

        // Les endroits du petit monde (x, en pixels du bureau).
        public readonly double Maison;                             // ou elle dort, a cote de la cabane
        public readonly double Special;                            // l'element de la fete
        public readonly double Aube, Horizon;                      // ou le soleil se leve

        static double Bruit(double x, int graine)
        {
            int i = (int)Math.Floor(x);
            double f = x - i;
            f = f * f * (3 - 2 * f);
            return Alea(i, graine) * (1 - f) + Alea(i + 1, graine) * f;
        }

        public static double Alea(int i, int graine)
        {
            unchecked
            {
                uint n = (uint)(i * 374761393 + graine * 668265263);
                n = (n ^ (n >> 13)) * 1274126177;
                return ((n ^ (n >> 16)) & 0xFFFF) / 65535.0;
            }
        }

        // Une chaine de montagnes : des pics droits, pas des vagues.
        static double Cretes(double x, int graine)
        {
            double t = 0, force = 1, total = 0;
            for (int o = 0; o < 4; o++)
            {
                int i = (int)Math.Floor(x);
                double f = x - i;
                t += force * (Alea(i, graine + o) * (1 - f) + Alea(i + 1, graine + o) * f);
                total += force; force *= 0.45; x *= 2.3;
            }
            return t / total;
        }

        double Loin(double x)
        {
            return terrain.Sol(x) - 150 - 330 * Points.Borne((Cretes((x - terrain.Tout.X) / 300, 11) - 0.22) / 0.6, 0, 1);
        }

        void Mettre(int i, int j, double rayon, double gris, double chaud = 0)
        {
            if (i < 0 || j < 0 || i >= Colonnes || j >= Rangees) return;
            cases[j * Colonnes + i] = new Case { Rayon = (float)rayon, Gris = (byte)gris, Chaud = (byte)(255 * chaud) };
            ciel[j * Colonnes + i] = false;
        }

        // Le sol ou elle marche.
        public static double Chemin(Terrain t, double x) { return t.Sol(x) - 84; }

        public Decor(Terrain t, Meteo m)
        {
            terrain = t; meteo = m;
            Colonnes = t.Tout.Width / Points.Pas + 1;
            Rangees = t.Tout.Height / Points.Pas + 1;
            cases = new Case[Colonnes * Rangees];
            ciel = new bool[Colonnes * Rangees];
            const int P = Points.Pas;
            var a = t.Autre;
            bool seul = t.Autre == t.Principal;
            Rect horloge = Horloge(t);

            Special = t.Principal.X + t.Principal.Width * (seul ? 0.80 : 0.25);
            Lune = new Point(a.X + a.Width * (seul ? 0.84 : 0.74), a.Y + a.Height * 0.2);
            double lx = Lune.X, ly = Lune.Y;

            // Le soleil se leve dans le creux le plus bas entre les montagnes.
            Horizon = double.MinValue;
            for (double x = a.X + a.Width * (seul ? 0.70 : 0.06); x < a.X + a.Width * (seul ? 0.88 : 0.26); x += P)
                if (Loin(x) > Horizon) { Horizon = Loin(x); Aube = x; }

            double neige1 = m.Couverture, charge = m.Charge;
            for (int i = 0; i < Colonnes; i++)
            {
                double x = t.Tout.X + i * P + 5, u = x - t.Tout.X, sol = t.Sol(x);
                double loin = Loin(x);
                double pres = sol - 130 - 95 * Cretes(u / 460, 41);
                double neige = sol - 62 - 58 * Bruit(u / 420, 71);
                double pente = Cretes((u + 30) / 300, 11) - Cretes((u - 30) / 300, 11);
                for (int j = 0; j < Rangees; j++)
                {
                    double y = t.Tout.Y + j * P + 5;
                    if (y > neige)
                    {
                        double c = Bruit(u / 150 + y / 70, 91) * Bruit(y / 26 + u / 900, 95);
                        // Neige : trame fine, quelques congeres plus claires. Par plaques quand elle fond.
                        bool blanc = neige1 >= 1 || Bruit(u / 120 + y / 55, 33) * 0.65 + Bruit(y / 21 - u / 260, 37) * 0.35 < neige1 * 0.8;
                        if (blanc && neige1 > 0) Mettre(i, j, c > 0.36 ? 2.4 : neige1 < 1 ? 1.9 : 1.3, c > 0.36 ? 54 : neige1 < 1 ? 50 : 40);
                        else Mettre(i, j, (i + j) % 2 == 0 ? 1.05 : 0, 34);      // terre nue : un point sur deux
                    }
                    else if (y > pres)
                    {
                        double p = (y - pres) / 90;
                        Mettre(i, j, 2.5 - 1.3 * Points.Borne(p, 0, 1), 52 - 14 * Points.Borne(p, 0, 1));
                    }
                    else if (y > loin)
                    {
                        // Versant eclaire par la lune, puis brume vers le bas.
                        double p = Points.Borne((y - loin) / 190, 0, 1);
                        double r = (pente < 0 ? 2.7 : 1.4) * (1 - 0.68 * p);
                        Mettre(i, j, Math.Max(0.8, r), 48 - 14 * p);
                    }
                    else
                    {
                        ciel[j * Colonnes + i] = true;
                        if (y < loin - 25 && !horloge.Contains(x, y) && Math.Sqrt((x - lx) * (x - lx) + (y - ly) * (y - ly)) > RayonLune + 30)
                            Ciel.Add(new Point(x, y));
                    }
                }
            }

            // Les arbres, en petits groupes, des plus loin aux plus proches.
            var hasard = new Random(23);
            double ecart = double.MaxValue, voulu = t.Principal.X + t.Principal.Width * 0.62 - t.Tout.X;
            for (double u = 20; u < t.Tout.Width; u += 45 + hasard.Next(75))
            {
                if (Bruit(u / 260, 57) < 0.46) { hasard.Next(); continue; }
                int hauteur = 70 + hasard.Next(130);
                // L'ete et l'automne, un arbre sur trois a des feuilles.
                if (m.Feuillage > 0.03 && m.Saison != Saison.Hiver && Alea((int)u, 61) < 0.4) { Feuillu((int)(u / P), hauteur, u); continue; }
                Sapin((int)(u / P), hauteur, u, charge);
                if (hauteur > 120 && Math.Abs(u - voulu) < ecart)
                {
                    ecart = Math.Abs(u - voulu);
                    Perchoir = Cime;
                }
            }
            if (m.Fete == Fete.Noel)
            {
                double u = Special - t.Tout.X;
                Sapin((int)(u / P), 230, u, charge * 0.3);
                Etoile = Cime;
                for (int k = 4; k < 22; k++)
                {
                    int demi = (int)Math.Round(k * 0.22 + (k % 4) / 4.0 * 1.4);
                    for (int c = -demi; c <= demi; c++)
                        if ((c + k * 2 + 60) % 5 == 0) Guirlande.Add(new Point(Etoile.X + c * P, Etoile.Y + k * P));
                }
            }

            // Une petite cabane, avec une lumiere.
            int ci = (int)((a.X + a.Width * (seul ? 0.13 : 0.40) - t.Tout.X) / P);
            double cx = t.Tout.X + ci * P;
            Maison = cx + Cabane[0].Length * P + 190;
            int cj = (int)((t.Sol(cx) - 108 - t.Tout.Y) / P) - Cabane.Length + 1;
            Cheminee = new Point(cx + 105, t.Tout.Y + cj * P - 5);
            for (int r = 0; r < Cabane.Length; r++)
                for (int c = 0; c < Cabane[0].Length; c++)
                {
                    char s = Cabane[r][c];
                    bool mur = r >= 5;
                    // La neige reste sur le bord du toit.
                    bool blanc = !mur && r > 0 && Cabane[r - 1][c] != '#' && s == '#' && neige1 > 0.5;
                    if (s == '#') Mettre(ci + c, cj + r, mur ? 2.2 : blanc ? 3.8 : 3.2, mur ? 56 : blanc ? 92 : 66);
                    else if (mur && c > 2 && c < 10) Mettre(ci + c, cj + r, 0, 0);
                    if (s == 'o') Mettre(ci + c, cj + r, -1, 0);      // reserve : la lumiere est dessinee a part
                    if (s == 'o') Fenetre.Add(new Point(t.Tout.X + (ci + c) * P + 5, t.Tout.Y + (cj + r) * P + 5));
                }
        }

        public static Rect Horloge(Terrain t)
        {
            var p = t.Principal;
            return new Rect(p.X + p.Width / 2 - 290, p.Y + (int)(p.Height * 0.42) - 49 - 60, 580, 230);
        }

        Point Cime;

        void Pied(double u, out double x, out int bas)
        {
            x = terrain.Tout.X + (int)(u / Points.Pas) * Points.Pas + 5;
            bas = (int)((terrain.Sol(x) - 85 - 40 * Bruit(u / 200, 77) - terrain.Tout.Y) / Points.Pas);
        }

        void Sapin(int i, int hauteur, double u, double charge)
        {
            double x; int bas, n = hauteur / Points.Pas, avant = -1;
            Pied(u, out x, out bas);
            Cime = new Point(x, terrain.Tout.Y + (bas - n + 1) * Points.Pas + 5);
            for (int k = 0; k < n; k++)
            {
                // Trois etages de branches qui s'elargissent.
                double etage = (k % 4) / 4.0;
                int demi = (int)Math.Round(k * 0.22 + etage * 1.4);
                Mettre(i - demi - 1, bas - n + 1 + k, 0, 0);        // un lisere noir pour les detacher
                Mettre(i + demi + 1, bas - n + 1 + k, 0, 0);
                for (int c = -demi; c <= demi; c++)
                {
                    // La neige se pose sur ce qui depasse de la rangee du dessus, et sur le haut de chaque etage.
                    bool dessus = Math.Abs(c) > avant || k % 4 == 1 && Math.Abs(c) >= demi - 1;
                    if (dessus && Alea(i * 97 + k * 31 + c, 19) < charge * 1.15) Mettre(i + c, bas - n + 1 + k, 3.6, 92);
                    else Mettre(i + c, bas - n + 1 + k, c < 0 || demi == 0 ? 2.9 : 2.1, charge > 0.4 ? 56 : 60);
                }
                avant = k % 4 == 3 ? demi - 2 : demi;
            }
        }

        // Un arbre rond ; ses feuilles rouillent puis tombent avec le calendrier.
        void Feuillu(int i, int hauteur, double u)
        {
            double x; int bas, n = Math.Max(8, hauteur / Points.Pas);
            Pied(u, out x, out bas);
            double ry = n * 0.36, rx = ry * 0.95, cj = bas - n + 1 + ry, feuilles = meteo.Feuillage, rouille = meteo.Rouille;
            for (int j = (int)(cj + ry * 0.4); j <= bas; j++) { Mettre(i, j, 2.2, 52); Mettre(i - 1, j, 0, 0); Mettre(i + 1, j, 0, 0); }
            for (int j = (int)(cj - ry - 1); j <= cj + ry + 1; j++)
                for (int c = (int)(-rx - 1); c <= rx + 1; c++)
                {
                    double d = Math.Sqrt(c * c / (rx * rx) + (j - cj) * (j - cj) / (ry * ry)), h = Alea(i * 131 + j * 17 + c, 83);
                    double angle = Math.Atan2(j - cj, c);
                    d *= 1.06 + 0.13 * Math.Sin(angle * 3 + i) + 0.08 * Math.Sin(angle * 5 + i * 2);      // une boule un peu bosselee
                    if (d > 1.22) continue;
                    if (d > 1 || h > 0.25 + feuilles * 0.75) { if (c != 0 || j < cj) Mettre(i + c, j, 0, 0); continue; }
                    Mettre(i + c, j, c < 0 ? 3.1 : 2.3, 58 + 16 * rouille, rouille * (0.35 + 0.6 * Alea(i * 7 + j * 5 + c * 3, 29)));
                }
        }

        // Le halo de la mascotte reprend la couleur de ce qu'il eclaire.
        public void Lire(int i, int j, out double rayon, out int r, out int v, out int b)
        {
            var c = cases[j * Colonnes + i];
            rayon = c.Rayon; r = v = b = 0;
            if (c.Rayon > 0) Couleur(c, false, 0, out r, out v, out b);
        }

        public bool EstCiel(int i, int j) { return ciel[j * Colonnes + i]; }

        void Couleur(Case c, bool jour, double lumiere, out int r, out int v, out int b)
        {
            double k = c.Chaud / 255.0, g = c.Gris;
            double x = g * (1 + 0.62 * k), y = g * (1 - 0.1 * k), z = g * (1 - 0.34 * k);
            if (jour) { x = x * 2.45 + 24 * lumiere; y = y * 1.85 + 12 * lumiere; z = z * 1.48 + 6 * lumiere; }
            r = (int)Math.Min(255, x); v = (int)Math.Min(255, y); b = (int)Math.Min(255, z);
        }

        // ---------------- Les images : une de nuit, une de jour, par ecran ----------------
        readonly Dictionary<string, BitmapSource> images = new Dictionary<string, BitmapSource>();

        public void Preparer(Int32Rect e, bool jour) { Image(e, false); if (jour) Image(e, true); }

        public BitmapSource Image(Int32Rect e, bool jour)
        {
            string cle = e + (jour ? " jour" : " nuit");
            BitmapSource deja;
            lock (images) if (images.TryGetValue(cle, out deja)) return deja;
            var px = new int[e.Width * e.Height];
            for (int j = 0; j < Rangees; j++)
                for (int i = 0; i < Colonnes; i++)
                {
                    var c = cases[j * Colonnes + i];
                    if (c.Rayon <= 0) continue;
                    int x = terrain.Tout.X + i * Points.Pas - e.X, y = terrain.Tout.Y + j * Points.Pas - e.Y, r, v, b;
                    if (x <= -Points.Pas || y <= -Points.Pas || x >= e.Width || y >= e.Height) continue;
                    double pres = Math.Abs(terrain.Tout.X + i * Points.Pas - Aube) / 1500;
                    Couleur(c, jour, Math.Exp(-pres * pres), out r, out v, out b);
                    Points.Poser(px, e.Width, e.Height, x, y, c.Rayon, r, v, b);
                }
            var image = Points.Image(px, e.Width, e.Height);
            lock (images) images[cle] = image;
            return image;
        }

        // La lune, en vraie phase.
        public static BitmapSource ImageLune(double phase)
        {
            const int N = 18, P = Points.Pas;
            var px = new int[N * P * N * P];
            double k = Math.Cos(2 * Math.PI * phase), plein = 1 - Math.Abs(phase * 2 - 1);
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    double x = (i - N / 2 + 0.5) * P / RayonLune, y = (j - N / 2 + 0.5) * P / RayonLune, d = Math.Sqrt(x * x + y * y);
                    if (d > 1) continue;
                    double w = Math.Sqrt(1 - y * y), eclaire = phase < 0.5 ? x - k * w : -k * w - x;     // distance au bord de l'ombre
                    if (eclaire <= 0) { if (d > 0.88) Points.Poser(px, N * P, N * P, i * P, j * P, 0.7, 40, 40, 40); continue; }
                    double mer = Alea(i / 3 + 7 * (j / 3), 5) < 0.3 ? 0.7 : 1;
                    int gris = (int)(88 - 18 * plein);
                    Points.Poser(px, N * P, N * P, i * P, j * P, (1.6 + 2.4 * Points.Borne(eclaire / 0.35, 0, 1)) * mer, gris, gris, gris);
                }
            return Points.Image(px, N * P, N * P);
        }
    }
}
