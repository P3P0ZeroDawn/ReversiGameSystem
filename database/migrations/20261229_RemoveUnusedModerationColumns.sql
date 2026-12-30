SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.ModerationRule', N'U') IS NULL
        OR OBJECT_ID(N'dbo.ModerationPattern', N'U') IS NULL
        THROW 50000, 'The moderation tables must exist before this migration.', 1;

    IF EXISTS (
        SELECT 1
        FROM dbo.ModerationPattern
        GROUP BY ruleCode, localeCode, patternValue
        HAVING COUNT(*) > 1
    )
        THROW 50001, 'Resolve duplicate moderation patterns before applying this migration.', 1;

    DROP INDEX UQ_ModerationPattern ON dbo.ModerationPattern;

    ALTER TABLE dbo.ModerationPattern DROP CONSTRAINT CK_ModerationPattern_Type;
    ALTER TABLE dbo.ModerationPattern DROP COLUMN patternTypeCode;
    ALTER TABLE dbo.ModerationRule DROP COLUMN violationThreshold, muteDurationSeconds;

    CREATE UNIQUE INDEX UQ_ModerationPattern
        ON dbo.ModerationPattern(ruleCode, localeCode, patternValue);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
