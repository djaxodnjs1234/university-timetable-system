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

CREATE TABLE IF NOT EXISTS RoomAvailability (
    ProjectId TEXT NOT NULL,
    RoomId    TEXT NOT NULL,
    Day       INTEGER NOT NULL,
    Period    INTEGER NOT NULL,
    IsAvailable INTEGER NOT NULL CHECK (IsAvailable IN (0, 1)),
    PRIMARY KEY (ProjectId, RoomId, Day, Period),
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id)
);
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
