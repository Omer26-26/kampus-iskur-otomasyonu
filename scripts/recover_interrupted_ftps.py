"""Restore the live files left by one interrupted, staged FTPS release.

This is a narrowly scoped emergency tool. Run it only after the release job
has stopped. It does not touch App_Data, user uploads, SQL, or configuration.
It keeps the displaced new files for later inspection.
"""

from __future__ import annotations

import argparse
import os
from pathlib import Path
import subprocess
import sys
import time
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen

import deploy_ftps as deploy


INTERRUPTED_REVISION = "8c6ccf179112807f33c3b81b5e9bdf25be091174"
INTERRUPTED_NONCE = "843d690c0e631235"


def site_healthy(url: str) -> bool:
    request = Request(url + "?codex_recovery_check=" + INTERRUPTED_NONCE,
                      headers={"Cache-Control": "no-cache", "User-Agent": "IskurRecovery/1.0"})
    try:
        with urlopen(request, timeout=12) as response:
            return response.status == 200
    except (HTTPError, URLError, TimeoutError):
        return False


def verify_exact_target(ftp) -> None:
    if not deploy.remote_file_exists(ftp, "web.config"):
        raise RuntimeError("FTP root lacks the existing site's web.config")
    current = ftp.pwd()
    try:
        ftp.cwd("App_Data")
    finally:
        ftp.cwd(current)
    executable = "IskurOtomasyonu.exe"
    if not any(deploy.remote_file_exists(ftp, path) for path in (
        executable,
        executable + ".codex-stage-" + INTERRUPTED_NONCE,
        executable + ".codex-backup-" + INTERRUPTED_NONCE,
    )):
        raise RuntimeError("FTP root does not contain the expected application")


def recover(source: Path, url: str, port: int) -> None:
    deploy.validate_health_url(url)
    host = os.environ.get("ISKUR_FTPS_HOST", "").strip()
    user = os.environ.get("ISKUR_FTPS_USER", "").strip()
    password = os.environ.get("ISKUR_FTPS_PASSWORD", "")
    if not host or not user or not password:
        raise RuntimeError("FTPS host, user and password are required")
    ancestor = subprocess.run(
        ["git", "merge-base", "--is-ancestor", INTERRUPTED_REVISION, "HEAD"],
        check=False, capture_output=True,
    )
    if ancestor.returncode:
        raise RuntimeError("Recovery branch does not contain the interrupted revision")
    files = deploy.source_files(source.resolve())
    print(f"Recovery manifest contains {len(files)} publish paths.", flush=True)

    ftp = deploy.connect(host, user, password, port)
    try:
        verify_exact_target(ftp)
        ftp.voidcmd("TYPE I")
        offline = deploy.remote_file_exists(ftp, deploy.OFFLINE_PATH)
        if not offline and site_healthy(url):
            print("Live site is healthy and not in maintenance mode; no recovery needed.", flush=True)
            return
        # This initial release had no deployment-state file. If one now exists,
        # the release may have completed and a later, unrelated fault occurred.
        if deploy.remote_file_exists(ftp, deploy.STATE_PATH):
            raise RuntimeError("A deployment state file exists; refusing automatic rollback")

        # Determine that this exact deployment left backups before touching the site.
        backups = [relative for relative in sorted(files)
                   if deploy.remote_file_exists(ftp, relative + ".codex-backup-" + INTERRUPTED_NONCE)]
        if not backups and not offline:
            raise RuntimeError("No matching backups or maintenance marker; refusing recovery")
        print(f"Found {len(backups)} backups from the interrupted release.", flush=True)
        if not offline:
            deploy.write_offline(ftp)
            time.sleep(5)

        restored = 0
        for relative in backups:
            backup = relative + ".codex-backup-" + INTERRUPTED_NONCE
            displaced = relative + ".codex-recovery-new-" + INTERRUPTED_NONCE
            if deploy.remote_file_exists(ftp, displaced):
                if deploy.remote_file_exists(ftp, relative):
                    raise RuntimeError(f"Ambiguous prior recovery state for {relative}")
            elif deploy.remote_file_exists(ftp, relative):
                ftp.rename(relative, displaced)
            try:
                ftp.rename(backup, relative)
            except Exception:
                if deploy.remote_file_exists(ftp, displaced) and not deploy.remote_file_exists(ftp, relative):
                    ftp.rename(displaced, relative)
                raise
            restored += 1
            if restored % 50 == 0 or restored == len(backups):
                print(f"Restored {restored}/{len(backups)} old files.", flush=True)

        deploy.remove_if_present(ftp, deploy.OFFLINE_PATH)
        try:
            deploy.health_check(url)
        except Exception:
            # Do not expose an unverified mix of files. Preserve all remaining
            # stage/recovery files for supervised repair.
            deploy.write_offline(ftp)
            raise
        print("Previous live application is healthy; preserved staged/new files for inspection.", flush=True)
    finally:
        try:
            ftp.quit()
        except Exception:
            ftp.close()


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--health-url", required=True)
    parser.add_argument("--port", type=int, default=21)
    args = parser.parse_args()
    try:
        recover(args.source, args.health_url, args.port)
    except Exception as exc:
        print(f"Recovery stopped ({type(exc).__name__}): {exc}", file=sys.stderr, flush=True)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
