"""
HackKU26 cloud saves — 3 slots per anonymous player id.

Run (local): uvicorn main:app --host 0.0.0.0 --port 8000

Env:
  SAVE_DB_PATH — sqlite file (default: saves.db)
  SAVE_API_KEY   — if set, require X-API-Key header on all /api routes
"""

from __future__ import annotations

import json
import os
import sqlite3
from typing import Any, Dict, Optional

from fastapi import FastAPI, Header, HTTPException
from fastapi.middleware.cors import CORSMiddleware

DB_PATH = os.environ.get("SAVE_DB_PATH", "saves.db")
API_KEY = os.environ.get("SAVE_API_KEY", "").strip()

app = FastAPI(title="HackKU26 Save API")
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)


def _db() -> sqlite3.Connection:
    conn = sqlite3.connect(DB_PATH, check_same_thread=False)
    conn.execute(
        """
        CREATE TABLE IF NOT EXISTS saves (
            player_id TEXT NOT NULL,
            slot INTEGER NOT NULL,
            data TEXT NOT NULL,
            updated_at TEXT DEFAULT CURRENT_TIMESTAMP,
            PRIMARY KEY (player_id, slot)
        )
        """
    )
    conn.commit()
    return conn


def _require_key(x_api_key: Optional[str]) -> None:
    if API_KEY and (x_api_key or "").strip() != API_KEY:
        raise HTTPException(status_code=401, detail="Invalid or missing X-API-Key")


@app.get("/api/players/{player_id}/slots/{slot}")
def load_save(
    player_id: str,
    slot: int,
    x_api_key: Optional[str] = Header(None, alias="X-API-Key"),
) -> Any:
    _require_key(x_api_key)
    if slot not in (1, 2, 3):
        raise HTTPException(status_code=400, detail="slot must be 1, 2, or 3")
    conn = _db()
    cur = conn.execute(
        "SELECT data FROM saves WHERE player_id = ? AND slot = ?",
        (player_id, slot),
    )
    row = cur.fetchone()
    conn.close()
    if not row:
        raise HTTPException(status_code=404, detail="empty slot")
    return json.loads(row[0])


@app.post("/api/players/{player_id}/slots/{slot}")
def save_slot(
    player_id: str,
    slot: int,
    body: Dict[str, Any],
    x_api_key: Optional[str] = Header(None, alias="X-API-Key"),
) -> dict[str, bool]:
    _require_key(x_api_key)
    if slot not in (1, 2, 3):
        raise HTTPException(status_code=400, detail="slot must be 1, 2, or 3")
    payload = json.dumps(body)
    conn = _db()
    conn.execute(
        """
        INSERT INTO saves (player_id, slot, data)
        VALUES (?, ?, ?)
        ON CONFLICT(player_id, slot) DO UPDATE SET
            data = excluded.data,
            updated_at = CURRENT_TIMESTAMP
        """,
        (player_id, slot, payload),
    )
    conn.commit()
    conn.close()
    return {"ok": True}


@app.delete("/api/players/{player_id}/slots/{slot}")
def delete_save(
    player_id: str,
    slot: int,
    x_api_key: Optional[str] = Header(None, alias="X-API-Key"),
) -> dict[str, bool]:
    _require_key(x_api_key)
    if slot not in (1, 2, 3):
        raise HTTPException(status_code=400, detail="slot must be 1, 2, or 3")
    conn = _db()
    cur = conn.execute(
        "DELETE FROM saves WHERE player_id = ? AND slot = ?",
        (player_id, slot),
    )
    conn.commit()
    deleted = cur.rowcount > 0
    conn.close()
    return {"ok": True, "deleted": deleted}


@app.get("/health")
def health() -> dict[str, str]:
    return {"status": "ok"}
