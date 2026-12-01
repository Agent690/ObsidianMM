namespace ObsidianMM.Infrastructure.Database;

/// <summary>A forward-only schema step. Applied inside one transaction together with <c>PRAGMA user_version</c>.</summary>
public sealed record Migration(int Version, string Description, string Sql);

/// <summary>
/// The ObsidianMM schema. Tables follow DEVELOPMENT_BLUEPRINT.md §4 and §12. Paths that refer to Windows files use
/// COLLATE NOCASE so case-only duplicates cannot be stored. Foreign keys default to RESTRICT so referenced rows
/// (for example archives still used by a mod version) cannot be removed underneath their users.
/// </summary>
public static class Schema
{
    public static IReadOnlyList<Migration> Migrations { get; } =
    [
        new Migration(1, "Initial V3.3 schema", V1),
        new Migration(2, "Lifecycle history for undo", V2),
        new Migration(3, "Per-installation verification checks", V3),
        new Migration(4, "Download job details", V4),
        new Migration(5, "Download queue states and watched folders", V5),
        new Migration(6, "Mod updates: version switch history and download versions", V6),
        new Migration(7, "Frameworks: framework folder check per verification", V7),
        new Migration(8, "Profiles: active profile, test profiles, Last Known Good members, profile switch history", V8),
        new Migration(9, "Diagnostics: save snapshots", V9),
    ];

    public static int LatestVersion => Migrations[^1].Version;

