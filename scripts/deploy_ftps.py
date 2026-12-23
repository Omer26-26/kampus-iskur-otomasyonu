"""Publish a self-contained ASP.NET Core site to its Plesk document root.

The FTP account must be scoped to the *existing* iskur.omeratici.com document
root. The script never uploads local configuration or touches live App_Data,
except for its own deployment state and reviewed one-time release markers.
Explicit TLS and certificate validation are required.
"""

from __future__ import annotations

import argparse
import hashlib
import io
import json
import os
from pathlib import Path
import re
import secrets
import ssl
import subprocess
import sys
import time
from datetime import datetime, timezone
from ftplib import FTP_TLS, error_perm
from urllib.error import HTTPError, URLError
from urllib.parse import urlparse
from urllib.request import Request, urlopen


STATE_PATH = "App_Data/codex-deploy-state.json"
OFFLINE_PATH = "app_offline.htm"
STUDENT_REGISTRATION_MARKER = "App_Data/apply-program-migrations-20261202.once"
STUDENT_REGISTRATION_MIGRATION = (
    "data/programmigrations/20261202185256_studentregistrationexcelstaging.cs"
)
STUDENT_REGISTRATION_SCHEMA_FILES = {
    STUDENT_REGISTRATION_MIGRATION,
    "data/programmigrations/20261202185256_studentregistrationexcelstaging.designer.cs",
    "data/programmigrations/programdbcontextmodelsnapshot.cs",
    "data/programdbcontext.cs",
    "data/turkishdatabasenames.cs",
    "services/onetimeprogrammigration.cs",
}
REVIEWED_REGISTRATION_BASE = "29cd8b7e5054aa35cfc6336884f0b912992a9bc7"
REVIEWED_REGISTRATION_SCHEMA_SHA256 = "83d45326aa08977c9ef5f9b6d035443851af9b95afb4efce862d692887c5f103"
SIGNED_ATTENDANCE_MARKER = "App_Data/apply-program-migrations-20261204-signature.once"
SIGNED_ATTENDANCE_SCHEMA_FILES = {
    "Data/ProgramMigrations/20261204094847_ProgramSignedAttendanceDocuments.cs",
    "Data/ProgramMigrations/20261204094847_ProgramSignedAttendanceDocuments.Designer.cs",
    "Data/ProgramMigrations/ProgramDbContextModelSnapshot.cs",
    "Data/ProgramDbContext.cs",
    "Data/TurkishDatabaseNames.cs",
    "Services/OneTimeProgramMigration.cs",
}
REVIEWED_SIGNED_ATTENDANCE_BASE = "93b652542464ebc3033fdfa8b6a2f04cd4d90b46"
REVIEWED_SIGNED_ATTENDANCE_SCHEMA_SHA256 = "9e144c0e36bf47577975b61cd6cf21636893b03870e0fc56a52f7f913e3299f5"
REVIEWED_ACCOUNT_MAPPING_BASE = "98e9353a97f5ddd140642eec1478f077ebc7d72c"
REVIEWED_ACCOUNT_MAPPING_SHA256 = "231b4d88282eab02d6673791cab379efe490927ffc674ab1088a6875be46ac8c"
DEPARTMENT_LEADERSHIP_MARKER = "App_Data/apply-program-department-leadership.once"
DEPARTMENT_LEADERSHIP_MARKER_CONTENTS = b"program-department-leadership\n"
DEPARTMENT_LEADERSHIP_RESULT = "App_Data/apply-program-department-leadership.result"
DEPARTMENT_LEADERSHIP_SCHEMA_FILES = {
    "Data/ProgramDbContext.cs",
    "Data/TurkishDatabaseNames.cs",
    "Data/ProgramMigrations/20261223142711_ProgramDepartmentLeadership.cs",
    "Data/ProgramMigrations/20261223142711_ProgramDepartmentLeadership.Designer.cs",
    "Data/ProgramMigrations/ProgramDbContextModelSnapshot.cs",
    "Models/ProgramDepartmentLeadership.cs",
    "Services/OneTimeDepartmentLeadershipMigration.cs",
}
REVIEWED_DEPARTMENT_LEADERSHIP_BASE = "8e78746919f25bbc6b667f10930b1c4b3a343887"
REVIEWED_DEPARTMENT_LEADERSHIP_SCHEMA_SHA256 = "476bd8a277f8f2ff13914b32495daec67563c1e778a55ab9d008695edfab77ff"
DEMO_RETIREMENT_MARKER = "App_Data/retire-demo-library-20261206.once"
DEMO_RETIREMENT_MARKER_CONTENTS = b"retire-demo-library-20261206\n"
DEMO_RETIREMENT_RESULT = "App_Data/retire-demo-library-20261206.result"
DEMO_RETIREMENT_SQL = "tools/Retire-DemoLibraryAndStudentOne.sql"
REVIEWED_DEMO_RETIREMENT_BASE = "29b0a304b30b0db1cde8ebb3e9cae267ee343578"
REVIEWED_DEMO_RETIREMENT_SQL_SHA256 = "69dc9716f2fb04b97240de221839737929da7af1d40b9dd2d340cee96aa37f50"
CERT_PATH = Path(__file__).with_name("mt-victoria-ftps.pem")
CERT_SHA256 = "c8d9c5951908ea498b43c1a298ad06d1666a8b5c923f9d589c517a6c22256126"
SHA_PATTERN = re.compile(r"^[0-9a-f]{40}$")
SCHEMA_PATHS = (
    "data/legacymigrations/",
    "data/programmigrations/",
    "data/applicationdbcontext.cs",
    "data/legacydbcontext.cs",
    "data/programdbcontext.cs",
    "data/turkishdatabasenames.cs",
    "models/programdepartmentleadership.cs",
    "services/onetimedepartmentleadershipmigration.cs",
    "services/onetimeprogrammigration.cs",
    "services/onetimeplacementcohortimport.cs",
    "services/onetimerealsuperbootstrap.cs",
    "services/onetimesyntheticaccountsbootstrap.cs",
    "mssql_schema.sql",
    "staff_schema.sql",
    "supabase_schema.sql",
    "data/program-relational-integrity.sql",
    "data/legacy-key-widths.sql",
    "data/local-staff-schema.sql",
    "data/local-application-schema.sql",
    "data/preview-hourly-supplement.sql",
    "data/preview-calendar-supplement.sql",
    "data/supabase-security.sql",
    "docs/program-migration.sql",
    "docs/program-bootstrap.sql",
    "docs/legacy-relational-migration.sql",
)


