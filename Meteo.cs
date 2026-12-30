// La meteo du mode nuit : Open-Meteo (gratuit, sans cle), une memoire sur disque, et sinon la saison du calendrier.
// Seules les coordonnees de la ville sont envoyees.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ModeNuit
{
    enum Saison { Hiver, Printemps, Ete, Automne }
    enum Fete { Aucune, Noel, NouvelAn, SuperBowl, Paques, SaintJean, Halloween }

    // Les occasions speciales : premier et dernier soir, en mois * 100 + jour. Change-les ici.
    static class Calendrier
    {
        const int NoelDebut = 1201, NoelFin = 1226;
        const int NouvelAnDebut = 1231, NouvelAnFin = 102;
        const int SaintJeanDebut = 623, SaintJeanFin = 624;
        const int HalloweenDebut = 1020, HalloweenFin = 1031;
        const int SuperBowlMois = 2, SuperBowlDimanche = 2;      // le 2e dimanche de fevrier
        const int PaquesAvant = 2, PaquesApres = 1;              // du vendredi saint au lundi
        const int FinDeNuit = 12;                                // une fete dure jusqu'au lendemain midi

        // Le soir et le matin d'apres montrent la meme fete.
        public static Fete FeteDe(DateTime moment)
        {
            Fete f = DuJour(moment.AddHours(-FinDeNuit).Date);
            return f != Fete.Aucune ? f : DuJour(moment.Date);
        }

        static Fete DuJour(DateTime d)
        {
            int j = d.Month * 100 + d.Day;
            if (j >= NoelDebut && j <= NoelFin) return Fete.Noel;
            if (j >= NouvelAnDebut || j <= NouvelAnFin) return Fete.NouvelAn;
            if (j >= SaintJeanDebut && j <= SaintJeanFin) return Fete.SaintJean;
            if (j >= HalloweenDebut && j <= HalloweenFin) return Fete.Halloween;
            if (d == SuperBowl(d.Year)) return Fete.SuperBowl;
            double p = (d - Paques(d.Year)).TotalDays;
            return p >= -PaquesAvant && p <= PaquesApres ? Fete.Paques : Fete.Aucune;
        }

        public static DateTime SuperBowl(int annee)
        {
            var d = new DateTime(annee, SuperBowlMois, 1);
            return d.AddDays((7 - (int)d.DayOfWeek) % 7 + 7 * (SuperBowlDimanche - 1));
        }

        // Dimanche de Paques (calcul de Meeus, calendrier gregorien).
        public static DateTime Paques(int an)
        {
            int a = an % 19, b = an / 100, c = an % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
            int h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7, m = (a + 11 * h + 22 * l) / 451;
            int n = h + l - 7 * m + 114;
            return new DateTime(an, n / 31, n % 31 + 1);
        }
    }

    // La hauteur du soleil, calculee (formules usuelles, precises a une minute pres).
    static class Soleil
    {
        public static double Hauteur(DateTime utc)
        {
            const double R = Math.PI / 180;
            double lat = double.Parse(Meteo.Latitude, CultureInfo.InvariantCulture) * R, lon = double.Parse(Meteo.Longitude, CultureInfo.InvariantCulture);
            double n = (utc - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays;
            double l = 280.46 + 0.9856474 * n, g = (357.528 + 0.9856003 * n) * R;
            double e = (l + 1.915 * Math.Sin(g) + 0.02 * Math.Sin(2 * g)) * R, o = 23.44 * R;
            double ascension = Math.Atan2(Math.Cos(o) * Math.Sin(e), Math.Cos(e)), declinaison = Math.Asin(Math.Sin(o) * Math.Sin(e));
            double angle = (280.46061837 + 360.98564736629 * n + lon) * R - ascension;
            return Math.Asin(Math.Sin(lat) * Math.Sin(declinaison) + Math.Cos(lat) * Math.Cos(declinaison) * Math.Cos(angle)) / R;
        }

        // Heure locale du lever, ce jour-la.
        public static DateTime Lever(DateTime jour)
        {
            DateTime t = DateTime.SpecifyKind(jour.Date.AddHours(3), DateTimeKind.Local);
            for (int i = 0; i < 480 && Hauteur(t.ToUniversalTime()) < -0.833; i++) t = t.AddMinutes(1);
            return t;
        }
    }

    class Meteo
    {
        // La ville : Quebec par defaut. Pour une autre ville, mets un fichier ville.txt a cote du
        // programme avec sa latitude et sa longitude, par exemple : 45.50, -73.57
        public static readonly string Latitude = Ville(0, "46.81"), Longitude = Ville(1, "-71.21");

        static string Ville(int rang, string defaut)
        {
            try
            {
                string fichier = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ville.txt");
                if (!File.Exists(fichier)) return defaut;
                var morceaux = File.ReadAllText(fichier).Split(',');
                if (morceaux.Length != 2) return defaut;
                double lat, lon;
                if (!double.TryParse(morceaux[0], NumberStyles.Float, CultureInfo.InvariantCulture, out lat)
                    || !double.TryParse(morceaux[1], NumberStyles.Float, CultureInfo.InvariantCulture, out lon)
                    || Math.Abs(lat) > 90 || Math.Abs(lon) > 180) return defaut;
                return (rang == 0 ? lat : lon).ToString(CultureInfo.InvariantCulture);
            }
            catch (Exception) { return defaut; }
        }
        const int Delai = 4000;              // millisecondes, pour la connexion puis pour la lecture

        public DateTime Date = DateTime.Now;
        public readonly List<DateTime> Levers = new List<DateTime>();    // heures de lever annoncees par Open-Meteo
        public Saison Saison;
        public double Temperature;           // degres
        public double NeigeSol;              // cm au sol
        public double NeigeRecente;          // cm tombes depuis 3 jours
        public double ChuteNeige;            // cm par heure, maintenant
        public double Pluie;                 // mm par heure, maintenant
        public double Nuages;                // 0 a 1
        public double Brouillard;            // 0 a 1
        public double Vent;                  // km/h
        public int SensVent = 1;             // 1 = vers la droite (l'est), -1 = vers la gauche
        public Fete Fete;
        public double Lune;                  // 0 nouvelle, 0.5 pleine, 1 nouvelle
        public string Source = "calendrier";

        // ---------------- Ce que la scene en deduit ----------------
        // Part du sol cachee par la neige : par plaques sous 10 cm.
        public double Couverture { get { return NeigeSol < 0.3 ? 0 : Points.Borne(0.22 + NeigeSol / 11, 0, 1); } }

        // Neige accrochee aux arbres.
        public double Charge
        {
            get
            {
                double c = Points.Borne(NeigeRecente / 11, 0, 1);
                if (NeigeSol >= 5 && Temperature < 1) c = Math.Max(c, 0.42);
                if (ChuteNeige > 0) c = Math.Max(c, Points.Borne(0.3 + ChuteNeige * 0.25, 0, 0.8));
                if (Temperature > 1.5) c *= Points.Borne(1 - (Temperature - 1.5) / 5, 0, 1);
                if (Vent > 45) c *= 0.6;
                return c;
            }
        }

        public bool Feu { get { return Temperature < 12; } }
        public double JourAnnee { get { return Date.DayOfYear; } }

        // Feuilles dans les arbres : bourgeons fin avril, plein feuillage en juin, tout tombe debut novembre.
        public double Feuillage
        {
            get
            {
                double j = JourAnnee;
                if (j < 200) return Points.Doux((j - 118) / 34);
                return 1 - 0.97 * Points.Doux((j - 268) / 46);
            }
        }
        public double Rouille { get { return Points.Doux((JourAnnee - 258) / 26); } }

        // L'heure du lever pour cette journee : la vraie si on l'a, sinon calculee.
        public DateTime Lever(DateTime jour)
        {
            foreach (var l in Levers) if (l.Date == jour.Date) return l;
            return Soleil.Lever(jour);
        }

        // Hauteur du soleil en degres dans le ciel de la scene (negatif : sous l'horizon).
        public double HauteurSoleil(DateTime heure)
        {
            DateTime calcule = Soleil.Lever(heure), lever = Lever(heure);
            if (Reglages.LeverEntre6hEt7h)
            {
                // Le soleil perce a 6 h 35 ; ensuite la journee suit son cours normal.
                DateTime perce = heure.Date.AddHours(Reglages.HeureReveil).AddMinutes(35);
                double m = (heure - perce).TotalMinutes;
                return Soleil.Hauteur(DateTime.SpecifyKind(calcule.AddMinutes(m < 0 ? m * 2.2 : m), DateTimeKind.Local).ToUniversalTime());
            }
            return Soleil.Hauteur(DateTime.SpecifyKind(heure + (calcule - lever), DateTimeKind.Local).ToUniversalTime());
        }

        public string Resume()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}, {1}, {2:0} degres, neige au sol {3:0} cm, tombee {4:0} cm, chute {5:0.0} cm/h, pluie {6:0.0} mm/h, nuages {7:0} %, brouillard {8:0.0}, vent {9:0} km/h, lune {10:0.00}, lever {11:HH:mm}",
                Saison, Fete, Temperature, NeigeSol, NeigeRecente, ChuteNeige, Pluie, Nuages * 100, Brouillard, Vent, Lune, Lever(Date));
        }

        // Decrit l'essentiel : deux meteos qui ont la meme cle donnent la meme scene.
        public string Cle()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0} {1:0} {2:0} {3:0} {4:0.0} {5:0.0} {6:0.0} {7:0.0} {8:0} {9}", Saison, Temperature / 3, Math.Min(12, NeigeSol / 3),
                Math.Min(5, NeigeRecente / 3), ChuteNeige, Pluie, Nuages, Brouillard, Vent / 8, SensVent);
        }

        // ---------------- Le calendrier ----------------
        static Saison SaisonDe(DateTime d)
        {
            if (Latitude.StartsWith("-")) d = d.AddMonths(6);    // hemisphere sud : saisons inversees
            int j = d.Month * 100 + d.Day;
            return j >= 1201 || j < 320 ? Saison.Hiver : j < 610 ? Saison.Printemps : j < 912 ? Saison.Ete : Saison.Automne;
        }

        public static double PhaseLune(DateTime utc)
        {
            double age = (utc - new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc)).TotalDays / 29.530588853;
            return age - Math.Floor(age);
        }

        // L'ambiance habituelle de la saison : sert hors ligne, et de depart pour --scene.
        public static Meteo DuCalendrier(DateTime date)
        {
            var m = new Meteo { Date = date, Saison = SaisonDe(date), Fete = Calendrier.FeteDe(date), Lune = PhaseLune(date.ToUniversalTime()) };
            switch (m.Saison)
            {
                case Saison.Hiver: m.Temperature = -9; m.NeigeSol = 32; m.NeigeRecente = 9; m.ChuteNeige = 0.4; m.Nuages = 0.35; m.Vent = 9; break;
                case Saison.Printemps:
                    bool fonte = date.DayOfYear < 118;
                    m.Temperature = fonte ? 4 : 11; m.NeigeSol = fonte ? 4 : 0; m.Pluie = 1.2; m.Nuages = 0.7; m.Vent = 12; break;
                case Saison.Ete: m.Temperature = 19; m.Nuages = 0.1; m.Vent = 6; break;
                default: m.Temperature = 6; m.Nuages = 0.4; m.Vent = 24; break;
            }
            return m;
        }

        // ---------------- --scene "automne vent sol=5" ----------------
        public static Meteo Forcer(string texte, out string erreur)
        {
            erreur = null;
            Meteo m = null;
            DateTime d = DateTime.Now;
            var mots = texte.ToLowerInvariant().Replace('é', 'e').Replace('ë', 'e').Replace('â', 'a').Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string mot in mots)
            {
                if (mot == "hiver") d = new DateTime(d.Year, 1, 20, 23, 0, 0);
                if (mot == "printemps") d = new DateTime(d.Year, 4, 12, 23, 0, 0);
                if (mot == "ete") d = new DateTime(d.Year, 7, 10, 23, 0, 0);
                if (mot == "automne") d = new DateTime(d.Year, 10, 12, 23, 0, 0);
                if (mot == "noel") d = new DateTime(d.Year, 12, 20, 23, 0, 0);
                if (mot == "nouvel-an") d = new DateTime(d.Year, 12, 31, 23, 0, 0);
                if (mot == "superbowl") d = Calendrier.SuperBowl(d.Year).AddHours(23);
                if (mot == "paques") d = Calendrier.Paques(d.Year).AddHours(23);
                if (mot == "saint-jean") d = new DateTime(d.Year, 6, 24, 23, 0, 0);
                if (mot == "halloween") d = new DateTime(d.Year, 10, 28, 23, 0, 0);
                if (mot.StartsWith("date=") && !DateTime.TryParse(mot.Substring(5), CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) { erreur = mot; return null; }
            }
            m = DuCalendrier(d);
            m.Lune = PhaseLune(DateTime.UtcNow);
            m.Source = "force";
            foreach (string mot in mots)
            {
                switch (mot)
                {
                    case "hiver": case "printemps": case "ete": case "automne": case "noel": case "nouvel-an": case "superbowl": case "paques": case "saint-jean": case "halloween": break;
                    case "sans-fete": m.Fete = Fete.Aucune; break;
                    case "clair": m.Nuages = 0; Secher(m); break;
                    case "nuageux": m.Nuages = 0.55; Secher(m); break;
                    case "couvert": m.Nuages = 1; Secher(m); break;
                    case "neige": Secher(m); Neiger(m, 1, 8); break;
                    case "neige-forte": Secher(m); Neiger(m, 4, 20); m.Vent = Math.Max(m.Vent, 26); break;
                    case "pluie": Secher(m); m.Pluie = 1.6; Mouiller(m); break;
                    case "pluie-forte": Secher(m); m.Pluie = 8; Mouiller(m); m.Vent = Math.Max(m.Vent, 22); break;
                    case "brouillard": Secher(m); m.Brouillard = 0.85; m.Nuages = 0.4; m.Vent = 3; break;
                    case "vent": m.Vent = 48; break;
                    case "enneige": Secher(m); m.NeigeSol = 45; m.NeigeRecente = 25; m.Temperature = Math.Min(m.Temperature, -8); m.Nuages = 0.1; break;
                    case "sans-neige": m.NeigeSol = m.NeigeRecente = m.ChuteNeige = 0; break;
                    case "fonte": m.NeigeSol = 4; m.NeigeRecente = m.ChuteNeige = 0; m.Temperature = 5; break;
                    default:
                        string[] p = mot.Split('=');
                        double v;
                        if (p[0] == "date") break;
                        if (p.Length != 2 || !double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) { erreur = mot; return null; }
                        if (p[0] == "t") m.Temperature = v;
                        else if (p[0] == "sol") m.NeigeSol = v;
                        else if (p[0] == "recente") m.NeigeRecente = v;
                        else if (p[0] == "nuages") m.Nuages = Points.Borne(v / 100, 0, 1);
                        else if (p[0] == "vent") { m.Vent = Math.Abs(v); m.SensVent = v < 0 ? -1 : 1; }
                        else if (p[0] == "lune") m.Lune = Points.Borne(v, 0, 1);
                        else { erreur = mot; return null; }
                        break;
                }
            }
            return m;
        }

        static void Secher(Meteo m) { m.Pluie = m.ChuteNeige = m.Brouillard = 0; }
        static void Mouiller(Meteo m) { m.Nuages = 0.95; m.Temperature = Math.Max(m.Temperature, 3); }
        static void Neiger(Meteo m, double force, double sol)
        {
            m.ChuteNeige = force; m.Nuages = 0.9; m.NeigeSol = Math.Max(m.NeigeSol, sol); m.NeigeRecente = Math.Max(m.NeigeRecente, sol * 0.7);
            m.Temperature = Math.Min(m.Temperature, -2);
        }

        // ---------------- La vraie meteo ----------------
        static readonly string Memoire = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "meteo.json");

        // Peut prendre quelques secondes : toujours appelee hors du fil principal. Null si ca ne marche pas.
        public static Meteo Telecharger()
        {
            var m = Demander();
            if (m != null) return m;
            System.Threading.Thread.Sleep(3000);      // un accroc du reseau : un deuxieme essai, puis on fait sans
            return Demander();
        }

        public static string Erreur = "";             // pour l'apercu

        static Meteo Demander()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;      // TLS 1.2
                var demande = (HttpWebRequest)WebRequest.Create("https://api.open-meteo.com/v1/forecast?latitude=" + Latitude + "&longitude=" + Longitude
                    + "&current=temperature_2m,rain,showers,snowfall,snow_depth,weather_code,cloud_cover,visibility,wind_speed_10m,wind_direction_10m"
                    + "&daily=snowfall_sum,sunrise&past_days=3&forecast_days=2&timezone=auto");
                demande.Timeout = demande.ReadWriteTimeout = Delai;
                string json;
                using (var reponse = demande.GetResponse())
                using (var lecteur = new StreamReader(reponse.GetResponseStream(), Encoding.UTF8)) json = lecteur.ReadToEnd();
                var m = Lire(json, DateTime.Now);
                if (m == null) return null;
                m.Source = "en direct";
                try { File.WriteAllText(Memoire, json); } catch (Exception) { }
                return m;
            }
            catch (Exception e) { Erreur = e.Message; return null; }
        }

        // La derniere reponse connue, prudente si elle a vieilli ; sinon le calendrier.
        public static Meteo DeMemoire()
        {
            try
            {
                if (File.Exists(Memoire))
                {
                    double heures = (DateTime.UtcNow - File.GetLastWriteTimeUtc(Memoire)).TotalHours;
                    var m = heures < 72 ? Lire(File.ReadAllText(Memoire), DateTime.Now) : null;
                    if (m != null)
                    {
                        m.Source = "memoire";
                        if (heures > 3) { Secher(m); m.Nuages = 0.35; }      // la neige au sol reste, pas l'averse
                        return m;
                    }
                }
            }
            catch (Exception) { }
            return DuCalendrier(DateTime.Now);
        }

        static double Nombre(string bloc, string nom, double absent)
        {
            var r = Regex.Match(bloc, "\"" + nom + "\"\\s*:\\s*(-?[0-9.]+(?:[eE][-+]?[0-9]+)?)");
            double v;
            return r.Success && double.TryParse(r.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : absent;
        }

        static List<double> Liste(string bloc, string nom)
        {
            var liste = new List<double>();
            var r = Regex.Match(bloc, "\"" + nom + "\"\\s*:\\s*\\[([^\\]]*)\\]");
            if (r.Success)
                foreach (string s in r.Groups[1].Value.Split(','))
                {
                    double v;
                    liste.Add(double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0);
                }
            return liste;
        }

        static Meteo Lire(string json, DateTime date)
        {
            var actuel = Regex.Match(json, "\"current\"\\s*:\\s*\\{([^}]*)\\}");
            var jours = Regex.Match(json, "\"daily\"\\s*:\\s*\\{([^}]*)\\}");
            if (!actuel.Success) return null;
            string a = actuel.Groups[1].Value, j = jours.Groups[1].Value;
            double temperature = Nombre(a, "temperature_2m", double.NaN);
            if (double.IsNaN(temperature)) return null;

            var m = new Meteo { Date = date, Saison = SaisonDe(date), Fete = Calendrier.FeteDe(date), Lune = PhaseLune(date.ToUniversalTime()), Temperature = temperature };
            int code = (int)Nombre(a, "weather_code", 0);
            // Les quantites valent pour l'intervalle (15 minutes) : on les ramene a l'heure.
            double parHeure = 3600 / Math.Max(60, Nombre(a, "interval", 900));
            m.ChuteNeige = Nombre(a, "snowfall", 0) * parHeure;
            m.Pluie = (Nombre(a, "rain", 0) + Nombre(a, "showers", 0)) * parHeure;
            if (code >= 71 && code <= 77 || code == 85 || code == 86) m.ChuteNeige = Math.Max(m.ChuteNeige, code == 75 || code == 86 ? 2.5 : code == 73 ? 1 : 0.3);
            if (code >= 51 && code <= 57) m.Pluie = Math.Max(m.Pluie, 0.4);
            if (code >= 61 && code <= 67 || code >= 80 && code <= 82) m.Pluie = Math.Max(m.Pluie, code == 65 || code == 82 ? 7 : code == 63 || code == 81 ? 3 : 1);
            if (code >= 95) m.Pluie = Math.Max(m.Pluie, 4);

            // Le dernier jour de la liste est demain : on n'en garde que le lever du soleil.
            var neiges = Liste(j, "snowfall_sum");
            for (int i = 0; i < neiges.Count - 1; i++) m.NeigeRecente += neiges[i];
            foreach (Match lever in Regex.Matches(Regex.Match(j, "\"sunrise\"\\s*:\\s*\\[([^\\]]*)\\]").Groups[1].Value, "\"([^\"]+)\""))
            {
                DateTime l;
                if (DateTime.TryParse(lever.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out l)) m.Levers.Add(l);
            }
            m.NeigeSol = Nombre(a, "snow_depth", temperature < 0 ? m.NeigeRecente / 100 : 0) * 100;
            m.NeigeRecente = Math.Min(m.NeigeRecente, m.NeigeSol * 1.6);      // ce qui a fondu n'est plus dans les arbres
            m.Nuages = Points.Borne(Nombre(a, "cloud_cover", 40) / 100, 0, 1);
            if (code == 45 || code == 48) m.Brouillard = 0.85;
            else if (m.Pluie == 0 && m.ChuteNeige == 0) m.Brouillard = Points.Borne(0.8 - Nombre(a, "visibility", 20000) / 4000, 0, 0.8);
            m.Vent = Nombre(a, "wind_speed_10m", 8);
            m.SensVent = Math.Sin(Nombre(a, "wind_direction_10m", 270) * Math.PI / 180) > 0 ? -1 : 1;   // direction d'ou il vient
            // La vraie meteo l'emporte sur le calendrier : un mois d'avril glacial reste l'hiver.
            if (m.Saison != Saison.Ete && m.NeigeSol > 18 && m.Temperature < -2) m.Saison = Saison.Hiver;
            return m;
        }
    }
}
