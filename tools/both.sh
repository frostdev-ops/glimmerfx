#!/bin/bash
# Library with DLL and contract, one user mod for each: build, pack, loader. KILN_LIBRARY_CHECK=<Kiln.LibraryCheck.dll> runs Kiln's
# library checker too, when you have it.
set -euo pipefail
cd "$(dirname "$0")/.."; R=$PWD; P=$R/dist; rm -rf "$P"; mkdir -p "$P"
pack() { echo "== $1"; dotnet build "$1" -c Release -t:KilnPack -p:KilnPackageOutputPath="$P" -nologo -v m; }
pack mod/GlimmerFX.csproj
cp mod/obj/Release/net10.0/glimmerfx.contract.json examples/contract/
pack examples/csharp/GlimmerFXUser.csproj
pack examples/contract/GlimmerFXContractUser.csproj
for p in "$P"/*.kiln; do echo "-- $(basename "$p"): $(python3 -I -c 'import sys,zipfile; print(*[n for n in zipfile.ZipFile(sys.argv[1]).namelist() if n.endswith((".dll",".json"))])' "$p")"; done
if [ -n "${KILN_LIBRARY_CHECK:-}" ]; then python3 -I tools/both-check.py "$P" "$KILN_LIBRARY_CHECK" || true; fi
dotnet run --project tools/both/Both.csproj -c Release -- "$P"
