"""Turns Unity's test report into GitHub annotations."""
import glob
import os
import re
import sys
import xml.etree.ElementTree as ET

folder, pictures = sys.argv[1], sys.argv[2]
esc = lambda t: (t or "").strip().replace("%", "%25").replace("\r", "").replace("\n", "%0A")
files = glob.glob(folder + "/**/*.xml", recursive=True)
if not files:
    print("::error title=PlayMode::Unity wrote no test report, so the tests did not finish")
    if os.path.isfile(os.path.join(pictures, "last.txt")):
        print(f"::error title=Last test::{esc(open(os.path.join(pictures, 'last.txt')).read())}")
    # The useful lines of the editor log. Nothing about accounts or licences.
    wanted = re.compile(r"error|exception|assert|fail|InitTestScene|Screenshots|crash|abort|graphics|renderer", re.I)
    private = re.compile(r"@|licen|serial|password|token|username", re.I)
    for log in glob.glob(folder + "/**/*.log", recursive=True) + glob.glob("logs/**/*.log", recursive=True):
        with open(log, errors="replace") as text:
            lines = [l.rstrip()[:300] for l in text if not private.search(l)]
        found = [l for l in lines if wanted.search(l)][-40:]
        print(f"::notice title=Log {os.path.basename(log)}::{esc(chr(10).join(found))[:6000]}")
        print(f"::notice title=End of {os.path.basename(log)}::{esc(chr(10).join(lines[-30:]))[:6000]}")
for f in files:
    root = ET.parse(f).getroot()
    print(f"::notice title=PlayMode::{root.get('passed')} passed, {root.get('failed')} failed, {root.get('skipped')} skipped of {root.get('total')}")
    shown = 0
    for c in root.iter("test-case"):
        if c.get("result") == "Failed" and shown < 8:
            shown += 1
            print(f"::error title={c.get('name')}::{esc(c.findtext('failure/message'))[:1200]}%0A{esc(c.findtext('failure/stack-trace'))[:1200]}")
    for c in root.iter("test-case"):
        if c.get("result") == "Skipped":
            print(f"::notice title=No pictures::{esc(c.findtext('reason/message'))}")
            break
names = sorted(n for n in os.listdir(pictures) if n.endswith('.png')) if os.path.isdir(pictures) else []
print(f"::notice title=Screenshots::{len(names)} pictures: {', '.join(names)}")
looks = os.path.join(pictures, "looks.txt")
if os.path.isfile(looks):
    lines = open(looks).read().splitlines()
    for i in range(0, len(lines), 12):
        print(f"::notice title=Pictures and their cost::{esc(chr(10).join(lines[i:i + 12]))}")
