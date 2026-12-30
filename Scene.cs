using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModeNuit
{
    class Etoile { public double X, Y, Phase, Rythme, Force, Fin; public bool Grande; }
    class Reve { public double X, Y, Naissance; public int Taille; }
    enum Genre { Neige, Pluie, Feuille }
    class Flocon { public double X, Y, Vitesse, Phase, Ampleur, Sol; public int Signe, Niveau; public Genre Genre; public bool Chaud; }

    enum Acte { Attendre, Marcher, Admirer, Feter, Brosser, Bonnet, OterBonnet, Bailler, Saluer, Coucher, Dormir, Reveiller, Etirer, Cafe, Asseoir }
    class Action1 { public Acte Acte; public double Duree, Cible; }

    // ------------------------------------------------------------------
    //  La scene : une seule, partagee par tous les ecrans. Le soir puis, plus tard, le matin.
    // ------------------------------------------------------------------
    class Scene
    {
        public readonly Terrain Terrain;
        public Decor Decor, Ancien;          // Ancien : le decor d'avant, le temps d'un fondu
        public double DebutFondu = -99;
        public const double DureeFondu = 4;
        public Meteo Meteo;
        public readonly bool Matin;
        public readonly DateTime Reveil;
        public DateTime Heure;               // l'heure montree (la vraie, sauf dans un essai)
        public readonly Mascotte M = new Mascotte();
        public readonly List<Etoile> Etoiles = new List<Etoile>();
        public readonly List<Flocon> Chutes = new List<Flocon>();
        public readonly List<Reve> Reves = new List<Reve>();
        public readonly Point HautHorloge;   // milieu du dessus de l'horloge
        public double Temps;                 // secondes depuis le debut de cette phase
        public double MinutesMatin;          // minutes depuis le reveil
        public int Image;
        public string Evenement = "";        // pour l'apercu : ce qui se passe en ce moment

        // Le ciel du matin.
        public double Hauteur = -90;         // du soleil, en degres
        public double Jour;                  // 0 nuit, 1 jour
        public Point Soleil;

        public double Lanterne = 1;          // 0 eteinte
        public double Fenetre = 1;           // la lumiere de la cabane
        public double Vapeur;

        readonly Random hasard;

        // La lueur : une grille de chaleur que la mascotte laisse derriere elle.
        public const int LueurL = 60, LueurH = 44;
        readonly float[] chaleur;
        readonly int[] lueur = new int[LueurL * Points.Pas * LueurH * Points.Pas];
        public readonly WriteableBitmap ImageLueur = new WriteableBitmap(LueurL * Points.Pas, LueurH * Points.Pas, 96, 96, PixelFormats.Pbgra32, null);
        public int LueurX, LueurY;           // position en pixels du bureau

        public Scene(Terrain t, int graine, Meteo meteo, bool matin, DateTime reveil, DateTime heure)
        {
            Terrain = t; Meteo = meteo; Matin = matin; Reveil = reveil; Heure = heure;
            hasard = new Random(graine);
            var p = t.Principal;
            HautHorloge = new Point(p.X + p.Width / 2, p.Y + (int)(p.Height * 0.42) - 49);
            Decor = new Decor(t, meteo);
            chaleur = new float[Decor.Colonnes * Decor.Rangees];
            M.Fete = meteo.Fete;

            int nombre = Math.Min(Decor.Ciel.Count, 62 * t.Ecrans.Count);
            for (int i = 0; i < nombre; i++)
            {
                var c = Decor.Ciel[hasard.Next(Decor.Ciel.Count)];
                Etoiles.Add(new Etoile { X = c.X, Y = c.Y, Phase = hasard.NextDouble() * 6.28, Rythme = 0.35 + hasard.NextDouble() * 1.1,
                    Force = 0.35 + 0.65 * hasard.NextDouble() * hasard.NextDouble(), Fin = 84 + hasard.NextDouble() * 26, Grande = i % 31 == 5 });
            }
            foreach (Genre g in new[] { Genre.Neige, Genre.Pluie, Genre.Feuille })
                for (int i = Combien(g); i > 0; i--) { var f = new Flocon { Genre = g }; Semer(f, true); Chutes.Add(f); }

            Ecrire();
        }

        public void Changer(Meteo m, Decor d)
        {
            Fete f = Meteo.Fete;
            Ancien = Decor; Decor = d; DebutFondu = Temps;
            Meteo = m; m.Fete = f;
        }

        // ------------------------- Ce qui tombe -------------------------
        int Combien(Genre g)
        {
            double n = 0;
            if (g == Genre.Neige && Meteo.ChuteNeige > 0) n = Points.Borne(44 + 44 * Math.Sqrt(Meteo.ChuteNeige), 0, 170);
            if (g == Genre.Pluie && Meteo.Pluie > 0) n = Points.Borne(46 + 34 * Math.Sqrt(Meteo.Pluie), 0, 160);
            if (g == Genre.Feuille && Meteo.Saison == Saison.Automne && Meteo.Feuillage > 0.04) n = Points.Borne(20 + Meteo.Vent * 0.9, 0, 64) * (Meteo.Pluie > 0 ? 0.5 : 1);
            return (int)(n * Terrain.Tout.Width / 3840);
        }

        void Semer(Flocon f, bool debut)
        {
            f.X = Terrain.Tout.X + hasard.NextDouble() * Terrain.Tout.Width;
            f.Y = Terrain.Tout.Y - 20 + (debut ? hasard.NextDouble() * Terrain.Tout.Height : 0);
            f.Niveau = hasard.Next(3);
            f.Phase = hasard.NextDouble() * 6.28;
            f.Sol = 40 + hasard.NextDouble() * 70;
            f.Signe = hasard.Next(Vitre.SignesNeige);
            f.Chaud = false;
            if (f.Genre == Genre.Neige) { f.Vitesse = 15 + f.Niveau * 7 + hasard.NextDouble() * 8 + 5 * Math.Min(4, Meteo.ChuteNeige); f.Ampleur = 8 + hasard.NextDouble() * 16; }
            if (f.Genre == Genre.Pluie) { f.Vitesse = 230 + f.Niveau * 45 + hasard.NextDouble() * 40; f.Ampleur = 0; }
            if (f.Genre == Genre.Feuille) { f.Vitesse = 24 + f.Niveau * 7 + hasard.NextDouble() * 10; f.Ampleur = 26 + hasard.NextDouble() * 30; f.Chaud = hasard.Next(5) < 3; }
        }

        double rafale, prochaineChute;
        void Tomber(double pas)
        {
            bool fin = !Matin && Temps > 100;
            double vent = Meteo.SensVent * Meteo.Vent;
            rafale += (0.7 + 0.45 * Math.Sin(Temps * 0.37) * Math.Sin(Temps * 0.13 + 1) - rafale) * Math.Min(1, pas);
            var compte = new int[3];
            for (int i = Chutes.Count - 1; i >= 0; i--)
            {
                var f = Chutes[i];
                compte[(int)f.Genre]++;
                f.Y += f.Vitesse * pas;
                f.X += vent * rafale * (f.Genre == Genre.Pluie ? 1.6 : f.Genre == Genre.Feuille ? 2.6 : 1.1) * pas;
                if (f.X < Terrain.Tout.X - 40) f.X += Terrain.Tout.Width + 80;
                if (f.X > Terrain.Tout.X + Terrain.Tout.Width + 40) f.X -= Terrain.Tout.Width + 80;
                if (f.Y < Terrain.Sol(f.X) - f.Sol) continue;
                if (fin || compte[(int)f.Genre] > Combien(f.Genre)) Chutes.RemoveAt(i); else Semer(f, false);
            }
            // La meteo vient de changer : l'averse s'installe petit a petit.
            if (fin || Temps < prochaineChute) return;
            prochaineChute = Temps + 0.12;
            for (int g = 0; g < 3; g++)
                if (compte[g] < Combien((Genre)g)) { var f = new Flocon { Genre = (Genre)g }; Semer(f, false); Chutes.Add(f); }
        }

        // ------------------------- Sa petite vie -------------------------
        readonly Queue<Action1> suite = new Queue<Action1>();
        Action1 action;
        double q, allure = 80;               // q : secondes depuis le debut de l'action

        void Dire(Acte a, double duree, double cible = 0) { suite.Enqueue(new Action1 { Acte = a, Duree = duree, Cible = cible }); }

        double Chez { get { return Decor.Maison; } }

        void Ecrire()
        {
            double cote = Chez > Decor.Special ? 1 : -1;
            if (!Matin)
            {
                // Le soir, en deux minutes : un dernier moment dehors, la route, les dents, le bonnet, la couverture.
                M.X = Decor.Special + cote * 190;
                Dire(Acte.Attendre, 1.6);
                if (Meteo.Fete != Fete.Aucune) Dire(Acte.Feter, 5); else Dire(Acte.Admirer, 5);
                Dire(Acte.Saluer, 2.6);
                double route = Math.Abs(Chez - M.X);
                allure = Points.Borne(route / 25, 55, 120);
                Dire(Acte.Marcher, 0, M.X + (Chez - M.X) * 0.52);
                Dire(Acte.Admirer, 3);
                Dire(Acte.Marcher, 0, Chez);
                Dire(Acte.Attendre, 0.8);
                Dire(Acte.Brosser, 7);
                Dire(Acte.Bonnet, 2.6);
                Dire(Acte.Bailler, 3.2);
                Dire(Acte.Coucher, 7);
                Dire(Acte.Dormir, 1e9);
                return;
            }
            M.X = Chez;
            Fenetre = 0;
            MinutesMatin = (Heure - Reveil).TotalMinutes;
            if (MinutesMatin < 5)
            {
                M.Dodo = M.Assise = M.Couverture = M.Bonnet = 1; Lanterne = 0;
                Dire(Acte.Dormir, 1e9);
                Dire(Acte.Reveiller, 9);
                Dire(Acte.Bailler, 3.2);
                Dire(Acte.Etirer, 5);
                Dire(Acte.OterBonnet, 2);
                Dire(Acte.Attendre, 2);
            }
            else Dire(Acte.Etirer, 5);
            Dire(Acte.Cafe, 75);
            allure = 55;
        }

        // Apres le cafe : de petites choses tranquilles, sans fin.
        void Improviser()
        {
            double g = Terrain.Tout.X + 160, d = Terrain.Tout.X + Terrain.Tout.Width - 160;
            switch (hasard.Next(9))
            {
                case 0: Dire(Acte.Marcher, 0, Decor.Special + (Chez > Decor.Special ? 190 : -190)); Dire(Meteo.Fete != Fete.Aucune ? Acte.Feter : Acte.Admirer, 6); break;
                case 1: Dire(Acte.Marcher, 0, Points.Borne(M.X + (hasard.NextDouble() - 0.5) * 900, g, d)); break;
                case 2: Dire(Acte.Marcher, 0, Chez); Dire(Acte.Cafe, 60 + hasard.Next(40)); break;
                case 3: Dire(Acte.Etirer, 5); break;
                case 4: Dire(Acte.Admirer, 8); break;
                case 5: Dire(Acte.Saluer, 3); break;
                case 6: Dire(Acte.Marcher, 0, Points.Borne(HautHorloge.X + hasard.Next(500) - 250, g, d)); Dire(Acte.Asseoir, 60 + hasard.Next(60)); break;
                default: Dire(Acte.Asseoir, 50 + hasard.Next(70)); break;
            }
            Dire(Acte.Attendre, 4 + hasard.Next(10));
        }

        static double Vers(double v, double cible, double pas, double vite) { return v + (cible - v) * Math.Min(1, pas * vite); }
        static double Cloche(double q, double duree, double pente) { return Points.Doux(q / pente) * (1 - Points.Doux((q - duree + pente) / pente)); }

        void Vivre(double pas)
        {
            if (action == null || q >= action.Duree && action.Acte != Acte.Marcher)
            {
                if (suite.Count == 0) Improviser();
                action = suite.Dequeue(); q = 0;
            }
            q += pas;
            double assise = 0, vx = 0, d = action.Duree;
            M.Salut = M.Joie = M.Baille = M.Bras = M.Brosse = M.Gorgee = M.Tasse = 0;
            double etire = 0;
            Evenement = "";
            regard = null;
            switch (action.Acte)
            {
                case Acte.Marcher:
                    double reste = action.Cible - M.X;
                    vx = Math.Sign(reste) * Math.Min(allure, Math.Min(18 + Math.Abs(reste) * 1.5, 18 + q * 90));
                    if (Math.Abs(reste) < 3) { vx = 0; action.Duree = 0; action.Acte = Acte.Attendre; }
                    Evenement = "marche";
                    break;
                case Acte.Admirer:
                    // Le soleil le matin, l'heure ou la lune le soir.
                    regard = Matin ? Soleil : M.X < Terrain.Principal.X + Terrain.Principal.Width && M.X > Terrain.Principal.X && Terrain.Autre != Terrain.Principal
                        ? new Point(HautHorloge.X, HautHorloge.Y) : Decor.Lune;
                    Evenement = "admire";
                    break;
                case Acte.Feter:
                    regard = new Point(Decor.Special, M.Y - 100);
                    M.Joie = Cloche(q - 0.8, d - 1.4, 0.4);
                    if (q > 0.8 && q < d - 0.6) etire = 0.12 * Math.Sin(q * 7);
                    Evenement = "fete";
                    break;
                case Acte.Brosser: M.Brosse = Cloche(q, d, 0.5); regard = new Point(M.X, M.Y); Evenement = "brosse"; break;
                case Acte.Bonnet:
                    M.Bras = Cloche(q, 1.9, 0.35);
                    M.Bonnet = Points.Doux((q - 0.5) / 0.9);
                    Evenement = "bonnet";
                    break;
                case Acte.OterBonnet:
                    M.Bras = Cloche(q, d, 0.4);
                    M.Bonnet = 1 - Points.Doux((q - 0.5) / 0.7);
                    Evenement = "bonnet";
                    break;
                case Acte.Bailler: M.Baille = Cloche(q, 2.8, 0.8); Evenement = "baille"; break;
                case Acte.Saluer: M.Salut = Cloche(q, d, 0.3); regard = new Point(M.X, M.Y); Evenement = "salut"; break;
                case Acte.Coucher:
                    assise = 1;
                    if (q > 1.5) M.Dodo = Vers(M.Dodo, 1, pas, 1.6);
                    M.Couverture = Points.Doux((q - 2.4) / 1.6);
                    regard = new Point(M.X, M.Y + 40);
                    Evenement = "couche";
                    break;
                case Acte.Dormir:
                    assise = 1; M.Dodo = 1;
                    if (Matin && MinutesMatin >= 5) action.Duree = 0;
                    Evenement = "dodo";
                    break;
                case Acte.Reveiller:
                    // Les yeux d'abord, puis la couverture, puis elle se leve.
                    assise = q < 6.5 ? 1 : 0;
                    if (q > 3) { M.Dodo = Vers(M.Dodo, 0, pas, 1.2); M.Couverture = 1 - Points.Doux((q - 3) / 1.5); }
                    regard = new Point(M.X + (q < 4 ? 0 : 200), M.Y);
                    Evenement = "reveil";
                    break;
                case Acte.Etirer: M.Bras = Cloche(q, d, 0.9); etire = -0.75 * M.Bras; Evenement = "etire"; break;
                case Acte.Cafe:
                    assise = 1; M.Tasse = 1;
                    double g = (q + 3) % 8.5;
                    M.Gorgee = Cloche(g - 5, 2.4, 0.7);
                    regard = Soleil;
                    Evenement = "cafe";
                    break;
                case Acte.Asseoir: assise = 1; regard = Soleil; Evenement = "assise"; break;
            }
            if (action.Acte != Acte.Coucher && action.Acte != Acte.Dormir && action.Acte != Acte.Reveiller)
            {
                M.Dodo = Vers(M.Dodo, 0, pas, 3); M.Couverture = Vers(M.Couverture, 0, pas, 4);
            }
            M.Assise = Vers(M.Assise, assise, pas, 5);
            M.VX = vx;
            M.X += vx * pas;
            M.MurX = 0; M.MurY = 1; M.Ecrase = etire;
            M.Y = Decor.Chemin(Terrain, M.X) - 60 + (Math.Abs(vx) > 8 && Math.Sin(Temps * 15) > 0.3 ? -Mascotte.Pixel : 0);

            // La lanterne et la fenetre s'eteignent quand elle ferme les yeux.
            if (!Matin)
            {
                bool dort = action.Acte == Acte.Dormir;
                Lanterne = dort && q > 1.5 ? Vers(Lanterne, 0, pas, 1.4) : 1;
                Fenetre = dort && q > 9 ? Vers(Fenetre, 0, pas, 0.8) : 1;
            }
            else
            {
                Lanterne = 0;
                Fenetre = Points.Doux((MinutesMatin - 5.6) / 0.5) * (1 - 0.6 * Jour);
            }
            Vapeur = M.Tasse * (1 - M.Gorgee);
        }

        public bool Calme { get { return Matin && action != null && action.Acte != Acte.Marcher && action.Acte != Acte.Etirer && Meteo.Pluie == 0; } }

        // ------------------------- Une image -------------------------
        public void Avancer(double maintenant, DateTime heure)
        {
            double pas = Points.Borne(maintenant - Temps, 0, 0.12);
            Temps = maintenant; Heure = heure;
            M.Temps = Temps;
            Image++;
            MinutesMatin = Matin ? (heure - Reveil).TotalMinutes : 0;
            if (Matin) Lever();
            Vivre(pas);
            Gestes(pas);
            M.Animer(pas);
            if (Image % 2 == 1 || pas == 0) Chauffer();
            Tomber(pas);
        }

        // Le vrai soleil, a sa vraie hauteur : il sort du creux entre les montagnes puis monte en s'adoucissant.
        void Lever()
        {
            Hauteur = Meteo.HauteurSoleil(Heure);
            Jour = Points.Doux((Hauteur + 9) / 15);
            double montee = Hauteur < 0 ? Hauteur * 30 : 640 * (1 - Math.Exp(-Hauteur / 22));
            double droite = Points.Borne(Hauteur, 0, 60) * 5 * (Terrain.Autre == Terrain.Principal ? 0.4 : 1);
            Soleil = new Point(Decor.Aube + droite, Decor.Horizon + 60 - montee);
        }

        Point? regard;
        double phaseSouffle, prochainClin = 2.2, clin = -1, prochainRegard = 3, cibleX, cibleY, prochainReve;

        void Gestes(double pas)
        {
            // Respiration : calme, puis plus lente quand elle dort.
            phaseSouffle += pas * 2 * Math.PI / (M.Dodo > 0.5 ? 5.6 : 3.8);
            M.Souffle = Math.Abs(M.VX) > 8 ? 0 : Math.Sin(phaseSouffle);

            // Paupieres : clignements irreguliers, parfois doubles ; plus lourdes avec la fatigue.
            bool dort = action.Acte == Acte.Dormir || action.Acte == Acte.Etirer && q > 0.6 && q < action.Duree - 0.6;
            double fatigue = Matin ? (action.Acte == Acte.Reveiller ? 0.45 * (1 - Points.Doux((q - 4) / 4)) : 0) : 0.3 * Points.Doux((Temps - 50) / 15);
            if (action.Acte == Acte.Coucher) fatigue = 0.3 + 0.7 * Points.Doux((q - 4.6) / 2);
            if (action.Acte == Acte.Reveiller && q < 1.2) dort = true;
            ouverture = Vers(ouverture, dort ? 0 : 1 - fatigue, pas, 4);
            double o = ouverture;
            if (clin < 0 && Temps > prochainClin) clin = 0;
            if (clin >= 0)
            {
                clin += pas;
                double duree = fatigue > 0.2 ? 0.42 : 0.24;
                o *= Points.Borne(Math.Abs(clin / duree * 2 - 1) * 1.35 - 0.2, 0, 1);
                if (Evenement == "" ) Evenement = "clin";
                if (clin > duree) { clin = -1; prochainClin = Temps + (hasard.Next(4) == 0 ? 0.16 : 2 + hasard.NextDouble() * 3.6); }
            }
            M.Paupiere = Points.Borne(o, 0, 1);

            // Regard : ce qu'elle fait, ou elle va, avec de petits coups d'oeil.
            if (Temps > prochainRegard)
            {
                prochainRegard = Temps + 1.6 + hasard.NextDouble() * 3.4;
                int choix = hasard.Next(4);
                if (choix == 0) { cibleX = 0; cibleY = 0.2; }                        // te regarde
                else if (choix == 1) { cibleX = 0.5 - hasard.NextDouble(); cibleY = -1; }
                else cibleX = double.NaN;
            }
            double gx = cibleX, gy = cibleY;
            if (double.IsNaN(gx)) { gx = Math.Abs(M.VX) > 8 ? Math.Sign(M.VX) : regard.HasValue ? Points.Borne((regard.Value.X - M.X) / 250, -1, 1) : 0.4; gy = regard.HasValue ? Points.Borne((regard.Value.Y - M.Y) / 200, -1, 1) : 0; }
            if (regard.HasValue && (action.Acte != Acte.Cafe && action.Acte != Acte.Asseoir)) { gx = Points.Borne((regard.Value.X - M.X) / 250, -1, 1); gy = Points.Borne((regard.Value.Y - M.Y) / 200, -1, 1); }
            if (M.Dodo > 0.8) { gx = 0; gy = 0.3; }
            M.RegardX += (gx - M.RegardX) * Math.Min(1, pas * 11);
            M.RegardY += (gy - M.RegardY) * Math.Min(1, pas * 11);

            // Les petits z.
            if (action.Acte == Acte.Dormir && Temps > prochainReve && (Matin || Temps < 112))
            {
                if (prochainReve > 0) Reves.Add(new Reve { X = M.X + 66, Y = M.Y - 34, Naissance = Temps, Taille = Reves.Count % 3 });
                prochainReve = Temps + 1.9;
                if (Reves.Count > 12) Reves.RemoveRange(0, 6);
            }
        }
        double ouverture;

        // Les points de la grille s'allument autour d'elle, puis s'eteignent derriere.
        double derniereChauffe;
        void Chauffer()
        {
            const int P = Points.Pas;
            int nc = Decor.Colonnes, nr = Decor.Rangees, ox = Terrain.Tout.X, oy = Terrain.Tout.Y;
            float garde = (float)Math.Exp(-(Temps - derniereChauffe) / 0.95);
            derniereChauffe = Temps;
            double centreY = M.Y - 8, force = (0.5 + 0.05 * M.Souffle) * Points.Doux(Temps / 2.5) * (1 - 0.45 * M.Dodo) * (1 - Jour);
            // La lanterne eclaire un peu autour du lit.
            double lampeX = Lampe.X, lampeY = Lampe.Y - 25, lampe = 0.62 * Lanterne * (Matin ? 0 : 1);
            int g = (int)Math.Floor((M.X - ox) / P) - LueurL / 2, h = (int)Math.Floor((centreY - oy) / P) - LueurH / 2;
            LueurX = ox + g * P; LueurY = oy + h * P;
            Array.Clear(lueur, 0, lueur.Length);
            const double Rayon = 165;
            // Un peu plus large que l'image : ce qui en sort s'eteint proprement.
            for (int j = Math.Max(0, h - 3); j < Math.Min(nr, h + LueurH + 3); j++)
                for (int i = Math.Max(0, g - 3); i < Math.Min(nc, g + LueurL + 3); i++)
                {
                    double x = ox + i * P + 5, y = oy + j * P + 5;
                    float c = chaleur[j * nc + i] * garde;
                    double dx = x - M.X, dy = y - centreY, d2 = dx * dx + dy * dy;
                    if (d2 < Rayon * Rayon)
                    {
                        double f = 1 - Math.Sqrt(d2) / Rayon;
                        c = Math.Max(c, (float)(force * f * Math.Sqrt(f)));
                    }
                    double ex = x - lampeX, ey = y - lampeY, e2 = ex * ex + ey * ey;
                    if (lampe > 0.02 && e2 < 130 * 130) { double f = 1 - Math.Sqrt(e2) / 130; c = Math.Max(c, (float)(lampe * f * Math.Sqrt(f))); }
                    chaleur[j * nc + i] = c < 0.012f ? 0 : c;
                    // Le bord de l'image s'efface pour qu'on ne devine jamais son cadre.
                    int marge = Math.Min(Math.Min(i - g, g + LueurL - 1 - i), Math.Min(j - h, h + LueurH - 1 - j));
                    double k = Math.Min(1, c * 1.25) * Points.Borne(marge / 7.0, 0, 1);
                    if (k < 0.025) continue;
                    // Un point du decor garde sa taille et se rechauffe a son passage.
                    double rayon; int r, v, b;
                    Decor.Lire(i, j, out rayon, out r, out v, out b);
                    if (rayon < 0) continue;
                    Points.Poser(lueur, LueurL * P, LueurH * P, (i - g) * P, (j - h) * P, Math.Max(rayon, 0.7 + 2.9 * k),
                        (int)Math.Max(r, 46 + 112 * k), (int)Math.Max(v * (1 - 0.5 * k), 25 + 61 * k), (int)Math.Max(b * (1 - 0.7 * k), 18 + 44 * k));
                }
            ImageLueur.WritePixels(new Int32Rect(0, 0, LueurL * P, LueurH * P), lueur, LueurL * P * 4, 0);
        }

        // Le pied de la lanterne, a cote du lit.
        public Point Lampe { get { double x = Decor.Maison + 125; return new Point(x, Decor.Chemin(Terrain, x)); } }
    }
}
