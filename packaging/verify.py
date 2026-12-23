"""Check the downloaded artifacts, including the contents of portable packages."""
import hashlib
import io
from pathlib import Path
import struct
import subprocess
import sys
import tarfile
import xml.etree.ElementTree as ET
import zipfile


def require(condition, name):
    if not condition:
        raise ValueError(f"Unexpected package or contents: {name}")


def verify(folder, version):
    expected = set()

    def asset(suffix):
        path = folder / f"AwAScreenshot-v{version}-{suffix}"
        expected.add(path)
        require(path.is_file() and path.stat().st_size > 0, path)
        return path

    docs = {"README.md", "LICENSE", "THIRD-PARTY-NOTICES.txt"}
    for arch, pe, elf, deb_arch in [("x64", 0x8664, 62, "amd64"), ("arm64", 0xAA64, 183, "arm64")]:
        with zipfile.ZipFile(asset(f"win-{arch}.zip")) as archive:
            require(sorted(archive.namelist()) == sorted(docs | {"AwAScreenshot.exe"}), archive.filename)
            require(archive.testzip() is None, archive.filename)
            binary = archive.read("AwAScreenshot.exe")
            offset = struct.unpack_from("<I", binary, 60)[0]
            require(binary[:2] == b"MZ" and struct.unpack_from("<4sH", binary, offset) == (b"PE\0\0", pe), arch)
        setup = asset(f"win-{arch}-setup.exe")
        require(setup.read_bytes()[:2] == b"MZ", setup)
        installed = subprocess.check_output(["7z", "e", "-so", str(setup), "AwAScreenshot.exe"])
        require(installed == binary, setup)

        with tarfile.open(asset(f"linux-{arch}.tar.xz"), "r:xz") as archive:
            require(sorted(archive.getnames()) == sorted(docs | {"AwAScreenshot"}), archive.name)
            entry = archive.getmember("AwAScreenshot")
            require(entry.isfile() and entry.mode & 0o111, entry.name)
            binary = archive.extractfile(entry).read()
            require(binary[:4] == b"\x7fELF" and struct.unpack_from("<H", binary, 18)[0] == elf, arch)
        deb = asset(f"linux-{arch}.deb")
        require(subprocess.check_output(["dpkg-deb", "-f", deb, "Architecture"], text=True).strip() == deb_arch, deb)
        with tarfile.open(fileobj=io.BytesIO(subprocess.check_output(["dpkg-deb", "--fsys-tarfile", deb]))) as payload:
            require(payload.extractfile("./usr/bin/awa-screenshot").read() == binary, deb)

        dmg = asset(f"osx-{arch}.dmg")
        with dmg.open("rb") as image:
            image.seek(-512, 2)
            require(image.read(4) == b"koly", dmg)

    require(set(folder.glob("AwAScreenshot-*")) == expected, folder)
    for path in sorted(expected):
        print(hashlib.sha256(path.read_bytes()).hexdigest(), path.name)


if __name__ == "__main__":
    project = Path(__file__).resolve().parents[1] / "Snap.Desktop" / "Snap.Desktop.csproj"
    verify(Path(sys.argv[1]), ET.parse(project).findtext(".//Version"))
