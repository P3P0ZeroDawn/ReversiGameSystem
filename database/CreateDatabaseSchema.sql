/*
    Script: CreateDatabaseSchema.sql
    Project: Reversi Game System
    DBMS: Microsoft SQL Server

    Creates the database (with collation Latin1_General_100_CI_AS_SC),
    all tables, primary keys, foreign keys, UNIQUE indexes, CHECK constraints,
    and DEFAULT values, consolidating:
      - crear_base_datos.sql
      - crear_tablas.sql
      - database/migrations/20261022_VerificationCodeAttempts.sql
      - database/migrations/20261023_VerificationCodeLoginPurpose.sql
      - database/migrations/20261030_PrivateMatchInvitations.sql
      - database/migrations/20261121_CustomBoardBackgroundPreference.sql
      - database/migrations/20261127_GuestMatchParticipants.sql
*/

USE [master];
GO

IF DB_ID(N'ReversiGameSystem') IS NULL
BEGIN
    EXEC(N'
        CREATE DATABASE [ReversiGameSystem]
        COLLATE Latin1_General_100_CI_AS_SC;
    ');
    PRINT 'Database ReversiGameSystem created successfully.';
END
ELSE
BEGIN
    PRINT 'Database ReversiGameSystem already exists. No database was replaced.';
END
GO

USE [ReversiGameSystem];
GO

SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO

/* =========================================================
   SupportedLocale
   ========================================================= */
CREATE TABLE dbo.SupportedLocale
(
    localeCode VARCHAR(35) NOT NULL,
    isEnabled  BIT         NOT NULL
        CONSTRAINT DF_SupportedLocale_isEnabled DEFAULT (1),

    CONSTRAINT PK_SupportedLocale
        PRIMARY KEY (localeCode)
);
GO

/* =========================================================
   Account
   ========================================================= */
CREATE TABLE dbo.Account
(
    accountId       BIGINT IDENTITY(1,1) NOT NULL,
    username        NVARCHAR(50)         NOT NULL,
    emailAddress    NVARCHAR(254)        NOT NULL,
    passwordHash    VARCHAR(255)         NOT NULL,
    profileImageUri NVARCHAR(2048)       NULL,
    statusCode      VARCHAR(20)          NOT NULL
        CONSTRAINT DF_Account_statusCode DEFAULT ('ACTIVE'),
    registeredAtUtc DATETIME2(3)         NOT NULL
        CONSTRAINT DF_Account_registeredAtUtc DEFAULT (SYSUTCDATETIME()),

    CONSTRAINT PK_Account
        PRIMARY KEY (accountId)
);
GO

CREATE UNIQUE INDEX UQ_Account_Username
ON dbo.Account(username);
GO

CREATE UNIQUE INDEX UQ_Account_EmailAddress
ON dbo.Account(emailAddress);
GO

/* =========================================================
   AccountSettings
   Includes 20261121_CustomBoardBackgroundPreference.sql
   ========================================================= */
CREATE TABLE dbo.AccountSettings
(
    accountId                BIGINT         NOT NULL,
    preferredLocaleCode      VARCHAR(35)    NOT NULL,
    timeZoneId               VARCHAR(100)   NULL,
    boardBackgroundUri       NVARCHAR(2048) NULL,
    pieceStyleCode           VARCHAR(20)    NOT NULL,
    useCustomBoardBackground BIT            NOT NULL
        CONSTRAINT DF_AccountSettings_UseCustomBoardBackground DEFAULT (0),

    CONSTRAINT PK_AccountSettings
        PRIMARY KEY (accountId),

    CONSTRAINT FK_AccountSettings_Account
        FOREIGN KEY (accountId)
        REFERENCES dbo.Account(accountId),

    CONSTRAINT FK_AccountSettings_SupportedLocale
        FOREIGN KEY (preferredLocaleCode)
        REFERENCES dbo.SupportedLocale(localeCode)
);
GO

/* =========================================================
   VerificationCode
   Includes 20261022_VerificationCodeAttempts.sql
   and 20261023_VerificationCodeLoginPurpose.sql
   ========================================================= */
CREATE TABLE dbo.VerificationCode
(
    verificationCodeId BIGINT IDENTITY(1,1)                         NOT NULL,
    emailAddress       NVARCHAR(254)                                NOT NULL,
    purposeCode        VARCHAR(30)                                  NOT NULL,
    codeHash           VARCHAR(255)                                 NOT NULL,
    createdAtUtc       DATETIME2(3)                                 NOT NULL,
    expiresAtUtc       DATETIME2(3)                                 NOT NULL,
    usedAtUtc          DATETIME2(3)                                 NULL,
    invalidatedAtUtc   DATETIME2(3)                                 NULL,
    identityKey        NVARCHAR(450) COLLATE Latin1_General_100_BIN2 NULL,
    failedAttempts     INT                                          NOT NULL
        CONSTRAINT DF_VerificationCode_FailedAttempts DEFAULT (0),

    CONSTRAINT PK_VerificationCode
        PRIMARY KEY (verificationCodeId),

    CONSTRAINT CK_VerificationCode_Purpose
        CHECK (purposeCode IN ('ACCOUNT_CREATION', 'PASSWORD_RESET', 'LOGIN')),

    CONSTRAINT CK_VerificationCode_Expiration
        CHECK (expiresAtUtc > createdAtUtc),

    CONSTRAINT CK_VerificationCode_FailedAttempts
        CHECK (failedAttempts BETWEEN 0 AND 5)
);
GO

CREATE INDEX IX_VerificationCode_EmailPurpose
ON dbo.VerificationCode(emailAddress, purposeCode, createdAtUtc);
GO

CREATE UNIQUE INDEX UX_VerificationCode_IdentityKey
ON dbo.VerificationCode(identityKey)
WHERE identityKey IS NOT NULL;
GO

/* =========================================================
   ModerationRule
   ========================================================= */
CREATE TABLE dbo.ModerationRule
(
    ruleCode            VARCHAR(50) NOT NULL,
    violationThreshold  TINYINT     NULL,
    muteDurationSeconds INT         NULL,
    isEnabled           BIT         NOT NULL
        CONSTRAINT DF_ModerationRule_isEnabled DEFAULT (1),

    CONSTRAINT PK_ModerationRule
        PRIMARY KEY (ruleCode)
);
GO

/* =========================================================
   ModerationPattern
   ========================================================= */
CREATE TABLE dbo.ModerationPattern
(
    moderationPatternId BIGINT IDENTITY(1,1) NOT NULL,
    ruleCode            VARCHAR(50)          NOT NULL,
    localeCode          VARCHAR(35)          NOT NULL,
    patternValue        NVARCHAR(200)        NOT NULL,
    patternTypeCode     VARCHAR(20)          NOT NULL,
    isEnabled           BIT                  NOT NULL
        CONSTRAINT DF_ModerationPattern_isEnabled DEFAULT (1),

    CONSTRAINT PK_ModerationPattern
        PRIMARY KEY (moderationPatternId),

    CONSTRAINT FK_ModerationPattern_ModerationRule
        FOREIGN KEY (ruleCode)
        REFERENCES dbo.ModerationRule(ruleCode),

    CONSTRAINT FK_ModerationPattern_SupportedLocale
        FOREIGN KEY (localeCode)
        REFERENCES dbo.SupportedLocale(localeCode),

    CONSTRAINT CK_ModerationPattern_Type
        CHECK (patternTypeCode IN ('WORD', 'PHRASE'))
);
GO

CREATE UNIQUE INDEX UQ_ModerationPattern
ON dbo.ModerationPattern(ruleCode, localeCode, patternTypeCode, patternValue);
GO

/* =========================================================
   GameMatch
   Includes 20261030_PrivateMatchInvitations.sql
   The FK for currentTurnSeatNumber is added after
   MatchParticipant because both tables reference each other.
   ========================================================= */
CREATE TABLE dbo.GameMatch
(
    matchId                  BIGINT IDENTITY(1,1) NOT NULL,
    matchCode                VARCHAR(12)          NOT NULL,
    statusCode               VARCHAR(20)          NOT NULL
        CONSTRAINT DF_GameMatch_statusCode DEFAULT ('WAITING'),
    turnDurationSeconds      SMALLINT             NOT NULL
        CONSTRAINT DF_GameMatch_turnDurationSeconds DEFAULT (40),
    countsTowardStatistics   BIT                  NOT NULL,
    createdAtUtc             DATETIME2(3)         NOT NULL
        CONSTRAINT DF_GameMatch_createdAtUtc DEFAULT (SYSUTCDATETIME()),
    startedAtUtc             DATETIME2(3)         NULL,
    endedAtUtc               DATETIME2(3)         NULL,
    endReasonCode            VARCHAR(30)          NULL,
    currentTurnSeatNumber    TINYINT              NULL,
    turnStartedAtUtc         DATETIME2(3)         NULL,
    isPrivate                BIT                  NOT NULL
        CONSTRAINT DF_GameMatch_IsPrivate DEFAULT (0),
    invitedAccountId         BIGINT               NULL,
    invitationConfirmedAtUtc DATETIME2(3)         NULL,

    CONSTRAINT PK_GameMatch
        PRIMARY KEY (matchId),

    CONSTRAINT FK_GameMatch_InvitedAccount
        FOREIGN KEY (invitedAccountId)
        REFERENCES dbo.Account(accountId),

    CONSTRAINT CK_GameMatch_Status
        CHECK (statusCode IN ('WAITING', 'IN_PROGRESS', 'FINISHED', 'CANCELLED')),

    CONSTRAINT CK_GameMatch_TurnDuration
        CHECK (turnDurationSeconds > 0),

    CONSTRAINT CK_GameMatch_CurrentTurn
        CHECK (currentTurnSeatNumber IS NULL OR currentTurnSeatNumber IN (1, 2)),

    CONSTRAINT CK_GameMatch_EndReason
        CHECK (
            endReasonCode IS NULL
            OR endReasonCode IN
            (
                'BOARD_FULL',
                'NO_LEGAL_MOVES',
                'ABANDONMENT',
                'INACTIVITY',
                'CREATOR_CANCELLED'
            )
        ),

    CONSTRAINT CK_GameMatch_Dates
        CHECK
        (
            (startedAtUtc IS NULL OR startedAtUtc >= createdAtUtc)
            AND
            (endedAtUtc IS NULL OR startedAtUtc IS NULL OR endedAtUtc >= startedAtUtc)
        ),

    CONSTRAINT CK_GameMatch_Privacy
        CHECK
        (
            (isPrivate = 0 AND invitedAccountId IS NULL AND invitationConfirmedAtUtc IS NULL)
            OR
            (isPrivate = 1 AND invitedAccountId IS NOT NULL)
        )
);
GO

CREATE UNIQUE INDEX UQ_GameMatch_MatchCode
ON dbo.GameMatch(matchCode);
GO

/* =========================================================
   MatchParticipant
   Includes 20261127_GuestMatchParticipants.sql
   ========================================================= */
CREATE TABLE dbo.MatchParticipant
(
    matchId                 BIGINT       NOT NULL,
    seatNumber              TINYINT      NOT NULL,
    accountId               BIGINT       NULL,
    participantTypeCode     VARCHAR(20)  NOT NULL,
    displayNameSnapshot     NVARCHAR(50) NULL,
    pieceColorCode          VARCHAR(10)  NOT NULL,
    resultCode              VARCHAR(10)  NULL,
    finalPieceCount         TINYINT      NULL,
    consecutiveTimeoutCount TINYINT      NOT NULL
        CONSTRAINT DF_MatchParticipant_consecutiveTimeoutCount DEFAULT (0),
    joinedAtUtc             DATETIME2(3) NOT NULL
        CONSTRAINT DF_MatchParticipant_joinedAtUtc DEFAULT (SYSUTCDATETIME()),
    isCreator               BIT          NOT NULL,

    CONSTRAINT PK_MatchParticipant
        PRIMARY KEY (matchId, seatNumber),

    CONSTRAINT FK_MatchParticipant_GameMatch
        FOREIGN KEY (matchId)
        REFERENCES dbo.GameMatch(matchId),

    CONSTRAINT FK_MatchParticipant_Account
        FOREIGN KEY (accountId)
        REFERENCES dbo.Account(accountId),

    CONSTRAINT CK_MatchParticipant_Seat
        CHECK (seatNumber IN (1, 2)),

    CONSTRAINT CK_MatchParticipant_Type
        CHECK (participantTypeCode IN ('REGISTERED', 'GUEST', 'SYSTEM')),

    CONSTRAINT CK_MatchParticipant_AccountByType
        CHECK
        (
            (participantTypeCode = 'REGISTERED' AND accountId IS NOT NULL)
            OR
            (participantTypeCode IN ('GUEST', 'SYSTEM') AND accountId IS NULL)
        ),

    CONSTRAINT CK_MatchParticipant_PieceColor
        CHECK (pieceColorCode IN ('BLACK', 'WHITE')),

    CONSTRAINT CK_MatchParticipant_Result
        CHECK (resultCode IS NULL OR resultCode IN ('WIN', 'LOSS', 'DRAW')),

    CONSTRAINT CK_MatchParticipant_FinalPieceCount
        CHECK (finalPieceCount IS NULL OR finalPieceCount BETWEEN 0 AND 64),

    CONSTRAINT CK_MatchParticipant_TimeoutCount
        CHECK (consecutiveTimeoutCount BETWEEN 0 AND 3)
);
GO

CREATE UNIQUE INDEX UQ_MatchParticipant_AccountPerMatch
ON dbo.MatchParticipant(matchId, accountId)
WHERE accountId IS NOT NULL;
GO

CREATE UNIQUE INDEX UQ_MatchParticipant_OneCreator
ON dbo.MatchParticipant(matchId, isCreator);
GO

CREATE UNIQUE INDEX UQ_MatchParticipant_PieceColor
ON dbo.MatchParticipant(matchId, pieceColorCode);
GO

ALTER TABLE dbo.GameMatch
ADD CONSTRAINT FK_GameMatch_MatchParticipant
    FOREIGN KEY (matchId, currentTurnSeatNumber)
    REFERENCES dbo.MatchParticipant(matchId, seatNumber);
GO

/* =========================================================
   GameMove
   ========================================================= */
CREATE TABLE dbo.GameMove
(
    matchId        BIGINT       NOT NULL,
    moveNumber     INT          NOT NULL,
    seatNumber     TINYINT      NOT NULL,
    rowIndex       TINYINT      NOT NULL,
    columnIndex    TINYINT      NOT NULL,
    moveSourceCode VARCHAR(30)  NOT NULL,
    playedAtUtc    DATETIME2(3) NOT NULL,

    CONSTRAINT PK_GameMove
        PRIMARY KEY (matchId, moveNumber),

    CONSTRAINT FK_GameMove_GameMatch
        FOREIGN KEY (matchId)
        REFERENCES dbo.GameMatch(matchId),

    CONSTRAINT FK_GameMove_MatchParticipant
        FOREIGN KEY (matchId, seatNumber)
        REFERENCES dbo.MatchParticipant(matchId, seatNumber),

    CONSTRAINT CK_GameMove_Row
        CHECK (rowIndex BETWEEN 0 AND 7),

    CONSTRAINT CK_GameMove_Column
        CHECK (columnIndex BETWEEN 0 AND 7),

    CONSTRAINT CK_GameMove_Number
        CHECK (moveNumber > 0),

    CONSTRAINT CK_GameMove_Source
        CHECK (moveSourceCode IN ('MANUAL', 'TIMEOUT_AUTOMATIC', 'SYSTEM'))
);
GO

/* =========================================================
   Friendship
   ========================================================= */
CREATE TABLE dbo.Friendship
(
    accountIdA           BIGINT       NOT NULL,
    accountIdB           BIGINT       NOT NULL,
    requestedByAccountId BIGINT       NOT NULL,
    statusCode           VARCHAR(20)  NOT NULL,
    requestedAtUtc       DATETIME2(3) NOT NULL,
    respondedAtUtc       DATETIME2(3) NULL,
    endedAtUtc           DATETIME2(3) NULL,

    CONSTRAINT PK_Friendship
        PRIMARY KEY (accountIdA, accountIdB),

    CONSTRAINT FK_Friendship_AccountA
        FOREIGN KEY (accountIdA)
        REFERENCES dbo.Account(accountId),

    CONSTRAINT FK_Friendship_AccountB
        FOREIGN KEY (accountIdB)
        REFERENCES dbo.Account(accountId),

    CONSTRAINT FK_Friendship_RequestedBy
        FOREIGN KEY (requestedByAccountId)
        REFERENCES dbo.Account(accountId),

    CONSTRAINT CK_Friendship_Order
        CHECK (accountIdA < accountIdB),

    CONSTRAINT CK_Friendship_Requester
        CHECK (requestedByAccountId = accountIdA OR requestedByAccountId = accountIdB),

    CONSTRAINT CK_Friendship_Status
        CHECK (statusCode IN ('PENDING', 'ACCEPTED', 'REJECTED', 'REMOVED'))
);
GO

/* =========================================================
   ChatMessage
   ========================================================= */
CREATE TABLE dbo.ChatMessage
(
    matchId          BIGINT         NOT NULL,
    messageNumber    INT            NOT NULL,
    senderSeatNumber TINYINT        NOT NULL,
    content          NVARCHAR(1000) NOT NULL,
    sentAtUtc        DATETIME2(3)   NOT NULL,

    CONSTRAINT PK_ChatMessage
        PRIMARY KEY (matchId, messageNumber),

    CONSTRAINT FK_ChatMessage_MatchParticipant
        FOREIGN KEY (matchId, senderSeatNumber)
        REFERENCES dbo.MatchParticipant(matchId, seatNumber)
);
GO

/* =========================================================
   ChatViolation
   ========================================================= */
CREATE TABLE dbo.ChatViolation
(
    violationId        BIGINT IDENTITY(1,1) NOT NULL,
    detectionEventId   UNIQUEIDENTIFIER     NOT NULL,
    matchId            BIGINT               NOT NULL,
    offenderSeatNumber TINYINT              NOT NULL,
    ruleCode           VARCHAR(50)          NOT NULL,
    detectedLocaleCode VARCHAR(35)          NULL,
    detectedAtUtc      DATETIME2(3)         NOT NULL,

    CONSTRAINT PK_ChatViolation
        PRIMARY KEY (violationId),

    CONSTRAINT FK_ChatViolation_MatchParticipant
        FOREIGN KEY (matchId, offenderSeatNumber)
        REFERENCES dbo.MatchParticipant(matchId, seatNumber),

    CONSTRAINT FK_ChatViolation_ModerationRule
        FOREIGN KEY (ruleCode)
        REFERENCES dbo.ModerationRule(ruleCode),

    CONSTRAINT FK_ChatViolation_SupportedLocale
        FOREIGN KEY (detectedLocaleCode)
        REFERENCES dbo.SupportedLocale(localeCode)
);
GO

CREATE UNIQUE INDEX UQ_ChatViolation_DetectionEventId
ON dbo.ChatViolation(detectionEventId);
GO

/* =========================================================
   ChatMute
   ========================================================= */
CREATE TABLE dbo.ChatMute
(
    muteId             BIGINT IDENTITY(1,1) NOT NULL,
    triggerViolationId BIGINT               NOT NULL,
    reasonCode         VARCHAR(50)          NOT NULL,
    startsAtUtc        DATETIME2(3)         NOT NULL,
    endsAtUtc          DATETIME2(3)         NOT NULL,

    CONSTRAINT PK_ChatMute
        PRIMARY KEY (muteId),

    CONSTRAINT FK_ChatMute_ChatViolation
        FOREIGN KEY (triggerViolationId)
        REFERENCES dbo.ChatViolation(violationId),

    CONSTRAINT CK_ChatMute_Dates
        CHECK (endsAtUtc > startsAtUtc)
);
GO
