import sys
import xml.etree.ElementTree as ET
from pathlib import Path
from zipfile import BadZipFile, ZipFile


CORE = "Enfilade"
ACCOUNT = "Enfilade.Account"
EF = "Enfilade.EntityFrameworkCore"
CORE_DEPS = {"MudBlazor", "MessageFormat"}
REQUIRED = {
    CORE: CORE_DEPS,
    ACCOUNT: CORE_DEPS | {CORE},
    EF: CORE_DEPS | {CORE, "Microsoft.EntityFrameworkCore", "Microsoft.Extensions.Validation"},
}


def check(condition, message):
    if not condition:
        raise ValueError(message)


def one(parent, name):
    matches = parent.findall("{*}" + name)
    check(len(matches) == 1, f"expected one <{name}>")
    return matches[0]


def dependencies(metadata, package, versions, symbols):
    if symbols and metadata.find("{*}dependencies") is None:
        return None
    deps = one(metadata, "dependencies")
    group = one(deps, "group")
    check(len(deps) == 1 and group.get("targetFramework") == "net10.0",
          "expected a single net10.0 dependency group")
    found = {}
    for dep in group:
        name = dep.get("id")
        check(dep.tag.split("}")[-1] == "dependency" and name in REQUIRED[package],
              f"unexpected dependency {name!r}")
        check(name != package and name not in found, f"invalid or duplicate dependency {name}")
        want = versions[name]
        actual = dep.get("version")
        check(actual in (want, f"[{want}]", f"[{want},)", f"[{want}, )"),
              f"{name}: expected {want}, got {actual!r}")
        found[name] = actual
    missing = REQUIRED[package] - found.keys()
    check(not missing, f"missing dependencies: {sorted(missing)}")
    return found


def inspect(path, package, versions, symbols):
    spec = f"{package}.nuspec"
    lib = f"lib/net10.0/{package}"
    required = {spec, lib + (".pdb" if symbols else ".dll")}
    if not symbols:
        required.add("README.md")
        if package in (CORE, ACCOUNT):
            required.add(f"lib/net10.0/ru/{package}.resources.dll")

    with ZipFile(path) as archive:
        names = archive.namelist()
        check(len(names) == len(set(names)), "duplicate ZIP entries")
        check([n for n in names if n.lower().endswith(".nuspec")] == [spec],
              f"expected only {spec}")
        for name in sorted(required):
            check(name in names and archive.getinfo(name).file_size > 0, f"missing or empty {name}")
        check(archive.testzip() is None, "corrupt ZIP entry")
        root = ET.fromstring(archive.read(spec))

    check(root.tag.split("}")[-1] == "package", "invalid nuspec root")
    metadata = one(root, "metadata")
    check(one(metadata, "id").text == package, f"expected id {package}")
    check(one(metadata, "version").text == versions[CORE], f"expected version {versions[CORE]}")
    if not symbols:
        check(one(metadata, "readme").text == "README.md", "wrong readme")
    return dependencies(metadata, package, versions, symbols)


def validate(directory, version):
    check(version.strip() and version == version.strip(), "invalid expected version")
    expected = {f"{p}.{version}.{ext}" for p in REQUIRED for ext in ("nupkg", "snupkg")}
    actual = {p.name for p in directory.iterdir()}
    check(actual == expected,
          f"missing: {sorted(expected - actual)}, unexpected: {sorted(actual - expected)}")

    props = Path(__file__).resolve().parents[2] / "Directory.Packages.props"
    versions = {n.attrib["Include"]: n.attrib["Version"] for n in ET.parse(props).iter("PackageVersion")}
    versions[CORE] = version
    for package in REQUIRED:
        base = f"{package}.{version}"
        for symbols, ext in ((False, "nupkg"), (True, "snupkg")):
            path = directory / f"{base}.{ext}"
            try:
                check(path.is_file() and not path.is_symlink(), "expected a regular file")
                deps = inspect(path, package, versions, symbols)
                if not symbols:
                    main = deps
                else:
                    check(deps is None or deps == main, "symbol dependencies differ")
            except (ValueError, BadZipFile, ET.ParseError, RuntimeError) as error:
                raise ValueError(f"{path}: {error}") from error


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(f"usage: {sys.argv[0]} <package-directory> <expected-version>")
    try:
        validate(Path(sys.argv[1]), sys.argv[2])
    except (OSError, ValueError, ET.ParseError, KeyError) as error:
        sys.exit(str(error))
    print(f"Validated 3 package/symbol pairs for {sys.argv[2]}")
