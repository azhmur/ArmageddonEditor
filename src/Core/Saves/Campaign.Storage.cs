using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Armageddon.Core
{
    public sealed partial class Campaign
    {
        public static Campaign Open(string path)
        {
            Check(new FileInfo(path).Length <= MaximumSaveSize, "This file is too large to be a supported save.");
            return new Campaign(File.ReadAllBytes(path));
        }

        public void SaveNew(string path, IList<Addition> additions, bool fit, MissionSettings settings = null)
        {
            Check(string.Equals(Path.GetExtension(path), ".whsav", StringComparison.OrdinalIgnoreCase), "Choose a .whsav filename.");
            byte[] edited = Edit(additions, fit, settings);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            bool created = false;
            try
            {
                using (var f = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    f.Write(edited, 0, edited.Length);
                    f.Flush(true);
                }

                Check(File.ReadAllBytes(temp).SequenceEqual(edited), "File verification failed.");
                File.Move(temp, path); // .NET Framework refuses to replace an existing file.
                created = false;
            }
            finally
            {
                if (created && File.Exists(temp))
                    File.Delete(temp);
            }
        }
    }
}