class PleskFTP_TLS(FTP_TLS):
    """Handle IIS FTPS data-channel shutdown without losing its control reply."""

    def storbinary(self, cmd, fp, blocksize=8192, callback=None, rest=None):
        self.voidcmd("TYPE I")
        with self.transfercmd(cmd, rest) as conn:
            while block := fp.read(blocksize):
                conn.sendall(block)
                if callback:
                    callback(block)
            # IIS sends the FTP 226 reply but does not finish TLS close_notify.
            # Send our close_notify, then bound the wait for its peer response.
            conn.settimeout(0.2)
            try:
                conn.unwrap()
            except TimeoutError:
                pass
        return self.voidresp()


def protected_path(relative: str) -> bool:
    path = relative.replace("\\", "/").lstrip("/").lower()
    parts = path.split("/")
    name = parts[-1]
    return (
        "app_data" in parts
        or "uploads" in parts
        or name == "web.config"
        or name == OFFLINE_PATH
        or (name.startswith("appsettings") and name.endswith(".json"))
        or name.startswith(".env")
        or name.endswith((".pfx", ".pem", ".key"))
    )


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for block in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def source_files(source: Path) -> dict[str, tuple[Path, str]]:
    required = (
        "IskurOtomasyonu.exe",
        "IskurOtomasyonu.dll",
        "IskurOtomasyonu.deps.json",
        "IskurOtomasyonu.runtimeconfig.json",
    )
    missing = [name for name in required if not (source / name).is_file()]
    if missing:
        raise RuntimeError(f"Incomplete self-contained publish: {', '.join(missing)}")
    files: dict[str, tuple[Path, str]] = {}
    for path in source.rglob("*"):
        if path.is_symlink():
            raise RuntimeError(f"Symlink in publish output: {path}")
        if not path.is_file():
            continue
        relative = path.relative_to(source).as_posix()
        if protected_path(relative):
            continue
        files[relative] = (path, sha256(path))
    return files


