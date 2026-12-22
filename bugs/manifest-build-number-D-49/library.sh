#!/bin/bash
# usage: bash library.sh <build>
# Turns the compiled program into library L too (L.manifest names the same class
# file, with build number <build>), and lets T depend on L 1.0.0.1.
[ -f T.manifest.orig ] || cp T.manifest T.manifest.orig
sed -e 's/name = "T"/name = "L"/' -e "s/build=\"0\" fversion/build=\"$1\" fversion/" T.manifest.orig > L.manifest
sed 's|<dependencies>|<dependencies>\n<dependency name="L" major="1" minor="0" revision="0" build="1"/>|' T.manifest.orig > T.manifest
