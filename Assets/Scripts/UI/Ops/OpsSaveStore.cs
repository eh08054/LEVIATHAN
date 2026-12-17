using System;
using System.IO;
using System.Linq;
using Sector.Ops;
using UnityEngine;

namespace Sector.UI
{
    // Save slots for the operations game, under persistentDataPath (sector_ops_save_<slot>.txt, slots 1..SlotCount).
    // A game lives in one slot (Current): the monthly settlement, the menu's 저장, going back to the title and quitting
    // all write there. The old single save (sector_ops_save.txt) moves into slot 1 the first time the slots are read.
    public static class OpsSaveStore
    {
        public const int SlotCount = 5;

        // the slot the running game saves into
        public static int Current = 1;

        static string Dir => Application.persistentDataPath;

        public static string PathOf(int slot) => Path.Combine(Dir, $"sector_ops_save_{slot}.txt");

        static void Migrate()
        {
            try
            {
                var legacy = Path.Combine(Dir, "sector_ops_save.txt");
                if (File.Exists(legacy) && !File.Exists(PathOf(1)))
                    File.Move(legacy, PathOf(1));
            }
            catch (IOException exception)
            {
                Debug.LogWarning($"Old save could not be moved: {exception.Message}");
            }
        }

        public static bool Exists(int slot)
        {
            Migrate();
            return File.Exists(PathOf(slot));
        }

        public static DateTime? SavedAt(int slot) => Exists(slot) ? File.GetLastWriteTime(PathOf(slot)) : (DateTime?)null;

        // the slot saved most recently, 0 when there is none
        public static int Latest() =>
            Enumerable.Range(1, SlotCount).Where(Exists).OrderByDescending(s => SavedAt(s)).FirstOrDefault();

        public static int FirstEmpty() => Enumerable.Range(1, SlotCount).FirstOrDefault(s => !Exists(s));

        public static OpsSession Load(int slot)
        {
            try
            {
                return Exists(slot) ? OpsSession.Load(File.ReadAllText(PathOf(slot))) : null;
            }
            catch (IOException exception)
            {
                Debug.LogWarning($"Save could not be read: {exception.Message}");
                return null;
            }
        }

        public static bool Save(OpsSession session) => Save(Current, session);

        public static bool Save(int slot, OpsSession session)
        {
            try
            {
                File.WriteAllText(PathOf(slot), session.Save());
                return true;
            }
            catch (IOException exception)
            {
                Debug.LogWarning($"Save could not be written: {exception.Message}");
                return false;
            }
        }

        // The player's profile, kept apart from the slots: whether the first game's tutorial was finished (OpsTutorial.cs).
        static string ProfilePath => Path.Combine(Dir, "sector_profile.txt");

        public static bool TutorialDone
        {
            get
            {
                try
                {
                    return File.Exists(ProfilePath) && File.ReadAllText(ProfilePath).Contains("tutorial=done");
                }
                catch (IOException)
                {
                    return false;
                }
            }
            set
            {
                try
                {
                    if (value)
                        File.WriteAllText(ProfilePath, "tutorial=done\n");
                    else if (File.Exists(ProfilePath))
                        File.Delete(ProfilePath);
                }
                catch (IOException exception)
                {
                    Debug.LogWarning($"Profile could not be written: {exception.Message}");
                }
            }
        }

        public static void Delete(int slot)
        {
            try
            {
                if (Exists(slot))
                    File.Delete(PathOf(slot));
            }
            catch (IOException exception)
            {
                Debug.LogWarning($"Save could not be deleted: {exception.Message}");
            }
        }
    }
}
