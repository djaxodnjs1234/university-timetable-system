namespace TimetableScheduler.Data;

internal static class SqliteSchema
{
    public const string ProjectMigrationFoundation = @"
CREATE TABLE IF NOT EXISTS SchemaMigrations (
    Version     INTEGER PRIMARY KEY,
    AppliedAt   TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS MigrationBackups (
    Id          TEXT PRIMARY KEY,
    CreatedAt   TEXT NOT NULL,
    FilePath    TEXT NOT NULL,
    SchemaFrom  INTEGER NOT NULL,
    SchemaTo    INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS Departments (
    Id          TEXT PRIMARY KEY,
    Name        TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS Semesters (
    Id          TEXT PRIMARY KEY,
    Name        TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS Projects (
    Id           TEXT PRIMARY KEY,
    DepartmentId TEXT NOT NULL,
    SemesterId   TEXT NOT NULL,
    Name         TEXT NOT NULL,
    AcademicYear INTEGER NOT NULL DEFAULT 0,
    CreatedAt    TEXT NOT NULL,
    FOREIGN KEY (DepartmentId) REFERENCES Departments(Id),
    FOREIGN KEY (SemesterId) REFERENCES Semesters(Id)
);
";

    public const string ProjectInputNormalization = @"
CREATE TABLE IF NOT EXISTS ProjectCourses (
    Id             TEXT PRIMARY KEY,
    ProjectId      TEXT NOT NULL,
    LegacyCourseId TEXT NOT NULL,
    Name           TEXT NOT NULL,
    Grade          INTEGER NOT NULL,
    CourseType     TEXT NOT NULL,
    Department     TEXT NOT NULL,
    UNIQUE (ProjectId, LegacyCourseId),
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id)
);

CREATE TABLE IF NOT EXISTS ProjectCourseSections (
    Id              TEXT PRIMARY KEY,
    ProjectCourseId TEXT NOT NULL,
    Section         INTEGER NOT NULL,
    ProfessorId     TEXT NOT NULL,
    HoursPerWeek    INTEGER NOT NULL,
    Enrollment      INTEGER NULL,
    UNIQUE (ProjectCourseId, Section),
    FOREIGN KEY (ProjectCourseId) REFERENCES ProjectCourses(Id)
);

CREATE TABLE IF NOT EXISTS ProjectCourseBlocks (
    Id                     TEXT PRIMARY KEY,
    ProjectCourseSectionId TEXT NOT NULL,
    BlockOrder             INTEGER NOT NULL,
    PeriodCount            INTEGER NOT NULL,
    UNIQUE (ProjectCourseSectionId, BlockOrder),
    FOREIGN KEY (ProjectCourseSectionId) REFERENCES ProjectCourseSections(Id)
);

CREATE TABLE IF NOT EXISTS ProfessorTimePreferences (
    ProjectId   TEXT NOT NULL,
    ProfessorId TEXT NOT NULL,
    Day         INTEGER NOT NULL,
    Period      INTEGER NOT NULL,
    State       TEXT NOT NULL CHECK (State IN ('AVAILABLE', 'PREFERRED', 'DISCOURAGED', 'UNAVAILABLE')),
    PRIMARY KEY (ProjectId, ProfessorId, Day, Period),
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id)
);
";

    // Additive tables are deliberately separated from the legacy migration DDL:
    // SQLite cannot add a foreign-key constraint to an existing table in place.
    // Fresh installs get these tables before any application data is written;
    // upgrades receive them in migration 10.
    public const string RelationalExtensions = @"
CREATE TABLE IF NOT EXISTS ProjectCourseSectionProfessors (
    ProjectId TEXT NOT NULL,
    CourseSectionId TEXT NOT NULL,
    ProfessorId TEXT NOT NULL,
    IsPrimary INTEGER NOT NULL DEFAULT 0 CHECK (IsPrimary IN (0, 1)),
    PRIMARY KEY (CourseSectionId, ProfessorId),
    FOREIGN KEY (CourseSectionId) REFERENCES ProjectCourseSections(Id) ON DELETE CASCADE,
    FOREIGN KEY (ProjectId, ProfessorId) REFERENCES Professors(ProjectId, Id) ON DELETE RESTRICT
);
CREATE TABLE IF NOT EXISTS ProjectCourseSectionRooms (
    ProjectId TEXT NOT NULL,
    CourseSectionId TEXT NOT NULL,
    RoomId TEXT NOT NULL,
    IsFixed INTEGER NOT NULL DEFAULT 1 CHECK (IsFixed IN (0, 1)),
    PRIMARY KEY (CourseSectionId, RoomId),
    FOREIGN KEY (CourseSectionId) REFERENCES ProjectCourseSections(Id) ON DELETE CASCADE,
    FOREIGN KEY (ProjectId, RoomId) REFERENCES Rooms(ProjectId, Id) ON DELETE RESTRICT
);
CREATE TABLE IF NOT EXISTS ProjectCourseSectionFixedSlots (
    CourseSectionId TEXT NOT NULL,
    Day INTEGER NOT NULL CHECK (Day BETWEEN 0 AND 6),
    Period INTEGER NOT NULL CHECK (Period BETWEEN 1 AND 24),
    PRIMARY KEY (CourseSectionId, Day, Period),
    FOREIGN KEY (CourseSectionId) REFERENCES ProjectCourseSections(Id) ON DELETE CASCADE
);
CREATE TABLE IF NOT EXISTS TimetableVersionCrossLinks (
    TimetableVersionId TEXT NOT NULL,
    AssignmentAId TEXT NOT NULL,
    AssignmentBId TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    PRIMARY KEY (TimetableVersionId, AssignmentAId, AssignmentBId),
    CHECK (AssignmentAId < AssignmentBId),
    FOREIGN KEY (TimetableVersionId) REFERENCES TimetableVersions(Id) ON DELETE CASCADE
);
";

    public const string UnifiedSchemaV11 = @"
CREATE TABLE SchemaMigrations_v11 (
    Version INTEGER PRIMARY KEY,
    Name TEXT NOT NULL,
    Checksum TEXT NOT NULL,
    AppliedAt TEXT NOT NULL,
    AppVersion TEXT NULL
);
CREATE TABLE MigrationBackups_v11 (
    Id TEXT PRIMARY KEY, CreatedAt TEXT NOT NULL, FilePath TEXT NOT NULL,
    SchemaFrom INTEGER NOT NULL CHECK (SchemaFrom >= 0),
    SchemaTo INTEGER NOT NULL CHECK (SchemaTo > SchemaFrom)
);
CREATE TABLE Departments_v11 (
    Id TEXT PRIMARY KEY, Name TEXT NOT NULL, UpdatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE Semesters_v11 (
    Id TEXT PRIMARY KEY, Name TEXT NOT NULL, UpdatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE Projects_v11 (
    Id TEXT PRIMARY KEY, DepartmentId TEXT NOT NULL, SemesterId TEXT NOT NULL,
    Name TEXT NOT NULL, NameKey TEXT NOT NULL, AcademicYear INTEGER NOT NULL CHECK (AcademicYear BETWEEN 2000 AND 2100),
    CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE (NameKey),
    FOREIGN KEY (DepartmentId) REFERENCES Departments_v11(Id) ON DELETE RESTRICT,
    FOREIGN KEY (SemesterId) REFERENCES Semesters_v11(Id) ON DELETE RESTRICT
);
CREATE TABLE Professors_v11 (
    ProjectId TEXT NOT NULL, ProfessorId TEXT NOT NULL, Name TEXT NOT NULL, UpdatedAt TEXT NOT NULL, DeletedAt TEXT NULL,
    PRIMARY KEY (ProjectId, ProfessorId),
    FOREIGN KEY (ProjectId) REFERENCES Projects_v11(Id) ON DELETE CASCADE
);
CREATE TABLE Rooms_v11 (
    ProjectId TEXT NOT NULL, RoomId TEXT NOT NULL, Name TEXT NOT NULL,
    IsLab INTEGER NOT NULL CHECK (IsLab IN (0,1)), Capacity INTEGER NULL CHECK (Capacity IS NULL OR Capacity >= 0),
    IsImportedFromExcel INTEGER NOT NULL CHECK (IsImportedFromExcel IN (0,1)), UpdatedAt TEXT NOT NULL, DeletedAt TEXT NULL,
    PRIMARY KEY (ProjectId, RoomId), FOREIGN KEY (ProjectId) REFERENCES Projects_v11(Id) ON DELETE CASCADE
);
CREATE TABLE ProjectCourses_v11 (
    ProjectId TEXT NOT NULL, ProjectCourseId TEXT NOT NULL, CourseCode TEXT NOT NULL,
    Name TEXT NOT NULL, Grade INTEGER NOT NULL CHECK (Grade BETWEEN 1 AND 6),
    CourseType TEXT NOT NULL, Department TEXT NOT NULL, UpdatedAt TEXT NOT NULL, DeletedAt TEXT NULL,
    PRIMARY KEY (ProjectId, ProjectCourseId), UNIQUE (ProjectId, CourseCode),
    FOREIGN KEY (ProjectId) REFERENCES Projects_v11(Id) ON DELETE CASCADE
);
CREATE TABLE ProjectCourseSections_v11 (
    ProjectId TEXT NOT NULL, CourseSectionId TEXT NOT NULL, ProjectCourseId TEXT NOT NULL,
    Section INTEGER NOT NULL CHECK (Section > 0), HoursPerWeek INTEGER NOT NULL CHECK (HoursPerWeek > 0),
    Enrollment INTEGER NULL CHECK (Enrollment IS NULL OR Enrollment >= 0),
    IsFixed INTEGER NOT NULL CHECK (IsFixed IN (0,1)), IsSchoolFixed INTEGER NOT NULL CHECK (IsSchoolFixed IN (0,1)),
    SchoolFixedTargetGrade INTEGER NULL CHECK (SchoolFixedTargetGrade IS NULL OR SchoolFixedTargetGrade BETWEEN 1 AND 6),
    UpdatedAt TEXT NOT NULL, DeletedAt TEXT NULL, PRIMARY KEY (ProjectId, CourseSectionId),
    UNIQUE (ProjectId, ProjectCourseId, Section),
    FOREIGN KEY (ProjectId, ProjectCourseId) REFERENCES ProjectCourses_v11(ProjectId, ProjectCourseId) ON DELETE CASCADE
);
CREATE TABLE ProjectCourseBlocks_v11 (
    ProjectId TEXT NOT NULL, CourseBlockId TEXT NOT NULL, CourseSectionId TEXT NOT NULL,
    BlockOrder INTEGER NOT NULL CHECK (BlockOrder > 0), PeriodCount INTEGER NOT NULL CHECK (PeriodCount > 0),
    UpdatedAt TEXT NOT NULL, DeletedAt TEXT NULL,
    PRIMARY KEY (ProjectId, CourseBlockId), UNIQUE (ProjectId, CourseSectionId, BlockOrder),
    FOREIGN KEY (ProjectId, CourseSectionId) REFERENCES ProjectCourseSections_v11(ProjectId, CourseSectionId) ON DELETE CASCADE
);
CREATE TABLE ProjectCourseSectionProfessors_v11 (
    ProjectId TEXT NOT NULL, CourseSectionId TEXT NOT NULL, ProfessorId TEXT NOT NULL,
    IsPrimary INTEGER NOT NULL CHECK (IsPrimary IN (0,1)),
    PRIMARY KEY (ProjectId, CourseSectionId, ProfessorId),
    FOREIGN KEY (ProjectId, CourseSectionId) REFERENCES ProjectCourseSections_v11(ProjectId, CourseSectionId) ON DELETE CASCADE,
    FOREIGN KEY (ProjectId, ProfessorId) REFERENCES Professors_v11(ProjectId, ProfessorId) ON DELETE RESTRICT
);
CREATE UNIQUE INDEX UQ_ProjectCourseSectionProfessors_Primary_v11
    ON ProjectCourseSectionProfessors_v11(ProjectId, CourseSectionId) WHERE IsPrimary = 1;
CREATE TABLE ProjectCourseSectionRooms_v11 (
    ProjectId TEXT NOT NULL, CourseSectionId TEXT NOT NULL, RoomId TEXT NOT NULL, RelationType TEXT NOT NULL CHECK (RelationType IN ('FIXED','UNAVAILABLE')),
    PRIMARY KEY (ProjectId, CourseSectionId, RoomId, RelationType),
    FOREIGN KEY (ProjectId, CourseSectionId) REFERENCES ProjectCourseSections_v11(ProjectId, CourseSectionId) ON DELETE CASCADE,
    FOREIGN KEY (ProjectId, RoomId) REFERENCES Rooms_v11(ProjectId, RoomId) ON DELETE RESTRICT
);
CREATE TABLE ProjectCourseSectionFixedSlots_v11 (
    ProjectId TEXT NOT NULL, CourseSectionId TEXT NOT NULL, Day INTEGER NOT NULL CHECK (Day BETWEEN 0 AND 6),
    Period INTEGER NOT NULL CHECK (Period BETWEEN 1 AND 24),
    PRIMARY KEY (ProjectId, CourseSectionId, Day, Period),
    FOREIGN KEY (ProjectId, CourseSectionId) REFERENCES ProjectCourseSections_v11(ProjectId, CourseSectionId) ON DELETE CASCADE
);
CREATE TABLE ProfessorTimePreferences_v11 (
    ProjectId TEXT NOT NULL, ProfessorId TEXT NOT NULL, Day INTEGER NOT NULL CHECK (Day BETWEEN 0 AND 6),
    Period INTEGER NOT NULL CHECK (Period BETWEEN 1 AND 24),
    State TEXT NOT NULL CHECK (State IN ('AVAILABLE','PREFERRED','DISCOURAGED','UNAVAILABLE')),
    PRIMARY KEY (ProjectId, ProfessorId, Day, Period),
    FOREIGN KEY (ProjectId, ProfessorId) REFERENCES Professors_v11(ProjectId, ProfessorId) ON DELETE CASCADE
);
CREATE TABLE ProjectCrossGroups_v11 (
    ProjectId TEXT NOT NULL, CrossGroupId TEXT NOT NULL, UpdatedAt TEXT NOT NULL,
    PRIMARY KEY (ProjectId, CrossGroupId), FOREIGN KEY (ProjectId) REFERENCES Projects_v11(Id) ON DELETE CASCADE
);
CREATE TABLE ProjectCrossGroupMembers_v11 (
    ProjectId TEXT NOT NULL, CrossGroupId TEXT NOT NULL, BaseCourseId TEXT NOT NULL,
    PRIMARY KEY (ProjectId, CrossGroupId, BaseCourseId),
    FOREIGN KEY (ProjectId, CrossGroupId) REFERENCES ProjectCrossGroups_v11(ProjectId, CrossGroupId) ON DELETE CASCADE
);
CREATE TABLE ProjectRetakeScenarios_v11 (
    ProjectId TEXT NOT NULL, CurrentGrade INTEGER NOT NULL CHECK (CurrentGrade BETWEEN 1 AND 6), RetakeBaseId TEXT NOT NULL,
    PRIMARY KEY (ProjectId, CurrentGrade, RetakeBaseId), FOREIGN KEY (ProjectId) REFERENCES Projects_v11(Id) ON DELETE CASCADE
);
CREATE TABLE ProjectSettings_v11 (
    ProjectId TEXT PRIMARY KEY, SchedulePolicyJson TEXT NOT NULL, UpdatedAt TEXT NOT NULL,
    FOREIGN KEY (ProjectId) REFERENCES Projects_v11(Id) ON DELETE CASCADE
);
CREATE TABLE AppSettings_v11 (
    Id INTEGER PRIMARY KEY CHECK (Id=1), LastActiveProjectId TEXT NULL,
    FOREIGN KEY (LastActiveProjectId) REFERENCES Projects_v11(Id) ON DELETE SET NULL
);
CREATE TABLE SchedulingRuns_v11 (
    Id TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, CreatedAt TEXT NOT NULL, CompletedAt TEXT NULL,
    Status TEXT NOT NULL CHECK (Status IN ('PENDING','RUNNING','COMPLETED','FAILED','CANCELLED')),
    CandidateCount INTEGER NOT NULL CHECK (CandidateCount > 0), TimeLimitSeconds INTEGER NOT NULL CHECK (TimeLimitSeconds > 0),
    DiversityLevel INTEGER NOT NULL CHECK (DiversityLevel >= 0), RandomSeed INTEGER NOT NULL,
    ExistingTimetableRetentionRate REAL NOT NULL CHECK (ExistingTimetableRetentionRate BETWEEN 0 AND 1),
    PreferenceWeight REAL NOT NULL CHECK (PreferenceWeight >= 0), SnapshotJson TEXT NOT NULL, SnapshotSchemaVersion INTEGER NOT NULL CHECK (SnapshotSchemaVersion > 0),
    SelectedCandidateId TEXT NULL, SavedTimetableId TEXT NULL, UNIQUE (ProjectId, Id),
    FOREIGN KEY (ProjectId) REFERENCES Projects_v11(Id) ON DELETE CASCADE,
    FOREIGN KEY (ProjectId, Id, SelectedCandidateId) REFERENCES SchedulingCandidates_v11(ProjectId, RunId, Id) DEFERRABLE INITIALLY DEFERRED,
    FOREIGN KEY (ProjectId, SavedTimetableId) REFERENCES SavedTimetables_v11(ProjectId, Id) DEFERRABLE INITIALLY DEFERRED
);
CREATE TABLE SchedulingRunLogs_v11 (
    Id TEXT PRIMARY KEY, RunId TEXT NOT NULL, CreatedAt TEXT NOT NULL,
    Level TEXT NOT NULL CHECK (Level IN ('TRACE','DEBUG','INFO','WARNING','ERROR','CRITICAL')),
    Message TEXT NOT NULL, Sequence INTEGER NOT NULL CHECK (Sequence >= 0), UNIQUE (RunId, Sequence),
    FOREIGN KEY (RunId) REFERENCES SchedulingRuns_v11(Id) ON DELETE CASCADE
);
CREATE TABLE SchedulingCandidates_v11 (
    Id TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, RunId TEXT NOT NULL, Rank INTEGER NOT NULL CHECK (Rank > 0), TotalScore REAL NOT NULL,
    LunchPeriodsJson TEXT NOT NULL, UNIQUE (RunId, Rank), UNIQUE (ProjectId, Id), UNIQUE (ProjectId, RunId, Id),
    FOREIGN KEY (ProjectId, RunId) REFERENCES SchedulingRuns_v11(ProjectId, Id) ON DELETE CASCADE
);
CREATE TABLE SchedulingCandidateScores_v11 (
    CandidateId TEXT NOT NULL, Metric TEXT NOT NULL CHECK (Metric IN ('SC01','SC02','SC03','SC04')),
    Score REAL NOT NULL, PRIMARY KEY (CandidateId, Metric), FOREIGN KEY (CandidateId) REFERENCES SchedulingCandidates_v11(Id) ON DELETE CASCADE
);
CREATE TABLE SchedulingCandidateAssignments_v11 (
    CandidateId TEXT NOT NULL, AssignmentId TEXT NOT NULL, Sequence INTEGER NOT NULL CHECK (Sequence >= 0),
    ProjectId TEXT NOT NULL, CourseSectionId TEXT NOT NULL, CourseBlockId TEXT NULL,
    Day INTEGER NOT NULL CHECK (Day BETWEEN 0 AND 6), Period INTEGER NOT NULL CHECK (Period BETWEEN 1 AND 24), RoomId TEXT NOT NULL,
    PRIMARY KEY (CandidateId, Sequence), UNIQUE (CandidateId, AssignmentId),
    FOREIGN KEY (ProjectId, CandidateId) REFERENCES SchedulingCandidates_v11(ProjectId, Id) ON DELETE CASCADE,
    FOREIGN KEY (ProjectId, CourseSectionId) REFERENCES ProjectCourseSections_v11(ProjectId, CourseSectionId) ON DELETE RESTRICT,
    FOREIGN KEY (ProjectId, CourseBlockId) REFERENCES ProjectCourseBlocks_v11(ProjectId, CourseBlockId) ON DELETE RESTRICT,
    FOREIGN KEY (ProjectId, RoomId) REFERENCES Rooms_v11(ProjectId, RoomId) ON DELETE RESTRICT
);
CREATE TABLE SavedTimetables_v11 (
    Id TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, Name TEXT NOT NULL, NameKey TEXT NOT NULL,
    CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL, CurrentVersionId TEXT NULL,
    UNIQUE (ProjectId, NameKey), UNIQUE (ProjectId, Id), FOREIGN KEY (ProjectId) REFERENCES Projects_v11(Id) ON DELETE CASCADE,
    FOREIGN KEY (ProjectId, Id, CurrentVersionId) REFERENCES TimetableVersions_v11(ProjectId, SavedTimetableId, Id) DEFERRABLE INITIALLY DEFERRED
);
CREATE TABLE TimetableVersions_v11 (
    Id TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, SavedTimetableId TEXT NOT NULL, Version INTEGER NOT NULL CHECK (Version > 0), CreatedAt TEXT NOT NULL,
    SourceCandidateId TEXT NULL, SnapshotJson TEXT NULL, SnapshotSchemaVersion INTEGER NOT NULL CHECK (SnapshotSchemaVersion > 0), LunchPeriodsJson TEXT NULL,
    UNIQUE (SavedTimetableId, Version), UNIQUE (ProjectId, Id), UNIQUE (ProjectId, SavedTimetableId, Id),
    FOREIGN KEY (ProjectId, SavedTimetableId) REFERENCES SavedTimetables_v11(ProjectId, Id) ON DELETE CASCADE,
    FOREIGN KEY (ProjectId, SourceCandidateId) REFERENCES SchedulingCandidates_v11(ProjectId, Id) DEFERRABLE INITIALLY DEFERRED
);
CREATE TABLE TimetableVersionAssignments_v11 (
    TimetableVersionId TEXT NOT NULL, AssignmentId TEXT NOT NULL, Sequence INTEGER NOT NULL CHECK (Sequence >= 0),
    ProjectId TEXT NOT NULL, CourseSectionId TEXT NOT NULL, CourseBlockId TEXT NULL,
    Day INTEGER NOT NULL CHECK (Day BETWEEN 0 AND 6), Period INTEGER NOT NULL CHECK (Period BETWEEN 1 AND 24), RoomId TEXT NOT NULL,
    PRIMARY KEY (TimetableVersionId, Sequence), UNIQUE (TimetableVersionId, AssignmentId),
    FOREIGN KEY (ProjectId, TimetableVersionId) REFERENCES TimetableVersions_v11(ProjectId, Id) ON DELETE CASCADE,
    FOREIGN KEY (ProjectId, CourseSectionId) REFERENCES ProjectCourseSections_v11(ProjectId, CourseSectionId) ON DELETE RESTRICT,
    FOREIGN KEY (ProjectId, CourseBlockId) REFERENCES ProjectCourseBlocks_v11(ProjectId, CourseBlockId) ON DELETE RESTRICT,
    FOREIGN KEY (ProjectId, RoomId) REFERENCES Rooms_v11(ProjectId, RoomId) ON DELETE RESTRICT
);
CREATE TABLE TimetableVersionCrossLinks_v11 (
    TimetableVersionId TEXT NOT NULL, AssignmentAId TEXT NOT NULL, AssignmentBId TEXT NOT NULL, CreatedAt TEXT NOT NULL,
    PRIMARY KEY (TimetableVersionId, AssignmentAId, AssignmentBId), CHECK (AssignmentAId <= AssignmentBId),
    FOREIGN KEY (TimetableVersionId, AssignmentAId) REFERENCES TimetableVersionAssignments_v11(TimetableVersionId, AssignmentId) ON DELETE CASCADE,
    FOREIGN KEY (TimetableVersionId, AssignmentBId) REFERENCES TimetableVersionAssignments_v11(TimetableVersionId, AssignmentId) ON DELETE CASCADE
);
CREATE TABLE SavedTimetableActivities_v11 (
    Id TEXT PRIMARY KEY, SavedTimetableId TEXT NOT NULL, CreatedAt TEXT NOT NULL,
    Category TEXT NOT NULL CHECK (Category IN ('CREATED','EDITED','FINALIZED','UNFINALIZED','EXPORTED','RESTORED','INFO','저장','편집','수동 편집','확정','내보내기','복원','정보')),
    Description TEXT NOT NULL, RouteKey TEXT NULL,
    FOREIGN KEY (SavedTimetableId) REFERENCES SavedTimetables_v11(Id) ON DELETE CASCADE
);
CREATE TABLE FinalizedTimetables_v11 (
    ProjectId TEXT PRIMARY KEY, TimetableVersionId TEXT NOT NULL UNIQUE, FinalizedAt TEXT NOT NULL,
    FOREIGN KEY (ProjectId) REFERENCES Projects_v11(Id) ON DELETE RESTRICT,
    FOREIGN KEY (ProjectId, TimetableVersionId) REFERENCES TimetableVersions_v11(ProjectId, Id) ON DELETE RESTRICT
);
CREATE INDEX IX_Professors_Project_v11 ON Professors_v11(ProjectId, ProfessorId);
CREATE INDEX IX_Sections_ProjectProfessor_v11 ON ProjectCourseSectionProfessors_v11(ProjectId, ProfessorId, CourseSectionId);
CREATE INDEX IX_Runs_ProjectCreated_v11 ON SchedulingRuns_v11(ProjectId, CreatedAt DESC);
CREATE INDEX IX_Logs_RunSequence_v11 ON SchedulingRunLogs_v11(RunId, Sequence);
CREATE INDEX IX_Candidates_RunRank_v11 ON SchedulingCandidates_v11(RunId, Rank);
CREATE INDEX IX_CandidateAssignments_ParentSequence_v11 ON SchedulingCandidateAssignments_v11(CandidateId, Sequence);
CREATE INDEX IX_SavedTimetables_ProjectCreated_v11 ON SavedTimetables_v11(ProjectId, CreatedAt DESC);
CREATE INDEX IX_Versions_SavedCreated_v11 ON TimetableVersions_v11(SavedTimetableId, CreatedAt DESC);
CREATE INDEX IX_VersionAssignments_ParentSequence_v11 ON TimetableVersionAssignments_v11(TimetableVersionId, Sequence);
";

    public const string SavedTimetableActivityCategoriesV12 = @"
CREATE TABLE SavedTimetableActivities_v12 (
    Id TEXT PRIMARY KEY,
    SavedTimetableId TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    Category TEXT NOT NULL CHECK (Category IN (
        'CREATED','EDITED','FINALIZED','UNFINALIZED','EXPORTED','RESTORED','INFO',
        '저장','편집','수동 편집','확정','내보내기','복원','정보',
        '시간표 불러오기','시간표 저장','시간표 확정','시간표 확정 취소','교수 추가')),
    Description TEXT NOT NULL,
    RouteKey TEXT NULL,
    FOREIGN KEY (SavedTimetableId) REFERENCES SavedTimetables(Id) ON DELETE CASCADE
);
INSERT INTO SavedTimetableActivities_v12
    (Id,SavedTimetableId,CreatedAt,Category,Description,RouteKey)
SELECT Id,SavedTimetableId,CreatedAt,Category,Description,RouteKey
FROM SavedTimetableActivities;
DROP TABLE SavedTimetableActivities;
ALTER TABLE SavedTimetableActivities_v12 RENAME TO SavedTimetableActivities;
";

    public const string TimetableAssignmentSlotsV13 = @"
CREATE TABLE TimetableVersionAssignmentSlots (
    TimetableVersionId TEXT NOT NULL,
    AssignmentId TEXT NOT NULL,
    SlotSequence INTEGER NOT NULL CHECK (SlotSequence >= 0),
    ProjectId TEXT NOT NULL,
    Day INTEGER NOT NULL CHECK (Day BETWEEN 0 AND 6),
    Period INTEGER NOT NULL CHECK (Period BETWEEN 1 AND 24),
    RoomId TEXT NOT NULL,
    PRIMARY KEY (TimetableVersionId, AssignmentId, SlotSequence),
    UNIQUE (TimetableVersionId, SlotSequence),
    FOREIGN KEY (TimetableVersionId, AssignmentId)
        REFERENCES TimetableVersionAssignments(TimetableVersionId, AssignmentId) ON DELETE CASCADE,
    FOREIGN KEY (ProjectId, TimetableVersionId)
        REFERENCES TimetableVersions(ProjectId, Id) ON DELETE CASCADE,
    FOREIGN KEY (ProjectId, RoomId)
        REFERENCES Rooms(ProjectId, RoomId) ON DELETE RESTRICT
);
INSERT INTO TimetableVersionAssignmentSlots
    (TimetableVersionId,AssignmentId,SlotSequence,ProjectId,Day,Period,RoomId)
SELECT TimetableVersionId,AssignmentId,Sequence,ProjectId,Day,Period,RoomId
FROM TimetableVersionAssignments;
CREATE INDEX IX_VersionAssignmentSlots_ParentSequence
    ON TimetableVersionAssignmentSlots(TimetableVersionId, SlotSequence);
";

    public const string SchoolOnboardingSettingsV14 = @"
ALTER TABLE AppSettings ADD COLUMN SchoolOnboardingCompleted INTEGER NOT NULL DEFAULT 0;
ALTER TABLE AppSettings ADD COLUMN SchoolName TEXT NULL;
";

    public const string SchoolContactSettingsV15 = @"
ALTER TABLE AppSettings ADD COLUMN ContactPersonName TEXT NULL;
";

    // First-run state per user database: whether the bundled example project still has to be
    // added (see FirstRunGuideStates) and whether the usage tutorial was completed or skipped.
    public const string FirstRunGuideV16 = @"
ALTER TABLE AppSettings ADD COLUMN ExampleProjectState TEXT NULL;
ALTER TABLE AppSettings ADD COLUMN TutorialState TEXT NULL;
";

    public const string ProjectScopedStorage = @"
CREATE TABLE IF NOT EXISTS ProjectCrossGroups (
    ProjectId   TEXT NOT NULL,
    Id          TEXT NOT NULL,
    BaseIdsJson TEXT NOT NULL,
    PRIMARY KEY (ProjectId, Id),
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id)
);

CREATE TABLE IF NOT EXISTS ProjectRetakeScenarios (
    ProjectId    TEXT NOT NULL,
    CurrentGrade INTEGER NOT NULL,
    RetakeBaseId TEXT NOT NULL,
    PRIMARY KEY (ProjectId, CurrentGrade, RetakeBaseId),
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id)
);

CREATE TABLE IF NOT EXISTS ProjectSettings (
    ProjectId          TEXT PRIMARY KEY,
    SchedulePolicyJson TEXT NOT NULL,
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id)
);
";

    public const string SchedulingRunPersistence = @"
CREATE TABLE IF NOT EXISTS SchedulingRuns (
    Id TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, CreatedAt TEXT NOT NULL,
    CompletedAt TEXT NULL, Status TEXT NOT NULL, CandidateCount INTEGER NOT NULL,
    TimeLimitSeconds INTEGER NOT NULL, DiversityLevel INTEGER NOT NULL,
    RandomSeed INTEGER NOT NULL, ExistingTimetableRetentionRate REAL NOT NULL,
    PreferenceWeight REAL NOT NULL, SnapshotJson TEXT NOT NULL,
    SelectedCandidateId TEXT NULL, SavedTimetableId TEXT NULL,
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id)
);
CREATE INDEX IF NOT EXISTS IX_SchedulingRuns_ProjectCreated
    ON SchedulingRuns(ProjectId, CreatedAt DESC);
CREATE TABLE IF NOT EXISTS SchedulingRunLogs (
    Id TEXT PRIMARY KEY, RunId TEXT NOT NULL, CreatedAt TEXT NOT NULL,
    Level TEXT NOT NULL, Message TEXT NOT NULL, Sequence INTEGER NOT NULL,
    UNIQUE (RunId, Sequence), FOREIGN KEY (RunId) REFERENCES SchedulingRuns(Id)
);
CREATE TABLE IF NOT EXISTS SchedulingCandidates (
    Id TEXT PRIMARY KEY, RunId TEXT NOT NULL, Rank INTEGER NOT NULL,
    TotalScore REAL NOT NULL, Sc01 REAL NOT NULL, Sc02 REAL NOT NULL,
    Sc03 REAL NOT NULL, Sc04 REAL NOT NULL, LunchPeriodsJson TEXT NOT NULL,
    UNIQUE (RunId, Rank), FOREIGN KEY (RunId) REFERENCES SchedulingRuns(Id)
);
CREATE TABLE IF NOT EXISTS SchedulingCandidateAssignments (
    CandidateId TEXT NOT NULL, Sequence INTEGER NOT NULL, CourseId TEXT NOT NULL,
    Day INTEGER NOT NULL, Period INTEGER NOT NULL, RoomId TEXT NOT NULL,
    AssignmentId TEXT NOT NULL, PRIMARY KEY (CandidateId, Sequence),
    FOREIGN KEY (CandidateId) REFERENCES SchedulingCandidates(Id)
);
CREATE TABLE IF NOT EXISTS TimetableVersions (
    Id TEXT PRIMARY KEY, SavedTimetableId TEXT NOT NULL, Version INTEGER NOT NULL,
    CreatedAt TEXT NOT NULL, SourceCandidateId TEXT NOT NULL,
    UNIQUE (SavedTimetableId, Version),
    FOREIGN KEY (SavedTimetableId) REFERENCES SavedTimetables(Id),
    FOREIGN KEY (SourceCandidateId) REFERENCES SchedulingCandidates(Id)
);
CREATE TABLE IF NOT EXISTS TimetableVersionAssignments (
    TimetableVersionId TEXT NOT NULL, Sequence INTEGER NOT NULL, CourseId TEXT NOT NULL,
    Day INTEGER NOT NULL, Period INTEGER NOT NULL, RoomId TEXT NOT NULL,
    AssignmentId TEXT NOT NULL, PRIMARY KEY (TimetableVersionId, Sequence),
    FOREIGN KEY (TimetableVersionId) REFERENCES TimetableVersions(Id)
);
";

