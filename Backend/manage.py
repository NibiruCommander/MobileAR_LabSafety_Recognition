#!/usr/bin/env python3
from __future__ import annotations

import argparse
import getpass
import sys
import uuid

from app.admission import SessionLocal, User, initialize_database, normalize_email, password_hasher, utcnow
from sqlalchemy import select


def create_admin(email: str, display_name: str) -> None:
    password = getpass.getpass("Admin password (12+ characters): ")
    if len(password) < 12:
        raise SystemExit("Password must contain at least 12 characters.")
    confirmation = getpass.getpass("Confirm password: ")
    if password != confirmation:
        raise SystemExit("Passwords do not match.")
    initialize_database()
    with SessionLocal() as database:
        normalized = normalize_email(email)
        user = database.scalar(select(User).where(User.email == normalized))
        if user is None:
            user = User(
                id=str(uuid.uuid4()),
                email=normalized,
                school_person_id=f"admin-{uuid.uuid4().hex[:10]}",
                display_name=display_name.strip(),
                account_type="staff",
                password_hash=password_hasher.hash(password),
                is_admin=True,
            )
            database.add(user)
        else:
            user.password_hash = password_hasher.hash(password)
            user.display_name = display_name.strip()
            user.is_admin = True
            user.updated_at = utcnow()
        database.commit()
    print(f"Administrator ready: {normalized}")


def main() -> None:
    parser = argparse.ArgumentParser(description="Lab Safety backend management")
    subparsers = parser.add_subparsers(dest="command", required=True)
    create = subparsers.add_parser("create-admin")
    create.add_argument("--email", required=True)
    create.add_argument("--name", default="Lab Administrator")
    arguments = parser.parse_args()
    if arguments.command == "create-admin":
        create_admin(arguments.email, arguments.name)


if __name__ == "__main__":
    sys.path.insert(0, ".")
    main()
