using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;

internal static class LoadFolders
{
    private const string Aasb = "astryl.asabovesobelow2";
    private const string Legacy = "bammalting.roofdrawingsystem.aasb2";

    // Evaluate the package filters used by the core for both game versions.
    internal static void CheckPackage()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "LoadFolders.xml")))
            root = root.Parent;
        if (root == null) throw new Exception("Could not locate the Roof Drawing System package.");
        var meta = XElement.Load(Path.Combine(root.FullName, "About", "About.xml"));
        if (meta.Element("modDependencies").Descendants("packageId").Any(x => x.Value == Aasb))
            throw new Exception("AASB2 must remain optional.");
        var folders = XElement.Load(Path.Combine(root.FullName, "LoadFolders.xml"));
        foreach (string version in new[] { "1.6", "1.7" })
        {
            Check(false);
            Check(true, Aasb);
            Check(false, Aasb, Legacy);

            void Check(bool enabled, params string[] mods)
            {
                bool Match(XElement li) =>
                    (li.Attribute("IfModActive") == null || mods.Contains((string)li.Attribute("IfModActive"))) &&
                    (li.Attribute("IfModNotActive") == null || !mods.Contains((string)li.Attribute("IfModNotActive")));
                var dirs = folders.Element("v" + version).Elements("li").Where(Match)
                    .Select(li => li.Value.Trim('/')).ToArray();
                int Copies(string file) => dirs.Count(dir => File.Exists(Path.Combine(root.FullName, dir, file)));
                string core = "Assemblies/RoofsOnRoofs_Core.dll";
                string addon = "Assemblies/RoofDrawingSystem_AASB2.dll";
                int expected = enabled ? 1 : 0;
                if (!dirs.Contains("") || !dirs.Contains(version) || Copies(core) != 1 ||
                    Copies(addon) != expected || Copies("Patches/HeightDesignator.xml") != expected ||
                    Copies("Languages/Korean/Keyed/StoreyHeight.xml") != expected ||
                    (enabled && !dirs.Contains("Compatibility/AASB2/" + version)))
                    throw new Exception($"Unexpected folders for {version} with [{string.Join(", ", mods)}]");
                Console.WriteLine($"PASS {version} with [{string.Join(", ", mods)}]");
            }
        }
    }
}