def connect(host: str, user: str, password: str, port: int) -> FTP_TLS:
    # The hosting provider's FTP endpoint currently uses a self-signed leaf
    # certificate. Trust that exact public certificate, verify its fingerprint
    # and hostname, and fail closed when the certificate rotates. Plesk HTTPS
    # uses a different certificate and is not a trust anchor for this service.
    pinned_der = ssl.PEM_cert_to_DER_cert(CERT_PATH.read_text(encoding="ascii"))
    if hashlib.sha256(pinned_der).hexdigest() != CERT_SHA256:
        raise RuntimeError("FTPS trust anchor changed without a reviewed pin update")
    ftp = PleskFTP_TLS(context=ssl.create_default_context(cafile=str(CERT_PATH)), timeout=45)
    for attempt in range(3):
        try:
            ftp.connect(host, port)
            break
        except (TimeoutError, ConnectionError):
            ftp.close()
            if attempt == 2:
                raise
            print(f"FTPS TCP connection unavailable; retrying ({attempt + 1}/2).", flush=True)
            time.sleep(5 * (attempt + 1))
    ftp.login(user, password)
    if hashlib.sha256(ftp.sock.getpeercert(binary_form=True)).hexdigest() != CERT_SHA256:
        raise RuntimeError("FTPS control certificate does not match its reviewed pin")
    ftp.prot_p()
    ftp.set_pasv(True)
    return ftp


def remote_names(ftp: FTP_TLS) -> set[str]:
    return {item.replace("\\", "/").rstrip("/").split("/")[-1].lower()
            for item in ftp.nlst()}


def verify_document_root(ftp: FTP_TLS) -> None:
    names = remote_names(ftp)
    if "web.config" not in names or "iskurotomasyonu.exe" not in names:
        raise RuntimeError("FTP home is not the existing application document root")
    current = ftp.pwd()
    try:
        ftp.cwd("App_Data")
    except error_perm as exc:
        raise RuntimeError("App_Data is missing; refusing to deploy to this FTP root") from exc
    finally:
        ftp.cwd(current)


def read_state(ftp: FTP_TLS) -> dict | None:
    data = io.BytesIO()
    try:
        ftp.retrbinary(f"RETR {STATE_PATH}", data.write)
    except error_perm as exc:
        if str(exc).startswith("550"):
            return None
        raise
    try:
        state = json.loads(data.getvalue().decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError) as exc:
        raise RuntimeError("Live deployment state is unreadable; check it before retrying") from exc
    if not isinstance(state, dict) or not SHA_PATTERN.fullmatch(str(state.get("revision", ""))):
        raise RuntimeError("Live deployment state has an invalid revision")
    if not isinstance(state.get("files"), dict):
        raise RuntimeError("Live deployment state has no file manifest")
    return state


def git_changes(base: str, revision: str) -> list[str]:
    if not SHA_PATTERN.fullmatch(base) or not SHA_PATTERN.fullmatch(revision):
        raise RuntimeError("Deployment revisions must be full Git commit hashes")
    ancestor = subprocess.run(
        ["git", "merge-base", "--is-ancestor", base, revision],
        check=False, capture_output=True, text=True,
    )
    if ancestor.returncode:
        raise RuntimeError("Live revision is not an ancestor of the requested commit")
    result = subprocess.run(
        ["git", "diff", "--name-only", "--diff-filter=ACDMRT", base, revision],
        check=True, capture_output=True, text=True,
    )
    return result.stdout.splitlines()