    private const string V1 = """
        CREATE TABLE Games (
            id              INTEGER PRIMARY KEY,
            adapter_id      TEXT NOT NULL UNIQUE,
            display_name    TEXT NOT NULL
        );

        CREATE TABLE Installations (
            id              INTEGER PRIMARY KEY,
            game_id         INTEGER NOT NULL REFERENCES Games(id),
            root_path       TEXT NOT NULL UNIQUE COLLATE NOCASE,
            store           TEXT NOT NULL CHECK (store IN ('steam','epic','manual','other')),
            build_id        TEXT,
            verified_utc    TEXT,
            created_utc     TEXT NOT NULL
        );

        CREATE TABLE Profiles (
            id              INTEGER PRIMARY KEY,
            installation_id INTEGER NOT NULL REFERENCES Installations(id),
            name            TEXT NOT NULL COLLATE NOCASE,
            is_test         INTEGER NOT NULL DEFAULT 0 CHECK (is_test IN (0,1)),
            created_utc     TEXT NOT NULL,
            UNIQUE (installation_id, name)
        );

        CREATE TABLE Archives (
            id                    INTEGER PRIMARY KEY,
            sha256                TEXT NOT NULL UNIQUE CHECK (length(sha256) = 64 AND sha256 = lower(sha256)),
            size_bytes            INTEGER NOT NULL CHECK (size_bytes >= 0),
            stored_relative_path  TEXT NOT NULL UNIQUE COLLATE NOCASE,
            original_file_name    TEXT NOT NULL,
            imported_utc          TEXT NOT NULL
        );

        -- Archive content is immutable: identity columns can never change after import.
        CREATE TRIGGER Archives_Immutable
        BEFORE UPDATE OF sha256, size_bytes, stored_relative_path ON Archives
        BEGIN
            SELECT RAISE(ABORT, 'archives are immutable');
        END;

        CREATE TABLE Mods (
            id              INTEGER PRIMARY KEY,
            game_id         INTEGER NOT NULL REFERENCES Games(id),
            name            TEXT NOT NULL,
            author          TEXT,
            notes           TEXT,
            created_utc     TEXT NOT NULL
        );

        CREATE TABLE ModVersions (
            id              INTEGER PRIMARY KEY,
            mod_id          INTEGER NOT NULL REFERENCES Mods(id),
            archive_id      INTEGER NOT NULL REFERENCES Archives(id),
            version_label   TEXT,
            pinned          INTEGER NOT NULL DEFAULT 0 CHECK (pinned IN (0,1)),
            created_utc     TEXT NOT NULL,
            UNIQUE (mod_id, archive_id)
        );

        CREATE TABLE ModFiles (
            id              INTEGER PRIMARY KEY,
            mod_version_id  INTEGER NOT NULL REFERENCES ModVersions(id),
            relative_path   TEXT NOT NULL COLLATE NOCASE,
            size_bytes      INTEGER NOT NULL CHECK (size_bytes >= 0),
            sha256          TEXT NOT NULL CHECK (length(sha256) = 64),
            UNIQUE (mod_version_id, relative_path)
        );

        CREATE TABLE ProfileMods (
            profile_id      INTEGER NOT NULL REFERENCES Profiles(id),
            mod_version_id  INTEGER NOT NULL REFERENCES ModVersions(id),
            enabled         INTEGER NOT NULL DEFAULT 0 CHECK (enabled IN (0,1)),
            sort_order      INTEGER,
            PRIMARY KEY (profile_id, mod_version_id)
        );

        CREATE TABLE Backups (
            id              INTEGER PRIMARY KEY,
            installation_id INTEGER REFERENCES Installations(id),
            kind            TEXT NOT NULL CHECK (kind IN ('preimage','save_snapshot','database')),
            relative_path   TEXT NOT NULL UNIQUE COLLATE NOCASE,
            sha256          TEXT CHECK (sha256 IS NULL OR length(sha256) = 64),
            size_bytes      INTEGER CHECK (size_bytes IS NULL OR size_bytes >= 0),
            pinned          INTEGER NOT NULL DEFAULT 0 CHECK (pinned IN (0,1)),
            created_utc     TEXT NOT NULL,
            verified_utc    TEXT
        );

        CREATE TABLE Transactions (
            id              INTEGER PRIMARY KEY,
            installation_id INTEGER NOT NULL REFERENCES Installations(id),
            kind            TEXT NOT NULL,
            state           TEXT NOT NULL CHECK (state IN ('planned','running','committed','rolled_back','recovery_blocked')),
            plan_hash       TEXT NOT NULL,
            started_utc     TEXT NOT NULL,
            finished_utc    TEXT
        );

        CREATE TABLE TransactionSteps (
            id                  INTEGER PRIMARY KEY,
            transaction_id      INTEGER NOT NULL REFERENCES Transactions(id),
            seq                 INTEGER NOT NULL,
            action              TEXT NOT NULL,
            target_path         TEXT NOT NULL COLLATE NOCASE,
            preimage_backup_id  INTEGER REFERENCES Backups(id),
            state               TEXT NOT NULL CHECK (state IN ('intent','done','undone','failed')),
            UNIQUE (transaction_id, seq)
        );

        CREATE TABLE Deployments (
            id              INTEGER PRIMARY KEY,
            installation_id INTEGER NOT NULL REFERENCES Installations(id),
            profile_id      INTEGER NOT NULL REFERENCES Profiles(id),
            transaction_id  INTEGER REFERENCES Transactions(id),
            state           TEXT NOT NULL CHECK (state IN ('desired','deployed','drifted','recovery_blocked')),
            created_utc     TEXT NOT NULL
        );

        -- Shared identical files keep one row per owner; a file is only removed when its last owner leaves.
        CREATE TABLE FileOwners (
            installation_id INTEGER NOT NULL REFERENCES Installations(id),
            normalized_path TEXT NOT NULL COLLATE NOCASE,
            mod_file_id     INTEGER NOT NULL REFERENCES ModFiles(id),
            sha256          TEXT NOT NULL CHECK (length(sha256) = 64),
            deployed_utc    TEXT NOT NULL,
            PRIMARY KEY (installation_id, normalized_path, mod_file_id)
        );

        CREATE TABLE DownloadJobs (
            id              INTEGER PRIMARY KEY,
            provider        TEXT NOT NULL,
            url_redacted    TEXT NOT NULL,
            archive_id      INTEGER REFERENCES Archives(id),
            state           TEXT NOT NULL CHECK (state IN ('pending','running','paused','failed','cancelled','completed')),
            bytes_total     INTEGER,
            bytes_done      INTEGER NOT NULL DEFAULT 0,
            etag            TEXT,
            created_utc     TEXT NOT NULL,
            updated_utc     TEXT NOT NULL
        );

        CREATE TABLE ProviderLinks (
            id                INTEGER PRIMARY KEY,
            provider          TEXT NOT NULL,
            provider_game_id  TEXT NOT NULL,
            provider_mod_id   TEXT NOT NULL,
            provider_file_id  TEXT NOT NULL,
            mod_version_id    INTEGER REFERENCES ModVersions(id),
            archive_id        INTEGER REFERENCES Archives(id),
            UNIQUE (provider, provider_game_id, provider_mod_id, provider_file_id)
        );

        CREATE TABLE Dependencies (
            id                INTEGER PRIMARY KEY,
            mod_version_id    INTEGER NOT NULL REFERENCES ModVersions(id),
            depends_on_mod_id INTEGER NOT NULL REFERENCES Mods(id),
            min_version       TEXT,
            kind              TEXT NOT NULL CHECK (kind IN ('requires','optional','incompatible')),
            UNIQUE (mod_version_id, depends_on_mod_id, kind)
        );

        CREATE TABLE ImportJobs (
            id                    INTEGER PRIMARY KEY,
            source_name           TEXT NOT NULL,
            archive_id            INTEGER REFERENCES Archives(id),
            state                 TEXT NOT NULL CHECK (state IN ('pending','staging','classified','failed','completed')),
            created_utc           TEXT NOT NULL,
            updated_utc           TEXT NOT NULL
        );

        CREATE TABLE AutomationRules (
            id                INTEGER PRIMARY KEY,
            installation_id   INTEGER NOT NULL REFERENCES Installations(id),
            package_class     TEXT NOT NULL,
            policy_revision   INTEGER NOT NULL,
            enabled           INTEGER NOT NULL DEFAULT 0 CHECK (enabled IN (0,1)),
            created_utc       TEXT NOT NULL,
            revoked_utc       TEXT
        );

        CREATE TABLE DetectionCandidates (
            id              INTEGER PRIMARY KEY,
            adapter_id      TEXT NOT NULL,
            candidate_path  TEXT NOT NULL COLLATE NOCASE,
            source          TEXT NOT NULL CHECK (source IN ('steam','epic','manual')),
            state           TEXT NOT NULL CHECK (state IN ('pending','verified','rejected')),
            detected_utc    TEXT NOT NULL,
            UNIQUE (adapter_id, candidate_path)
        );

        CREATE TABLE Settings (
            key             TEXT PRIMARY KEY,
            value           TEXT NOT NULL,
            updated_utc     TEXT NOT NULL
        );

        CREATE TABLE CompatibilityEvidence (
            id              INTEGER PRIMARY KEY,
            mod_version_id  INTEGER NOT NULL REFERENCES ModVersions(id),
            installation_id INTEGER NOT NULL REFERENCES Installations(id),
            game_build      TEXT,
            state           TEXT NOT NULL CHECK (state IN ('tested','incompatible','review_required','unknown')),
            source          TEXT NOT NULL,
            recorded_utc    TEXT NOT NULL,
            invalidated_utc TEXT
        );

        CREATE TABLE TaskJobs (
            id                  INTEGER PRIMARY KEY,
            kind                TEXT NOT NULL,
            idempotency_key     TEXT NOT NULL UNIQUE,
            payload             TEXT NOT NULL CHECK (length(payload) <= 65536),
            state               TEXT NOT NULL CHECK (state IN ('pending','running','waiting','failed','cancelled','completed','recovery_blocked')),
            attempts            INTEGER NOT NULL DEFAULT 0 CHECK (attempts >= 0),
            max_attempts        INTEGER NOT NULL CHECK (max_attempts BETWEEN 1 AND 20),
            mutates_game_files  INTEGER NOT NULL CHECK (mutates_game_files IN (0,1)),
            last_error          TEXT,
            created_utc         TEXT NOT NULL,
            updated_utc         TEXT NOT NULL
        );

        CREATE TABLE RestorePoints (
            id                INTEGER PRIMARY KEY,
            installation_id   INTEGER NOT NULL REFERENCES Installations(id),
            profile_id        INTEGER REFERENCES Profiles(id),
            label             TEXT NOT NULL,
            last_known_good   INTEGER NOT NULL DEFAULT 0 CHECK (last_known_good IN (0,1)),
            created_utc       TEXT NOT NULL,
            confirmed_utc     TEXT
        );

        CREATE TABLE Diagnostics (
            id              INTEGER PRIMARY KEY,
            installation_id INTEGER REFERENCES Installations(id),
            severity        TEXT NOT NULL CHECK (severity IN ('info','warning','error','critical')),
            code            TEXT NOT NULL,
            message         TEXT NOT NULL,
            created_utc     TEXT NOT NULL,
            resolved_utc    TEXT
        );

        CREATE INDEX IX_Installations_Game ON Installations(game_id);
        CREATE INDEX IX_ModVersions_Archive ON ModVersions(archive_id);
        CREATE INDEX IX_FileOwners_ModFile ON FileOwners(mod_file_id);
        CREATE INDEX IX_TransactionSteps_Tx ON TransactionSteps(transaction_id);
        CREATE INDEX IX_Transactions_State ON Transactions(installation_id, state);
        CREATE INDEX IX_TaskJobs_State ON TaskJobs(state, id);
        """;

