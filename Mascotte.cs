using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModeNuit
{
    // ------------------------------------------------------------------
    //  La mascotte : corps, yeux, respiration, bonnet de nuit. Un petit tableau de gros pixels.
    // ------------------------------------------------------------------
    class Mascotte
    {
        public const int Pixel = 5, Largeur = 84, Hauteur = 76, CentreX = 42, CentreY = 44;

        const int Corps = 0xC96F52, Ombre = 0x9C543D, Noir = 0x000000;
        const int Bord = 0x8A8A8A, Laine = 0x585858, Raie = 0x444444, Pompon = 0x969696;

        // Pose, reglee par la scene a chaque image.
        public double X, Y, VX;                 // position (pixels d'ecran) et vitesse
        public double Ecrase; public int MurX, MurY;   // > 0 : ecrasee contre un mur ; < 0 : etiree
        public double Souffle;                  // -1 a 1
        public double Paupiere = 1;             // 1 ouvert, 0 ferme
        public double RegardX, RegardY;         // -1 a 1
        public double Baille;                   // 0 a 1
        public double Joie;                     // 0 a 1 : yeux rieurs, bras en l'air
        public double Salut;                    // 0 a 1 : fait bonjour
        public double Assise;                   // 0 debout, 1 assise
        public double Dodo;                     // 0 a 1 : couchee
        public double Bras;                     // 0 a 1 : bras leves (etirement)
        public double Couverture;               // 0 a 1 : couverture remontee
        public double Brosse;                   // 0 a 1 : se brosse les dents
        public double Tasse, Gorgee;            // tient sa tasse ; 1 = la porte a sa bouche
        public double Bonnet;                   // 0 tete nue, 1 bonnet enfonce
        public Fete Fete;                       // costume du jour
        public double Temps;

        readonly int[] art = new int[Largeur * Hauteur];
        readonly int[] sortie = new int[Largeur * Hauteur];
        readonly int[] grand = new int[Largeur * Pixel * Hauteur * Pixel];
        public readonly WriteableBitmap Image = new WriteableBitmap(Largeur * Pixel, Hauteur * Pixel, 96, 96, PixelFormats.Pbgra32, null);

        // Le bout du bonnet : une petite chaine qui flotte derriere elle.
        const int Maillons = 6;
        const double Ecart = 2.9;
        readonly double[] bx = new double[Maillons], by = new double[Maillons], vx = new double[Maillons], vy = new double[Maillons];
        bool pret;
        double penche = -1;                     // cote ou tombe le bonnet
        double attacheX, attacheY, sommetDoux;

        void Carre(int x, int y, int l, int h, int couleur)
        {
            for (int j = y; j < y + h; j++)
                for (int i = x; i < x + l; i++)
                    Un(i, j, couleur);
        }

        void Un(int x, int y, int couleur)
        {
            x += CentreX; y += CentreY;
            if (x >= 0 && y >= 0 && x < Largeur && y < Hauteur) art[y * Largeur + x] = unchecked((int)0xFF000000) | couleur;
        }

        void Disque(double cx, double cy, double r, int couleur)
        {
            for (int y = (int)Math.Floor(cy - r); y <= cy + r; y++)
                for (int x = (int)Math.Floor(cx - r); x <= cx + r; x++)
                    if ((x + 0.5 - cx) * (x + 0.5 - cx) + (y + 0.5 - cy) * (y + 0.5 - cy) <= r * r) Un(x, y, couleur);
        }

        static int Arrondi(double v) { return (int)Math.Floor(v + 0.5); }

        public void Animer(double pas)
        {
            Array.Clear(art, 0, art.Length);
            double s = Points.Borne(Ecrase, -0.6, 1), force = MurX != 0 && MurY != 0 ? 0.65 : 1;
            double sx = MurX != 0 ? s * force : 0, sy = MurY != 0 ? s * force : 0;

            // --- Taille du corps : respiration + chocs + sommeil.
            double large = 24 - 8 * sx + 6 * sy, haut = 16 + 4 * sx - 6 * sy;
            large += 3 * Dodo; haut -= 3 * Dodo;
            if (Souffle > 0.55) large += 2;
            if (Souffle > 0.0) haut += 1;
            if (Souffle < -0.7 && Dodo > 0.5) haut -= 1;
            haut += Baille > 0.4 ? 1 : 0;
            int l = Arrondi(large / 2) * 2, h = Arrondi(haut);
            int cx = Arrondi(7 * sx * MurX);
            int jambe = Arrondi(4 - 3 * Math.Max(0, MurY > 0 ? sy : 0) - 2 * Assise - 1 * Dodo);
            int bas = 12 - jambe;
            int sommet = bas - h, gauche = cx - l / 2;

            // --- Pattes : elles marchent deux par deux ; assise, elle balance les pieds.
            int[] place = { 2, 6, l - 8, l - 4 };
            bool marche = Math.Abs(VX) > 8;
            double allure = Math.Min(1, Math.Abs(VX) / 100);
            for (int i = 0; i < 4; i++)
            {
                double cycle = Math.Sin(Temps * 7.5 + i % 2 * Math.PI);
                int leve = marche && cycle > 0.1 ? 2 : 0, avance = marche ? Arrondi(cycle * 0.9) * Math.Sign(VX) : 0;
                int balance = Assise > 0.6 && Dodo < 0.4 && Math.Sin(Temps * 2.1 + i * 0.7) > 0.75 ? 1 : 0;
                Carre(gauche + place[i] + avance + balance, bas, 2, Math.Max(1, jambe - leve), i == 1 || i == 2 ? Ombre : Corps);
            }

            // --- Bras.
            if (Couverture > 0.3) goto LeCorps;        // les bras sont au chaud
            double flotte = marche ? Math.Sin(Temps * 7.5) * 1.2 : (Souffle > 0.3 ? -1 : 0);
            for (int cote = -1; cote <= 1; cote += 2)
            {
                int long1 = Arrondi(4 - 3 * Math.Max(0, sx) * (cote == MurX ? 1 : 0));
                double leve = Math.Max(Math.Max(Joie * 6, Baille * 4), Bras * 8);
                if (cote == 1) leve = Math.Max(leve, Math.Max(Brosse * 1.5, Gorgee * 1.5));
                if (cote == 1 && Salut > 0) leve = Math.Max(leve, Salut * (6 + 2 * Math.Sin(Temps * 9)));
                int y = sommet + 8 + Arrondi(flotte * cote * (marche ? 1 : 0.6) * (marche || cote == 1 ? 1 : -1) - leve + 2 * Dodo);
                int x = cote < 0 ? gauche - long1 : gauche + l;
                Carre(x, y, long1, 4, Corps);
                Carre(x, y + 3, long1, 1, Ombre);
                if (leve > 4) Carre(cote < 0 ? x : x + long1 - 2, y - 2, 2, 2, Corps);   // petite main levee
            }

            LeCorps:
            // --- Corps, avec une ombre dessous et un cote plus sombre.
            Carre(gauche, sommet, l, h, Corps);
            Carre(gauche, bas - 1, l, 1, Ombre);
            Carre(gauche + 1, bas - 2, l - 2, 1, h > 12 ? Ombre : Corps);
            Carre(RegardX >= 0 ? gauche : gauche + l - 1, sommet + 3, 1, h - 3, Ombre);

            // --- Yeux.
            int ox = Arrondi(RegardX * 2), oy = Arrondi(RegardY * 1.4), yo = sommet + 5 + oy;
            if (Couverture > 0.5) yo = Math.Min(yo, 3);      // jamais sous la couverture
            int og = gauche + 4 + ox, od = gauche + l - 6 + ox;
            foreach (int e in new[] { og, od })
            {
                if (Joie > 0.35)
                {
                    Un(e - 1, yo + 2, Noir); Carre(e, yo + 1, 2, 1, Noir); Un(e + 2, yo + 2, Noir);   // yeux qui rient
                }
                else if (Paupiere < 0.2 || Baille > 0.45)
                {
                    int bout = e == og ? e - 1 : e;                 // yeux fermes : un trait doux
                    Carre(bout, yo + 3, 3, 1, Noir);
                }
                else
                {
                    int ouvert = Math.Max(1, Arrondi(4 * Paupiere));
                    Carre(e, yo + 4 - ouvert, 2, ouvert, Noir);
                }
            }
            if (Baille > 0.15)
            {
                int bh = Math.Max(1, Arrondi(4 * Baille)), bl = Baille > 0.6 ? 4 : 2;
                Carre((og + od) / 2 + 1 - bl / 2, yo + 4, bl, bh, 0x2A120C);
            }

            if (Brosse > 0.4)
            {
                // La brosse a dents va et vient ; un peu de mousse.
                int va = Arrondi(Math.Sin(Temps * 11) * 1.5), by0 = sommet + 10, bx0 = cx + 2 + va;
                Carre(bx0, by0, gauche + l + 3 - bx0, 1, 0x8E8E8E);
                Carre(bx0, by0 - 1, 3, 1, 0xB4B4B4);
                Carre(cx - 1, by0 + 1, 3 + (va > 0 ? 1 : 0), 1, 0xA8A8A8);
            }
            if (Tasse > 0.5)
            {
                // La tasse : dans la main, puis devant la bouche.
                int tx = Arrondi(gauche + l + 3 + (cx + 1 - gauche - l - 3) * Gorgee), ty = sommet + 7 + Arrondi(Gorgee * 1.5);
                Carre(tx - 1, ty - 1, 8, 7, Noir);
                Carre(tx, ty, 6, 6, 0xA6A6A6); Carre(tx, ty, 6, 1, 0x3A2018); Carre(tx, ty + 5, 6, 1, 0x7C7C7C);
                Carre(tx + 6, ty + 1, 2, 1, 0xA6A6A6); Carre(tx + 7, ty + 2, 1, 2, 0xA6A6A6); Carre(tx + 6, ty + 4, 2, 1, 0xA6A6A6);
                TasseX = X + (tx + 3) * Pixel; TasseY = Y + (ty - 1) * Pixel;
            }

            Coiffer(pas, cx, l, sommet, gauche);

            // --- La couverture, par-dessus tout le reste.
            if (Couverture > 0.05)
            {
                int ch = Arrondi(5 * Couverture), cg = gauche - 6, cl = l + 12;
                Carre(cg, 12 - ch, cl, ch + 1, 0x474747);
                Carre(cg, 12 - ch, cl, 1, 0x7A7A7A);
                for (int x = cg + 3; x < cg + cl - 1; x += 5) Carre(x, 13 - ch, 1, ch, 0x595959);
            }

            // --- Contour noir : elle se detache toujours du decor.
            for (int y = 0; y < Hauteur; y++)
                for (int x = 0; x < Largeur; x++)
                {
                    int i = y * Largeur + x;
                    sortie[i] = art[i];
                    if (art[i] != 0) continue;
                    if ((x > 0 && art[i - 1] != 0) || (x < Largeur - 1 && art[i + 1] != 0)
                        || (y > 0 && art[i - Largeur] != 0) || (y < Hauteur - 1 && art[i + Largeur] != 0))
                        sortie[i] = unchecked((int)0xFF000000);
                }
            Points.Agrandir(sortie, Largeur, Hauteur, Pixel, grand);
            Image.WritePixels(new Int32Rect(0, 0, Largeur * Pixel, Hauteur * Pixel), grand, Largeur * Pixel * 4, 0);
        }

        public double TasseX, TasseY;           // pour la vapeur du cafe

        void Coiffer(double pas, int cx, int l, int sommet, int gauche)
        {
            if (Math.Abs(VX) > 10) penche += (-Math.Sign(VX) - penche) * Math.Min(1, pas * 3);
            if (Fete == Fete.Paques) { Oreilles(cx, sommet); return; }
            if (Fete == Fete.SuperBowl) { Casque(cx, l, sommet, gauche); return; }
            if (Fete == Fete.NouvelAn) { Cone(cx, sommet); return; }
            if (Fete == Fete.Halloween) { Sorciere(cx, l, sommet, gauche); return; }

            // Le bonnet de nuit ; rouge sombre a Noel, bleu a la Saint-Jean.
            if (Fete == Fete.Aucune && Bonnet < 0.05) { pret = false; return; }
            int laine = Laine, raie = Raie, bord = Bord, pompon = Pompon;
            if (Fete == Fete.Noel) { laine = 0x8A2F26; raie = 0x76271F; bord = 0xA4A4A4; pompon = 0xB0B0B0; }
            if (Fete == Fete.SaintJean) { laine = 0x3C5A80; raie = 0x324C6E; bord = 0xA0A6AE; pompon = 0xA8AEB6; }
            if (Fete == Fete.Aucune) sommet -= Arrondi(9 * (1 - Bonnet));
            for (int k = 6; k >= 1; k--)
            {
                double f = (double)k / 6;
                int demi = Arrondi((l / 2 - 1.5) * (1 - 0.62 * f * f));
                Carre(cx - demi + Arrondi(penche * 3.2 * f * f), sommet - k - 1, demi * 2, 1, k % 4 == 3 ? raie : laine);
            }
            // Le corps bouge par gros pixels ; le bonnet, lui, suit en douceur (sinon chaque souffle le ferait sauter).
            sommetDoux += (sommet - sommetDoux) * (pret ? Math.Min(1, pas * 7) : 1);
            attacheX = cx + penche * 3.2; attacheY = sommetDoux - 6.5;
            Physique(pas, cx, l / 2 + 2, sommetDoux);
            for (int i = 1; i < Maillons; i++)
                for (int q = 0; q < 3; q++)
                {
                    double f = q / 3.0, r = 3.7 - 0.42 * (i - 1 + f);
                    Disque(bx[i - 1] * (1 - f) + bx[i] * f - X / Pixel, by[i - 1] * (1 - f) + by[i] * f - Y / Pixel, r, i == 2 || i == 4 ? raie : laine);
                }
            Disque(bx[Maillons - 1] - X / Pixel, by[Maillons - 1] - Y / Pixel, 2.6, pompon);
            // Le bord du bonnet passe par-dessus tout.
            Carre(gauche + 1, sommet - 1, l - 2, 3, bord);
            for (int x = gauche + 2; x < gauche + l - 1; x += 3) Un(x, sommet + 1, 0x6C6C6C);   // mailles
        }

        // Oreilles de lapin : elles penchent en marchant et se couchent pour dormir.
        void Oreilles(int cx, int sommet)
        {
            int haut = Arrondi(12 - 7 * Dodo);
            for (int cote = -1; cote <= 1; cote += 2)
                for (int k = 0; k < haut; k++)
                {
                    double f = k / 12.0;
                    int x = cx + cote * 5 - 2 + Arrondi(penche * 3.5 * f * f * (Math.Abs(VX) > 10 ? 1.6 : 0.5) + cote * (1.5 * f + 5 * Dodo * f));
                    bool bout = k == haut - 1;
                    Carre(bout ? x + 1 : x, sommet - 1 - k, bout ? 2 : 4, 1, 0x9A9A9A);
                    if (k > 1 && k < haut - 2) Carre(x + 1, sommet - 1 - k, 2, 1, 0xA06450);
                }
        }

        void Casque(int cx, int l, int sommet, int gauche)
        {
            for (int k = 0; k < 6; k++)
            {
                int demi = Arrondi((l / 2 + 1) * Math.Sqrt(1 - k * k / 42.0));
                Carre(cx - demi, sommet - k, demi * 2, 1, 0x7C7C7C);
                Carre(cx - 2, sommet - k, 4, 1, 0xB07058);                       // la bande
            }
            Carre(gauche - 1, sommet, l + 2, 3, 0x7C7C7C); Carre(cx - 2, sommet, 4, 3, 0xB07058);
            Carre(gauche - 1, sommet + 3, 3, 8, 0x7C7C7C); Carre(gauche + l - 2, sommet + 3, 3, 8, 0x6A6A6A);
            Carre(gauche + 2, sommet + 11, l - 4, 1, 0xA8A8A8);                  // la grille
        }

        void Cone(int cx, int sommet)
        {
            for (int k = 0; k < 13; k++)
            {
                int demi = Arrondi(6.5 - k * 0.5);
                Carre(cx - demi, sommet - 1 - k, demi * 2, 1, (k / 2) % 2 == 0 ? 0x8C8C8C : 0xA85F48);
            }
            Disque(cx, sommet - 14.5, 2.2, 0xB8B8B8);
        }

        void Sorciere(int cx, int l, int sommet, int gauche)
        {
            for (int k = 1; k <= 13; k++)
            {
                double f = k / 13.0;
                int demi = Math.Max(1, Arrondi((l / 2 - 3) * (1 - f) + 0.6)), dec = Arrondi(penche * 5 * f * f * f);
                Carre(cx - demi + dec, sommet - 1 - k, demi * 2, 1, k <= 3 ? 0xA85F48 : 0x4A4650);
            }
            Carre(gauche - 5, sommet - 1, l + 10, 2, 0x5A5662);
        }

        // Chaine en "gros pixels" du bureau : gravite legere, freinee par l'air.
        void Physique(double pas, double centre, double demi, double sommet)
        {
            double ax = X / Pixel + attacheX, ay = Y / Pixel + attacheY;
            if (!pret)
            {
                for (int i = 0; i < Maillons; i++) { bx[i] = ax + penche * i * 2.4; by[i] = ay - i * 0.2; }
                pret = true;
            }
            const int Tours = 3;
            double dt = Math.Min(pas, 0.1) / Tours;
            for (int t = 0; t < Tours && dt > 0; t++)
            {
                for (int i = 1; i < Maillons; i++)
                {
                    double ox = bx[i], oy = by[i];
                    double brise = 7 * Math.Sin(Temps * 1.3 + i * 0.8) + 45 * penche;
                    vx[i] += (brise - 3.4 * vx[i]) * dt;
                    vy[i] += (70 - 3.4 * vy[i]) * dt;
                    bx[i] += vx[i] * dt; by[i] += vy[i] * dt;
                    vx[i] = ox; vy[i] = oy;               // garde l'ancienne position le temps des contraintes
                }
                for (int r = 0; r < 6; r++)
                {
                    bx[0] = ax; by[0] = ay;
                    for (int i = 1; i < Maillons; i++)
                    {
                        double dx = bx[i] - bx[i - 1], dy = by[i] - by[i - 1], d = Math.Sqrt(dx * dx + dy * dy) + 1e-6;
                        double k = (d - Ecart) / d * (i == 1 ? 1 : 0.5);
                        bx[i] -= dx * k; by[i] -= dy * k;
                        if (i > 1) { bx[i - 1] += dx * k; by[i - 1] += dy * k; }
                        // La laine ne se plie pas en deux.
                        if (i > 1)
                        {
                            double ex = bx[i] - bx[i - 2], ey = by[i] - by[i - 2], e = Math.Sqrt(ex * ex + ey * ey);
                            if (e < 0.01) { ex = penche; ey = 0; e = 1; }
                            double manque = Ecart * 1.75 - e;
                            if (manque > 0) { bx[i] += ex / e * manque * 0.7; by[i] += ey / e * manque * 0.7; }
                        }
                        // Ne tombe jamais devant les yeux : le bonnet glisse sur le cote.
                        double rx = bx[i] - X / Pixel - centre, ry = by[i] - Y / Pixel - sommet;
                        if (ry > -5 && Math.Abs(rx) < demi)
                        {
                            if (Math.Abs(rx) > demi - 3 && ry > -2) bx[i] += (penche < 0 ? -demi - rx : demi - rx) * 0.5;
                            else by[i] += (-5 - ry) * 0.6;
                        }
                    }
                }
                bx[0] = ax; by[0] = ay;
                for (int i = 1; i < Maillons; i++) { vx[i] = (bx[i] - vx[i]) / dt; vy[i] = Math.Max(-28, (by[i] - vy[i]) / dt); }
            }
        }
    }
}