def schema_fingerprint(files: set[str]) -> str | None:
    root = Path(__file__).resolve().parent.parent
    digest = hashlib.sha256()
    for relative in sorted(files, key=str.lower):
        path = root / relative
        if not path.is_file():
            return None
        digest.update(relative.lower().encode("ascii"))
        digest.update(path.read_bytes().replace(b"\r\n", b"\n"))
    return digest.hexdigest()


def reviewed_registration_schema_matches() -> bool:
    return schema_fingerprint(STUDENT_REGISTRATION_SCHEMA_FILES) == REVIEWED_REGISTRATION_SCHEMA_SHA256


def ensure_schema_ready(
    paths: list[str], manually_applied: bool, managed_registration: bool = False,
    base_revision: str | None = None,
    *, managed_signed_attendance: bool = False,
) -> str | None:
    changed = [path.lower().replace("\\", "/") for path in paths
               if path.lower().replace("\\", "/").startswith(SCHEMA_PATHS)]
    if changed and not manually_applied:
        if (managed_registration and base_revision == REVIEWED_REGISTRATION_BASE and
                STUDENT_REGISTRATION_MIGRATION in changed and
                "services/onetimeprogrammigration.cs" in changed and
                "data/programdbcontext.cs" in changed and
                set(changed).issubset(STUDENT_REGISTRATION_SCHEMA_FILES) and
                reviewed_registration_schema_matches()):
            print("Reviewed Excel-registration schema change will run through its "
                  "one-time marker at application startup.", flush=True)
            return STUDENT_REGISTRATION_MARKER
        if (managed_signed_attendance and base_revision == REVIEWED_SIGNED_ATTENDANCE_BASE and
                set(changed) == {path.lower() for path in SIGNED_ATTENDANCE_SCHEMA_FILES} and
                schema_fingerprint(SIGNED_ATTENDANCE_SCHEMA_FILES) == REVIEWED_SIGNED_ATTENDANCE_SCHEMA_SHA256):
            print("Reviewed signed attendance schema change will run through its "
                  "one-time marker at application startup.", flush=True)
            return SIGNED_ATTENDANCE_MARKER
        if (base_revision == REVIEWED_ACCOUNT_MAPPING_BASE and
                set(changed) == {"data/programdbcontext.cs"} and
                schema_fingerprint({"Data/ProgramDbContext.cs"}) == REVIEWED_ACCOUNT_MAPPING_SHA256):
            print("Reviewed account mapping uses existing SQL tables; "
                  "no migration marker is required.", flush=True)
            return None
        if (base_revision == REVIEWED_DEPARTMENT_LEADERSHIP_BASE and
                set(changed) == {path.lower() for path in DEPARTMENT_LEADERSHIP_SCHEMA_FILES} and
                schema_fingerprint(DEPARTMENT_LEADERSHIP_SCHEMA_FILES) == REVIEWED_DEPARTMENT_LEADERSHIP_SCHEMA_SHA256):
            print("Reviewed additive department leadership migration will run after the site opens.", flush=True)
            return DEPARTMENT_LEADERSHIP_MARKER
        print("Database-related changes require manual live SQL review before publication:")
        for path in changed:
            print(f"  {path}")
        raise RuntimeError(
            "No files were deployed. Apply/check the SQL changes, then run this "
            "workflow manually with schema_already_applied enabled."
        )
    return None