    /// <summary>
    /// Phase 10: one row per user-visible mod change (install, enable, disable, uninstall, Vanilla Mode) so the last one
    /// can be undone. <c>payload</c> is JSON written by ObsidianMM: the mod versions involved and, for uninstall, what is
    /// needed to register the mod again from its library archive.
    /// </summary>
    private const string V2 = """
        CREATE TABLE LifecycleHistory (
            id              INTEGER PRIMARY KEY,
            installation_id INTEGER NOT NULL REFERENCES Installations(id),
            kind            TEXT NOT NULL CHECK (kind IN ('install','enable','disable','uninstall','vanilla_on','vanilla_off')),
            payload         TEXT NOT NULL,
            created_utc     TEXT NOT NULL,
            undone_utc      TEXT
        );

        CREATE INDEX IX_LifecycleHistory_Installation ON LifecycleHistory(installation_id, id);
        """;

    /// <summary>
    /// Phase 11: a passed verification check for one installation, bound to a fingerprint of the game build. Revoked
    /// rows are kept as history. <c>load_confirmed_utc</c> is set only when the owner confirms a mod loaded in game.
    /// </summary>
    private const string V3 = """
        CREATE TABLE GameVerifications (
            id                  INTEGER PRIMARY KEY,
            installation_id     INTEGER NOT NULL REFERENCES Installations(id),
            adapter_id          TEXT NOT NULL,
            fingerprint         TEXT NOT NULL,
            build_id            TEXT,
            backup_path         TEXT NOT NULL,
            verified_utc        TEXT NOT NULL,
            load_confirmed_utc  TEXT,
            revoked_utc         TEXT
        );

        CREATE INDEX IX_GameVerifications_Installation ON GameVerifications(installation_id, id);
        """;

