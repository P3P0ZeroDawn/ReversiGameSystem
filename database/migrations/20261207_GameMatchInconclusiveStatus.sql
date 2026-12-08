-- Apply to the configured Reversi database to support inconclusive matches and the NO_CONTEST end reason.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.GameMatch', N'U') IS NULL
    THROW 50000, 'The GameMatch table must exist before this migration.', 1;

DECLARE @sql nvarchar(max);

SELECT TOP (1) @sql = N'ALTER TABLE dbo.GameMatch DROP CONSTRAINT ' + QUOTENAME(cc.name) + N';'
FROM sys.check_constraints AS cc
INNER JOIN sys.columns AS col
    ON col.object_id = cc.parent_object_id
    AND col.column_id = cc.parent_column_id
WHERE cc.parent_object_id = OBJECT_ID(N'dbo.GameMatch')
    AND col.name = N'statusCode';

IF @sql IS NOT NULL
    EXEC(@sql);

ALTER TABLE dbo.GameMatch WITH CHECK
    ADD CONSTRAINT CK_GameMatch_StatusCode
    CHECK (statusCode IN ('WAITING', 'IN_PROGRESS', 'FINISHED', 'CANCELLED', 'INCONCLUSIVE'));

SET @sql = NULL;

SELECT TOP (1) @sql = N'ALTER TABLE dbo.GameMatch DROP CONSTRAINT ' + QUOTENAME(cc.name) + N';'
FROM sys.check_constraints AS cc
LEFT JOIN sys.columns AS col
    ON col.object_id = cc.parent_object_id
    AND col.column_id = cc.parent_column_id
WHERE cc.parent_object_id = OBJECT_ID(N'dbo.GameMatch')
    AND (cc.name = N'CK_GameMatch_EndReason' OR col.name = N'endReasonCode');

IF @sql IS NOT NULL
    EXEC(@sql);

ALTER TABLE dbo.GameMatch WITH CHECK
    ADD CONSTRAINT CK_GameMatch_EndReason
    CHECK (
        endReasonCode IS NULL OR endReasonCode IN (
            'BOARD_FULL',
            'NO_LEGAL_MOVES',
            'ABANDONMENT',
            'INACTIVITY',
            'CREATOR_CANCELLED',
            'NO_CONTEST'
        )
    );

COMMIT TRANSACTION;
