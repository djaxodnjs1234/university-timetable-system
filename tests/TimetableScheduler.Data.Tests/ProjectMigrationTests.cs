using Microsoft.Data.Sqlite;
using System.Text.Json;
using TimetableScheduler.Domain;

namespace TimetableScheduler.Data.Tests;

public sealed class ProjectMigrationTests : IDisposable
{
    private readonly string _dir=Path.Combine(Path.GetTempPath(),"TimetableScheduler.ProjectMigrationTests",Guid.NewGuid().ToString("N"));
    private readonly string _db;

    public ProjectMigrationTests()
    {
        Directory.CreateDirectory(_dir);
        _db=Path.Combine(_dir,"schema.db");
    }

    [Fact]
    public void EnsureCreated_UsesOnlyUnifiedRelationalSchema()
    {
        Repository().EnsureCreated();
        using var conn=Open();
        foreach(var removed in new[]{"Courses","CrossGroups","RetakeScenarios","SavedTimetableManualCrossLinks","RoomAvailability","AppUsers"})
            Assert.Equal(0,Scalar(conn,"SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='"+removed+"'"));
        foreach(var required in new[]{"ProjectCourses","ProjectCourseSections","ProjectCourseBlocks","ProjectCourseSectionProfessors","ProjectCourseSectionRooms","ProjectCourseSectionFixedSlots","ProjectCrossGroupMembers","SchedulingCandidateScores","TimetableVersionCrossLinks","TimetableVersionAssignmentSlots"})
            Assert.Equal(1,Scalar(conn,"SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='"+required+"'"));
    }

