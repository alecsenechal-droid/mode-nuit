// Mode nuit. Le soir : ecrans au plus sombre et deux minutes dans un petit monde en points, ou la mascotte
// se prepare a dormir ; puis noir complet. A 6 h, le meme monde se rallume tout doucement avec le lever du soleil.
// Pour sortir : relancer le programme (bouton etoile). Echap ne fait rien, pour ne pas fermer
// le mode nuit quand on s'en sert pour arreter Claude. L'ordinateur reste reveille.
//
// Options :
//   --restaurer                 remet la luminosite et le son
//   --test secondes             montre le vrai mode nuit, puis sort tout seul
//   --apercu image.png [moments] [ecrans]   dessine dans des images, sans toucher aux ecrans (voir Apercu)
// Avec --test ou --apercu :
//   --scene "mots"    saison :  hiver printemps ete automne   (ou date=2026-05-20)
//                     fete :    noel nouvel-an superbowl paques saint-jean halloween   (ou sans-fete)
//                     meteo :   clair nuageux couvert neige neige-forte enneige pluie pluie-forte brouillard vent fonte sans-neige
//                     nombres : t=-12 (degres) sol=25 (cm) nuages=60 (%) vent=40 (km/h) lune=0.5 (0 a 1)
//   --heure 6:45      de 6:00 a 11:59 : le matin a cette heure-la ; sinon le soir
//   --vitesse 60      le soleil et l'horloge avancent 60 fois plus vite
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ModeNuit
{
    static class Reglages
    {
        public const double DureeSoir = 120;        // secondes d'animation avant le noir complet
        public const int LuminositeNuit = 0;        // 0 = le plus bas possible
        public const int HeureReveil = 6;           // les ecrans se rallument a cette heure
        public const double MinutesApparition = 4;  // l'image sort du noir en 4 minutes
        public const double MinutesLumiere = 25;    // la luminosite remonte a celle d'avant en 25 minutes

        // false : le soleil se leve a sa vraie heure. true : le lever est ramene entre 6 h et 7 h.
        public static readonly bool LeverEntre6hEt7h = false;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    static class Natif
    {
        public delegate bool MonitorProc(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PHYSICAL_MONITOR
        {
            public IntPtr Handle;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO { public int Size; public RECT Monitor; public RECT Work; public int Flags; }

        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc proc, IntPtr data);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);

        // Le voile : les clics passent au travers et les captures d'ecran ne le voient pas.
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int index, int valeur);
        [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint couleur, byte opacite, uint drapeaux);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint mode);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int commande);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);

        [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint flags);
        [DllImport("dxva2.dll")] public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);
        [DllImport("dxva2.dll")] public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] PHYSICAL_MONITOR[] list);
        [DllImport("dxva2.dll")] public static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte code, IntPtr type, out uint current, out uint max);
        [DllImport("dxva2.dll")] public static extern bool SetVCPFeature(IntPtr h, byte code, uint value);
        [DllImport("dxva2.dll")] public static extern bool DestroyPhysicalMonitor(IntPtr h);

        public static List<IntPtr> Moniteurs()
        {
            var liste = new List<IntPtr>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr dc, IntPtr r, IntPtr d) { liste.Add(m); return true; }, IntPtr.Zero);
            return liste;
        }
    }

    // Luminosite : le portable passe par Windows, le moniteur externe par le cable.
    static class Lumiere
    {
        static readonly string Memoire = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "luminosite-avant.txt");

        static int LirePortable()
        {
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                    foreach (ManagementObject o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]);
            }
            catch (Exception) { }
            return -1;
        }

        static void EcrirePortable(int valeur)
        {
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods"))
                    foreach (ManagementObject o in s.Get()) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)valeur });
            }
            catch (Exception) { }
        }

        // Appelle l'action pour chaque moniteur externe qui accepte les ordres.
        static void Externes(Action<int, IntPtr, uint> action)
        {
            int numero = 0;
            foreach (IntPtr moniteur in Natif.Moniteurs())
            {
                uint nombre;
                if (!Natif.GetNumberOfPhysicalMonitorsFromHMONITOR(moniteur, out nombre) || nombre == 0) continue;
                var liste = new Natif.PHYSICAL_MONITOR[nombre];
                if (!Natif.GetPhysicalMonitorsFromHMONITOR(moniteur, nombre, liste)) continue;
                foreach (var p in liste)
                {
                    uint actuel, max;
                    if (Natif.GetVCPFeatureAndVCPFeatureReply(p.Handle, 0x10, IntPtr.Zero, out actuel, out max) && max > 0)
                        action(numero++, p.Handle, actuel);
                    Natif.DestroyPhysicalMonitor(p.Handle);
                }
            }
        }

        static readonly object Tour = new object();
        static readonly Dictionary<string, int> dernieres = new Dictionary<string, int>();
        static bool rendue;          // une fois la luminosite rendue, la montee du matin ne touche plus a rien

        // Le matin : une part (0 a 1) du chemin vers les valeurs d'avant. La memoire reste intacte jusqu'a Restaurer.
        public static void Monter(double part)
        {
            lock (Tour)
            {
                if (rendue || !File.Exists(Memoire)) return;
                var valeurs = LireMemoire();
                int v;
                if (valeurs.TryGetValue("portable", out v) && Nouvelle("portable", Entre(v, part))) EcrirePortable(Entre(v, part));
                bool change = false;
                foreach (var paire in valeurs) if (paire.Key != "portable" && Nouvelle(paire.Key, Entre(paire.Value, part))) change = true;
                if (change) Externes(delegate(int n, IntPtr h, uint actuel)
                {
                    int w;
                    if (valeurs.TryGetValue("externe" + n, out w)) Natif.SetVCPFeature(h, 0x10, (uint)Entre(w, part));
                });
            }
        }

        static int Entre(int valeur, double part)
        {
            return (int)Math.Round(Reglages.LuminositeNuit + (valeur - Reglages.LuminositeNuit) * Points.Borne(part, 0, 1));
        }

        static bool Nouvelle(string nom, int valeur)
        {
            int avant;
            if (!dernieres.TryGetValue(nom, out avant)) avant = Reglages.LuminositeNuit;
            dernieres[nom] = valeur;
            return avant != valeur;
        }

        static Dictionary<string, int> LireMemoire()
        {
            var valeurs = new Dictionary<string, int>();
            foreach (string ligne in File.ReadAllLines(Memoire))
            {
                var morceaux = ligne.Split('=');
                int v;
                if (morceaux.Length == 2 && int.TryParse(morceaux[1], out v)) valeurs[morceaux[0]] = v;
            }
            return valeurs;
        }

        public static void Assombrir() { lock (Tour) Baisser(); }

        static void Baisser()
        {
            // Si la memoire existe deja (fermeture brusque), on la garde : elle a les bonnes valeurs.
            if (!File.Exists(Memoire))
            {
                var lignes = new List<string>();
                int portable = LirePortable();
                if (portable >= 0) lignes.Add("portable=" + portable);
                Externes(delegate(int n, IntPtr h, uint actuel) { lignes.Add("externe" + n + "=" + actuel); });
                File.WriteAllLines(Memoire, lignes.ToArray());
            }
            EcrirePortable(Reglages.LuminositeNuit);
            Externes(delegate(int n, IntPtr h, uint actuel) { Natif.SetVCPFeature(h, 0x10, (uint)Reglages.LuminositeNuit); });
        }

        public static void Restaurer()
        {
            lock (Tour) { rendue = true; Rendre(); }
        }

        static void Rendre()
        {
            if (!File.Exists(Memoire)) return;
            var valeurs = LireMemoire();
            int portable;
            if (valeurs.TryGetValue("portable", out portable)) EcrirePortable(portable);
            bool toutOk = true;
            Externes(delegate(int n, IntPtr h, uint actuel)
            {
                int v;
                if (!valeurs.TryGetValue("externe" + n, out v)) return;
                if (!Natif.SetVCPFeature(h, 0x10, (uint)v))
                {
                    Thread.Sleep(200);
                    if (!Natif.SetVCPFeature(h, 0x10, (uint)v)) toutOk = false;
                }
            });
            if (toutOk) File.Delete(Memoire);
        }
    }

    // ------------------------------------------------------------------
    //  Outils de dessin : tout est fait de petits points ronds sur une grille.
    // ------------------------------------------------------------------
    static class Points
    {
        public const int Pas = 10;          // un point tous les 10 pixels
        const int Niveaux = 24;
        static readonly byte[][] masques = Fabriquer();

        static byte[][] Fabriquer()
        {
            var m = new byte[Niveaux][];
            for (int n = 0; n < Niveaux; n++)
            {
                double rayon = 0.6 + n * 4.2 / (Niveaux - 1);
                m[n] = new byte[Pas * Pas];
                for (int y = 0; y < Pas; y++)
                    for (int x = 0; x < Pas; x++)
                    {
                        double d = Math.Sqrt((x - 4.5) * (x - 4.5) + (y - 4.5) * (y - 4.5));
                        m[n][y * Pas + x] = (byte)(255 * Math.Max(0, Math.Min(1, rayon - d + 0.5)));
                    }
            }
            return m;
        }

        // Un point de la grille ; (x0, y0) = coin de sa case dans l'image.
        public static void Poser(int[] image, int largeur, int hauteur, int x0, int y0, double rayon, int r, int v, int b)
        {
            int n = (int)Math.Round((rayon - 0.6) * (Niveaux - 1) / 4.2);
            byte[] m = masques[n < 0 ? 0 : n >= Niveaux ? Niveaux - 1 : n];
            for (int y = 0; y < Pas; y++)
            {
                int py = y0 + y;
                if (py < 0 || py >= hauteur) continue;
                for (int x = 0; x < Pas; x++)
                {
                    int px = x0 + x, a = m[y * Pas + x];
                    if (a == 0 || px < 0 || px >= largeur) continue;
                    image[py * largeur + px] = a << 24 | (r * a / 255) << 16 | (v * a / 255) << 8 | (b * a / 255);
                }
            }
        }

        // Un rond de n'importe quelle taille (horloge).
        public static void Rond(int[] image, int largeur, int hauteur, double cx, double cy, double rayon, int gris)
        {
            for (int y = Math.Max(0, (int)(cy - rayon - 1)); y <= Math.Min(hauteur - 1, (int)(cy + rayon + 1)); y++)
                for (int x = Math.Max(0, (int)(cx - rayon - 1)); x <= Math.Min(largeur - 1, (int)(cx + rayon + 1)); x++)
                {
                    double d = Math.Sqrt((x + 0.5 - cx) * (x + 0.5 - cx) + (y + 0.5 - cy) * (y + 0.5 - cy));
                    int a = (int)(255 * Math.Max(0, Math.Min(1, rayon - d + 0.5)));
                    if (a > 0) image[y * largeur + x] = a << 24 | (gris * a / 255) * 0x010101;
                }
        }

        public static BitmapSource Image(int[] pixels, int largeur, int hauteur)
        {
            var i = BitmapSource.Create(largeur, hauteur, 96, 96, PixelFormats.Pbgra32, null, pixels, largeur * 4);
            i.Freeze();
            return i;
        }

        // Gros pixels parfaitement nets, peu importe comment Windows agrandit les images.
        public static void Agrandir(int[] source, int largeur, int hauteur, int k, int[] sortie)
        {
            int l = largeur * k;
            for (int y = 0; y < hauteur; y++)
            {
                for (int x = 0; x < largeur; x++)
                    for (int i = 0; i < k; i++) sortie[y * k * l + x * k + i] = source[y * largeur + x];
                for (int j = 1; j < k; j++) Array.Copy(sortie, y * k * l, sortie, (y * k + j) * l, l);
            }
        }

        public static double Borne(double v, double min, double max) { return v < min ? min : v > max ? max : v; }
        public static double Doux(double v) { v = Borne(v, 0, 1); return v * v * (3 - 2 * v); }
    }

    // ------------------------------------------------------------------
    //  La forme reelle : l'ensemble des ecrans, en pixels du bureau.
    // ------------------------------------------------------------------
    class Terrain
    {
        public readonly List<Int32Rect> Ecrans = new List<Int32Rect>();
        public readonly Int32Rect Principal, Autre, Tout;   // Autre = Principal s'il n'y a qu'un ecran


        public Terrain(List<Int32Rect> ecrans, int principal)
        {
            Ecrans.AddRange(ecrans);
            Principal = Autre = ecrans[principal];
            int g = int.MaxValue, h = int.MaxValue, d = int.MinValue, b = int.MinValue;
            for (int i = 0; i < ecrans.Count; i++)
            {
                var e = ecrans[i];
                if (i != principal && Autre == Principal) Autre = e;
                g = Math.Min(g, e.X); h = Math.Min(h, e.Y);
                d = Math.Max(d, e.X + e.Width); b = Math.Max(b, e.Y + e.Height);
            }
            Tout = new Int32Rect(g, h, d - g, b - h);
        }

        // Bas de l'ecran le plus bas a cet endroit (adouci : le paysage monte en pente d'un ecran a l'autre).
        double BasBrut(double x)
        {
            double bas = double.MinValue;
            foreach (var e in Ecrans)
                if (x >= e.X && x < e.X + e.Width) bas = Math.Max(bas, e.Y + e.Height);
            return bas == double.MinValue ? Principal.Y + Principal.Height : bas;
        }

        public double Sol(double x)
        {
            double somme = 0;
            for (int i = -8; i <= 8; i++)
                somme += BasBrut(Points.Borne(x + i * 50, Tout.X, Tout.X + Tout.Width - 1));
            return somme / 17;
        }
    }

    static class Programme
    {
        static readonly List<Window> fenetres = new List<Window>();
        static readonly List<Vitre> vitres = new List<Vitre>();
        static volatile bool fini;

        [STAThread]
        static void Main(string[] args)
        {
            string erreur;
            args = LireOptions(args, out erreur);
            if (args.Length > 0 && args[0] == "--restaurer") { Lumiere.Restaurer(); Son.Restaurer(); return; }
            bool apercu = args.Length > 1 && args[0] == "--apercu";
            if (erreur != null)
            {
                // Une faute de frappe dans un essai : on le dit au lieu de montrer autre chose.
                if (apercu) { Console.Error.WriteLine("Mot inconnu : " + erreur); Environment.Exit(2); }
                MessageBox.Show("Je ne connais pas « " + erreur + " ».\nLa liste des mots est au début de ModeNuit.cs.", "Mode nuit");
                return;
            }
            if (apercu) { Apercu(args); return; }
            double essai = 0;
            if (args.Length > 1 && args[0] == "--test") double.TryParse(args[1], NumberStyles.Any, CultureInfo.InvariantCulture, out essai);

            // Une seule copie : relancer le programme (bouton etoile) ferme celle qui roule.
            bool premier;
            var verrou = new Mutex(true, @"Local\ModeNuit", out premier);
            var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ModeNuitFermer");
            if (!premier) { signal.Set(); return; }

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Quitter("erreur " + e.Exception); };
            app.SessionEnding += delegate { Quitter("fermeture de Windows"); };
            Noter("ouvert " + string.Join(" ", args));
            var chrono = Stopwatch.StartNew();

            // Tout de suite avec la derniere meteo connue ; la nouvelle arrive en fondu, si elle arrive.
            debutHeure = Maintenant();
            var terrain = LireEcrans();
            bool matin = heureForcee != null && EstMatin(debutHeure);
            DateTime reveil = matin ? debutHeure.Date.AddHours(Reglages.HeureReveil) : ProchainReveil(debutHeure);
            var scene = new Scene(terrain, Environment.TickCount, sceneForcee ?? Meteo.DeMemoire(), matin, reveil, debutHeure);
            double debutPhase = 0;                               // en secondes du chrono
            for (int i = 0; i < terrain.Ecrans.Count; i++) Ouvrir(scene, terrain.Ecrans[i], i);
            if (matin) MonterLumiere(reveil);
            Action rafraichir = delegate
            {
                if (sceneForcee != null) return;
                var cible = scene;
                var fil = new Thread(delegate()
                {
                    var m = Meteo.Telecharger();
                    if (m == null || m.Cle() == cible.Meteo.Cle()) return;
                    var d = new Decor(terrain, m);
                    foreach (var e in terrain.Ecrans) d.Preparer(e, cible.Matin);
                    app.Dispatcher.BeginInvoke(new Action(delegate { cible.Changer(m, d); }));
                });
                fil.IsBackground = true; fil.Priority = ThreadPriority.BelowNormal;
                fil.Start();
            };
            rafraichir();

            ThreadPool.RegisterWaitForSingleObject(signal, delegate
            {
                if (chrono.Elapsed.TotalSeconds > 1.5) app.Dispatcher.BeginInvoke(new Action(delegate { Quitter("bouton étoile (relancé)"); }));
            }, null, -1, false);

            // Garde l'ordinateur et l'affichage reveilles tant que le mode nuit roule.
            Natif.SetThreadExecutionState(0x80000000 | 0x00000001 | 0x00000002);

            app.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(Lumiere.Assombrir));

            // Silence sauf les appels, et Teams ouvert pour qu'un appel puisse sonner.
            Son.Demarrer();
            OuvrirTeams();

            // Le dessin suit l'ecran (environ 30 images par seconde ; 15 le matin quand elle ne marche pas).
            TimeSpan derniere = TimeSpan.MinValue;
            EventHandler image = delegate(object s, EventArgs e)
            {
                TimeSpan instant = ((RenderingEventArgs)e).RenderingTime;
                if (derniere != TimeSpan.MinValue && (instant - derniere).TotalMilliseconds < (scene.Calme ? 62 : 30)) return;
                bool premiere = derniere == TimeSpan.MinValue;
                derniere = instant;
                double t = chrono.Elapsed.TotalSeconds - debutPhase;
                if (!scene.Matin && t >= Reglages.DureeSoir) return;
                scene.Avancer(t, Maintenant());
                foreach (var v in vitres) v.Dessiner(premiere);
            };
            CompositionTarget.Rendering += image;

            // Le deroulement ne depend pas du dessin : cette minuterie eteint et rallume aux heures prevues.
            bool noir = false, meteoDuMatin = false;
            double prochaineMeteo = 1800;
            var minuterie = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(250) };
            minuterie.Tick += delegate
            {
                double total = chrono.Elapsed.TotalSeconds;
                if (essai > 0 && total >= essai) { Quitter("fin de l'essai"); return; }
                Maintenir();   // meme dans le noir, le voile reste devant
                if (scene.Matin)
                {
                    if (total - debutPhase > prochaineMeteo) { prochaineMeteo += 1800; rafraichir(); }
                    return;
                }
                if (!noir && total >= Reglages.DureeSoir)
                {
                    noir = true;
                    CompositionTarget.Rendering -= image;
                    foreach (var v in vitres) v.Eteindre();   // noir complet, plus aucun dessin
                }
                if (!noir) return;
                DateTime heure = Maintenant();
                if (!meteoDuMatin && heure >= reveil.AddMinutes(-2))
                {
                    // La meteo a change pendant la nuit : on la demande juste avant de rallumer.
                    meteoDuMatin = true;
                    if (sceneForcee == null) ThreadPool.QueueUserWorkItem(delegate { Meteo.Telecharger(); });
                }
                if (heure < reveil) return;
                debutPhase = total;
                scene = new Scene(terrain, Environment.TickCount, sceneForcee ?? Meteo.DeMemoire(), true, reveil, heure);
                vitres.Clear();
                for (int i = 0; i < fenetres.Count; i++)
                {
                    var v = new Vitre(scene, terrain.Ecrans[i]);
                    vitres.Add(v);
                    fenetres[i].Content = v;
                }
                derniere = TimeSpan.MinValue;
                CompositionTarget.Rendering += image;
                MonterLumiere(reveil);
                rafraichir();
            };
            minuterie.Start();
            Natif.SetCursorPos(100000, 100000);   // la souris va se cacher dans un coin

            try { app.Run(); }
            finally { Lumiere.Restaurer(); Son.Restaurer(); }
            GC.KeepAlive(verrou);
            Environment.Exit(0);   // ferme tout de suite : le bouton etoile peut relancer sans attendre
        }

        // ------------------ L'heure, et les options d'essai ------------------
        static Meteo sceneForcee;
        static TimeSpan? heureForcee;
        static double vitesse = 1;
        static DateTime debutHeure;
        static readonly Stopwatch depuisLancement = Stopwatch.StartNew();

        static DateTime Maintenant()
        {
            if (heureForcee == null && vitesse == 1) return DateTime.Now;
            if (debutHeure == default(DateTime))
            {
                DateTime jour = sceneForcee != null ? sceneForcee.Date.Date : DateTime.Now.Date;
                debutHeure = jour + (heureForcee ?? DateTime.Now.TimeOfDay);
                depuisLancement.Restart();
            }
            return debutHeure.AddSeconds(depuisLancement.Elapsed.TotalSeconds * vitesse);
        }

        static bool EstMatin(DateTime h) { return h.Hour >= Reglages.HeureReveil && h.Hour < 12; }

        static DateTime ProchainReveil(DateTime h)
        {
            DateTime r = h.Date.AddHours(Reglages.HeureReveil);
            return r > h ? r : r.AddDays(1);
        }

        // Retire --scene, --heure et --vitesse de la liste, peu importe ou ils sont ecrits.
        static string[] LireOptions(string[] args, out string erreur)
        {
            erreur = null;
            var reste = new List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                if (i + 1 < args.Length && args[i] == "--scene")
                {
                    string faute;
                    sceneForcee = Meteo.Forcer(args[++i], out faute);
                    erreur = erreur ?? faute;
                }
                else if (i + 1 < args.Length && args[i] == "--heure")
                {
                    TimeSpan h;
                    if (TimeSpan.TryParse(args[++i], CultureInfo.InvariantCulture, out h) && h.TotalDays < 1) heureForcee = h; else erreur = args[i];
                }
                else if (i + 1 < args.Length && args[i] == "--vitesse")
                {
                    double v;
                    if (double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0) vitesse = v; else erreur = args[i];
                }
                else reste.Add(args[i]);
            }
            return reste.ToArray();
        }

        // La luminosite remonte par tout petits pas, dans son propre fil (les ecrans repondent lentement).
        static void MonterLumiere(DateTime reveil)
        {
            var fil = new Thread(delegate()
            {
                while (!fini)
                {
                    double part = (Maintenant() - reveil).TotalMinutes / Reglages.MinutesLumiere;
                    try { Lumiere.Monter(Points.Doux(part)); } catch (Exception) { }
                    if (part >= 1) return;
                    Thread.Sleep(vitesse > 1 ? 1000 : 12000);
                }
            });
            fil.IsBackground = true;
            fil.Start();
        }

        static void OuvrirTeams()
        {
            try
            {
                if (Process.GetProcessesByName("ms-teams").Length == 0)
                    Process.Start("ms-teams.exe", "msteams:system-initiated");   // en arriere-plan
            }
            catch (Exception) { }
        }

        // Les clics passent au travers, le voile ne prend jamais le clavier et les captures ne le voient pas.
        static void Voiler(IntPtr h)
        {
            Natif.SetWindowLong(h, -20, Natif.GetWindowLong(h, -20) | 0x80000 | 0x20 | 0x80 | 0x08000000);
            Natif.SetLayeredWindowAttributes(h, 0, 255, 2);
            Natif.SetWindowDisplayAffinity(h, 0x11);
        }

        // Si un outil cache ou minimise le voile, il revient, sans jamais prendre le clavier.
        // On attend 2 secondes avant de le remettre : le temps qu'une capture d'ecran de computer use
        // voie le bureau (la luminosite reste au minimum pendant ce temps).
        static readonly Dictionary<Window, Stopwatch> cachees = new Dictionary<Window, Stopwatch>();

        static void Maintenir()
        {
            foreach (var f in fenetres)
            {
                IntPtr h = new WindowInteropHelper(f).Handle;
                if (!Natif.IsWindowVisible(h) || Natif.IsIconic(h))
                {
                    Stopwatch depuis;
                    if (!cachees.TryGetValue(f, out depuis)) cachees[f] = Stopwatch.StartNew();
                    else if (depuis.ElapsedMilliseconds >= 2000) { Natif.ShowWindow(h, 4); cachees.Remove(f); }
                    continue;
                }
                cachees.Remove(f);
                Natif.SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x13);
            }
        }

        // La disposition reelle des ecrans, en pixels.
        static Terrain LireEcrans()
        {
            var ecrans = new List<Int32Rect>();
            int principal = 0;
            foreach (IntPtr moniteur in Natif.Moniteurs())
            {
                var info = new Natif.MONITORINFO();
                info.Size = Marshal.SizeOf(info);
                if (!Natif.GetMonitorInfo(moniteur, ref info)) continue;
                if ((info.Flags & 1) != 0) principal = ecrans.Count;
                RECT r = info.Monitor;
                ecrans.Add(new Int32Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top));
            }
            return new Terrain(ecrans, principal);
        }

        static void Ouvrir(Scene scene, Int32Rect r, int numero)
        {
            var vitre = new Vitre(scene, r);
            var f = new Window
            {
                Title = "Mode nuit",
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                Background = Brushes.Black,
                ShowInTaskbar = false,
                Topmost = true,
                ShowActivated = false,
                Content = vitre
            };
            Action placer = delegate
            {
                IntPtr h = new WindowInteropHelper(f).Handle;
                Natif.SetWindowPos(h, new IntPtr(-1), r.X, r.Y, r.Width, r.Height, 0x0050);
            };
            f.SourceInitialized += delegate
            {
                Voiler(new WindowInteropHelper(f).Handle);
                placer();
            };
            f.ContentRendered += delegate { placer(); };
            f.Closing += delegate { Quitter("fenêtre fermée"); };
            fenetres.Add(f);
            vitres.Add(vitre);
            f.Show();
        }

        // Petit journal (journal.txt) : quand le mode nuit s'ouvre et pourquoi il se ferme.
        static void Noter(string ligne)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "journal.txt"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + ligne + Environment.NewLine);
            }
            catch (Exception) { }
        }

        static void Quitter(string raison)
        {
            if (fini) return;
            Noter("fermé : " + raison);
            fini = true;
            Lumiere.Restaurer();
            Son.Restaurer();
            Natif.SetThreadExecutionState(0x80000000);
            Application.Current.Shutdown();
        }

        // Dessine l'animation dans des images PNG, sans toucher aux ecrans (pour verifier le look).
        //   --apercu image.png "3;cafe;film:20:0.12" "0,0,1920,1200;1920,0,1920,1080" --scene "hiver neige" --heure 6:45
        // Moments : des secondes, un evenement (fete, marche, admire, brosse, bonnet, baille, salut, couche, dodo,
        // reveil, etire, cafe, assise, clin) apres le moment precedent, ou film:debut:pas = 12 images de la mascotte.
        // Ecrans : ceux branches si on n'ecrit rien ; le premier est le principal. Zone grise = pas d'ecran la.
        static void Apercu(string[] args)
        {
            string[] moments = (args.Length > 2 ? args[2] : "24").Split(';');
            Terrain terrain;
            if (args.Length > 3)
            {
                var ecrans = new List<Int32Rect>();
                foreach (string e in args[3].Split(';')) ecrans.Add(Int32Rect.Parse(e));
                terrain = new Terrain(ecrans, 0);
            }
            else terrain = LireEcrans();

            DateTime debut = Maintenant();
            if (debutHeure == default(DateTime)) debutHeure = debut;
            bool matin = heureForcee != null && EstMatin(debut);
            var meteo = sceneForcee ?? Meteo.Telecharger() ?? Meteo.DeMemoire();
            Console.WriteLine("Meteo " + meteo.Source + " : " + meteo.Resume() + (Meteo.Erreur == "" ? "" : "  (reseau : " + Meteo.Erreur + ")"));
            var scene = new Scene(terrain, 7, meteo, matin, matin ? debut.Date.AddHours(Reglages.HeureReveil) : ProchainReveil(debut), debut);
            Action<double> avancer = delegate(double s) { scene.Avancer(s, debut.AddSeconds(s * vitesse)); };
            var liste = new List<Vitre>();
            foreach (var e in terrain.Ecrans)
            {
                // Le principal a 125 %, comme en vrai ; les autres a 100 %.
                double z = e.Equals(terrain.Principal) ? 1.25 : 1;
                var v = new Vitre(scene, e);
                v.Measure(new Size(e.Width / z, e.Height / z));
                v.Arrange(new Rect(0, 0, e.Width / z, e.Height / z));
                liste.Add(v);
            }
            string racine = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[1])), Path.GetFileNameWithoutExtension(args[1]));
            double t = 0;
            avancer(0);
            foreach (string moment in moments)
            {
                string[] m = moment.Split(':');
                double cible;
                bool film = m[0] == "film";
                if (double.TryParse(film ? m[1] : m[0], NumberStyles.Any, CultureInfo.InvariantCulture, out cible))
                    while (t < cible) avancer(t += 1 / 30.0);
                else
                {
                    double limite = t + 900;
                    do avancer(t += 1 / 30.0);
                    while (t < limite && !(scene.Evenement == m[0] && (m[0] != "clin" || scene.M.Paupiere < 0.1)));
                    for (int i = 0; i < 45 && m[0] != "clin"; i++) avancer(t += 1 / 30.0);
                }
                string nom = racine + "-" + moment.Replace(':', '_') + (cible > 0 ? "" : "-" + t.ToString("0.0", CultureInfo.InvariantCulture) + "s") + ".png";
                if (!film) { Enregistrer(Composer(terrain, liste), nom); continue; }

                const int L = 500, H = 420;
                double pas = double.Parse(m[2], CultureInfo.InvariantCulture);
                var planche = new DrawingVisual();
                using (var dc = planche.RenderOpen())
                    for (int i = 0; i < 12; i++)
                    {
                        var tout = Composer(terrain, liste);
                        int x = (int)Points.Borne(scene.M.X - terrain.Tout.X - L / 2, 0, terrain.Tout.Width - L);
                        int y = (int)Points.Borne(scene.M.Y - terrain.Tout.Y - H / 2 - 20, 0, terrain.Tout.Height - H);
                        dc.DrawImage(new CroppedBitmap(tout, new Int32Rect(x, y, L, H)), new Rect(i % 4 * (L + 4), i / 4 * (H + 4), L, H));
                        for (double fin = t + pas; t < fin - 1e-6; ) avancer(t = Math.Min(fin, t + 1 / 30.0));
                    }
                var image = new RenderTargetBitmap(4 * (L + 4), 3 * (H + 4), 96, 96, PixelFormats.Pbgra32);
                image.Render(planche);
                Enregistrer(image, nom);
            }
        }

        static BitmapSource Composer(Terrain terrain, List<Vitre> liste)
        {
            var visuel = new DrawingVisual();
            using (var dc = visuel.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(70, 70, 80)), null, new Rect(0, 0, terrain.Tout.Width, terrain.Tout.Height));
                for (int i = 0; i < liste.Count; i++)
                {
                    var e = terrain.Ecrans[i];
                    liste[i].Dessiner(true);
                    liste[i].UpdateLayout();
                    double ppp = 96 * e.Width / liste[i].ActualWidth;
                    var image = new RenderTargetBitmap(e.Width, e.Height, ppp, ppp, PixelFormats.Pbgra32);
                    image.Render(liste[i]);
                    dc.DrawImage(image, new Rect(e.X - terrain.Tout.X, e.Y - terrain.Tout.Y, e.Width, e.Height));
                }
            }
            var tout = new RenderTargetBitmap(terrain.Tout.Width, terrain.Tout.Height, 96, 96, PixelFormats.Pbgra32);
            tout.Render(visuel);
            return tout;
        }

        static void Enregistrer(BitmapSource image, string fichier)
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using (var flux = File.Create(fichier)) png.Save(flux);
        }
    }
}