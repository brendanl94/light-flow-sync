#!/usr/bin/env python3
"""Assemble a hybrid .wgt: a web launcher plus a .NET service in one package.

Layout (as produced by the Tizen tools for a web app with a service dependency):
  config.xml, tizen-manifest.xml, bin/, shared/, *.deps.json   at the root
  res/wgt/                                                     the web app

The service comes from its own build (a .tpk); its signatures are dropped. License
texts go in res/wgt/licenses/. The result is unsigned: the installer signs it for the TV.

A release package cannot open network connections from the launcher. --allow-network
adds that permission for development builds that report measurements to a computer.
"""
import argparse
import re
import sys
import zipfile
from pathlib import Path
import xml.etree.ElementTree as ET

SIGNATURES = {"author-signature.xml", "signature1.xml"}
W3C = "http://www.w3.org/ns/widgets"
TIZEN = "http://tizen.org/ns/widgets"
PACKAGES = "http://tizen.org/ns/packages"


def merged_config(config_text, service_manifest):
    """The root config.xml: the web config plus the service's privileges."""
    have = set(re.findall(r'<tizen:privilege name="([^"]+)"', config_text))
    wanted = [p.text.strip() for p in ET.fromstring(service_manifest).iter("{%s}privilege" % PACKAGES)]
    extra = "".join('   <tizen:privilege name="%s"></tizen:privilege>\n' % p for p in wanted if p not in have)
    return config_text.replace("</widget>", extra + "</widget>")


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--service-tpk", type=Path, required=True)
    ap.add_argument("--web", type=Path, required=True, help="built web app (index.html, assets/)")
    ap.add_argument("--config", type=Path, required=True)
    ap.add_argument("--icon", type=Path, required=True)
    ap.add_argument("--licenses", type=Path, action="append", default=[], help="folder of license texts (repeatable)")
    ap.add_argument("--allow-network", action="store_true", help="development only: let the launcher make requests")
    ap.add_argument("--out", type=Path, required=True)
    args = ap.parse_args()

    config = args.config.read_text(encoding="utf-8")
    if args.allow_network:
        config = config.replace("</widget>", '   <access origin="*" subdomains="true"></access>\n'
                                '   <tizen:privilege name="http://tizen.org/privilege/internet"></tizen:privilege>\n</widget>')
    elif "<access" in config:
        sys.exit("config.xml grants network access; release packages must not")
    widget = ET.fromstring(config)
    app = widget.find("{%s}application" % TIZEN)
    package = app.get("package")
    version = widget.get("version")
    if not re.fullmatch(r"[A-Za-z0-9]{10}", package or ""):
        sys.exit("config.xml: the package id must be 10 letters or digits")

    entries = {}
    with zipfile.ZipFile(args.service_tpk) as tpk:
        manifest = tpk.read("tizen-manifest.xml").decode("utf-8")
        root = ET.fromstring(manifest)
        if root.get("package") != package or root.get("version") != version:
            sys.exit("service manifest %s %s does not match config.xml %s %s"
                     % (root.get("package"), root.get("version"), package, version))
        for svc in root.iter("{%s}service-application" % PACKAGES):
            if not svc.get("appid", "").startswith(package + "."):
                sys.exit("service id %s is not inside package %s" % (svc.get("appid"), package))
        for info in tpk.infolist():
            if info.is_dir() or info.filename in SIGNATURES:
                continue
            entries[info.filename] = tpk.read(info)

    entries["config.xml"] = merged_config(config, manifest).encode("utf-8")
    entries["res/wgt/config.xml"] = config.encode("utf-8")
    entries["res/wgt/icon.png"] = args.icon.read_bytes()
    for path in sorted(args.web.rglob("*")):
        if path.is_file():
            entries["res/wgt/" + path.relative_to(args.web).as_posix()] = path.read_bytes()
    for folder in args.licenses:
        for path in sorted(folder.glob("*.txt")):
            entries["res/wgt/licenses/" + path.name] = path.read_bytes()
    if "res/wgt/index.html" not in entries:
        sys.exit("the web folder has no index.html")

    args.out.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(args.out, "w", zipfile.ZIP_DEFLATED) as out:
        for name in sorted(entries):
            info = zipfile.ZipInfo(name, date_time=(2026, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            out.writestr(info, entries[name])
    print("wrote %s (%d files, package %s, version %s)" % (args.out, len(entries), package, version))


if __name__ == "__main__":
    main()