def ensure_demo_retirement_ready(paths: list[str], base_revision: str) -> bool:
    changed = {path.lower().replace("\\", "/") for path in paths}
    if DEMO_RETIREMENT_SQL.lower() not in changed:
        return False
    if (base_revision != REVIEWED_DEMO_RETIREMENT_BASE or
            "services/onetimedemolibraryretirement.cs" not in changed or
            any(path.startswith(SCHEMA_PATHS) for path in changed) or
            schema_fingerprint({DEMO_RETIREMENT_SQL}) != REVIEWED_DEMO_RETIREMENT_SQL_SHA256):
        raise RuntimeError("No files were deployed. The one-time demo retirement does not "
                           "match its reviewed release or SQL script.")
    return True


def ensure_directories(ftp: FTP_TLS, relative: str, made: set[str]) -> None:
    parts = relative.split("/")[:-1]
    for index in range(1, len(parts) + 1):
        folder = "/".join(parts[:index])
        if folder in made:
            continue
        try:
            ftp.mkd(folder)
        except error_perm as exc:
            # Plesk returns 550 when an existing folder is created again.
            try:
                current = ftp.pwd()
                ftp.cwd(folder)
                ftp.cwd(current)
            except error_perm:
                raise RuntimeError(f"Cannot create deployment folder {folder}") from exc
        made.add(folder)


def remote_file_exists(ftp: FTP_TLS, relative: str) -> bool:
    try:
        size = ftp.size(relative)
        if size is None:
            raise RuntimeError(f"Unexpected FTP response while checking {relative}")
        return True
    except error_perm as exc:
        if str(exc).startswith("550"):
            return False
        raise


def remove_if_present(ftp: FTP_TLS, relative: str) -> None:
    try:
        ftp.delete(relative)
    except error_perm as exc:
        if not str(exc).startswith("550"):
            raise


def reconnect_if_needed(ftp: FTP_TLS, host: str, user: str, password: str, port: int) -> FTP_TLS:
    try:
        ftp.voidcmd("NOOP")
        return ftp
    except Exception:
        ftp.close()
        return connect(host, user, password, port)


def write_offline(ftp: FTP_TLS) -> None:
    content = (
        b"<!doctype html><html lang='tr'><meta charset='utf-8'>"
        b"<title>Bakim</title><body><h1>Sistem guncelleniyor</h1>"
        b"<p>Lutfen biraz sonra yeniden deneyin.</p></body></html>"
    )
    ftp.storbinary(f"STOR {OFFLINE_PATH}", io.BytesIO(content))


def rollback(ftp: FTP_TLS, swaps: list[dict[str, object]], nonce: str) -> None:
    for swap in reversed(swaps):
        destination = str(swap["destination"])
        backup = swap["backup"]
        if backup and not remote_file_exists(ftp, str(backup)):
            continue
        if remote_file_exists(ftp, destination):
            displaced = f"{destination}.codex-failed-{nonce}"
            for attempt in range(4):
                try:
                    ftp.rename(destination, displaced)
                    break
                except error_perm as exc:
                    if not str(exc).startswith("550") or attempt == 3:
                        raise
                    time.sleep(10)
        if backup:
            ftp.rename(str(backup), destination)


def wait_for_background_release(ftp: FTP_TLS, marker: str, result_path: str, operation: str) -> None:
    deadline = time.monotonic() + 165
    while remote_file_exists(ftp, marker):
        if remote_file_exists(ftp, result_path):
            if ftp.size(result_path) > 48:
                raise RuntimeError(f"{operation} returned an invalid private result")
            content = io.BytesIO()
            ftp.retrbinary(f"RETR {result_path}", content.write)
            result = content.getvalue()
            if re.fullmatch(rb"(sql-error:-?[0-9]{1,6}|operation-failed)\n", result):
                raise RuntimeError(f"{operation} did not apply: {result.decode('ascii').strip()}")
            raise RuntimeError(f"{operation} returned an invalid private result")
        if time.monotonic() >= deadline:
            raise RuntimeError(f"Site is responding, but {operation.lower()} did not verify in time")
        time.sleep(5)


