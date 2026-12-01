"""Fail fast if the live FTPS account cannot stage and rename a small file."""

import os
import secrets

from deploy_ftps import connect, verify_document_root, verify_rename


def main() -> None:
    host = os.environ.get("ISKUR_FTPS_HOST", "").strip()
    user = os.environ.get("ISKUR_FTPS_USER", "").strip()
    password = os.environ.get("ISKUR_FTPS_PASSWORD", "")
    if not host or not user or not password:
        raise RuntimeError("FTPS host, user and password are required")

    ftp = connect(host, user, password, 21)
    try:
        verify_document_root(ftp)
    finally:
        ftp.close()

    ftp = connect(host, user, password, 21)
    try:
        ftp.voidcmd("TYPE I")
        verify_rename(ftp, secrets.token_hex(8))
        verify_rename(ftp, secrets.token_hex(8))
        print("FTPS upload, rename and cleanup checks passed.")
    finally:
        try:
            ftp.quit()
        except Exception:
            ftp.close()


if __name__ == "__main__":
    main()