    [Fact]
    public void EnsureCreated_NormalizesLegacyProfessorTimeStatesAndEnforcesTwoStates()
    {
        var repo = Repository();
        repo.EnsureCreated();
        repo.SaveAll(SampleData());
        using (var conn = Open())
        {
            Execute(conn, @"DROP TABLE ProfessorTimePreferences;
                CREATE TABLE ProfessorTimePreferences (
                    ProjectId TEXT NOT NULL, ProfessorId TEXT NOT NULL,
                    Day INTEGER NOT NULL, Period INTEGER NOT NULL,
                    State TEXT NOT NULL CHECK (State IN ('AVAILABLE','PREFERRED','DISCOURAGED','UNAVAILABLE')),
                    PRIMARY KEY (ProjectId,ProfessorId,Day,Period),
                    FOREIGN KEY (ProjectId,ProfessorId) REFERENCES Professors(ProjectId,ProfessorId) ON DELETE CASCADE
                );
                INSERT INTO ProfessorTimePreferences VALUES
                    ('legacy-workspace','P1',0,1,'PREFERRED'),
                    ('legacy-workspace','P1',0,2,'DISCOURAGED'),
                    ('legacy-workspace','P1',0,3,'UNAVAILABLE');
                DELETE FROM SchemaMigrations WHERE Version=16;");
        }

        repo.EnsureCreated();

        Assert.Equal(new[] { ProjectInputState.Available, ProjectInputState.Available, ProjectInputState.Unavailable },
            repo.LoadProfessorTimePreferences(ProjectScope.LegacyProjectId, "P1").Select(row => row.State));
        using var migrated = Open();
        Assert.Throws<SqliteException>(() => Execute(migrated,
            "INSERT INTO ProfessorTimePreferences VALUES ('legacy-workspace','P1',0,4,'PREFERRED')"));
        Assert.Empty(QueryForeignKeyIssues(migrated));
    }

    [Fact]
    public void EnsureCreated_UpgradesPopulatedVersionTenDatabaseWithoutDataLoss()
    {
        SeedVersionTenDatabase();
        var repo=Repository();repo.EnsureCreated();

        var data=repo.LoadAll();var saved=Assert.Single(repo.LoadSavedTimetables());
        var course=Assert.Single(data.Courses);
        Assert.Equal("C1",course.Id);Assert.Equal("P1",course.ProfessorId);Assert.Equal(new[]{"P2"},course.CoteachProfs);
        Assert.Equal("A1",Assert.Single(saved.Assignments).AssignmentId);
        Assert.Equal("saved",repo.LoadFinalizedTimetableId(ProjectScope.LegacyProjectId));
        using var conn=Open();
        Assert.Equal(0,Scalar(conn,"SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Courses'"));
        Assert.Equal(0,Scalar(conn,"SELECT COUNT(*) FROM pragma_table_info('SavedTimetables') WHERE name='AssignmentsJson'"));
        Assert.Empty(QueryForeignKeyIssues(conn));
    }

    [Fact]
    public void EnsureCreated_RecordsNamedChecksummedMigrationAndReservedVersionThree()
    {
        Repository().EnsureCreated();
        using var conn=Open();
        Assert.Equal("reserved-migration-number",Text(conn,"SELECT Name FROM SchemaMigrations WHERE Version=3"));
        Assert.Equal("not-released",Text(conn,"SELECT Checksum FROM SchemaMigrations WHERE Version=3"));
        Assert.Equal("unified-relational-storage",Text(conn,"SELECT Name FROM SchemaMigrations WHERE Version=11"));
        Assert.Equal(64,Text(conn,"SELECT Checksum FROM SchemaMigrations WHERE Version=11").Length);
        Assert.Equal("saved-timetable-activity-categories",Text(conn,"SELECT Name FROM SchemaMigrations WHERE Version=12"));
        Assert.Equal(64,Text(conn,"SELECT Checksum FROM SchemaMigrations WHERE Version=12").Length);
        Assert.Equal("timetable-assignment-slots",Text(conn,"SELECT Name FROM SchemaMigrations WHERE Version=13"));
        Assert.Equal(64,Text(conn,"SELECT Checksum FROM SchemaMigrations WHERE Version=13").Length);
    }

    [Fact]
    public void EnsureCreated_UpgradesVersionElevenActivityConstraintAndAcceptsApplicationCategories()
    {
        var repo=Repository();repo.EnsureCreated();repo.SaveAll(SampleData());
        repo.UpsertSavedTimetable(new SavedTimetableRecord("saved","Saved",DateTime.UtcNow,Array.Empty<TimetableAssignmentRow>()));
        using(var conn=Open())
        {
            Execute(conn,@"DELETE FROM SchemaMigrations WHERE Version=12;
                ALTER TABLE SavedTimetableActivities RENAME TO SavedTimetableActivities_latest;
                CREATE TABLE SavedTimetableActivities (
                    Id TEXT PRIMARY KEY,SavedTimetableId TEXT NOT NULL,CreatedAt TEXT NOT NULL,
                    Category TEXT NOT NULL CHECK (Category IN ('CREATED','EDITED','FINALIZED','UNFINALIZED','EXPORTED','RESTORED','INFO','저장','편집','수동 편집','확정','내보내기','복원','정보')),
                    Description TEXT NOT NULL,RouteKey TEXT NULL,
                    FOREIGN KEY (SavedTimetableId) REFERENCES SavedTimetables(Id) ON DELETE CASCADE);
                INSERT INTO SavedTimetableActivities SELECT * FROM SavedTimetableActivities_latest;
                DROP TABLE SavedTimetableActivities_latest;");
        }

        repo.EnsureCreated();
        var categories=new[]{"시간표 불러오기","시간표 저장","시간표 확정","시간표 확정 취소","교수 추가","수동 편집","내보내기"};
        foreach(var category in categories)
            repo.AddSavedTimetableActivity(new SavedTimetableActivityRecord(Guid.NewGuid().ToString(),"saved",DateTime.UtcNow,category,"test"));

        Assert.True(File.Exists(repo.LastMigrationBackupPath));
        Assert.Equal(categories.Order(),repo.LoadSavedTimetableActivities("saved").Select(activity=>activity.Category).Order());
    }

    [Fact]
    public void InputAndSavedTimetable_RoundTripWithoutRelationshipJsonColumns()
    {
        var repo=Repository();repo.EnsureCreated();repo.SaveAll(SampleData());
        repo.UpsertSavedTimetable(new SavedTimetableRecord("saved","Saved",DateTime.UtcNow,new[]{new TimetableAssignmentRow("C1",0,1,"R1","A1")}));
        var data=repo.LoadAll();var saved=Assert.Single(repo.LoadSavedTimetables());
        Assert.Equal("P1",Assert.Single(data.Courses).ProfessorId);
        Assert.Equal("A1",Assert.Single(saved.Assignments).AssignmentId);
        using var conn=Open();
        Assert.Equal(0,Scalar(conn,"SELECT COUNT(*) FROM pragma_table_info('SavedTimetables') WHERE name='AssignmentsJson'"));
        Assert.Equal(0,Scalar(conn,"SELECT COUNT(*) FROM pragma_table_info('Professors') WHERE name='UnavailableSlotsJson'"));
        Assert.Equal(0,Scalar(conn,"SELECT COUNT(*) FROM pragma_table_info('ProjectCourses') WHERE name LIKE '%Json'"));
    }

    [Fact]
    public void AssignmentIds_AreUniqueWithinTheirParent()
    {
        var repo=Repository();repo.EnsureCreated();repo.SaveAll(SampleData());
        repo.UpsertSavedTimetable(new SavedTimetableRecord("saved","Saved",DateTime.UtcNow,new[]{new TimetableAssignmentRow("C1",0,1,"R1","A1")}));
        using var conn=Open();using var command=conn.CreateCommand();
        command.CommandText=@"INSERT INTO TimetableVersionAssignments
            (TimetableVersionId,AssignmentId,Sequence,ProjectId,CourseSectionId,CourseBlockId,Day,Period,RoomId)
            SELECT TimetableVersionId,AssignmentId,99,ProjectId,CourseSectionId,CourseBlockId,Day,Period,RoomId FROM TimetableVersionAssignments LIMIT 1";
        Assert.Throws<SqliteException>(()=>command.ExecuteNonQuery());
    }

    [Fact]
    public void CandidateAssignmentIds_AreUniqueWithinCandidate()
    {
        var repo=Repository();repo.EnsureCreated();repo.SaveAll(SampleData());
        var run=new SchedulingRunRecord("run",ProjectScope.LegacyProjectId,DateTime.UtcNow,null,"RUNNING",1,30,0,1,0,1,JsonSerializer.Serialize(AppData.Empty()));
        repo.CreateSchedulingRun(run);
        repo.CompleteSchedulingRun(run.Id,"COMPLETED",
            new[]{new SchedulingCandidateRecord("candidate",run.Id,1,1,1,1,1,1,"{}")},
            new[]{new SchedulingCandidateAssignmentRecord("candidate",0,"C1",0,1,"R1","A1")});
        using var conn=Open();using var command=conn.CreateCommand();
        command.CommandText=@"INSERT INTO SchedulingCandidateAssignments
            (CandidateId,AssignmentId,Sequence,ProjectId,CourseSectionId,CourseBlockId,Day,Period,RoomId)
            SELECT CandidateId,AssignmentId,99,ProjectId,CourseSectionId,CourseBlockId,Day,Period,RoomId FROM SchedulingCandidateAssignments LIMIT 1";
        Assert.Throws<SqliteException>(()=>command.ExecuteNonQuery());
    }

    [Fact]
    public void VersionAssignments_CannotReferenceAnotherProjectsSection()
    {
        var repo=Repository();repo.EnsureCreated();repo.SaveAll(SampleData());
        repo.UpsertSavedTimetable(new SavedTimetableRecord("saved","Saved",DateTime.UtcNow,new[]{new TimetableAssignmentRow("C1",0,1,"R1","A1")}));
        var second=repo.CreateProject("Second",2026,"1학기");repo.SaveAll(SampleData(),second.Id);
        using var conn=Open();using var command=conn.CreateCommand();
        command.CommandText=@"INSERT INTO TimetableVersionAssignments
            (TimetableVersionId,AssignmentId,Sequence,ProjectId,CourseSectionId,CourseBlockId,Day,Period,RoomId)
            SELECT v.Id,'CROSS-PROJECT',99,@ProjectId,s.CourseSectionId,NULL,0,2,'R1'
            FROM TimetableVersions v,ProjectCourseSections s
            WHERE v.SavedTimetableId='saved' AND s.ProjectId=@ProjectId LIMIT 1";
        command.Parameters.AddWithValue("@ProjectId",second.Id);
        Assert.Throws<SqliteException>(()=>command.ExecuteNonQuery());
    }

    [Fact]
    public void ProfessorPreferences_AreProjectScopedAndForeignKeyProtected()
    {
        var repo=Repository();repo.EnsureCreated();repo.SaveAll(SampleData());
        repo.SaveProfessorTimePreferences(ProjectScope.LegacyProjectId,"P1",new[]{new ProfessorTimePreferenceRecord(ProjectScope.LegacyProjectId,"P1",0,1,ProjectInputState.Unavailable)});
        Assert.Equal(ProjectInputState.Unavailable,Assert.Single(repo.LoadProfessorTimePreferences(ProjectScope.LegacyProjectId,"P1")).State);
        Assert.Throws<SqliteException>(()=>repo.SaveProfessorTimePreferences(ProjectScope.LegacyProjectId,"missing",new[]{new ProfessorTimePreferenceRecord(ProjectScope.LegacyProjectId,"missing",0,1,ProjectInputState.Available)}));
    }

    [Fact]
    public void Finalization_ReferencesImmutableCurrentVersion()
    {
        var repo=Repository();repo.EnsureCreated();repo.SaveAll(SampleData());
        repo.UpsertSavedTimetable(new SavedTimetableRecord("saved","Saved",DateTime.UtcNow,new[]{new TimetableAssignmentRow("C1",0,1,"R1","A1")}));
        var version=Assert.Single(repo.LoadTimetableVersions("saved"));repo.FinalizeSavedTimetable(ProjectScope.LegacyProjectId,"saved");
        using var conn=Open();Assert.Equal(version.Id,Text(conn,"SELECT TimetableVersionId FROM FinalizedTimetables"));
    }

    [Fact]
    public void EnsureCreated_IsIdempotentAndKeepsWalEnabled()
    {
        var repo=Repository();repo.EnsureCreated();repo.EnsureCreated();
        using var conn=Open();Assert.Equal(1,Scalar(conn,"SELECT COUNT(*) FROM SchemaMigrations WHERE Version=11"));
        Assert.Equal("wal",Text(conn,"PRAGMA journal_mode").ToLowerInvariant());
    }

    [Fact]
    public void EnsureCreated_DetectsChangedAppliedMigration()
    {
        var repo=Repository();repo.EnsureCreated();
        using(var conn=Open()){using var command=conn.CreateCommand();command.CommandText="UPDATE SchemaMigrations SET Checksum='changed' WHERE Version=11";command.ExecuteNonQuery();}
        Assert.Throws<InvalidOperationException>(()=>repo.EnsureCreated());
    }

    [Fact]
    public void EnsureCreated_StoresLineEndingIndependentChecksums()
    {
        Repository().EnsureCreated();
        using var conn=Open();
        foreach(var (version,field) in ChecksummedMigrations)
            Assert.Equal(SchemaHash(field,"\n"),Text(conn,"SELECT Checksum FROM SchemaMigrations WHERE Version="+version));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void EnsureCreated_AcceptsChecksumsFromEitherLineEndingBuild(string newline)
    {
        var repo=Repository();repo.EnsureCreated();
        using(var conn=Open())
            foreach(var (version,field) in ChecksummedMigrations)
                Execute(conn,$"UPDATE SchemaMigrations SET Checksum='{SchemaHash(field,newline)}' WHERE Version={version}");
        repo.EnsureCreated();
    }

    private static readonly (int Version,string Field)[] ChecksummedMigrations=
        {(11,"UnifiedSchemaV11"),(12,"SavedTimetableActivityCategoriesV12"),(13,"TimetableAssignmentSlotsV13")};

    private static string SchemaHash(string field,string newline)
    {
        var schema=typeof(SqliteRepository).Assembly.GetType("TimetableScheduler.Data.SqliteSchema",throwOnError:true)!;
        var sql=(string)schema.GetField(field)!.GetRawConstantValue()!;
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(sql.ReplaceLineEndings(newline))));
    }

    [Fact]
    public void SnapshotReadsUseStoredSchemaVersion()
    {
        var repo=Repository();repo.EnsureCreated();repo.SaveAll(SampleData());
        repo.UpsertSavedTimetable(new SavedTimetableRecord("saved","Saved",DateTime.UtcNow,Array.Empty<TimetableAssignmentRow>(),SnapshotJson:"{}"));
        using(var conn=Open()){using var command=conn.CreateCommand();command.CommandText="UPDATE TimetableVersions SET SnapshotSchemaVersion=99 WHERE SavedTimetableId='saved'";command.ExecuteNonQuery();}
        Assert.Throws<NotSupportedException>(()=>repo.LoadSavedTimetables());
    }

    [Fact]
    public void DatabaseChecksRejectInvalidRanges()
    {
        var repo=Repository();repo.EnsureCreated();repo.SaveAll(SampleData());
        using var conn=Open();using var command=conn.CreateCommand();
        command.CommandText="INSERT INTO ProfessorTimePreferences VALUES('legacy-workspace','P1',99,1,'AVAILABLE')";
        Assert.Throws<SqliteException>(()=>command.ExecuteNonQuery());
    }

    private SqliteRepository Repository()=>new(_db);

    private void SeedVersionTenDatabase()
    {
        using var conn=Open();
        Execute(conn,LegacySchema("CreateAll"));
        Execute(conn,LegacySchema("ProjectMigrationFoundation"));
        Execute(conn,LegacySchema("ProjectInputNormalization"));
        Execute(conn,LegacySchema("ProjectScopedStorage"));
        Execute(conn,LegacySchema("SchedulingRunPersistence"));
        Execute(conn,LegacySchema("RelationalExtensions"));
        Execute(conn,@"ALTER TABLE SchemaMigrations ADD COLUMN Name TEXT;
            ALTER TABLE SchemaMigrations ADD COLUMN Checksum TEXT;
            ALTER TABLE AppSettings ADD COLUMN LastActiveProjectId TEXT NULL;
            INSERT INTO Departments VALUES('legacy-department','Department');
            INSERT INTO Semesters VALUES('legacy-semester','Semester');
            INSERT INTO Projects VALUES('legacy-workspace','legacy-department','legacy-semester','Legacy',2026,'2026-01-01T00:00:00Z');
            INSERT INTO AppSettings VALUES(1,'{}','legacy-workspace');
            INSERT INTO Professors VALUES('legacy-workspace','P1','Primary','[]','[]');
            INSERT INTO Professors VALUES('legacy-workspace','P2','Co-teacher','[]','[]');
            INSERT INTO Rooms VALUES('legacy-workspace','R1','Room',0,20,0);
            INSERT INTO Courses VALUES('legacy-workspace','C1','Course',1,1,'MAJOR','P1',10,1,'Department','[""R1""]','[]','[1]',1,'[{""Day"":0,""Period"":1}]',0,0,'[""P2""]');
            INSERT INTO ProjectCourses VALUES('legacy-workspace:course:C1','legacy-workspace','C1','Course',1,'MAJOR','Department');
            INSERT INTO ProjectCourseSections VALUES('legacy-workspace:course:C1:section:1','legacy-workspace:course:C1',1,'P1',1,10);
            INSERT INTO ProjectCourseBlocks VALUES('legacy-workspace:course:C1:section:1:block:1','legacy-workspace:course:C1:section:1',1,1);
            INSERT INTO ProjectSettings VALUES('legacy-workspace','{}');
            INSERT INTO SavedTimetables VALUES('saved','legacy-workspace','Saved','2026-01-01T00:00:00Z','[{""CourseId"":""C1"",""Day"":0,""Period"":1,""RoomId"":""R1"",""AssignmentId"":""A1""}]',NULL,NULL);
            INSERT INTO FinalizedTimetables VALUES('legacy-workspace','saved','2026-01-01T00:00:00Z');
            INSERT INTO SchemaMigrations(Version,Name,Checksum,AppliedAt)
              SELECT value,CASE WHEN value=3 THEN 'reserved-migration-number' ELSE 'legacy-migration-'||value END,
                     CASE WHEN value=3 THEN 'not-released' ELSE 'legacy-unverified' END,'2026-01-01T00:00:00Z'
              FROM json_each('[1,2,3,4,5,6,7,8,9,10]');");
    }

    private static string LegacySchema(string name)=>
        (string)typeof(SqliteRepository).Assembly.GetType("TimetableScheduler.Data.SqliteSchema")!
            .GetField(name,System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static)!.GetValue(null)!;

    private static void Execute(SqliteConnection conn,string sql){using var command=conn.CreateCommand();command.CommandText=sql;command.ExecuteNonQuery();}
    private static List<string> QueryForeignKeyIssues(SqliteConnection conn)
    {
        using var command=conn.CreateCommand();command.CommandText="PRAGMA foreign_key_check";using var reader=command.ExecuteReader();
        var issues=new List<string>();while(reader.Read())issues.Add(reader.GetString(0));return issues;
    }

    private static AppData SampleData()=>new(
        new List<Course>{new(){Id="C1",Name="Course",Grade=1,HoursPerWeek=1,ProfessorId="P1",FixedRooms=new(){"R1"},BlockStructure=new(){1}}},
        new List<Professor>{new(){Id="P1",Name="Professor"}},
        new List<Room>{new(){Id="R1",Name="Room",Capacity=10}},new List<CrossGroup>(),new List<RetakeScenario>());

    private SqliteConnection Open(){var conn=new SqliteConnection($"Data Source={_db}");conn.Open();conn.ExecuteForeignKeys();return conn;}
    private static long Scalar(SqliteConnection conn,string sql){using var command=conn.CreateCommand();command.CommandText=sql;return Convert.ToInt64(command.ExecuteScalar());}
    private static string Text(SqliteConnection conn,string sql){using var command=conn.CreateCommand();command.CommandText=sql;return Convert.ToString(command.ExecuteScalar())!;}

    public void Dispose(){SqliteConnection.ClearAllPools();if(Directory.Exists(_dir))Directory.Delete(_dir,true);}
}

internal static class SqliteTestConnectionExtensions
{
    public static void ExecuteForeignKeys(this SqliteConnection connection){using var command=connection.CreateCommand();command.CommandText="PRAGMA foreign_keys=ON";command.ExecuteNonQuery();}
}
