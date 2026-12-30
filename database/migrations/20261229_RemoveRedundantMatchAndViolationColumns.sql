SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.MatchParticipant', N'U') IS NULL
        OR OBJECT_ID(N'dbo.ChatViolation', N'U') IS NULL
        THROW 50000, 'The participant and violation tables must exist before this migration.', 1;

    DROP INDEX UQ_MatchParticipant_PieceColor ON dbo.MatchParticipant;
    ALTER TABLE dbo.MatchParticipant DROP CONSTRAINT CK_MatchParticipant_PieceColor;
    ALTER TABLE dbo.MatchParticipant DROP COLUMN pieceColorCode;

    DROP INDEX UQ_ChatViolation_DetectionEventId ON dbo.ChatViolation;
    ALTER TABLE dbo.ChatViolation DROP COLUMN detectionEventId;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