    /// <summary>Phase 12: what a download produced (library archive hash), its file name, and a redacted error.</summary>
    private const string V4 = """
        ALTER TABLE DownloadJobs ADD COLUMN file_name TEXT NOT NULL DEFAULT '';
        ALTER TABLE DownloadJobs ADD COLUMN archive_sha256 TEXT CHECK (archive_sha256 IS NULL OR length(archive_sha256) = 64);
        ALTER TABLE DownloadJobs ADD COLUMN error TEXT;
        """;

    /// <summary>
    /// Phase 13: the queue states from SMART_MOD_ENGINE.md (waiting and recovery-blocked replace paused), a provider file
    /// identity for deduplication, retry attempts, watched download folders and archives found in them. SQLite cannot
    /// change a CHECK constraint in place, so DownloadJobs is rebuilt and its rows copied.
    /// </summary>
    private const string V5 = """
        CREATE TABLE DownloadJobs_v5 (
            id              INTEGER PRIMARY KEY,
            provider        TEXT NOT NULL,
            url_redacted    TEXT NOT NULL,
            archive_id      INTEGER REFERENCES Archives(id),
            state           TEXT NOT NULL CHECK (state IN ('pending','running','waiting','failed','cancelled','completed','recovery_blocked')),
            bytes_total     INTEGER,
            bytes_done      INTEGER NOT NULL DEFAULT 0,
            etag            TEXT,
            created_utc     TEXT NOT NULL,
            updated_utc     TEXT NOT NULL,
            file_name       TEXT NOT NULL DEFAULT '',
            archive_sha256  TEXT CHECK (archive_sha256 IS NULL OR length(archive_sha256) = 64),
            error           TEXT,
            target_key      TEXT,
            attempts        INTEGER NOT NULL DEFAULT 0 CHECK (attempts >= 0)
        );

        INSERT INTO DownloadJobs_v5 (id, provider, url_redacted, archive_id, state, bytes_total, bytes_done, etag, created_utc, updated_utc, file_name, archive_sha256, error)
        SELECT id, provider, url_redacted, archive_id, CASE state WHEN 'paused' THEN 'waiting' ELSE state END,
               bytes_total, bytes_done, etag, created_utc, updated_utc, file_name, archive_sha256, error
          FROM DownloadJobs;

        DROP TABLE DownloadJobs;
        ALTER TABLE DownloadJobs_v5 RENAME TO DownloadJobs;
        CREATE INDEX IX_DownloadJobs_Target ON DownloadJobs(target_key, id);

        CREATE TABLE WatchedFolders (
            id          INTEGER PRIMARY KEY,
            path        TEXT NOT NULL UNIQUE COLLATE NOCASE,
            added_utc   TEXT NOT NULL
        );

        CREATE TABLE FoundArchives (
            id              INTEGER PRIMARY KEY,
            folder_path     TEXT NOT NULL,
            file_name       TEXT NOT NULL,
            size_bytes      INTEGER NOT NULL CHECK (size_bytes >= 0),
            archive_sha256  TEXT NOT NULL UNIQUE CHECK (length(archive_sha256) = 64),
            found_utc       TEXT NOT NULL,
            dismissed_utc   TEXT
        );
        """;

