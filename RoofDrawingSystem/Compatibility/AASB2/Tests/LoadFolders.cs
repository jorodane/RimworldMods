using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

internal static class LoadFolders
{
    const string Aasb = "astryl.asabovesobelow2";
    const string Legacy = "bammalting.roofdrawingsystem.aasb2";

    internal static void CheckPackage()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "LoadFolders.xml")))
            root = root.Parent;
        if (root == null) throw new Exception("Could not locate the Roof Drawing System package.");
        string FileInMod(string path) => Path.Combine(root.FullName, path);
        var meta = XElement.Load(FileInMod("About/About.xml"));
        if (meta.Element("packageId")?.Value != "bammalting.roofdrawingsystem" ||
            !meta.Element("modDependencies").Descendants("packageId").Select(x => x.Value).SequenceEqual(new[] { "brrainz.harmony" }) ||
            !meta.Element("forceLoadAfter").Elements("li").Any(li => li.Value == Aasb) ||
            !meta.Element("incompatibleWith").Elements("li").Any(li => li.Value == Legacy))
            throw new Exception("Unexpected optional dependency, legacy exclusion or load order.");
        Console.WriteLine("PASS optional AASB2 with enforced ordering, Harmony required");
        var menu = XElement.Load(FileInMod("Defs/Misc/Designations/DesignationCategories_RoofsOnRoofs.xml"));
        if (menu.Descendants("specialDesignatorClasses").Elements("li").Count(li => li.Value == "RoofsOnRoofs.Designator_StoreyHeight") != 1)
            throw new Exception("Missing or duplicate height tool.");
        var translations = Directory.GetDirectories(FileInMod("Languages"));
        string[] keys = { "Height", "Description", "Default", "Raise", "Lower", "Step", "Limit", "Cells", "Linked", "Missing", "Failed", "Legacy", "Unavailable", "Hidden", "Editing" };
        if (translations.Length < 9) throw new Exception("Missing languages.");
        foreach (var directory in translations)
        {
            var xml = XElement.Load(Path.Combine(directory, "Keyed/StoreyHeight.xml"));
            foreach (string key in keys)
                if (string.IsNullOrWhiteSpace(xml.Elements("RDSAB_" + key).Single().Value))
                    throw new Exception("Empty translation " + key);
        }
        Console.WriteLine($"PASS one menu entry and {translations.Length} languages");
        var bases = XElement.Load(FileInMod("Defs/ThingDefs_Buildings/BaseDefs.xml"));
        var window = bases.Elements("ThingDef").Single(e => (string)e.Attribute("Name") == "Roof_WallSideWindowBase");
        if ((string)window.Attribute("ParentName") != "Roof_WallSideBase" ||
            !bool.Parse((string)window.Attribute("Abstract")) ||
            !window.Descendants("li").Any(e => (string)e.Attribute("Class") == "RoofsOnRoofs.RoofWindow"))
            throw new Exception("Missing window facade base or window marker.");
        Console.WriteLine("PASS abstract facade window def");
        var folders = XElement.Load(FileInMod("LoadFolders.xml"));
        foreach (string version in new[] { "1.6", "1.7" })
        {
            var entries = folders.Element("v" + version).Elements("li").ToArray();
            if (entries.Any(x => x.HasAttributes) || !entries.Select(x => x.Value).SequenceEqual(new[] { "/", version }))
                throw new Exception("Unexpected load folders for " + version);
            string[] dlls = Directory.GetFiles(FileInMod(version + "/Assemblies"), "*.dll");
            if (Path.GetFileName(dlls.Single()) != "RoofsOnRoofs_Core.dll")
                throw new Exception("Unexpected game assembly for " + version);
            using var pe = new PEReader(File.OpenRead(dlls.Single()));
            var md = pe.GetMetadataReader();
            string[] types = md.TypeDefinitions.Select(md.GetTypeDefinition)
                .Where(t => md.GetString(t.Namespace) == "RoofsOnRoofs").Select(t => md.GetString(t.Name)).ToArray();
            if (new[] { "Designator_StoreyHeight", "UpperRoofVisibility", "RoofsOnRoofs_AASB2", "SectionLayer_RoofSurface", "RoofWindow", "SectionLayer_WindowInterior" }.Except(types).Any())
                throw new Exception("Missing built-in support in " + version);
            // All roof graphics are provided by Building_Roof.Print. A
            // separate plane, mesh material or sprite mask cannot stand in for it.
            if (md.TypeReferences.Select(md.GetTypeReference).Any(t => md.GetString(t.Namespace) == "Verse" &&
                md.GetString(t.Name) == "Printer_Plane"))
                throw new Exception("Direct tile drawing in " + version);
            if (md.AssemblyReferences.Select(md.GetAssemblyReference).Any(a => md.GetString(a.Name).Contains("AsAboveSoBelow")))
                throw new Exception("AASB2 must not be a hard reference.");
            Console.WriteLine($"PASS {version} linked into one core DLL, no AASB2 assembly reference");
        }
    }
}
