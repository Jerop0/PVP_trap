"""Turns Unity's test report into GitHub annotations."""
import glob
import os
import sys
import xml.etree.ElementTree as ET

folder, pictures = sys.argv[1], sys.argv[2]
esc = lambda t: (t or "").strip().replace("%", "%25").replace("\r", "").replace("\n", "%0A")
files = glob.glob(folder + "/**/*.xml", recursive=True)
if not files:
    print("::warning::Unity wrote no test report")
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
names = sorted(os.listdir(pictures)) if os.path.isdir(pictures) else []
print(f"::notice title=Screenshots::{len(names)} pictures: {', '.join(names)}")
