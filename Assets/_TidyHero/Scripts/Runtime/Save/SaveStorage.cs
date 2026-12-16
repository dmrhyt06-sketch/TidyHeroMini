using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TidyHero.Save
{
    /// <summary>
    /// The only place that touches save files. Every path is relative to <see cref="Root"/>
    /// (<c>persistentDataPath/saves/</c>), so one folder holds everything (Steam Auto-Cloud can sync it).
    /// Writes are atomic: write <c>name.tmp</c>, then replace the file and keep the previous one as
    /// <c>name.bak</c>. A Steam package can swap the backend by replacing these methods' bodies.
    /// Thread-safe for different paths (the save system writes from a worker thread).
    /// </summary>
    public static class SaveStorage
    {
        /// <summary>Environment variable that redirects the save root (tests in the Editor; never set in builds).</summary>
        public const string RootEnv = "TIDYHERO_SAVE_ROOT";

        static string persistent;

        // The override is read ONCE per session and then latched: a test that clears TIDYHERO_SAVE_ROOT while the game
        // is still quitting (the quit-save runs a tick later) must never redirect that save into the player's real
        // saves (that overwrote a real slot once). Reset only when the next Play session starts.
        static bool latched;
        static string latchedOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLatch()
        {
            latched = false;
            latchedOverride = null;
        }

        static string Override
        {
            get
            {
                if (!latched)
                {
                    latchedOverride = System.Environment.GetEnvironmentVariable(RootEnv);
                    if (string.IsNullOrEmpty(latchedOverride)) latchedOverride = null;
                    latched = true;
                }
                return latchedOverride;
            }
        }

        /// <summary>Call once on the main thread before any IO (Application.persistentDataPath is main-thread only).</summary>
        public static void Init()
        {
            if (persistent == null) persistent = Application.persistentDataPath;
            _ = Override; // latch the root for this session as early as possible
        }

        /// <summary>True while saves are redirected to a test folder (latched for the session).</summary>
        public static bool IsOverridden => Override != null;

        /// <summary>Absolute save folder: <c>persistentDataPath/saves</c>, or the test override (latched for the session).</summary>
        public static string Root
        {
            get
            {
                string o = Override;
                if (o != null) return o;
                Init();
                return Path.Combine(persistent, "saves");
            }
        }

        /// <summary>Where the pre-slot saves (collection.json, progress.json) lived. Under a test override: <c>{root}/legacy</c>.</summary>
        public static string LegacyRoot
        {
            get
            {
                string o = Override;
                if (o != null) return Path.Combine(o, "legacy");
                Init();
                return persistent;
            }
        }

        static string Full(string rel) => Path.Combine(Root, rel);

        public static bool Exists(string rel)
        {
            string p = Full(rel);
            return File.Exists(p) || File.Exists(p + ".bak");
        }

        public static bool DirectoryExists(string rel) => Directory.Exists(Full(rel));

        // One write / delete at a time, whatever thread: the autosave worker and the menus' small main-thread writes
        // (slot screen, NEW SHIFT, TouchActive) used the same "name.tmp" and could collide (sharing violation, or one
        // replace moving the other's half-written file).
        static readonly object ioLock = new();

        // ---------------- Test hooks (forced failures; never set outside tests) ----------------
        /// <summary>Tests: the next N writes fail like a full disk (a partial .tmp is left, the old file stays).</summary>
        public static int FailNextWrites;
        /// <summary>Tests: every write sleeps this long while holding the lock (overlapping saves).</summary>
        public static int TestWriteDelayMs;
        /// <summary>Writes that threw (any reason), for tests and the report.</summary>
        public static int FailedWrites;
        /// <summary>Damaged main files that were not made the backup (the good .bak was kept).</summary>
        public static int DamagedNotBackedUp;

        /// <summary>Atomic write (tmp + replace) keeping one <c>.bak</c> of the previous content.</summary>
        public static void Write(string rel, byte[] bytes)
        {
            lock (ioLock)
            {
                try { WriteLocked(rel, bytes); }
                catch { FailedWrites++; throw; }
            }
        }

        static void WriteLocked(string rel, byte[] bytes)
        {
            string path = Full(rel);
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            if (TestWriteDelayMs > 0) System.Threading.Thread.Sleep(TestWriteDelayMs);
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                if (FailNextWrites > 0)
                {
                    FailNextWrites--;
                    fs.Write(bytes, 0, bytes.Length / 2);
                    throw new IOException("There is not enough space on the disk. (simulated)");
                }
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(path))
            {
                // A damaged current file (torn by a crash or power loss) must not push the good backup out.
                if (!LooksComplete(path))
                {
                    DamagedNotBackedUp++;
                    File.Delete(path);
                }
                else
                {
                    for (int attempt = 0; ; attempt++)
                    {
                        try { File.Replace(tmp, path, path + ".bak", true); return; }
                        catch (IOException) when (attempt < 2 && File.Exists(tmp))
                        {
                            System.Threading.Thread.Sleep(20); // a virus scanner / cloud sync briefly holding the file
                        }
                        catch (Exception)
                        {
                            // Some file systems don't support Replace: copy the old one aside, then move.
                            if (File.Exists(path))
                            {
                                File.Copy(path, path + ".bak", true);
                                File.Delete(path);
                            }
                            break;
                        }
                    }
                }
            }
            File.Move(tmp, path);
        }

        /// <summary>The file starts with '{' and ends with '}' (whitespace aside): not torn or zero-filled.</summary>
        static bool LooksComplete(string path)
        {
            try
            {
                byte[] b = File.ReadAllBytes(path);
                int s = 0, e = b.Length - 1;
                while (s <= e && (b[s] <= 32 || b[s] == 0xEF || b[s] == 0xBB || b[s] == 0xBF)) s++;
                while (e >= s && b[e] <= 32) e--;
                return s < e && b[s] == (byte)'{' && b[e] == (byte)'}';
            }
            catch (Exception) { return true; } // unreadable now: let Replace decide
        }

        /// <summary>
        /// The file's bytes, or null if it doesn't exist. <paramref name="backup"/> reads the <c>.bak</c> instead. When the
        /// main file is missing (a crash between the fallback's delete and move), a complete <c>.tmp</c> is the newest copy.
        /// </summary>
        public static byte[] Read(string rel, bool backup = false)
        {
            lock (ioLock)
            {
                string path = Full(rel);
                if (backup) path += ".bak";
                else if (!File.Exists(path) && File.Exists(path + ".tmp") && LooksComplete(path + ".tmp")) path += ".tmp";
                return File.Exists(path) ? File.ReadAllBytes(path) : null;
            }
        }

        /// <summary>Deletes a file (and its .bak/.tmp) or a whole folder.</summary>
        public static void Delete(string rel)
        {
            lock (ioLock)
            {
                string path = Full(rel);
                if (Directory.Exists(path)) { Directory.Delete(path, true); return; }
                foreach (string p in new[] { path, path + ".bak", path + ".tmp" })
                    if (File.Exists(p)) File.Delete(p);
            }
        }

        /// <summary>Sub-folders of a folder (names only).</summary>
        public static List<string> List(string rel = "")
        {
            var result = new List<string>();
            string path = Full(rel);
            if (!Directory.Exists(path)) return result;
            foreach (string d in Directory.GetDirectories(path)) result.Add(Path.GetFileName(d));
            return result;
        }

        /// <summary>Reads a file outside the save root (only the legacy migration uses it).</summary>
        public static byte[] ReadAbsolute(string absolutePath) => File.Exists(absolutePath) ? File.ReadAllBytes(absolutePath) : null;

        // ---------------- Company / product rename ----------------

        /// <summary>Unity company and product name the game was developed under (Player Settings defaults).</summary>
        public const string OldCompany = "DefaultCompany", OldProduct = "TidyHero";

        /// <summary>
        /// The saves folder under the old company/product name (<c>…/DefaultCompany/TidyHero/saves</c>, next to the
        /// current <c>persistentDataPath</c>), or null when the names are unchanged.
        /// </summary>
        public static string OldCompanySavesRoot
        {
            get
            {
                Init();
                // persistentDataPath = {base}/{Company}/{Product} on Windows, macOS and Linux.
                string companyDir = Path.GetDirectoryName(persistent.Replace('\\', '/').TrimEnd('/'));
                string parent = string.IsNullOrEmpty(companyDir) ? null : Path.GetDirectoryName(companyDir);
                if (string.IsNullOrEmpty(parent)) return null;
                string old = Path.Combine(parent, OldCompany, OldProduct, "saves");
                return SamePath(old, Path.Combine(persistent, "saves")) ? null : old;
            }
        }

        /// <summary>
        /// Once, after the Unity Company/Product name changed: copies the saves from the old folder (see
        /// <see cref="OldCompanySavesRoot"/>) so players keep their slots. Runs only when the new folder has no
        /// slot yet and the old one has one; the old files are left in place. Not under a test override.
        /// </summary>
        public static int CopyFromOldCompanyFolderIfNeeded()
        {
            if (IsOverridden) return 0;
            return 0; // Course build (TidyHeroMini): never copy the real TidyHero saves.
#pragma warning disable CS0162
            string old = OldCompanySavesRoot;
            return old == null ? 0 : CopySavesIfEmpty(old, Root);
#pragma warning restore CS0162
        }

        /// <summary>
        /// Copies every save file from <paramref name="fromSaves"/> to <paramref name="toSaves"/> (sub-folders too,
        /// <c>.tmp</c> skipped, nothing overwritten) when <paramref name="toSaves"/> holds no slot and
        /// <paramref name="fromSaves"/> does. Returns the number of files copied (0 = guard said no).
        /// </summary>
        public static int CopySavesIfEmpty(string fromSaves, string toSaves)
        {
            if (string.IsNullOrEmpty(fromSaves) || string.IsNullOrEmpty(toSaves) || SamePath(fromSaves, toSaves)) return 0;
            if (HasSlot(toSaves) || !HasSlot(fromSaves)) return 0;
            int n = 0;
            string from = Path.GetFullPath(fromSaves);
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                string target = Path.Combine(toSaves, file.Substring(from.Length).TrimStart('\\', '/'));
                if (File.Exists(target)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(file, target, false);
                n++;
            }
            Debug.Log($"[TidyHero] Save: copied {n} save files from the old folder {fromSaves} to {toSaves} (company/product name changed); old files left in place");
            return n;
        }

        /// <summary>A saves folder with at least one slot (slotN/meta.json or its .bak).</summary>
        static bool HasSlot(string savesRoot)
        {
            if (!Directory.Exists(savesRoot)) return false;
            foreach (string d in Directory.GetDirectories(savesRoot, "slot*"))
                if (File.Exists(Path.Combine(d, "meta.json")) || File.Exists(Path.Combine(d, "meta.json.bak"))) return true;
            return false;
        }

        static bool SamePath(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
    }
}