    /// <summary>
    /// Phase 14: downloads remember the provider's version label, and undo history gains "switch" (changing which version
    /// of a mod is active, also used for rollback). LifecycleHistory is rebuilt because SQLite cannot change a CHECK.
    /// </summary>
    private const string V6 = """
        ALTER TABLE DownloadJobs ADD COLUMN version_label TEXT;

        CREATE TABLE LifecycleHistory_v6 (
            id              INTEGER PRIMARY KEY,
            installation_id INTEGER NOT NULL REFERENCES Installations(id),
            kind            TEXT NOT NULL CHECK (kind IN ('install','enable','disable','uninstall','vanilla_on','vanilla_off','switch')),
            payload         TEXT NOT NULL,
            created_utc     TEXT NOT NULL,
            undone_utc      TEXT
        );

        INSERT INTO LifecycleHistory_v6 (id, installation_id, kind, payload, created_utc, undone_utc)
        SELECT id, installation_id, kind, payload, created_utc, undone_utc FROM LifecycleHistory;

        DROP TABLE LifecycleHistory;
        ALTER TABLE LifecycleHistory_v6 RENAME TO LifecycleHistory;
        CREATE INDEX IX_LifecycleHistory_Installation ON LifecycleHistory(installation_id, id);
        CREATE INDEX IX_ProviderLinks_Version ON ProviderLinks(mod_version_id);
        CREATE INDEX IX_CompatibilityEvidence_Version ON CompatibilityEvidence(mod_version_id, installation_id);
        """;

