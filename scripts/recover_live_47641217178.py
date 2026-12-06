"""Restore only the verified backups left by live deployment run 47641217178."""

from __future__ import annotations

from contextlib import closing
import hashlib
import io
import os
import re
import sys
import time
from ftplib import error_perm
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen

import deploy_ftps as deploy


GOOD_REVISION = "29b0a304b30b0db1cde8ebb3e9cae267ee343578"
HEALTH_URL = "https://iskur.omeratici.com/"
BACKUP = re.compile(r"(?P<file>IskurOtomasyonu[.][A-Za-z0-9.]+)[.]codex-backup-(?P<nonce>[0-9a-f]{16})")
APP_ROOT_FILE = re.compile(r"IskurOtomasyonu[.][A-Za-z0-9.]+")
OFFLINE_CONTENT = (
    b"<!doctype html><html lang='tr'><meta charset='utf-8'>"
    b"<title>Bakim</title><body><h1>Sistem guncelleniyor</h1>"
    b"<p>Lutfen biraz sonra yeniden deneyin.</p></body></html>"
)


def connect():
    return deploy.connect(
        os.environ["ISKUR_FTPS_HOST"].strip(),
        os.environ["ISKUR_FTPS_USER"].strip(),
        os.environ["ISKUR_FTPS_PASSWORD"],
        21,
    )


def site_healthy() -> bool:
    request = Request(HEALTH_URL, headers={
        "Cache-Control": "no-cache", "User-Agent": "IskurRecovery/1.0",
    })
    try:
        with urlopen(request, timeout=10) as response:
            return response.status == 200
    except (HTTPError, URLError, TimeoutError):
        return False


def retrieve(ftp, path, callback):
    try:
        ftp.retrbinary(f"RETR {path}", callback)
        return True
    except error_perm as exc:
        if str(exc).startswith("550"):
            return False
        raise


def remote_digest(ftp, path):
    digest = hashlib.sha256()
    return digest.hexdigest() if retrieve(ftp, path, digest.update) else None


def checked_payload(ftp, path, expected):
    buffer = io.BytesIO()
    if not retrieve(ftp, path, buffer.write):
        return False
    if buffer.getvalue() != expected:
        raise RuntimeError(f"Existing {path} did not match this deployment")
    return True


def find_verified_backups(ftp, manifest, current):
    expected = {path for path, digest in manifest.items() if current[path] != digest}
    if not expected:
        return {}
    basenames = [
        item.replace(chr(92), "/").rstrip("/").split("/")[-1]
        for item in ftp.nlst()
    ]
    candidates = {}
    for name in basenames:
        match = BACKUP.fullmatch(name)
        if match and match["file"] in expected:
            candidates.setdefault(match["nonce"], {})[match["file"]] = name
    matching = [
        backups for backups in candidates.values()
        if backups.keys() == expected
        and all(remote_digest(ftp, path) == manifest[file] for file, path in backups.items())
    ]
    if len(matching) != 1:
        raise RuntimeError("No unique group of backups matches all changed application files")
    return matching[0]


def restore_one(ftp, path, backup):
    nonce = BACKUP.fullmatch(backup)["nonce"]
    displaced = f"{path}.codex-recovery-47641217178-{nonce}"
    for attempt in range(4):
        try:
            if deploy.remote_file_exists(ftp, path):
                if deploy.remote_file_exists(ftp, displaced):
                    raise RuntimeError(f"Ambiguous earlier restore for {path}")
                ftp.rename(path, displaced)
            ftp.rename(backup, path)
            return
        except error_perm as exc:
            if not str(exc).startswith("550") or attempt == 3:
                raise
            print(f"Waiting for IIS to release {path}.", flush=True)
            time.sleep(10)


def run():
    with closing(connect()) as ftp:
        if not deploy.remote_file_exists(ftp, "web.config"):
            raise RuntimeError("FTPS root does not contain the live web configuration")
        state = deploy.read_state(ftp)
        if not state or state["revision"] != GOOD_REVISION:
            raise RuntimeError("The recorded live revision is not the expected rollback target")
        manifest = {path: digest for path, digest in state["files"].items()
                    if APP_ROOT_FILE.fullmatch(path)}
        if "IskurOtomasyonu.dll" not in manifest or "IskurOtomasyonu.exe" not in manifest:
            raise RuntimeError("The last live manifest lacks the application files")
        offline = checked_payload(ftp, deploy.OFFLINE_PATH, OFFLINE_CONTENT)
        marker = checked_payload(
            ftp, deploy.DEMO_RETIREMENT_MARKER, deploy.DEMO_RETIREMENT_MARKER_CONTENTS)
        if not offline and site_healthy():
            print("The live site already responds normally. No files changed.", flush=True)
            return
        current = {path: remote_digest(ftp, path) for path in manifest}
        backups = find_verified_backups(ftp, manifest, current)

    print(f"Preflight matched {len(backups)} backups to the recorded live revision.", flush=True)
    if not backups and not offline and not marker:
        raise RuntimeError("The failure left no app files or release marker to recover")

    with closing(connect()) as ftp:
        if not offline:
            deploy.write_offline(ftp)
        time.sleep(15)
        if marker and deploy.remote_file_exists(ftp, deploy.DEMO_RETIREMENT_MARKER):
            ftp.rename(deploy.DEMO_RETIREMENT_MARKER,
                       "App_Data/retire-demo-library-20261206.failed-run-47641217178")
        for path, backup in sorted(backups.items()):
            print(f"Restoring {path}.", flush=True)
            restore_one(ftp, path, backup)

    with closing(connect()) as ftp:
        if any(remote_digest(ftp, path) != digest for path, digest in manifest.items()):
            raise RuntimeError("Restored files do not match the live manifest; site left in maintenance")

    with closing(connect()) as ftp:
        ftp.delete(deploy.OFFLINE_PATH)
    try:
        deploy.health_check(HEALTH_URL)
    except Exception:
        with closing(connect()) as ftp:
            if not deploy.remote_file_exists(ftp, deploy.OFFLINE_PATH):
                deploy.write_offline(ftp)
        raise
    print("Previous live application is healthy and matches its manifest.", flush=True)


if __name__ == "__main__":
    try:
        run()
    except Exception as exc:
        print(f"Recovery stopped ({type(exc).__name__}): {exc}", file=sys.stderr)
        raise SystemExit(1)
