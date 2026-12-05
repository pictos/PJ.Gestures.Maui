import tempfile
import unittest
from pathlib import Path

from verify_results import verify


class ReportValidationTests(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.report = Path(self.directory.name) / "results.trx"

    def write_report(self, total=3, executed=3, outcomes=("Passed",) * 3):
        results = "".join(f'<UnitTestResult outcome="{outcome}"/>' for outcome in outcomes)
        self.report.write_text(
            '<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">'
            f'<Results>{results}</Results><ResultSummary>'
            f'<Counters total="{total}" executed="{executed}"/>'
            '</ResultSummary></TestRun>', encoding="utf-8")

    def test_accepts_complete_passing_run(self):
        self.write_report()
        verify(self.report, 3)

    def test_rejects_missing_and_empty_reports(self):
        with self.assertRaises(ValueError):
            verify(self.report, 3)
        self.report.touch()
        with self.assertRaises(ValueError):
            verify(self.report, 3)

    def test_rejects_zero_and_partial_execution(self):
        for count in (0, 2):
            self.write_report(executed=count)
            with self.assertRaises(ValueError):
                verify(self.report, 3)

    def test_rejects_missing_test_results(self):
        self.write_report(outcomes=("Passed",))
        with self.assertRaises(ValueError):
            verify(self.report, 3)

    def test_rejects_failures_and_skips(self):
        for outcome in ("Failed", "NotExecuted"):
            self.write_report(outcomes=("Passed", "Passed", outcome))
            with self.assertRaises(ValueError):
                verify(self.report, 3)


if __name__ == "__main__":
    unittest.main()
