"""Reject missing, partial, skipped, empty, or failed device-test runs."""
import sys
import xml.etree.ElementTree as ET
from pathlib import Path


def verify(path, expected):
    if not path.is_file() or not path.stat().st_size:
        raise ValueError(f"Missing or empty test report: {path}")
    root = ET.parse(path).getroot()
    ns = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
    counters = root.find("t:ResultSummary/t:Counters", ns)
    results = root.findall("t:Results/t:UnitTestResult", ns)
    if counters is None:
        raise ValueError("TRX has no execution counters")
    if int(counters.get("total", "0")) != expected or int(counters.get("executed", "0")) != expected:
        raise ValueError(f"Expected {expected} discovered and executed tests; got {counters.attrib}")
    if len(results) != expected or any(result.get("outcome") != "Passed" for result in results):
        raise ValueError(f"Expected {expected} passing test results")
    print(f"Verified {expected} executed, passing device tests in {path}")


if __name__ == "__main__":
    try:
        verify(Path(sys.argv[1]), int(sys.argv[2]))
    except (ValueError, OSError, ET.ParseError) as error:
        print(error, file=sys.stderr)
        sys.exit(1)
