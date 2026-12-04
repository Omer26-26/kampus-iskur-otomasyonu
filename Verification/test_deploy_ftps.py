"""Only exact reviewed additive releases may use the startup migration markers."""

import unittest
from unittest.mock import patch

from scripts.deploy_ftps import (
    REVIEWED_REGISTRATION_BASE,
    REVIEWED_SIGNED_ATTENDANCE_BASE,
    REVIEWED_SIGNED_ATTENDANCE_SCHEMA_SHA256,
    SIGNED_ATTENDANCE_MARKER,
    SIGNED_ATTENDANCE_SCHEMA_FILES,
    STUDENT_REGISTRATION_MARKER,
    ensure_schema_ready,
    schema_fingerprint,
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
        self.assertEqual(schema_fingerprint(SIGNED_ATTENDANCE_SCHEMA_FILES), REVIEWED_SIGNED_ATTENDANCE_SCHEMA_SHA256)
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


if __name__ == "__main__":
    unittest.main()
