"""Turns a .trx test report into GitHub annotations, so failures are visible without opening the log."""
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


def escape(text):
    return text.replace("%", "%25").replace("\r", "").replace("\n", "%0A")


try:
    root = ET.parse(sys.argv[1]).getroot()
except (OSError, ET.ParseError) as e:
    print(f"::warning::No test report: {e}")
    sys.exit(0)

counts = root.find(".//t:Counters", NS).attrib
print(f"::notice title=Tests::{counts['passed']} passed, {counts['failed']} failed, {counts['total']} total")
shown = 0
for r in root.iterfind(".//t:UnitTestResult", NS):
    out = r.findtext(".//t:StdOut", "", NS)
    if r.get("outcome") == "Failed" and shown < 9:
        shown += 1
        message = r.findtext(".//t:Message", "", NS)[:900] + "\n" + r.findtext(".//t:StackTrace", "", NS)[:700]
        print(f"::error title={r.get('testName')}::{escape(message)}")
    if out and any(k in r.get("testName") for k in ("balance", "mission")):
        print(f"::notice title={r.get('testName').split('.')[-1]}::{escape(out[:3500])}")