def verify_rename(ftp: FTP_TLS, nonce: str) -> None:
    source = f"App_Data/codex-ftp-probe-{nonce}.tmp"
    target = f"App_Data/codex-ftp-probe-{nonce}.renamed"
    try:
        print("Checking FTPS staging upload", flush=True)
        ftp.storbinary(f"STOR {source}", io.BytesIO(b"probe"))
        if ftp.size(source) != len(b"probe"):
            raise RuntimeError("FTPS staging probe size mismatch")
        print("Checking FTPS staging rename", flush=True)
        ftp.rename(source, target)
    finally:
        remove_if_present(ftp, source)
        remove_if_present(ftp, target)


def write_state_atomically(
    ftp: FTP_TLS, host: str, user: str, password: str, port: int,
    data: bytes, nonce: str,
) -> FTP_TLS:
    staged = f"{STATE_PATH}.stage-{nonce}"
    backup = f"{STATE_PATH}.backup-{nonce}"
    try:
        ftp.storbinary(f"STOR {staged}", io.BytesIO(data))
        if ftp.size(staged) != len(data):
            raise RuntimeError("Deployment state staging was incomplete")
        if remote_file_exists(ftp, STATE_PATH):
            ftp.rename(STATE_PATH, backup)
        ftp.rename(staged, STATE_PATH)
    except Exception:
        ftp = reconnect_if_needed(ftp, host, user, password, port)
        if not remote_file_exists(ftp, STATE_PATH) and remote_file_exists(ftp, backup):
            ftp.rename(backup, STATE_PATH)
        elif remote_file_exists(ftp, STATE_PATH):
            remove_if_present(ftp, backup)
        remove_if_present(ftp, staged)
        raise
    remove_if_present(ftp, backup)
    return ftp


def validate_health_url(url: str) -> None:
    parsed = urlparse(url)
    if parsed.scheme != "https" or parsed.hostname != "iskur.omeratici.com":
        raise RuntimeError("Health URL must be the live HTTPS site")


def health_check(url: str) -> None:
    validate_health_url(url)
    last_error: Exception | None = None
    for attempt in range(12):
        try:
            request = Request(url, headers={"Cache-Control": "no-cache", "User-Agent": "IskurDeploy/1.0"})
            with urlopen(request, timeout=12) as response:
                if response.status == 200:
                    return
                raise RuntimeError(f"HTTP {response.status}")
        except (HTTPError, URLError, TimeoutError, RuntimeError) as exc:
            last_error = exc
            if attempt < 11:
                time.sleep(5)
    raise RuntimeError(f"Live health check failed after deploy: {last_error}")


