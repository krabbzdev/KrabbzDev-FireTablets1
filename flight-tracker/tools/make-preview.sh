#!/bin/sh
# Builds tools/preview.html: flighttracker.html with tools/mock.js injected before the first <script>.
cd "$(dirname "$0")/.." || exit 1
awk -v f=tools/mock.js '!d && /<script>/{print "<script>"; while((getline l < f)>0) print l; print "</script>"; d=1}1' flighttracker.html > tools/preview.html
echo "wrote tools/preview.html (open with #calm, #night or #alert)"
