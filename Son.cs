// Silence du mode nuit : tout est coupe, sauf les applications d'appel (Teams, Zoom, Mobile connecte...).
// Chrome reste audible seulement si une fenetre Meet est ouverte (Chrome n'a qu'un seul bouton de son).
// Tout est note dans son-avant.txt pour etre remis exactement comme avant.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ModeNuit
{
    static class Son
    {
        const float VolumeAppel = 0.8f;   // volume minimum pour qu'un appel te reveille

        static readonly string Memoire = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "son-avant.txt");
        static readonly string[] Appels = { "ms-teams", "teams", "zoom", "phoneexperiencehost", "skype" };

        // ---- Acces au melangeur de son de Windows (l'ordre des fonctions est impose) ----
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerateur { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flux, int etats, out IMMDeviceCollection liste);
            [PreserveSig] int GetDefaultAudioEndpoint(int flux, int role, out IMMDevice appareil);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out int nombre);
            [PreserveSig] int Item(int i, out IMMDevice appareil);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int contexte, IntPtr parametres, [MarshalAs(UnmanagedType.IUnknown)] out object objet);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr a);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr a);
            [PreserveSig] int GetChannelCount(out int n);
            [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid contexte);
            [PreserveSig] int SetMasterVolumeLevelScalar(float niveau, ref Guid contexte);
            [PreserveSig] int GetMasterVolumeLevel(out float db);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float niveau);
            [PreserveSig] int SetChannelVolumeLevel(int c, float db, ref Guid contexte);
            [PreserveSig] int SetChannelVolumeLevelScalar(int c, float niveau, ref Guid contexte);
            [PreserveSig] int GetChannelVolumeLevel(int c, out float db);
            [PreserveSig] int GetChannelVolumeLevelScalar(int c, out float niveau);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muet, ref Guid contexte);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muet);
        }

        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionManager2
        {
            [PreserveSig] int GetAudioSessionControl(IntPtr guid, int drapeaux, out IntPtr controle);
            [PreserveSig] int GetSimpleAudioVolume(IntPtr guid, int drapeaux, out IntPtr volume);
            [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator liste);
        }

        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionEnumerator
        {
            [PreserveSig] int GetCount(out int nombre);
            [PreserveSig] int GetSession(int i, out IAudioSessionControl2 session);
        }

        [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionControl2
        {
            [PreserveSig] int GetState(out int etat);
            [PreserveSig] int GetDisplayName(out IntPtr nom);
            [PreserveSig] int SetDisplayName(IntPtr nom, IntPtr contexte);
            [PreserveSig] int GetIconPath(out IntPtr chemin);
            [PreserveSig] int SetIconPath(IntPtr chemin, IntPtr contexte);
            [PreserveSig] int GetGroupingParam(out Guid g);
            [PreserveSig] int SetGroupingParam(IntPtr g, IntPtr contexte);
            [PreserveSig] int RegisterAudioSessionNotification(IntPtr n);
            [PreserveSig] int UnregisterAudioSessionNotification(IntPtr n);
            [PreserveSig] int GetSessionIdentifier(out IntPtr id);
            [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
            [PreserveSig] int GetProcessId(out uint pid);
            [PreserveSig] int IsSystemSoundsSession();
        }

        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISimpleAudioVolume
        {
            [PreserveSig] int SetMasterVolume(float niveau, ref Guid contexte);
            [PreserveSig] int GetMasterVolume(out float niveau);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muet, ref Guid contexte);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muet);
        }

        // ---- Qui fait le son ? Teams joue ses sons par un programme enfant : on remonte aux parents. ----
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCESSENTRY32
        {
            public uint Taille, Usage, Id; public IntPtr Tas; public uint Module, Fils, Parent; public int Priorite; public uint Drapeaux;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Nom;
        }
        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint quoi, uint id);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref PROCESSENTRY32 p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref PROCESSENTRY32 p);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        delegate bool FenetreProc(IntPtr h, IntPtr d);
        [DllImport("user32.dll")] static extern bool EnumWindows(FenetreProc p, IntPtr d);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);

        static Dictionary<uint, PROCESSENTRY32> Programmes()
        {
            var tous = new Dictionary<uint, PROCESSENTRY32>();
            IntPtr h = CreateToolhelp32Snapshot(2, 0);
            var p = new PROCESSENTRY32();
            p.Taille = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
            if (Process32FirstW(h, ref p)) do { tous[p.Id] = p; } while (Process32NextW(h, ref p));
            CloseHandle(h);
            return tous;
        }

        static string Court(string nom)
        {
            return nom.ToLowerInvariant().Replace(".exe", "");
        }

        static bool MeetOuvert()
        {
            bool trouve = false;
            EnumWindows(delegate(IntPtr h, IntPtr d)
            {
                var s = new StringBuilder(300);
                GetWindowText(h, s, s.Capacity);
                string t = s.ToString();
                if (t.StartsWith("Meet - ", StringComparison.Ordinal) || t.StartsWith("Meet – ", StringComparison.Ordinal) || t.Contains("Google Meet")) trouve = true;
                return true;
            }, IntPtr.Zero);
            return trouve;
        }

        static bool EstUnAppel(uint pid, Dictionary<uint, PROCESSENTRY32> tous, bool meet)
        {
            for (int i = 0; i < 6 && tous.ContainsKey(pid); i++)
            {
                string nom = Court(tous[pid].Nom);
                if (Array.IndexOf(Appels, nom) >= 0) return true;
                if (meet && nom == "chrome") return true;
                pid = tous[pid].Parent;
            }
            return false;
        }

        // ---- Parcours des sorties de son ----
        static void Sessions(Action<string, uint, ISimpleAudioVolume> action, Dictionary<uint, PROCESSENTRY32> tous)
        {
            var enumerateur = (IMMDeviceEnumerator)new Enumerateur();
            IMMDeviceCollection sorties;
            if (enumerateur.EnumAudioEndpoints(0, 1, out sorties) != 0) return;
            int n;
            sorties.GetCount(out n);
            for (int i = 0; i < n; i++)
            {
                IMMDevice appareil;
                object o;
                var iid = typeof(IAudioSessionManager2).GUID;
                if (sorties.Item(i, out appareil) != 0 || appareil.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) continue;
                IAudioSessionEnumerator liste;
                if (((IAudioSessionManager2)o).GetSessionEnumerator(out liste) != 0) continue;
                int combien;
                liste.GetCount(out combien);
                for (int s = 0; s < combien; s++)
                {
                    IAudioSessionControl2 session;
                    if (liste.GetSession(s, out session) != 0) continue;
                    uint pid;
                    session.GetProcessId(out pid);
                    string nom = session.IsSystemSoundsSession() == 0 ? "sons-windows"
                               : tous.ContainsKey(pid) ? Court(tous[pid].Nom) : null;
                    if (nom != null) action(nom, pid, (ISimpleAudioVolume)session);
                }
            }
        }

        static IAudioEndpointVolume VolumeGeneral()
        {
            var enumerateur = (IMMDeviceEnumerator)new Enumerateur();
            IMMDevice appareil;
            object o;
            var iid = typeof(IAudioEndpointVolume).GUID;
            if (enumerateur.GetDefaultAudioEndpoint(0, 1, out appareil) != 0 || appareil.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return null;
            return (IAudioEndpointVolume)o;
        }

        static HashSet<string> Notes()
        {
            return File.Exists(Memoire) ? new HashSet<string>(File.ReadAllLines(Memoire)) : new HashSet<string>();
        }

        static readonly object verrou = new object();
        static System.Threading.Timer minuterie;

        // Chaque seconde : un nouveau programme qui veut faire du bruit est coupe.
        public static void Demarrer()
        {
            lock (verrou) minuterie = new System.Threading.Timer(delegate { lock (verrou) if (minuterie != null) Silence(); }, null, 0, 1000);
        }

        static void Silence()
        {
            try
            {
                var notes = Notes();
                int avant = notes.Count;
                bool generalNote = false;
                foreach (string l in notes) if (l.StartsWith("general-volume=")) generalNote = true;
                Guid rien = Guid.Empty;

                // Le volume general doit rester assez fort pour les appels.
                var general = VolumeGeneral();
                if (general != null)
                {
                    bool muet;
                    float niveau;
                    general.GetMute(out muet);
                    general.GetMasterVolumeLevelScalar(out niveau);
                    if (!generalNote)
                    {
                        notes.Add("general-muet=" + (muet ? "1" : "0"));
                        notes.Add("general-volume=" + niveau.ToString(CultureInfo.InvariantCulture));
                    }
                    if (muet) general.SetMute(false, ref rien);
                    if (niveau < VolumeAppel) general.SetMasterVolumeLevelScalar(VolumeAppel, ref rien);
                }

                var tous = Programmes();
                bool meet = MeetOuvert();
                Sessions(delegate(string nom, uint pid, ISimpleAudioVolume volume)
                {
                    bool muet;
                    volume.GetMute(out muet);
                    if (nom != "sons-windows" && EstUnAppel(pid, tous, meet))
                    {
                        // Un appel doit s'entendre, meme si l'application avait ete coupee par nous.
                        if (muet && notes.Contains("coupe=" + nom)) volume.SetMute(false, ref rien);
                        return;
                    }
                    if (!muet)
                    {
                        notes.Add("coupe=" + nom);
                        volume.SetMute(true, ref rien);
                    }
                }, tous);

                if (notes.Count != avant || !File.Exists(Memoire)) File.WriteAllLines(Memoire, new List<string>(notes).ToArray());
            }
            catch (Exception) { }
        }

        public static void Restaurer()
        {
            lock (verrou)
            {
                if (minuterie != null) { minuterie.Dispose(); minuterie = null; }
                Remettre();
            }
        }

        static void Remettre()
        {
            try
            {
                if (!File.Exists(Memoire)) return;
                var notes = Notes();
                var restants = new HashSet<string>();
                foreach (string l in notes) if (l.StartsWith("coupe=")) restants.Add(l);
                var rendus = new HashSet<string>();
                Guid rien = Guid.Empty;

                Sessions(delegate(string nom, uint pid, ISimpleAudioVolume volume)
                {
                    if (!notes.Contains("coupe=" + nom)) return;
                    volume.SetMute(false, ref rien);
                    rendus.Add("coupe=" + nom);
                }, Programmes());

                var general = VolumeGeneral();
                foreach (string l in notes)
                {
                    float v;
                    if (general == null) break;
                    if (l.StartsWith("general-volume=") && float.TryParse(l.Substring(15), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                        general.SetMasterVolumeLevelScalar(v, ref rien);
                    if (l == "general-muet=1") general.SetMute(true, ref rien);
                }

                // Un programme ferme pendant la nuit sera remis au prochain passage.
                restants.ExceptWith(rendus);
                if (restants.Count == 0) File.Delete(Memoire);
                else File.WriteAllLines(Memoire, new List<string>(restants).ToArray());
            }
            catch (Exception) { }
        }
    }
}