def deploy(args: argparse.Namespace) -> None:
    validate_health_url(args.health_url)
    host = os.environ.get("ISKUR_FTPS_HOST", "").strip()
    user = os.environ.get("ISKUR_FTPS_USER", "").strip()
    password = os.environ.get("ISKUR_FTPS_PASSWORD", "")
    if not host or not user or not password:
        raise RuntimeError("ISKUR_FTPS_HOST and USER variables and PASSWORD secret are required")
    source = args.source.resolve()
    if not source.is_dir():
        raise RuntimeError(f"Publish folder does not exist: {source}")
    files = source_files(source)
    ftp = connect(host, user, password, args.port)
    try:
        verify_document_root(ftp)
        ftp.voidcmd("TYPE I")
        previous = read_state(ftp)
        base = previous["revision"] if previous else args.initial_live_revision
        if base == args.revision:
            print("This commit is already deployed.")
            return
        changes = git_changes(base, args.revision)
        migration_marker = ensure_schema_ready(
            changes,
            os.environ.get("ISKUR_SCHEMA_ALREADY_APPLIED", "").lower() in {"true", "1"},
            args.managed_student_registration_migration,
            base,
            managed_signed_attendance=args.managed_signed_attendance_migration,
        )
        demo_retirement = ensure_demo_retirement_ready(changes, base)
        release_marker = DEMO_RETIREMENT_MARKER if demo_retirement else migration_marker
        result_path = None
        operation = ""
        if demo_retirement:
            marker_contents = DEMO_RETIREMENT_MARKER_CONTENTS
            result_path = DEMO_RETIREMENT_RESULT
            operation = "Demo data retirement"
        elif release_marker == DEPARTMENT_LEADERSHIP_MARKER:
            marker_contents = DEPARTMENT_LEADERSHIP_MARKER_CONTENTS
            result_path = DEPARTMENT_LEADERSHIP_RESULT
            operation = "Department leadership migration"
        else:
            marker_contents = f"reviewed-release:{args.revision}\n".encode("ascii")
        # Listing and state reads are finished. Start data writes on a clean
        # control channel to avoid carrying a delayed completion reply into STOR.
        ftp.close()
        ftp = connect(host, user, password, args.port)
        ftp.voidcmd("TYPE I")
        print("Opened a clean FTPS control channel for uploads", flush=True)
        prior_hashes = previous["files"] if previous else {}
        changed_files = {
            relative: file
            for relative, file in files.items()
            if prior_hashes.get(relative) != file[1]
        }
        print(f"Deploying {len(changed_files)} of {len(files)} publish files; live data is preserved.", flush=True)
        nonce = secrets.token_hex(8)
        staged: list[str] = []
        swaps: list[dict[str, object]] = []
        offline_created = False
        live_healthy = False
        rollback_complete = False
        release_marker_created = False
        try:
            if changed_files or release_marker:
                # An NLST transfer immediately before STOR may leave an extra
                # completion reply on this IIS FTP endpoint. SIZE avoids a
                # data-channel transfer for this single known path.
                print("Checking existing maintenance marker", flush=True)
                if remote_file_exists(ftp, OFFLINE_PATH):
                    raise RuntimeError("The site is already in maintenance mode; nothing was changed")
                verify_rename(ftp, nonce)
                made: set[str] = set()
                # Upload sidecars while the old application is still running.
                for index, (relative, (local, _digest)) in enumerate(sorted(changed_files.items()), 1):
                    ensure_directories(ftp, relative, made)
                    sidecar = f"{relative}.codex-stage-{nonce}"
                    staged.append(sidecar)
                    with local.open("rb") as handle:
                        ftp.storbinary(f"STOR {sidecar}", handle, blocksize=256 * 1024)
                    if ftp.size(sidecar) != local.stat().st_size:
                        raise RuntimeError(f"Staged file size mismatch: {relative}")
                    if index % 50 == 0 or index == len(changed_files):
                        print(f"Staged {index}/{len(changed_files)} files", flush=True)
                if remote_file_exists(ftp, OFFLINE_PATH):
                    raise RuntimeError("Maintenance mode appeared during staging; no live files changed")
                offline_created = True
                write_offline(ftp)
                # Let ASP.NET Core Module stop the process before swapping DLLs.
                time.sleep(5)
                if release_marker:
                    if remote_file_exists(ftp, release_marker):
                        raise RuntimeError("The reviewed release marker already exists; "
                                           "inspect the previous attempt first")
                    if result_path and remote_file_exists(ftp, result_path):
                        raise RuntimeError(f"A previous {operation.lower()} result already exists; "
                                           "review it before starting this release")
                    release_marker_created = True
                    ftp.storbinary(f"STOR {release_marker}",
                                   io.BytesIO(marker_contents))
                    if ftp.size(release_marker) != len(marker_contents):
                        raise RuntimeError("Reviewed release marker upload was incomplete")
                for index, relative in enumerate(sorted(changed_files), 1):
                    backup = f"{relative}.codex-backup-{nonce}" if remote_file_exists(ftp, relative) else None
                    swaps.append({"destination": relative, "backup": backup})
                    if backup:
                        ftp.rename(relative, backup)
                    ftp.rename(f"{relative}.codex-stage-{nonce}", relative)
                    if index % 50 == 0 or index == len(changed_files):
                        print(f"Swapped {index}/{len(changed_files)} files", flush=True)
                ftp.delete(OFFLINE_PATH)
                offline_created = False
            health_check(args.health_url)
            ftp = reconnect_if_needed(ftp, host, user, password, args.port)
            if release_marker and release_marker_created and result_path:
                wait_for_background_release(ftp, release_marker, result_path, operation)
            if release_marker and (not release_marker_created or remote_file_exists(ftp, release_marker)):
                raise RuntimeError("Site responded, but the reviewed release marker "
                                   "was not consumed; release was not verified")
            if demo_retirement:
                print("Verified one-time demo data retirement and Atakan's unassigned status.", flush=True)
            elif release_marker == DEPARTMENT_LEADERSHIP_MARKER:
                print("Verified additive department leadership migration.", flush=True)
            live_healthy = True
            state = {
                "revision": args.revision,
                "deployedAtUtc": datetime.now(timezone.utc).isoformat(),
                "files": {relative: digest for relative, (_file, digest) in files.items()},
            }
            data = (json.dumps(state, ensure_ascii=False, sort_keys=True) + "\n").encode("utf-8")
            ftp = write_state_atomically(ftp, host, user, password, args.port, data, nonce)
            print(f"Live site healthy; recorded revision {args.revision[:12]}.")
        except Exception:
            if not live_healthy and (offline_created or swaps or release_marker_created):
                try:
                    ftp.close()
                    ftp = connect(host, user, password, args.port)
                    ftp.voidcmd("TYPE I")
                    if not remote_file_exists(ftp, OFFLINE_PATH):
                        offline_created = True
                        write_offline(ftp)
                        time.sleep(5)
                    rollback(ftp, swaps, nonce)
                    if release_marker_created and release_marker:
                        remove_if_present(ftp, release_marker)
                    if result_path and release_marker_created and remote_file_exists(ftp, result_path):
                        ftp.rename(result_path, f"{result_path}.failed-{nonce}")
                    remove_if_present(ftp, OFFLINE_PATH)
                    offline_created = False
                    rollback_complete = True
                    print("Previous live files restored after deployment failure.", file=sys.stderr)
                except Exception as recovery_error:
                    print(
                        "ROLLBACK FAILED: keep or restore app_offline.htm, then repair the site "
                        f"in Plesk. Details: {recovery_error}",
                        file=sys.stderr,
                    )
            raise
        finally:
            # After a failed rollback, keep both backup and stage files for
            # recovery. Successful and cleanly rolled-back runs remove them.
            if live_healthy or rollback_complete or not swaps:
                try:
                    ftp = reconnect_if_needed(ftp, host, user, password, args.port)
                    for sidecar in staged:
                        remove_if_present(ftp, sidecar)
                    if live_healthy:
                        for swap in swaps:
                            if swap["backup"]:
                                remove_if_present(ftp, str(swap["backup"]))
                except Exception as cleanup_error:
                    print(f"Temporary FTP files need cleanup: {cleanup_error}", file=sys.stderr)
    finally:
        try:
            ftp.quit()
        except Exception:
            ftp.close()


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--revision", required=True)
    parser.add_argument("--initial-live-revision", required=True)
    parser.add_argument("--health-url", required=True)
    parser.add_argument("--port", type=int, default=21)
    parser.add_argument("--managed-student-registration-migration", action="store_true",
                        help="Allow only the reviewed additive Excel-registration migration")
    parser.add_argument("--managed-signed-attendance-migration", action="store_true",
                        help="Allow only the reviewed additive signed attendance migration")
    args = parser.parse_args()
    try:
        deploy(args)
    except Exception as exc:
        print(f"Deployment stopped ({type(exc).__name__}): {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
