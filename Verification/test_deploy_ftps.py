"""Only exact reviewed additive releases may use the startup migration markers."""

import hashlib
import subprocess
import unittest
from ftplib import error_perm
from pathlib import Path
from unittest.mock import Mock, call, patch

from scripts.deploy_ftps import (
    DEMO_RETIREMENT_MARKER,
    DEMO_RETIREMENT_MARKER_CONTENTS,
    DEMO_RETIREMENT_RESULT,
    DEMO_RETIREMENT_SQL,
    REVIEWED_DEMO_RETIREMENT_BASE,
    REVIEWED_DEMO_RETIREMENT_SQL_SHA256,
    REVIEWED_REGISTRATION_BASE,
    REVIEWED_ACCOUNT_MAPPING_BASE,
    REVIEWED_ACCOUNT_MAPPING_SHA256,
    REVIEWED_SIGNED_ATTENDANCE_BASE,
    REVIEWED_SIGNED_ATTENDANCE_SCHEMA_SHA256,
    SIGNED_ATTENDANCE_MARKER,
    SIGNED_ATTENDANCE_SCHEMA_FILES,
    STUDENT_REGISTRATION_MARKER,
    ensure_demo_retirement_ready,
    ensure_schema_ready,
    rollback,
    schema_fingerprint,
    wait_for_demo_retirement,
)


REVIEWED_FILES = [
    "Data/ProgramDbContext.cs",
    "Data/TurkishDatabaseNames.cs",
    "Services/OneTimeProgramMigration.cs",
    "Data/ProgramMigrations/20261202185256_StudentRegistrationExcelStaging.cs",
    "Data/ProgramMigrations/20261202185256_StudentRegistrationExcelStaging.Designer.cs",
    "Data/ProgramMigrations/ProgramDbContextModelSnapshot.cs",
]


class DeploymentSchemaGateTests(unittest.TestCase):
    def test_reviewed_demo_retirement_enables_exact_startup_marker(self):
        paths = [DEMO_RETIREMENT_SQL, "Services/OneTimeDemoLibraryRetirement.cs", "Program.cs"]
        self.assertEqual(schema_fingerprint({DEMO_RETIREMENT_SQL}), REVIEWED_DEMO_RETIREMENT_SQL_SHA256)
        self.assertTrue(ensure_demo_retirement_ready(paths, REVIEWED_DEMO_RETIREMENT_BASE))
        self.assertEqual(DEMO_RETIREMENT_MARKER, "App_Data/retire-demo-library-20261206.once")
        self.assertEqual(DEMO_RETIREMENT_MARKER_CONTENTS, b"retire-demo-library-20261206\n")
        self.assertFalse(ensure_demo_retirement_ready(["Controllers/ProgramController.cs"], "0" * 40))

    def test_demo_retirement_rejects_other_baselines_missing_runner_and_schema_changes(self):
        paths = [DEMO_RETIREMENT_SQL, "Services/OneTimeDemoLibraryRetirement.cs"]
        for changed, base in (
            (paths, "0" * 40),
            (paths[:1], REVIEWED_DEMO_RETIREMENT_BASE),
            (paths + ["Data/ProgramDbContext.cs"], REVIEWED_DEMO_RETIREMENT_BASE),
        ):
            with self.subTest(paths=changed, base=base):
                with self.assertRaisesRegex(RuntimeError, "No files were deployed"):
                    ensure_demo_retirement_ready(changed, base)
        with patch("scripts.deploy_ftps.schema_fingerprint", return_value="unreviewed"):
            with self.assertRaisesRegex(RuntimeError, "No files were deployed"):
                ensure_demo_retirement_ready(paths, REVIEWED_DEMO_RETIREMENT_BASE)

    def test_existing_account_table_mapping_needs_no_migration(self):
        self.assertEqual(
            schema_fingerprint({"Data/ProgramDbContext.cs"}),
            REVIEWED_ACCOUNT_MAPPING_SHA256,
        )
        self.assertIsNone(ensure_schema_ready(
            ["Data/ProgramDbContext.cs", "Controllers/ProgramStudentRegistrationController.cs"],
            False, base_revision=REVIEWED_ACCOUNT_MAPPING_BASE,
        ))

    def test_account_mapping_exception_rejects_other_schema_changes(self):
        with self.assertRaisesRegex(RuntimeError, "No files were deployed"):
            ensure_schema_ready(
                ["Data/ProgramDbContext.cs", "Data/ProgramMigrations/Unexpected.cs"],
                False, base_revision=REVIEWED_ACCOUNT_MAPPING_BASE,
            )
        with self.assertRaisesRegex(RuntimeError, "No files were deployed"):
            ensure_schema_ready(
                ["Data/ProgramDbContext.cs"], False, base_revision="0" * 40,
            )

    def test_reviewed_registration_release_uses_one_time_marker(self):
        # Later releases change the shared schema files and cannot match the old fingerprint.
        with patch("scripts.deploy_ftps.reviewed_registration_schema_matches", return_value=True):
            self.assertEqual(
                ensure_schema_ready(REVIEWED_FILES, False, True, REVIEWED_REGISTRATION_BASE),
                STUDENT_REGISTRATION_MARKER,
            )

    def test_other_migration_does_not_get_automatic_access(self):
        with self.assertRaisesRegex(RuntimeError, "No files were deployed"):
            ensure_schema_ready(
                REVIEWED_FILES + ["Data/ProgramMigrations/20270101000000_Unexpected.cs"],
                False,
                True,
                REVIEWED_REGISTRATION_BASE,
            )

    def test_unmarked_schema_change_is_refused(self):
        with self.assertRaisesRegex(RuntimeError, "No files were deployed"):
            ensure_schema_ready(REVIEWED_FILES, False, False, REVIEWED_REGISTRATION_BASE)

    def test_already_applied_schema_does_not_recreate_marker(self):
        self.assertFalse(ensure_schema_ready(REVIEWED_FILES, True, True, REVIEWED_REGISTRATION_BASE))

    def test_managed_schema_exception_does_not_apply_to_later_releases(self):
        with self.assertRaisesRegex(RuntimeError, "No files were deployed"):
            ensure_schema_ready(REVIEWED_FILES, False, True, "0" * 40)

    def test_signed_attendance_schema_matches_reviewed_fingerprint(self):
        # The reviewed release is historical; ProgramDbContext now has a later,
        # separately reviewed account mapping.
        digest = hashlib.sha256()
        for path in sorted(SIGNED_ATTENDANCE_SCHEMA_FILES, key=str.lower):
            source = subprocess.check_output([
                "git", "-c", f"safe.directory={Path(__file__).resolve().parents[1]}",
                "show", f"527a41c:{path}",
            ])
            digest.update(path.lower().encode("ascii"))
            digest.update(source.replace(b"\r\n", b"\n"))
        self.assertEqual(digest.hexdigest(), REVIEWED_SIGNED_ATTENDANCE_SCHEMA_SHA256)
        with patch("scripts.deploy_ftps.schema_fingerprint", return_value=REVIEWED_SIGNED_ATTENDANCE_SCHEMA_SHA256):
            self.assertEqual(
                ensure_schema_ready(list(SIGNED_ATTENDANCE_SCHEMA_FILES) + ["Views/ProgramSignature/Index.cshtml"],
                                    False, base_revision=REVIEWED_SIGNED_ATTENDANCE_BASE, managed_signed_attendance=True),
                SIGNED_ATTENDANCE_MARKER,
            )

    def test_signed_attendance_rejects_non_reviewed_changes(self):
        paths = sorted(SIGNED_ATTENDANCE_SCHEMA_FILES)
        for unreviewed, base in ((paths + ["Data/LegacyMigrations/Unexpected.cs"], REVIEWED_SIGNED_ATTENDANCE_BASE),
                                 (paths[1:], REVIEWED_SIGNED_ATTENDANCE_BASE), (paths, "0" * 40)):
            with self.subTest(paths=unreviewed, base=base):
                with self.assertRaisesRegex(RuntimeError, "No files were deployed"):
                    ensure_schema_ready(unreviewed, False, base_revision=base, managed_signed_attendance=True)
        with patch("scripts.deploy_ftps.schema_fingerprint", return_value="unreviewed"):
            with self.assertRaisesRegex(RuntimeError, "No files were deployed"):
                ensure_schema_ready(paths, False, base_revision=REVIEWED_SIGNED_ATTENDANCE_BASE,
                                    managed_signed_attendance=True)


