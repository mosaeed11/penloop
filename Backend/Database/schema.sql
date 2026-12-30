-- ============================================================================
-- PenLoop MySQL Database Schema
-- قاعدة بيانات منصة PenLoop (اختبار الاختراق المستمر للمواقع)
-- ============================================================================

CREATE DATABASE IF NOT EXISTS penloop_db
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;

USE penloop_db;

-- 1. المؤسسات (Organizations)
-- تمثل الشركة أو الجهة التي يمتلكها أو ينتمي إليها المستخدمون
CREATE TABLE organizations (
    id              CHAR(36) PRIMARY KEY,
    name            VARCHAR(150) NOT NULL,
    plan_tier       ENUM('basic', 'advanced', 'expert_hybrid') NOT NULL DEFAULT 'basic',
    billing_cycle   ENUM('monthly', 'annual') NOT NULL DEFAULT 'monthly',
    created_at      DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 2. المستخدمون (Users)
CREATE TABLE users (
    id              CHAR(36) PRIMARY KEY,
    organization_id CHAR(36) NOT NULL,
    full_name       VARCHAR(150) NOT NULL,
    -- utf8mb4_bin: المقارنة العادية بتعتبر a و ä نفس الحرف، ودول إيميلين مختلفين
    email           VARCHAR(255) COLLATE utf8mb4_bin NOT NULL UNIQUE,
    password_hash   VARCHAR(255) NOT NULL,
    role            ENUM('owner', 'admin', 'security_engineer', 'viewer') NOT NULL DEFAULT 'owner',
    two_factor_enabled BOOLEAN NOT NULL DEFAULT FALSE,
    two_factor_secret  VARCHAR(255) NULL,       -- مشفّر (AES-GCM)
    two_factor_last_step BIGINT NULL,           -- آخر كود اتقبل، عشان نفس الكود ما يتستخدمش مرتين
    two_factor_recovery_codes TEXT NULL,        -- رموز الاسترداد (SHA-256) بصيغة JSON
    password_reset_token VARCHAR(255) NULL UNIQUE, -- SHA-256 لرمز "نسيت كلمة السر"
    password_reset_expires_at DATETIME NULL,
    is_expert       BOOLEAN NOT NULL DEFAULT FALSE, -- خبير من PenLoop. بتتغير من الداتابيز بس
    created_at      DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (organization_id) REFERENCES organizations(id) ON DELETE CASCADE
);

-- 3. الجلسات النشطة ورموز التحديث (User Sessions & Refresh Tokens)
CREATE TABLE user_sessions (
    id              CHAR(36) PRIMARY KEY,
    user_id         CHAR(36) NOT NULL,
    refresh_token   VARCHAR(512) NOT NULL UNIQUE, -- SHA-256 للرمز، وليس الرمز نفسه
    device_info     VARCHAR(255) NULL,
    ip_address      VARCHAR(64) NULL,
    is_revoked      BOOLEAN NOT NULL DEFAULT FALSE,
    expires_at      DATETIME NOT NULL,
    created_at      DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
);

-- 4. دعوات أعضاء الفريق (Organization Invitations)
CREATE TABLE organization_invitations (
    id              CHAR(36) PRIMARY KEY,
    organization_id CHAR(36) NOT NULL,
    email           VARCHAR(255) COLLATE utf8mb4_bin NOT NULL,
    role            ENUM('admin', 'security_engineer', 'viewer') NOT NULL DEFAULT 'viewer',
    token           VARCHAR(255) NOT NULL UNIQUE, -- SHA-256 للرمز، وليس الرمز نفسه
    status          ENUM('pending', 'accepted', 'expired') NOT NULL DEFAULT 'pending',
    expires_at      DATETIME NOT NULL,
    created_at      DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (organization_id) REFERENCES organizations(id) ON DELETE CASCADE
);

-- 5. المواقع المستهدفة (Websites)
CREATE TABLE websites (
    id                  CHAR(36) PRIMARY KEY,
    organization_id     CHAR(36) NOT NULL,
    name                VARCHAR(150) NOT NULL,
    domain              VARCHAR(255) NOT NULL,
    dns_txt_token       VARCHAR(255) NOT NULL,
    verification_status ENUM('pending', 'verified', 'failed') NOT NULL DEFAULT 'pending',
    verified_at         DATETIME NULL,
    scan_cadence        ENUM('one_time', 'weekly', 'monthly') NOT NULL DEFAULT 'one_time',
    next_scan_at        DATETIME NULL,          -- ميعاد الفحص المتكرر الجاي، وNULL لو مفيش تكرار
    created_at          DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE (organization_id, domain),
    INDEX (next_scan_at),
    FOREIGN KEY (organization_id) REFERENCES organizations(id) ON DELETE CASCADE
);

-- 6. نطاق الاختبار والتفويض (Authorization Scopes)
CREATE TABLE website_scopes (
    id                  CHAR(36) PRIMARY KEY,
    website_id          CHAR(36) NOT NULL UNIQUE,
    included_paths      TEXT NOT NULL,          -- مسارات مسموح بفحصها (كل مسار في سطر)
    excluded_paths      TEXT NULL,              -- مسارات مستثناة (مثل /billing/*)
    test_level          ENUM('passive', 'standard', 'aggressive') NOT NULL DEFAULT 'standard',
    authorization_expires_at DATETIME NOT NULL,
    is_authorized       BOOLEAN NOT NULL DEFAULT FALSE,
    updated_at          DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    FOREIGN KEY (website_id) REFERENCES websites(id) ON DELETE CASCADE
);

-- 7. الفحوصات الأمنية (Security Scans / Cycles)
CREATE TABLE security_scans (
    id              CHAR(36) PRIMARY KEY,
    website_id      CHAR(36) NOT NULL,
    cycle_number    INT NOT NULL,
    cadence         ENUM('one_time', 'weekly', 'monthly') NOT NULL DEFAULT 'one_time',
    status          ENUM('queued', 'running', 'completed', 'cancelled', 'failed') NOT NULL DEFAULT 'queued',
    progress_pct    INT NOT NULL DEFAULT 0,
    failure_reason  VARCHAR(500) NULL,
    started_at      DATETIME NULL,
    completed_at    DATETIME NULL,
    created_at      DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    -- قيمته موجودة طول ما الفحص شغال بس، فالـ UNIQUE يمنع فحصين مع بعض على نفس الموقع
    active_website_id CHAR(36) GENERATED ALWAYS AS (CASE WHEN status IN ('queued', 'running') THEN website_id END) VIRTUAL,
    UNIQUE (active_website_id),
    UNIQUE (website_id, cycle_number),
    INDEX (status, created_at),
    FOREIGN KEY (website_id) REFERENCES websites(id) ON DELETE CASCADE
);

-- 8. الثغرات المكتشفة (Findings)
CREATE TABLE findings (
    id                  CHAR(36) PRIMARY KEY,
    website_id          CHAR(36) NOT NULL,
    scan_id             CHAR(36) NOT NULL,
    title               VARCHAR(255) NOT NULL,
    severity            ENUM('critical', 'high', 'medium', 'low') NOT NULL,
    lifecycle_state     ENUM('new', 'still_open', 'regression', 'verified_clean') NOT NULL DEFAULT 'new',
    affected_asset      VARCHAR(500) NOT NULL,
    evidence_payload    TEXT NULL,
    impact_summary      TEXT NOT NULL,
    suggested_fix       TEXT NOT NULL,
    retest_requested    BOOLEAN NOT NULL DEFAULT FALSE,
    first_seen_cycle    INT NOT NULL,
    created_at          DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (website_id) REFERENCES websites(id) ON DELETE CASCADE,
    FOREIGN KEY (scan_id) REFERENCES security_scans(id) ON DELETE CASCADE
);

-- 9. طلبات مراجعة الخبراء (Expert Review Requests)
CREATE TABLE expert_reviews (
    id              CHAR(36) PRIMARY KEY,
    scan_id         CHAR(36) NOT NULL,
    requested_by    CHAR(36) NULL,              -- NULL لو العضو خرج من المؤسسة
    assigned_to     CHAR(36) NULL,              -- الخبير اللي استلم الطلب
    brief           TEXT NOT NULL,
    status          ENUM('submitted', 'in_review', 'completed') NOT NULL DEFAULT 'submitted',
    final_notes     TEXT NULL,
    created_at      DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (scan_id) REFERENCES security_scans(id) ON DELETE CASCADE,
    FOREIGN KEY (requested_by) REFERENCES users(id) ON DELETE SET NULL,
    FOREIGN KEY (assigned_to) REFERENCES users(id) ON DELETE SET NULL
);

-- رسايل بين العميل والخبير على طلب المراجعة
CREATE TABLE expert_review_messages (
    id              CHAR(36) PRIMARY KEY,
    review_id       CHAR(36) NOT NULL,
    author_id       CHAR(36) NULL,              -- NULL لو صاحب الرسالة حسابه اتمسح
    is_from_expert  BOOLEAN NOT NULL,
    body            TEXT NOT NULL,
    created_at      DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6), -- بأجزاء الثانية عشان ترتيب الرسايل
    INDEX (review_id, created_at),
    FOREIGN KEY (review_id) REFERENCES expert_reviews(id) ON DELETE CASCADE,
    FOREIGN KEY (author_id) REFERENCES users(id) ON DELETE SET NULL
);