    // Phase 15: a verification check that also covered the folder next to the game executable allows frameworks.
    private const string V7 = """
        ALTER TABLE GameVerifications ADD COLUMN frameworks_checked INTEGER NOT NULL DEFAULT 0 CHECK (frameworks_checked IN (0,1));
        """;

    // Phase 16: several profiles per installation. Exactly one is active: its ProfileMods rows are the live state of the
    // game folder; the others keep their own wanted state. Every installed mod has a row in every profile.
    private const string V8 = """
        ALTER TABLE Profiles ADD COLUMN is_active INTEGER NOT NULL DEFAULT 0 CHECK (is_active IN (0,1));
        ALTER TABLE Profiles ADD COLUMN return_profile_id INTEGER REFERENCES Profiles(id);
        UPDATE Profiles SET is_active = 1 WHERE name = 'Default';
        CREATE UNIQUE INDEX UX_Profiles_Active ON Profiles(installation_id) WHERE is_active = 1;

        INSERT INTO ProfileMods (profile_id, mod_version_id, enabled, sort_order)
        SELECT p.id, pm.mod_version_id, 0, pm.sort_order
          FROM Profiles p
          JOIN Profiles a ON a.installation_id = p.installation_id AND a.is_active = 1 AND a.id <> p.id
          JOIN ProfileMods pm ON pm.profile_id = a.id
         WHERE NOT EXISTS (SELECT 1 FROM ProfileMods x WHERE x.profile_id = p.id AND x.mod_version_id = pm.mod_version_id);

        -- No foreign key to ModVersions: a restore point outlives uninstalls and then reports what is missing.
        CREATE TABLE RestorePointMods (
            restore_point_id INTEGER NOT NULL REFERENCES RestorePoints(id),
            mod_version_id   INTEGER NOT NULL,
            mod_name         TEXT NOT NULL,
            enabled          INTEGER NOT NULL CHECK (enabled IN (0,1)),
            archive_sha256   TEXT NOT NULL CHECK (length(archive_sha256) = 64),
            PRIMARY KEY (restore_point_id, mod_version_id)
        );

        CREATE TABLE LifecycleHistory_v8 (
            id              INTEGER PRIMARY KEY,
            installation_id INTEGER NOT NULL REFERENCES Installations(id),
            kind            TEXT NOT NULL CHECK (kind IN ('install','enable','disable','uninstall','vanilla_on','vanilla_off','switch','profile')),
            payload         TEXT NOT NULL,
            created_utc     TEXT NOT NULL,
            undone_utc      TEXT
        );

        INSERT INTO LifecycleHistory_v8 (id, installation_id, kind, payload, created_utc, undone_utc)
        SELECT id, installation_id, kind, payload, created_utc, undone_utc FROM LifecycleHistory;

        DROP TABLE LifecycleHistory;
        ALTER TABLE LifecycleHistory_v8 RENAME TO LifecycleHistory;
        CREATE INDEX IX_LifecycleHistory_Installation ON LifecycleHistory(installation_id, id);
        CREATE INDEX IX_Dependencies_Version ON Dependencies(mod_version_id);
        """;

    // Phase 17: verified save-game snapshots. The files and their hash manifest live in the snapshot folder.
    private const string V9 = """
        CREATE TABLE SaveSnapshots (
            id              INTEGER PRIMARY KEY,
            installation_id INTEGER NOT NULL REFERENCES Installations(id),
            created_utc     TEXT NOT NULL,
            label           TEXT NOT NULL,
            kind            TEXT NOT NULL CHECK (kind IN ('manual','before_restore','before_launch')),
            pinned          INTEGER NOT NULL DEFAULT 0 CHECK (pinned IN (0,1)),
            file_count      INTEGER NOT NULL CHECK (file_count >= 0),
            total_bytes     INTEGER NOT NULL CHECK (total_bytes >= 0),
            folder_name     TEXT NOT NULL UNIQUE
        );
        CREATE INDEX IX_SaveSnapshots_Installation ON SaveSnapshots(installation_id, created_utc);
        """;
}