class DemoReleaseRecoveryTests(unittest.TestCase):
    @patch("scripts.deploy_ftps.time.sleep")
    def test_waits_until_verified_demo_marker_is_consumed(self, sleep):
        ftp = Mock()
        ftp.size.side_effect = [29, error_perm("550 missing result"), error_perm("550 marker consumed")]
        wait_for_demo_retirement(ftp)
        sleep.assert_called_once_with(5)
        self.assertEqual(ftp.size.call_args_list, [
            call(DEMO_RETIREMENT_MARKER), call(DEMO_RETIREMENT_RESULT), call(DEMO_RETIREMENT_MARKER),
        ])

    def test_surfaces_only_valid_private_demo_failure_code(self):
        ftp = Mock()
        ftp.size.return_value = 16
        for value, expected in [(b"sql-error:51107\n", "sql-error:51107"),
                                (b"unexpected text\n", "invalid private result")]:
            with self.subTest(value=value):
                ftp.retrbinary.side_effect = lambda _cmd, write: write(value)
                with self.assertRaisesRegex(RuntimeError, expected):
                    wait_for_demo_retirement(ftp)

    @patch("scripts.deploy_ftps.time.sleep")
    def test_rollback_preserves_failed_live_file_and_retries_iis_lock(self, sleep):
        ftp = Mock()
        ftp.size.return_value = 14
        ftp.rename.side_effect = [error_perm("550 file in use"), None, None]
        rollback(ftp, [{"destination": "app.dll", "backup": "app.dll.codex-backup-test"}], "test")
        self.assertEqual(ftp.rename.call_args_list, [
            call("app.dll", "app.dll.codex-failed-test"),
            call("app.dll", "app.dll.codex-failed-test"),
            call("app.dll.codex-backup-test", "app.dll"),
        ])
        ftp.delete.assert_not_called()
        sleep.assert_called_once_with(10)


if __name__ == "__main__":
    unittest.main()
