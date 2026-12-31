import os
import re
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path
from html import escape

from browser import verify

root = Path.cwd()
here = Path(__file__).resolve().parent
feed = Path(os.environ.get("ENFILADE_PACKAGE_FEED", root / "artifacts/packages")).resolve()
dependency_source = os.environ.get("ENFILADE_DEPENDENCY_SOURCE", "https://api.nuget.org/v3/index.json")
versions = {}
for path in feed.glob("*.nupkg"):
    with zipfile.ZipFile(path) as package:
        spec, = [name for name in package.namelist() if name.endswith(".nuspec")]
        data = ET.fromstring(package.read(spec)).find("{*}metadata")
        name = data.findtext("{*}id")
        versions[name] = data.findtext("{*}version")
        print(package.read(spec).decode("utf-8-sig"), flush=True)


def run(folder, *args):
    subprocess.run(["dotnet", *args], cwd=folder, check=True, timeout=180)


def build(project, *ids):
    tree = ET.parse(project)
    for group in tree.findall("ItemGroup"):
        for ref in group.findall("ProjectReference"):
            group.remove(ref)
    assert not tree.findall(".//ProjectReference")
    group = ET.SubElement(tree.getroot(), "ItemGroup")
    for name in ids:
        ET.SubElement(group, "PackageReference", Include=name, Version=f"[{versions[name]}]")
    if "Enfilade.Account" in ids:
        props = ET.SubElement(tree.getroot(), "PropertyGroup")
        ET.SubElement(props, "TargetFramework").text = "net10.0"
        ET.SubElement(props, "ImplicitUsings").text = "enable"
        ET.SubElement(props, "Nullable").text = "enable"
        ET.SubElement(group, "PackageReference", Include="Microsoft.EntityFrameworkCore.Sqlite",
                      Version="10.0.12")
    tree.write(project, encoding="utf-8")
    run(project.parent, "restore", "--configfile", str(config), "--no-http-cache")
    run(project.parent, "package", "list", "--include-transitive", "--no-restore")
    run(project.parent, "build", "-c", "Release", "--no-restore")
    verify(project.parent, project.stem, "Enfilade.Account" in ids)


def snippets(language):
    doc = (root / f"docs/{language}/getting-started.md").read_text()
    return [re.findall(rf"```{kind}\n(.*?)```", doc, re.S)[index]
            for kind, index in [("csharp", 0), ("razor", 0), ("razor", 1)]]


def quick_start(filename):
    doc = (root / filename).read_text()
    return re.findall(r"```(?:csharp|razor)\n(.*?)```", doc, re.S)[1:4]


with tempfile.TemporaryDirectory() as tmp:
    work = Path(tmp)
    shutil.copy(root / "global.json", work)
    os.environ["NUGET_PACKAGES"] = str(work / "packages")
    config = work / "NuGet.Config"
    config.write_text(f"""<configuration>
  <packageSources>
    <clear />
    <add key="local" value="{escape(str(feed))}" />
    <add key="nuget" value="{escape(dependency_source)}" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="Enfilade*" /></packageSource>
    <packageSource key="nuget"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>""")
    run(work, "--version")
    run(work, "new", "web", "-n", "PanelHost", "-f", "net10.0", "--no-https", "--no-restore")
    host = work / "PanelHost"
    (host / "Pages").mkdir()
    files = ["Program.cs", "_Imports.razor", "Pages/Home.razor"]
    code = snippets("en")
    assert code == snippets("ru"), "Getting-started samples differ"
    for path, snippet in zip(files, code, strict=True):
        (host / path).write_text(snippet)
    build(host / "PanelHost.csproj", "Enfilade")

    code = quick_start("README.md")
    assert code == quick_start("README.ru.md"), "README samples differ"
    (host / "Pages/Home.razor").unlink()
    for path, snippet in zip(["Program.cs", "_Imports.razor", "Orders.razor"], code, strict=True):
        (host / path).write_text(snippet)
    run(host, "build", "-c", "Release", "--no-restore")
    verify(host, "PanelHost", False, orders=True)

    demo = work / "Enfilade.Account.Demo"
    shutil.copytree(root / "samples" / demo.name, demo,
                    ignore=shutil.ignore_patterns("bin", "obj"))
    for name in ["Inspection.cs", "EfProbe.razor"]:
        shutil.copy(here / name, demo)
    program = demo / "Program.cs"
    source = program.read_text()
    anchor = ".AddAccount<DemoAccountService>()"
    assert source.count(anchor) == source.count("app.Run();") == 1
    source = source.replace(anchor, anchor + '\n.AddSection<EfProbe>("EF")')
    program.write_text(source.replace("app.Run();", "app.MapChecks();\napp.Run();"))
    build(demo / f"{demo.name}.csproj", "Enfilade", "Enfilade.Account", "Enfilade.EntityFrameworkCore")
