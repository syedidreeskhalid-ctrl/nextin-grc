-- ════════════════════════════════════════════════════════════════
-- NEXTIN SAP GRC — Database Schema (SQLite)
-- Mirrors the SAP tables used in GRC Access Control:
--   users        ~ USR02        user_roles  ~ AGR_USERS
--   roles        ~ AGR_DEFINE   role_tcodes ~ AGR_TCODES
--   tcodes/auth_objects ~ TSTC / USOBT
-- ════════════════════════════════════════════════════════════════
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS departments (
    dept_id  INTEGER PRIMARY KEY AUTOINCREMENT,
    name     TEXT NOT NULL UNIQUE
);

CREATE TABLE IF NOT EXISTS users (
    user_id     TEXT PRIMARY KEY,                      -- e.g. USR_001
    name        TEXT NOT NULL,
    email       TEXT NOT NULL UNIQUE,
    dept_id     INTEGER NOT NULL REFERENCES departments(dept_id),
    status      TEXT NOT NULL DEFAULT 'ACTIVE' CHECK (status IN ('ACTIVE','LOCKED')),
    created_at  TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS auth_objects (
    object_id    TEXT PRIMARY KEY,                     -- e.g. F_LFA1_BUK
    description  TEXT
);

CREATE TABLE IF NOT EXISTS roles (
    role_id      TEXT PRIMARY KEY,                     -- e.g. ROLE_FI
    name         TEXT NOT NULL,
    sensitivity  TEXT NOT NULL CHECK (sensitivity IN ('LOW','MEDIUM','HIGH','CRITICAL'))
);

CREATE TABLE IF NOT EXISTS tcodes (
    tcode        TEXT PRIMARY KEY,                     -- e.g. XK01
    name         TEXT NOT NULL,
    sensitivity  TEXT NOT NULL CHECK (sensitivity IN ('LOW','MEDIUM','HIGH','CRITICAL')),
    object_id    TEXT REFERENCES auth_objects(object_id)
);

-- Many-to-many: user <-> role
CREATE TABLE IF NOT EXISTS user_roles (
    user_id      TEXT NOT NULL REFERENCES users(user_id) ON DELETE CASCADE,
    role_id      TEXT NOT NULL REFERENCES roles(role_id) ON DELETE CASCADE,
    assigned_at  TEXT NOT NULL DEFAULT (datetime('now')),
    PRIMARY KEY (user_id, role_id)
);

-- Many-to-many: role <-> transaction code
CREATE TABLE IF NOT EXISTS role_tcodes (
    role_id  TEXT NOT NULL REFERENCES roles(role_id)  ON DELETE CASCADE,
    tcode    TEXT NOT NULL REFERENCES tcodes(tcode)   ON DELETE CASCADE,
    PRIMARY KEY (role_id, tcode)
);

CREATE TABLE IF NOT EXISTS sod_rules (
    rule_id      INTEGER PRIMARY KEY AUTOINCREMENT,
    tcode_a      TEXT NOT NULL REFERENCES tcodes(tcode),
    tcode_b      TEXT NOT NULL REFERENCES tcodes(tcode),
    risk_type    TEXT NOT NULL,
    description  TEXT,
    UNIQUE (tcode_a, tcode_b),
    CHECK (tcode_a <> tcode_b)
);

-- History of risk scans (one row per user per scan)
CREATE TABLE IF NOT EXISTS risk_assessments (
    assessment_id  INTEGER PRIMARY KEY AUTOINCREMENT,
    user_id        TEXT NOT NULL REFERENCES users(user_id) ON DELETE CASCADE,
    score          INTEGER NOT NULL CHECK (score BETWEEN 0 AND 100),
    level          TEXT NOT NULL CHECK (level IN ('LOW','MEDIUM','HIGH')),
    assessed_at    TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS sod_violations (
    violation_id  INTEGER PRIMARY KEY AUTOINCREMENT,
    user_id       TEXT NOT NULL REFERENCES users(user_id) ON DELETE CASCADE,
    rule_id       INTEGER NOT NULL REFERENCES sod_rules(rule_id) ON DELETE CASCADE,
    weight        INTEGER NOT NULL,
    status        TEXT NOT NULL DEFAULT 'OPEN'
                  CHECK (status IN ('OPEN','REMEDIATION_APPLIED')),
    detected_at   TEXT NOT NULL DEFAULT (datetime('now')),
    UNIQUE (user_id, rule_id)
);

CREATE TABLE IF NOT EXISTS remediation_actions (
    action_id     INTEGER PRIMARY KEY AUTOINCREMENT,
    user_id       TEXT NOT NULL REFERENCES users(user_id) ON DELETE CASCADE,
    action_type   TEXT NOT NULL
                  CHECK (action_type IN ('role_redesign','dual_control','monitor','audit_trail')),
    before_score  INTEGER NOT NULL,
    after_score   INTEGER NOT NULL,
    applied_at    TEXT NOT NULL DEFAULT (datetime('now')),
    note          TEXT
);

CREATE TABLE IF NOT EXISTS audit_log (
    log_id      INTEGER PRIMARY KEY AUTOINCREMENT,
    table_name  TEXT NOT NULL,
    record_key  TEXT NOT NULL,
    operation   TEXT NOT NULL,
    details     TEXT,
    logged_at   TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS email_verifications (
    user_id      TEXT PRIMARY KEY REFERENCES users(user_id) ON DELETE CASCADE,
    otp_hash     TEXT NOT NULL,                        -- SHA-256 of the 6-digit code (never the code itself)
    token_hash   TEXT NOT NULL UNIQUE,                 -- SHA-256 of the link token
    created_at   TEXT NOT NULL,                        -- UTC, ISO 8601
    expires_at   TEXT NOT NULL,
    attempts     INTEGER NOT NULL DEFAULT 0,           -- wrong OTP tries
    verified_at  TEXT                                  -- NULL until verified
);

-- Login: one username and password per SAP user (passwords stored only as PBKDF2 hashes)
CREATE TABLE IF NOT EXISTS credentials (
    user_id        TEXT PRIMARY KEY REFERENCES users(user_id) ON DELETE CASCADE,
    username       TEXT NOT NULL UNIQUE COLLATE NOCASE,
    password_hash  TEXT NOT NULL,                      -- pbkdf2-sha256$iterations$salt$hash
    created_at     TEXT NOT NULL
);

-- Login step 2: the pending 6-digit code that was emailed (only its SHA-256 hash is stored)
CREATE TABLE IF NOT EXISTS login_challenges (
    user_id     TEXT PRIMARY KEY REFERENCES users(user_id) ON DELETE CASCADE,
    otp_hash    TEXT NOT NULL,
    created_at  TEXT NOT NULL,
    expires_at  TEXT NOT NULL,
    attempts    INTEGER NOT NULL DEFAULT 0
);

-- Logged-in sessions (the cookie holds a random token; only its SHA-256 hash is stored)
CREATE TABLE IF NOT EXISTS sessions (
    token_hash  TEXT PRIMARY KEY,
    user_id     TEXT NOT NULL REFERENCES users(user_id) ON DELETE CASCADE,
    created_at  TEXT NOT NULL,
    expires_at  TEXT NOT NULL
);

-- ── Indexes (speed up the joins used by the graph/risk engines) ─────
CREATE INDEX IF NOT EXISTS idx_user_roles_role   ON user_roles(role_id);
CREATE INDEX IF NOT EXISTS idx_role_tcodes_tcode ON role_tcodes(tcode);
CREATE INDEX IF NOT EXISTS idx_assess_user       ON risk_assessments(user_id, assessment_id);

-- ── Triggers: every role assignment/revocation is audited ───────────
CREATE TRIGGER IF NOT EXISTS trg_user_roles_insert
AFTER INSERT ON user_roles
BEGIN
    INSERT INTO audit_log(table_name, record_key, operation, details)
    VALUES ('user_roles', NEW.user_id, 'ASSIGN', 'Role ' || NEW.role_id || ' assigned');
END;

CREATE TRIGGER IF NOT EXISTS trg_user_roles_delete
AFTER DELETE ON user_roles
BEGIN
    INSERT INTO audit_log(table_name, record_key, operation, details)
    VALUES ('user_roles', OLD.user_id, 'REVOKE', 'Role ' || OLD.role_id || ' revoked');
END;

-- ── Views ───────────────────────────────────────────────────────────
-- Every t-code each user can reach (USER -> ROLE -> TCODE)
CREATE VIEW IF NOT EXISTS v_user_tcodes AS
SELECT DISTINCT ur.user_id, rt.tcode
FROM user_roles ur
JOIN role_tcodes rt ON rt.role_id = ur.role_id;

-- Every access path with its sensitivity (used for reports)
CREATE VIEW IF NOT EXISTS v_access_paths AS
SELECT ur.user_id, ur.role_id, rt.tcode, t.sensitivity
FROM user_roles ur
JOIN role_tcodes rt ON rt.role_id = ur.role_id
JOIN tcodes t       ON t.tcode = rt.tcode;

-- Pure-SQL SoD detection (used to cross-check the graph engine)
CREATE VIEW IF NOT EXISTS v_sod_conflicts AS
SELECT DISTINCT a.user_id, r.rule_id, r.tcode_a, r.tcode_b, r.risk_type
FROM sod_rules r
JOIN v_user_tcodes a ON a.tcode = r.tcode_a
JOIN v_user_tcodes b ON b.tcode = r.tcode_b AND b.user_id = a.user_id;

-- Most recent risk score per user
CREATE VIEW IF NOT EXISTS v_latest_risk AS
SELECT ra.*
FROM risk_assessments ra
WHERE ra.assessment_id = (SELECT MAX(assessment_id)
                          FROM risk_assessments WHERE user_id = ra.user_id);