    public const string CreateAll = @"
CREATE TABLE IF NOT EXISTS Courses (
    ProjectId         TEXT NOT NULL,
    Id                TEXT NOT NULL,
    Name              TEXT NOT NULL,
    Grade             INTEGER NOT NULL,
    HoursPerWeek      INTEGER NOT NULL,
    CourseType        TEXT NOT NULL,
    ProfessorId       TEXT NOT NULL,
    ExpectedEnrollment INTEGER NULL,
    Section           INTEGER NOT NULL DEFAULT 1,
    Department        TEXT NOT NULL,
    FixedRoomsJson    TEXT NOT NULL,
    UnavailableRoomsJson TEXT NOT NULL DEFAULT '[]',
    BlockStructureJson TEXT NOT NULL,
    IsFixed           INTEGER NOT NULL,
    FixedSlotsJson    TEXT NOT NULL,
    IsSchoolFixed     INTEGER NOT NULL DEFAULT 0,
    SchoolFixedTargetGrade INTEGER NOT NULL DEFAULT 0,
    CoteachProfsJson  TEXT NOT NULL,
    PRIMARY KEY (ProjectId, Id, Section)
);

CREATE TABLE IF NOT EXISTS Professors (
    ProjectId            TEXT NOT NULL,
    Id                   TEXT NOT NULL,
    Name                 TEXT NOT NULL,
    UnavailableSlotsJson TEXT NOT NULL,
    UnavailableRoomsJson TEXT NOT NULL DEFAULT '[]',
    PRIMARY KEY (ProjectId, Id)
);

CREATE TABLE IF NOT EXISTS Rooms (
    ProjectId           TEXT NOT NULL,
    Id                  TEXT NOT NULL,
    Name                TEXT NOT NULL,
    IsLab               INTEGER NOT NULL DEFAULT 0,
    Capacity            INTEGER NOT NULL DEFAULT 0,
    IsImportedFromExcel INTEGER NOT NULL DEFAULT 0,
    PRIMARY KEY (ProjectId, Id)
);

CREATE TABLE IF NOT EXISTS CrossGroups (
    Id          TEXT PRIMARY KEY,
    BaseIdsJson TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS RetakeScenarios (
    CurrentGrade  INTEGER NOT NULL,
    RetakeBaseId  TEXT NOT NULL,
    PRIMARY KEY (CurrentGrade, RetakeBaseId)
);

CREATE TABLE IF NOT EXISTS AppSettings (
    Id                 INTEGER PRIMARY KEY CHECK (Id = 1),
    SchedulePolicyJson TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS SavedTimetables (
    Id              TEXT PRIMARY KEY,
    ProjectId       TEXT NOT NULL,
    Name            TEXT NOT NULL,
    CreatedAt       TEXT NOT NULL,
    AssignmentsJson TEXT NOT NULL,
    SnapshotJson    TEXT,
    LunchPeriodsJson TEXT
);

CREATE TABLE IF NOT EXISTS SavedTimetableManualCrossLinks (
    Id              TEXT PRIMARY KEY,
    SavedTimetableId TEXT NOT NULL,
    SourceCourseId  TEXT NOT NULL,
    SourceGrade     INTEGER NOT NULL,
    SourceSection   TEXT NULL,
    SourceDay       INTEGER NOT NULL,
    SourcePeriod    INTEGER NOT NULL,
    SourceRoomId    TEXT NOT NULL,
    TargetCourseId  TEXT NOT NULL,
    TargetGrade     INTEGER NOT NULL,
    TargetSection   TEXT NULL,
    TargetDay       INTEGER NOT NULL,
    TargetPeriod    INTEGER NOT NULL,
    TargetRoomId    TEXT NOT NULL,
    PolicyType      TEXT NOT NULL,
    SourceAssignmentId TEXT NULL,
    TargetAssignmentId TEXT NULL,
    CreatedAt       TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS SavedTimetableActivities (
    Id                TEXT PRIMARY KEY,
    SavedTimetableId  TEXT NOT NULL,
    CreatedAt         TEXT NOT NULL,
    Category          TEXT NOT NULL,
    Description       TEXT NOT NULL,
    RouteKey          TEXT NULL
);

CREATE TABLE IF NOT EXISTS FinalizedTimetables (
    ProjectId         TEXT PRIMARY KEY,
    SavedTimetableId  TEXT NOT NULL,
    FinalizedAt       TEXT NOT NULL,
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id),
    FOREIGN KEY (SavedTimetableId) REFERENCES SavedTimetables(Id)
);
";
}
