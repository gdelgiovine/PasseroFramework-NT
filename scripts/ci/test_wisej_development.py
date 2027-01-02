"""F22.1.12: portable defaults, Visual Studio designer inputs and local launch profiles."""
import json
import os
from pathlib import Path
import re
import subprocess
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
HOSTS = {
    "samples/Passero.Framework.NT.Pubs.Wisej": 5189,
    "samples/Passero.Framework.NT.PasseroDemo.Wisej": 5190,
    "tests/Passero.Framework.NT.Wisej.RuntimeSmoke": 5187,
}
VISUAL = tuple(HOSTS) + (
    "src/Passero.Framework.NT.Wisej",
    "src/Passero.Framework.NT.Barcode.Wisej",
    "src/Passero.Framework.NT.Authentication.Wisej",
)
ORDER = "net10.0;net10.0-windows"


def project(directory):
    return ROOT / directory / (directory.rsplit("/", 1)[-1] + ".csproj")


class WisejDevelopmentTests(unittest.TestCase):
    def test_visual_project_inventory_and_targets(self):
        actual = set()
        for path in ROOT.rglob("*.csproj"):
            if any(part in ("bin", "obj", ".git") for part in path.parts):
                continue
            xml = ET.parse(path).getroot()
            if any(p.get("Include") == "Wisej-4" for p in xml.iter("PackageReference")):
                actual.add(path.parent.relative_to(ROOT).as_posix())
        self.assertEqual(actual, set(VISUAL))
        for directory in VISUAL:
            with self.subTest(directory=directory):
                xml = ET.parse(project(directory)).getroot()
                group = next(g for g in xml.findall("PropertyGroup") if g.find("TargetFrameworks") is not None)
                self.assertEqual(group.findtext("TargetFrameworks"), ORDER)
                self.assertEqual(group.findtext("TargetFramework") or "", "")
                for marker in ("BuildingInsideVisualStudio", "PasseroWisejDesigner", "DesignTimeBuild", "Windows_NT"):
                    self.assertIn(marker, group.attrib["Condition"])
                for p in ("UseWindowsForms", "CopyLocalLockFileAssemblies"):
                    groups = [g for g in xml.findall("PropertyGroup") if g.find(p) is not None]
                    self.assertEqual(len(groups), 1)
                    self.assertEqual(groups[0].findtext(p), "true")
                    self.assertEqual(groups[0].attrib["Condition"], "'$(TargetFramework)' == 'net10.0-windows'")
                self.assertEqual(xml.findtext(".//EmbeddedResourceUseDependentUponConvention"), "true")
                self.assertTrue(any(g.attrib.get("Condition") == "'$(TargetFramework)' == 'net10.0-windows'"
                                    and any(u.get("Remove") == "System.Windows.Forms" for u in g.findall("Using"))
                                    for g in xml.findall("ItemGroup")))

    def test_local_profiles_and_publish_isolation(self):
        for directory, port in HOSTS.items():
            with self.subTest(directory=directory):
                path = ROOT / directory / "Properties/launchSettings.json"
                profiles = json.loads(path.read_text(encoding="utf-8"))["profiles"]
                self.assertTrue(profiles)
                for profile in profiles.values():
                    self.assertEqual(profile["commandName"], "Project")
                    self.assertEqual(profile["applicationUrl"], f"http://127.0.0.1:{port}")
                    self.assertEqual(profile["launchUrl"], "Default.html")
                    for key in ("ASPNETCORE_ENVIRONMENT", "DOTNET_ENVIRONMENT"):
                        self.assertEqual(profile["environmentVariables"][key], "Development")
                xml = ET.parse(project(directory)).getroot()
                for kind in ("None", "Content"):
                    items = [i for i in xml.iter(kind) if i.get("Update") == "Properties/launchSettings.json"]
                    self.assertEqual(len(items), 1)
                    for key in ("CopyToOutputDirectory", "CopyToPublishDirectory"):
                        self.assertEqual(items[0].get(key), "Never")
                source = (ROOT / directory / "Program.cs").read_text(encoding="utf-8")
                self.assertNotRegex(source, r"(?i)(EnvironmentName\s*=|UseEnvironment\s*\(|SetEnvironmentVariable\s*\(\s*\"(?:ASPNETCORE|DOTNET)_ENVIRONMENT)")
                self.assertIn(f"http://127.0.0.1:{port}", source)

    def test_physical_forms_have_designer_metadata(self):
        for directory in HOSTS:
            base = ROOT / directory
            xml = ET.parse(project(directory)).getroot()
            metadata = {i.get("Update"): i for i in xml.iter("Compile") if i.get("Update")}
            forms = list(base.rglob("*.Designer.cs"))
            self.assertTrue(forms, directory)
            for designer in forms:
                if any(part in ("bin", "obj") for part in designer.parts):
                    continue
                form = designer.with_name(designer.name.replace(".Designer.cs", ".cs"))
                self.assertTrue(form.is_file(), form)
                self.assertEqual(metadata[form.relative_to(base).as_posix()].get("SubType"), "Form")
                self.assertEqual(metadata[designer.relative_to(base).as_posix()].get("DependentUpon"), form.name)
                source = form.read_text(encoding="utf-8")
                self.assertRegex(source, rf"public\s+partial\s+class\s+{re.escape(form.stem)}\s*:\s*Form")
                self.assertRegex(source, rf"public\s+{re.escape(form.stem)}\s*\(\s*\)\s*(?:=>\s*InitializeComponent\s*\(|\{{\s*InitializeComponent\s*\()")
                self.assertIn("using Wisej.Web;", source)
                self.assertNotIn("using System.Windows.Forms;", source)
                # Existing runtime-only #if reporting sections may be present;
                # no platform conditional is required to select the designer file.
                self.assertNotIn("using System.Windows.Forms;", designer.read_text(encoding="utf-8"))

    @unittest.skipUnless(os.environ.get("PASSERO_VERIFY_WISEJ_MSBUILD") == "1",
                         "explicit Windows CI MSBuild evaluation")
    def test_evaluated_msbuild_properties(self):
        def evaluate(directory, *props):
            out = subprocess.check_output(
                ["dotnet", "msbuild", str(project(directory)), "-nologo",
                 "-getProperty:TargetFramework,TargetFrameworks,UseWindowsForms,CopyLocalLockFileAssemblies",
                 *props], cwd=ROOT, text=True)
            return json.loads(out)["Properties"]

        for directory in VISUAL:
            with self.subTest(directory=directory):
                portable = evaluate(directory)
                self.assertEqual(portable["TargetFramework"], "net10.0")
                self.assertEqual(portable["TargetFrameworks"], "")
                self.assertNotEqual(portable["UseWindowsForms"].lower(), "true")
                for flag in ("BuildingInsideVisualStudio", "DesignTimeBuild", "PasseroWisejDesigner"):
                    ide = evaluate(directory, f"-p:{flag}=true")
                    self.assertEqual(ide["TargetFrameworks"], ORDER)
                inner = evaluate(directory, "-p:TargetFramework=net10.0-windows")
                self.assertEqual(inner["TargetFrameworks"], ORDER)
                self.assertEqual(inner["UseWindowsForms"].lower(), "true")
                self.assertEqual(inner["CopyLocalLockFileAssemblies"].lower(), "true")


if __name__ == "__main__":
    unittest.main()
