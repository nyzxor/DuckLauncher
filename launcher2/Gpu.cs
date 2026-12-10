// Duck Launcher: which graphics card this PC has. LarpCity ships one package for NVIDIA cards and another for AMD
// Radeon; the launcher uses the card to prefer the matching package, to offer the right presets (DLSS or FSR) and
// to say so on the Home page.
//
// Read from the registry's display-adapter class, where each driver leaves its name, its PCI id and the card's
// memory as a 64-bit number (WMI's AdapterRAM stops at 4 GB).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DuckLauncher2
{
    static class Gpu
    {
        public class Card
        {
            public string Name = "";
            public string Vendor = "";   // "nvidia", "amd", "intel" or "" (unknown, or a virtual adapter)
            public long VramMb;
            public bool Dedicated { get { return Vendor == "nvidia" || Vendor == "amd"; } }
        }

        static Card best;
        // The card the game would run on: an NVIDIA or AMD one before anything else, and of those the one with the
        // most memory (so a Ryzen's built-in Radeon does not win over the card beside it). Never null.
        public static Card Best
        {
            get
            {
                if (best == null) best = Pick(Read());
                return best;
            }
        }

        public static Card Pick(IEnumerable<Card> cards)
        {
            return cards.OrderByDescending(c => c.Dedicated).ThenByDescending(c => c.VramMb).FirstOrDefault() ?? new Card();
        }

        public static string VendorOf(string deviceId)
        {
            string id = (deviceId ?? "").ToLowerInvariant();
            return id.Contains("ven_10de") ? "nvidia" : id.Contains("ven_1002") ? "amd" : id.Contains("ven_8086") ? "intel" : "";
        }

        static List<Card> Read()
        {
            var found = new List<Card>();
            try
            {
                using (var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (cls == null) return found;
                    foreach (var sub in cls.GetSubKeyNames())
                    {
                        if (!Regex.IsMatch(sub, @"^\d{4}$")) continue;
                        try
                        {
                            using (var k = cls.OpenSubKey(sub))
                            {
                                string name = k.GetValue("DriverDesc") as string ?? "";
                                if (name.Length == 0) continue;
                                long bytes = 0;
                                object q = k.GetValue("HardwareInformation.qwMemorySize");
                                if (q is long) bytes = (long)q;
                                else if (q is byte[] && ((byte[])q).Length >= 8) bytes = BitConverter.ToInt64((byte[])q, 0);
                                else
                                {
                                    object m = k.GetValue("HardwareInformation.MemorySize");
                                    if (m is int) bytes = (uint)(int)m;
                                    else if (m is byte[] && ((byte[])m).Length >= 4) bytes = BitConverter.ToUInt32((byte[])m, 0);
                                }
                                found.Add(new Card { Name = name.Trim(), Vendor = VendorOf(k.GetValue("MatchingDeviceId") as string), VramMb = Math.Max(0, bytes) / (1024 * 1024) });
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return found;
        }
    }
}
