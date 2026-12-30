import hashlib
import os
import re
import subprocess
import sys
from http.client import HTTPSConnection
from io import BytesIO
from pathlib import Path
from xml.etree import ElementTree
from zipfile import ZipFile


PACKAGES = ("Enfilade", "Enfilade.Account", "Enfilade.EntityFrameworkCore")
SOURCE = "https://api.nuget.org/v3/index.json"
LIMIT = 128 * 1024 * 1024


def manifest(data, package, version):
    if len(data) > LIMIT:
        raise SystemExit(f"{package}: package too large")
    with ZipFile(BytesIO(data)) as archive:
        entries = archive.infolist()
        if sum(entry.file_size for entry in entries) > LIMIT:
            raise SystemExit(f"{package}: payload too large")
        files = {}
        seen = set()
        for entry in entries:
            name = entry.filename
            parts = name.removesuffix("/").split("/")
            if (name != entry.orig_filename or name.casefold() in seen
                    or "\\" in name or any(part in ("", ".", "..") for part in parts)):
                raise SystemExit(f"{package}: ambiguous ZIP entry {name!r}")
            seen.add(name.casefold())
            with archive.open(entry) as stream:
                files[name] = (entry.file_size, hashlib.file_digest(stream, "sha256").digest())

        spec = f"{package}.nuspec"
        if [name for name in files if name.lower().endswith(".nuspec")] != [spec]:
            raise SystemExit(f"{package}: unexpected nuspec")
        root = ElementTree.fromstring(archive.read(spec))
        for field, expected in (("id", package), ("version", version)):
            nodes = root.findall(f"{{*}}metadata/{{*}}{field}")
            if len(nodes) != 1 or nodes[0].text != expected:
                raise SystemExit(f"{package}: unexpected {field}")
        return files


def published(package, version, expected):
    name = package.lower()
    number = version.lower()
    url = f"/v3-flatcontainer/{name}/{number}/{name}.{number}.nupkg"
    connection = HTTPSConnection("api.nuget.org", timeout=30)
    try:
        connection.request("GET", url)
        response = connection.getresponse()
        if response.status == 404:
            return False
        if response.status != 200:
            raise SystemExit(f"{package}: unexpected HTTP {response.status}")
        data = response.read(LIMIT + 1)
        if response.length:
            raise SystemExit(f"{package}: incomplete HTTP response")
    finally:
        connection.close()

    actual = manifest(data, package, version)
    signature = ".signature.p7s"
    if signature not in expected and signature in actual and actual[signature][0]:
        del actual[signature]
    if actual != expected:
        raise SystemExit(f"{package} {version}: different NuGet payload")
    print(f"{package} {version}: verified existing package")
    return True


def publish(directory, version):
    if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?", version):
        raise SystemExit("Expected a normalized package version")
    paths = {name: directory / f"{name}.{version}.nupkg" for name in PACKAGES}
    if set(directory.glob("*.nupkg")) != set(paths.values()):
        raise SystemExit("Unexpected package set")
    pending = []
    for name, path in paths.items():
        expected = manifest(path.read_bytes(), name, version)
        if not published(name, version, expected):
            pending.append(path)

    for path in pending:
        result = subprocess.run([
            "dotnet", "nuget", "push", str(path),
            "--source", SOURCE, "--api-key", os.environ["NUGET_API_KEY"],
        ])
        if result.returncode:
            raise SystemExit(f"{path.name}: NuGet push failed")


if __name__ == "__main__":
    publish(Path(sys.argv[1]), sys.argv[2])
