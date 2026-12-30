/*
    Disposable test data only. Select a fresh database whose name ends in _Test in SSMS.
    Stop the game server before execution. Existing application data is rejected.
    All six accounts use the public test password: ReversiTest!2026
    Replace the six example email addresses below with controlled addresses for email flows.
    Never execute this script on a production database.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF RIGHT(DB_NAME(), 5) <> '_Test'
    THROW 50000, 'Select a disposable database whose name ends in _Test.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    IF EXISTS (SELECT 1 FROM dbo.Account)
        THROW 50001, 'Test data requires empty application tables.', 1;
    IF EXISTS (SELECT 1 FROM dbo.AccountSettings)
        THROW 50001, 'Test data requires empty application tables.', 1;
    IF EXISTS (SELECT 1 FROM dbo.VerificationCode)
        THROW 50001, 'Test data requires empty application tables.', 1;
    IF EXISTS (SELECT 1 FROM dbo.Friendship)
        THROW 50001, 'Test data requires empty application tables.', 1;
    IF EXISTS (SELECT 1 FROM dbo.GameMatch)
        THROW 50001, 'Test data requires empty application tables.', 1;
    IF EXISTS (SELECT 1 FROM dbo.MatchParticipant)
        THROW 50001, 'Test data requires empty application tables.', 1;
    IF EXISTS (SELECT 1 FROM dbo.GameMove)
        THROW 50001, 'Test data requires empty application tables.', 1;
    IF EXISTS (SELECT 1 FROM dbo.ChatMessage)
        THROW 50001, 'Test data requires empty application tables.', 1;
    IF EXISTS (SELECT 1 FROM dbo.ChatViolation)
        THROW 50001, 'Test data requires empty application tables.', 1;
    IF EXISTS (SELECT 1 FROM dbo.ChatMute)
        THROW 50001, 'Test data requires empty application tables.', 1;

    IF (SELECT COUNT(*) FROM dbo.SupportedLocale
        WHERE localeCode IN ('es-MX', 'en-US') AND isEnabled = 1) <> 2
        THROW 50002, 'The enabled Spanish and English catalogs are required.', 1;
    IF (SELECT COUNT(*) FROM dbo.ModerationRule
        WHERE ruleCode IN ('OFFENSIVE_LANGUAGE', 'HARASSMENT') AND isEnabled = 1) <> 2
        THROW 50003, 'The approved moderation rules are required.', 1;

    DECLARE @baseUtc datetime2(3) = DATEADD(DAY, -10, SYSUTCDATETIME());
    DECLARE @accountIds TABLE (TestNumber int PRIMARY KEY, AccountId bigint NOT NULL);
    DECLARE @matchIds TABLE (TestNumber int PRIMARY KEY, MatchId bigint NOT NULL);
    DECLARE @matchId bigint;
    DECLARE @startedUtc datetime2(3);
    DECLARE @endedUtc datetime2(3);

    INSERT INTO dbo.Account
        (username, emailAddress, passwordHash, statusCode, registeredAtUtc)
    VALUES (N'TestAlice', N'player1@example.com',
        'PBKDF2-SHA256$100000$91TFgncSyqVBgbCyARajbw==$WfesvF75qh6WOolwuaiBr4UTg49Uhv3NfNT6FPFvkXU=',
        'ACTIVE', DATEADD(DAY, -1, @baseUtc));
    INSERT INTO @accountIds VALUES (1, CONVERT(bigint, SCOPE_IDENTITY()));
    INSERT INTO dbo.AccountSettings
        (accountId, preferredLocaleCode, timeZoneId, pieceStyleCode, useCustomBoardBackground)
    SELECT AccountId, 'es-MX',
        'Central Standard Time (Mexico)', 'STANDARD', 0
    FROM @accountIds WHERE TestNumber = 1;

    INSERT INTO dbo.Account
        (username, emailAddress, passwordHash, statusCode, registeredAtUtc)
    VALUES (N'TestBruno', N'player2@example.com',
        'PBKDF2-SHA256$100000$W1DWUyAmPmkCheTkFACiMw==$HV3lIui06ko2XtVrbgY14Yvu+C0GqTJtOOA/MiLlJXc=',
        'ACTIVE', DATEADD(DAY, -1, @baseUtc));
    INSERT INTO @accountIds VALUES (2, CONVERT(bigint, SCOPE_IDENTITY()));
    INSERT INTO dbo.AccountSettings
        (accountId, preferredLocaleCode, timeZoneId, pieceStyleCode, useCustomBoardBackground)
    SELECT AccountId, 'en-US',
        'Eastern Standard Time', 'STANDARD', 0
    FROM @accountIds WHERE TestNumber = 2;

    INSERT INTO dbo.Account
        (username, emailAddress, passwordHash, statusCode, registeredAtUtc)
    VALUES (N'TestCarla', N'player3@example.com',
        'PBKDF2-SHA256$100000$e7PZeLgF3x/a8d3W6uz9bw==$mu5bRrX852sXQljVn5YNZdixzfFPKgZpUxTtw/bOGEI=',
        'ACTIVE', DATEADD(DAY, -1, @baseUtc));
    INSERT INTO @accountIds VALUES (3, CONVERT(bigint, SCOPE_IDENTITY()));
    INSERT INTO dbo.AccountSettings
        (accountId, preferredLocaleCode, timeZoneId, pieceStyleCode, useCustomBoardBackground)
    SELECT AccountId, 'es-MX',
        'Central Standard Time (Mexico)', 'STANDARD', 0
    FROM @accountIds WHERE TestNumber = 3;

    INSERT INTO dbo.Account
        (username, emailAddress, passwordHash, statusCode, registeredAtUtc)
    VALUES (N'TestDavid', N'player4@example.com',
        'PBKDF2-SHA256$100000$cQPxM8/m0E8PAZYnzBA9NQ==$pqOjDkcbFDgG1tVa3/0WwcXVmv16k+3ewQiUzt91X5o=',
        'ACTIVE', DATEADD(DAY, -1, @baseUtc));
    INSERT INTO @accountIds VALUES (4, CONVERT(bigint, SCOPE_IDENTITY()));
    INSERT INTO dbo.AccountSettings
        (accountId, preferredLocaleCode, timeZoneId, pieceStyleCode, useCustomBoardBackground)
    SELECT AccountId, 'en-US',
        'Eastern Standard Time', 'STANDARD', 0
    FROM @accountIds WHERE TestNumber = 4;

    INSERT INTO dbo.Account
        (username, emailAddress, passwordHash, statusCode, registeredAtUtc)
    VALUES (N'TestElena', N'player5@example.com',
        'PBKDF2-SHA256$100000$HHW63JIHesHK/Vt+P4jUqg==$jAbnPZY1XF9Xdqs37Qt9Ju7TeIMl4+BsP00DuW5DwSM=',
        'ACTIVE', DATEADD(DAY, -1, @baseUtc));
    INSERT INTO @accountIds VALUES (5, CONVERT(bigint, SCOPE_IDENTITY()));
    INSERT INTO dbo.AccountSettings
        (accountId, preferredLocaleCode, timeZoneId, pieceStyleCode, useCustomBoardBackground)
    SELECT AccountId, 'es-MX',
        'Central Standard Time (Mexico)', 'STANDARD', 0
    FROM @accountIds WHERE TestNumber = 5;

    INSERT INTO dbo.Account
        (username, emailAddress, passwordHash, statusCode, registeredAtUtc)
    VALUES (N'TestDisabled', N'player6@example.com',
        'PBKDF2-SHA256$100000$LcWCSRaXDsGJbbLo1yR53g==$DNe9tWR6HX9et0un4Zz2ibsXhDN8lbAo7aJm70OViEY=',
        'DISABLED', DATEADD(DAY, -1, @baseUtc));
    INSERT INTO @accountIds VALUES (6, CONVERT(bigint, SCOPE_IDENTITY()));
    INSERT INTO dbo.AccountSettings
        (accountId, preferredLocaleCode, timeZoneId, pieceStyleCode, useCustomBoardBackground)
    SELECT AccountId, 'en-US',
        'Eastern Standard Time', 'STANDARD', 0
    FROM @accountIds WHERE TestNumber = 6;

    SET @startedUtc = DATEADD(SECOND, 30, DATEADD(HOUR, 0, @baseUtc));
    SET @endedUtc = DATEADD(SECOND, 600, @startedUtc);
    INSERT INTO dbo.GameMatch
        (matchCode, statusCode, turnDurationSeconds, countsTowardStatistics,
         createdAtUtc, startedAtUtc, endedAtUtc, endReasonCode)
    VALUES ('TSTAAAAAAAA', 'FINISHED', 40, 1,
        DATEADD(SECOND, -30, @startedUtc), @startedUtc, @endedUtc, 'BOARD_FULL');
    SET @matchId = CONVERT(bigint, SCOPE_IDENTITY());
    INSERT INTO @matchIds VALUES (1, @matchId);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 1, (SELECT AccountId FROM @accountIds WHERE TestNumber = 1),
        'REGISTERED', N'TestAlice',
        'LOSS', 12, 0, DATEADD(SECOND, -30, @startedUtc), 1);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 2, (SELECT AccountId FROM @accountIds WHERE TestNumber = 2),
        'REGISTERED', N'TestBruno',
        'WIN', 52, 0, DATEADD(SECOND, 0, @startedUtc), 0);
    INSERT INTO dbo.GameMove
        (matchId, moveNumber, seatNumber, rowIndex, columnIndex, moveSourceCode, playedAtUtc)
    VALUES
        (@matchId, 1, 1, 5, 4, 'MANUAL', DATEADD(SECOND, 10, @startedUtc)),
        (@matchId, 2, 2, 5, 3, 'MANUAL', DATEADD(SECOND, 20, @startedUtc)),
        (@matchId, 3, 1, 2, 2, 'MANUAL', DATEADD(SECOND, 30, @startedUtc)),
        (@matchId, 4, 2, 3, 5, 'MANUAL', DATEADD(SECOND, 40, @startedUtc)),
        (@matchId, 5, 1, 6, 3, 'MANUAL', DATEADD(SECOND, 50, @startedUtc)),
        (@matchId, 6, 2, 4, 2, 'MANUAL', DATEADD(SECOND, 60, @startedUtc)),
        (@matchId, 7, 1, 3, 6, 'MANUAL', DATEADD(SECOND, 70, @startedUtc)),
        (@matchId, 8, 2, 2, 6, 'MANUAL', DATEADD(SECOND, 80, @startedUtc)),
        (@matchId, 9, 1, 3, 2, 'MANUAL', DATEADD(SECOND, 90, @startedUtc)),
        (@matchId, 10, 2, 4, 6, 'MANUAL', DATEADD(SECOND, 100, @startedUtc)),
        (@matchId, 11, 1, 4, 1, 'MANUAL', DATEADD(SECOND, 110, @startedUtc)),
        (@matchId, 12, 2, 6, 2, 'MANUAL', DATEADD(SECOND, 120, @startedUtc)),
        (@matchId, 13, 1, 4, 5, 'MANUAL', DATEADD(SECOND, 130, @startedUtc)),
        (@matchId, 14, 2, 4, 0, 'MANUAL', DATEADD(SECOND, 140, @startedUtc)),
        (@matchId, 15, 1, 5, 0, 'MANUAL', DATEADD(SECOND, 150, @startedUtc)),
        (@matchId, 16, 2, 7, 3, 'MANUAL', DATEADD(SECOND, 160, @startedUtc)),
        (@matchId, 17, 1, 3, 0, 'MANUAL', DATEADD(SECOND, 170, @startedUtc)),
        (@matchId, 18, 2, 6, 5, 'MANUAL', DATEADD(SECOND, 180, @startedUtc)),
        (@matchId, 19, 1, 5, 5, 'MANUAL', DATEADD(SECOND, 190, @startedUtc)),
        (@matchId, 20, 2, 2, 3, 'MANUAL', DATEADD(SECOND, 200, @startedUtc)),
        (@matchId, 21, 1, 3, 7, 'MANUAL', DATEADD(SECOND, 210, @startedUtc)),
        (@matchId, 22, 2, 1, 2, 'MANUAL', DATEADD(SECOND, 220, @startedUtc)),
        (@matchId, 23, 1, 6, 4, 'MANUAL', DATEADD(SECOND, 230, @startedUtc)),
        (@matchId, 24, 2, 2, 4, 'MANUAL', DATEADD(SECOND, 240, @startedUtc)),
        (@matchId, 25, 1, 5, 6, 'MANUAL', DATEADD(SECOND, 250, @startedUtc)),
        (@matchId, 26, 2, 7, 5, 'MANUAL', DATEADD(SECOND, 260, @startedUtc)),
        (@matchId, 27, 1, 3, 1, 'MANUAL', DATEADD(SECOND, 270, @startedUtc)),
        (@matchId, 28, 2, 2, 1, 'MANUAL', DATEADD(SECOND, 280, @startedUtc)),
        (@matchId, 29, 1, 1, 4, 'MANUAL', DATEADD(SECOND, 290, @startedUtc)),
        (@matchId, 30, 2, 4, 7, 'MANUAL', DATEADD(SECOND, 300, @startedUtc)),
        (@matchId, 31, 1, 5, 1, 'MANUAL', DATEADD(SECOND, 310, @startedUtc)),
        (@matchId, 32, 2, 2, 5, 'MANUAL', DATEADD(SECOND, 320, @startedUtc)),
        (@matchId, 33, 1, 5, 7, 'MANUAL', DATEADD(SECOND, 330, @startedUtc)),
        (@matchId, 34, 2, 6, 6, 'MANUAL', DATEADD(SECOND, 340, @startedUtc)),
        (@matchId, 35, 1, 5, 2, 'MANUAL', DATEADD(SECOND, 350, @startedUtc)),
        (@matchId, 36, 2, 6, 0, 'MANUAL', DATEADD(SECOND, 360, @startedUtc)),
        (@matchId, 37, 1, 1, 3, 'MANUAL', DATEADD(SECOND, 370, @startedUtc)),
        (@matchId, 38, 2, 0, 3, 'MANUAL', DATEADD(SECOND, 380, @startedUtc)),
        (@matchId, 39, 1, 0, 2, 'MANUAL', DATEADD(SECOND, 390, @startedUtc)),
        (@matchId, 40, 2, 0, 1, 'MANUAL', DATEADD(SECOND, 400, @startedUtc)),
        (@matchId, 41, 1, 7, 2, 'MANUAL', DATEADD(SECOND, 410, @startedUtc)),
        (@matchId, 42, 2, 1, 1, 'MANUAL', DATEADD(SECOND, 420, @startedUtc)),
        (@matchId, 43, 1, 6, 7, 'MANUAL', DATEADD(SECOND, 430, @startedUtc)),
        (@matchId, 44, 2, 7, 7, 'MANUAL', DATEADD(SECOND, 440, @startedUtc)),
        (@matchId, 45, 1, 1, 7, 'MANUAL', DATEADD(SECOND, 450, @startedUtc)),
        (@matchId, 46, 2, 2, 0, 'MANUAL', DATEADD(SECOND, 460, @startedUtc)),
        (@matchId, 47, 1, 2, 7, 'MANUAL', DATEADD(SECOND, 470, @startedUtc)),
        (@matchId, 48, 2, 0, 7, 'MANUAL', DATEADD(SECOND, 480, @startedUtc)),
        (@matchId, 49, 1, 1, 5, 'MANUAL', DATEADD(SECOND, 490, @startedUtc)),
        (@matchId, 50, 2, 1, 6, 'MANUAL', DATEADD(SECOND, 500, @startedUtc)),
        (@matchId, 51, 1, 0, 5, 'MANUAL', DATEADD(SECOND, 510, @startedUtc)),
        (@matchId, 52, 2, 0, 6, 'MANUAL', DATEADD(SECOND, 520, @startedUtc)),
        (@matchId, 53, 1, 7, 4, 'MANUAL', DATEADD(SECOND, 530, @startedUtc)),
        (@matchId, 54, 2, 7, 6, 'MANUAL', DATEADD(SECOND, 540, @startedUtc)),
        (@matchId, 55, 1, 1, 0, 'MANUAL', DATEADD(SECOND, 550, @startedUtc)),
        (@matchId, 56, 2, 0, 0, 'MANUAL', DATEADD(SECOND, 560, @startedUtc)),
        (@matchId, 57, 1, 6, 1, 'MANUAL', DATEADD(SECOND, 570, @startedUtc)),
        (@matchId, 58, 2, 7, 1, 'MANUAL', DATEADD(SECOND, 580, @startedUtc)),
        (@matchId, 59, 1, 7, 0, 'MANUAL', DATEADD(SECOND, 590, @startedUtc)),
        (@matchId, 60, 2, 0, 4, 'MANUAL', DATEADD(SECOND, 600, @startedUtc));

    SET @startedUtc = DATEADD(SECOND, 30, DATEADD(HOUR, 1, @baseUtc));
    SET @endedUtc = DATEADD(SECOND, 600, @startedUtc);
    INSERT INTO dbo.GameMatch
        (matchCode, statusCode, turnDurationSeconds, countsTowardStatistics,
         createdAtUtc, startedAtUtc, endedAtUtc, endReasonCode)
    VALUES ('TSTAAAAAAAB', 'FINISHED', 40, 1,
        DATEADD(SECOND, -30, @startedUtc), @startedUtc, @endedUtc, 'BOARD_FULL');
    SET @matchId = CONVERT(bigint, SCOPE_IDENTITY());
    INSERT INTO @matchIds VALUES (2, @matchId);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 1, (SELECT AccountId FROM @accountIds WHERE TestNumber = 1),
        'REGISTERED', N'TestAlice',
        'DRAW', 32, 0, DATEADD(SECOND, -30, @startedUtc), 1);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 2, (SELECT AccountId FROM @accountIds WHERE TestNumber = 3),
        'REGISTERED', N'TestCarla',
        'DRAW', 32, 0, DATEADD(SECOND, 0, @startedUtc), 0);
    INSERT INTO dbo.GameMove
        (matchId, moveNumber, seatNumber, rowIndex, columnIndex, moveSourceCode, playedAtUtc)
    VALUES
        (@matchId, 1, 1, 2, 3, 'MANUAL', DATEADD(SECOND, 10, @startedUtc)),
        (@matchId, 2, 2, 4, 2, 'MANUAL', DATEADD(SECOND, 20, @startedUtc)),
        (@matchId, 3, 1, 5, 5, 'MANUAL', DATEADD(SECOND, 30, @startedUtc)),
        (@matchId, 4, 2, 2, 4, 'MANUAL', DATEADD(SECOND, 40, @startedUtc)),
        (@matchId, 5, 1, 2, 5, 'MANUAL', DATEADD(SECOND, 50, @startedUtc)),
        (@matchId, 6, 2, 6, 6, 'MANUAL', DATEADD(SECOND, 60, @startedUtc)),
        (@matchId, 7, 1, 5, 2, 'MANUAL', DATEADD(SECOND, 70, @startedUtc)),
        (@matchId, 8, 2, 1, 5, 'MANUAL', DATEADD(SECOND, 80, @startedUtc)),
        (@matchId, 9, 1, 5, 4, 'MANUAL', DATEADD(SECOND, 90, @startedUtc)),
        (@matchId, 10, 2, 2, 2, 'MANUAL', DATEADD(SECOND, 100, @startedUtc)),
        (@matchId, 11, 1, 4, 1, 'MANUAL', DATEADD(SECOND, 110, @startedUtc)),
        (@matchId, 12, 2, 4, 5, 'MANUAL', DATEADD(SECOND, 120, @startedUtc)),
        (@matchId, 13, 1, 4, 6, 'MANUAL', DATEADD(SECOND, 130, @startedUtc)),
        (@matchId, 14, 2, 5, 6, 'MANUAL', DATEADD(SECOND, 140, @startedUtc)),
        (@matchId, 15, 1, 3, 6, 'MANUAL', DATEADD(SECOND, 150, @startedUtc)),
        (@matchId, 16, 2, 2, 6, 'MANUAL', DATEADD(SECOND, 160, @startedUtc)),
        (@matchId, 17, 1, 1, 4, 'MANUAL', DATEADD(SECOND, 170, @startedUtc)),
        (@matchId, 18, 2, 3, 5, 'MANUAL', DATEADD(SECOND, 180, @startedUtc)),
        (@matchId, 19, 1, 2, 1, 'MANUAL', DATEADD(SECOND, 190, @startedUtc)),
        (@matchId, 20, 2, 2, 0, 'MANUAL', DATEADD(SECOND, 200, @startedUtc)),
        (@matchId, 21, 1, 1, 7, 'MANUAL', DATEADD(SECOND, 210, @startedUtc)),
        (@matchId, 22, 2, 2, 7, 'MANUAL', DATEADD(SECOND, 220, @startedUtc)),
        (@matchId, 23, 1, 7, 7, 'MANUAL', DATEADD(SECOND, 230, @startedUtc)),
        (@matchId, 24, 2, 6, 4, 'MANUAL', DATEADD(SECOND, 240, @startedUtc)),
        (@matchId, 25, 1, 5, 3, 'MANUAL', DATEADD(SECOND, 250, @startedUtc)),
        (@matchId, 26, 2, 0, 5, 'MANUAL', DATEADD(SECOND, 260, @startedUtc)),
        (@matchId, 27, 1, 1, 1, 'MANUAL', DATEADD(SECOND, 270, @startedUtc)),
        (@matchId, 28, 2, 6, 1, 'MANUAL', DATEADD(SECOND, 280, @startedUtc)),
        (@matchId, 29, 1, 6, 3, 'MANUAL', DATEADD(SECOND, 290, @startedUtc)),
        (@matchId, 30, 2, 7, 3, 'MANUAL', DATEADD(SECOND, 300, @startedUtc)),
        (@matchId, 31, 1, 3, 1, 'MANUAL', DATEADD(SECOND, 310, @startedUtc)),
        (@matchId, 32, 2, 0, 7, 'MANUAL', DATEADD(SECOND, 320, @startedUtc)),
        (@matchId, 33, 1, 0, 4, 'MANUAL', DATEADD(SECOND, 330, @startedUtc)),
        (@matchId, 34, 2, 0, 2, 'MANUAL', DATEADD(SECOND, 340, @startedUtc)),
        (@matchId, 35, 1, 1, 2, 'MANUAL', DATEADD(SECOND, 350, @startedUtc)),
        (@matchId, 36, 2, 4, 0, 'MANUAL', DATEADD(SECOND, 360, @startedUtc)),
        (@matchId, 37, 1, 0, 0, 'MANUAL', DATEADD(SECOND, 370, @startedUtc)),
        (@matchId, 38, 2, 0, 1, 'MANUAL', DATEADD(SECOND, 380, @startedUtc)),
        (@matchId, 39, 1, 3, 0, 'MANUAL', DATEADD(SECOND, 390, @startedUtc)),
        (@matchId, 40, 2, 1, 3, 'MANUAL', DATEADD(SECOND, 400, @startedUtc)),
        (@matchId, 41, 1, 4, 7, 'MANUAL', DATEADD(SECOND, 410, @startedUtc)),
        (@matchId, 42, 2, 5, 1, 'MANUAL', DATEADD(SECOND, 420, @startedUtc)),
        (@matchId, 43, 1, 6, 5, 'MANUAL', DATEADD(SECOND, 430, @startedUtc)),
        (@matchId, 44, 2, 5, 7, 'MANUAL', DATEADD(SECOND, 440, @startedUtc)),
        (@matchId, 45, 1, 6, 7, 'MANUAL', DATEADD(SECOND, 450, @startedUtc)),
        (@matchId, 46, 2, 0, 3, 'MANUAL', DATEADD(SECOND, 460, @startedUtc)),
        (@matchId, 47, 1, 1, 0, 'MANUAL', DATEADD(SECOND, 470, @startedUtc)),
        (@matchId, 48, 2, 7, 6, 'MANUAL', DATEADD(SECOND, 480, @startedUtc)),
        (@matchId, 49, 1, 7, 5, 'MANUAL', DATEADD(SECOND, 490, @startedUtc)),
        (@matchId, 50, 2, 7, 4, 'MANUAL', DATEADD(SECOND, 500, @startedUtc)),
        (@matchId, 51, 1, 6, 0, 'MANUAL', DATEADD(SECOND, 510, @startedUtc)),
        (@matchId, 52, 2, 3, 2, 'MANUAL', DATEADD(SECOND, 520, @startedUtc)),
        (@matchId, 53, 1, 7, 2, 'MANUAL', DATEADD(SECOND, 530, @startedUtc)),
        (@matchId, 54, 2, 5, 0, 'MANUAL', DATEADD(SECOND, 540, @startedUtc)),
        (@matchId, 55, 1, 6, 2, 'MANUAL', DATEADD(SECOND, 550, @startedUtc)),
        (@matchId, 56, 2, 7, 0, 'MANUAL', DATEADD(SECOND, 560, @startedUtc)),
        (@matchId, 57, 1, 3, 7, 'MANUAL', DATEADD(SECOND, 570, @startedUtc)),
        (@matchId, 58, 2, 7, 1, 'MANUAL', DATEADD(SECOND, 580, @startedUtc)),
        (@matchId, 59, 1, 0, 6, 'MANUAL', DATEADD(SECOND, 590, @startedUtc)),
        (@matchId, 60, 2, 1, 6, 'MANUAL', DATEADD(SECOND, 600, @startedUtc));

    SET @startedUtc = DATEADD(SECOND, 30, DATEADD(HOUR, 2, @baseUtc));
    SET @endedUtc = DATEADD(SECOND, 105, @startedUtc);
    INSERT INTO dbo.GameMatch
        (matchCode, statusCode, turnDurationSeconds, countsTowardStatistics,
         createdAtUtc, startedAtUtc, endedAtUtc, endReasonCode)
    VALUES ('TSTAAAAAAAC', 'FINISHED', 40, 1,
        DATEADD(SECOND, -30, @startedUtc), @startedUtc, @endedUtc, 'ABANDONMENT');
    SET @matchId = CONVERT(bigint, SCOPE_IDENTITY());
    INSERT INTO @matchIds VALUES (3, @matchId);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 1, (SELECT AccountId FROM @accountIds WHERE TestNumber = 2),
        'REGISTERED', N'TestBruno',
        'LOSS', 8, 0, DATEADD(SECOND, -30, @startedUtc), 1);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 2, (SELECT AccountId FROM @accountIds WHERE TestNumber = 3),
        'REGISTERED', N'TestCarla',
        'WIN', 6, 0, DATEADD(SECOND, 0, @startedUtc), 0);
    INSERT INTO dbo.GameMove
        (matchId, moveNumber, seatNumber, rowIndex, columnIndex, moveSourceCode, playedAtUtc)
    VALUES
        (@matchId, 1, 1, 5, 4, 'MANUAL', DATEADD(SECOND, 10, @startedUtc)),
        (@matchId, 2, 2, 5, 3, 'MANUAL', DATEADD(SECOND, 20, @startedUtc)),
        (@matchId, 3, 1, 2, 2, 'MANUAL', DATEADD(SECOND, 30, @startedUtc)),
        (@matchId, 4, 2, 3, 5, 'MANUAL', DATEADD(SECOND, 40, @startedUtc)),
        (@matchId, 5, 1, 6, 3, 'MANUAL', DATEADD(SECOND, 50, @startedUtc)),
        (@matchId, 6, 2, 4, 2, 'MANUAL', DATEADD(SECOND, 60, @startedUtc)),
        (@matchId, 7, 1, 3, 6, 'MANUAL', DATEADD(SECOND, 70, @startedUtc)),
        (@matchId, 8, 2, 2, 6, 'MANUAL', DATEADD(SECOND, 80, @startedUtc)),
        (@matchId, 9, 1, 3, 2, 'MANUAL', DATEADD(SECOND, 90, @startedUtc)),
        (@matchId, 10, 2, 4, 6, 'MANUAL', DATEADD(SECOND, 100, @startedUtc));

    SET @startedUtc = DATEADD(SECOND, 30, DATEADD(HOUR, 3, @baseUtc));
    SET @endedUtc = DATEADD(SECOND, 205, @startedUtc);
    INSERT INTO dbo.GameMatch
        (matchCode, statusCode, turnDurationSeconds, countsTowardStatistics,
         createdAtUtc, startedAtUtc, endedAtUtc, endReasonCode)
    VALUES ('TSTAAAAAAAD', 'FINISHED', 40, 1,
        DATEADD(SECOND, -30, @startedUtc), @startedUtc, @endedUtc, 'INACTIVITY');
    SET @matchId = CONVERT(bigint, SCOPE_IDENTITY());
    INSERT INTO @matchIds VALUES (4, @matchId);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 1, (SELECT AccountId FROM @accountIds WHERE TestNumber = 3),
        'REGISTERED', N'TestCarla',
        'LOSS', 10, 3, DATEADD(SECOND, -30, @startedUtc), 1);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 2, (SELECT AccountId FROM @accountIds WHERE TestNumber = 4),
        'REGISTERED', N'TestDavid',
        'WIN', 5, 0, DATEADD(SECOND, 0, @startedUtc), 0);
    INSERT INTO dbo.GameMove
        (matchId, moveNumber, seatNumber, rowIndex, columnIndex, moveSourceCode, playedAtUtc)
    VALUES
        (@matchId, 1, 1, 5, 4, 'MANUAL', DATEADD(SECOND, 10, @startedUtc)),
        (@matchId, 2, 2, 5, 3, 'MANUAL', DATEADD(SECOND, 20, @startedUtc)),
        (@matchId, 3, 1, 2, 2, 'MANUAL', DATEADD(SECOND, 30, @startedUtc)),
        (@matchId, 4, 2, 3, 5, 'MANUAL', DATEADD(SECOND, 40, @startedUtc)),
        (@matchId, 5, 1, 6, 3, 'MANUAL', DATEADD(SECOND, 50, @startedUtc)),
        (@matchId, 6, 2, 4, 2, 'MANUAL', DATEADD(SECOND, 60, @startedUtc)),
        (@matchId, 7, 1, 3, 6, 'TIMEOUT_AUTOMATIC', DATEADD(SECOND, 100, @startedUtc)),
        (@matchId, 8, 2, 2, 6, 'MANUAL', DATEADD(SECOND, 110, @startedUtc)),
        (@matchId, 9, 1, 3, 2, 'TIMEOUT_AUTOMATIC', DATEADD(SECOND, 150, @startedUtc)),
        (@matchId, 10, 2, 4, 6, 'MANUAL', DATEADD(SECOND, 160, @startedUtc)),
        (@matchId, 11, 1, 4, 1, 'TIMEOUT_AUTOMATIC', DATEADD(SECOND, 200, @startedUtc));

    SET @startedUtc = DATEADD(SECOND, 30, DATEADD(HOUR, 4, @baseUtc));
    SET @endedUtc = DATEADD(SECOND, 600, @startedUtc);
    INSERT INTO dbo.GameMatch
        (matchCode, statusCode, turnDurationSeconds, countsTowardStatistics,
         createdAtUtc, startedAtUtc, endedAtUtc, endReasonCode)
    VALUES ('TSTAAAAAAAE', 'FINISHED', 40, 0,
        DATEADD(SECOND, -30, @startedUtc), @startedUtc, @endedUtc, 'BOARD_FULL');
    SET @matchId = CONVERT(bigint, SCOPE_IDENTITY());
    INSERT INTO @matchIds VALUES (5, @matchId);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 1, (SELECT AccountId FROM @accountIds WHERE TestNumber = 4),
        'REGISTERED', N'TestDavid',
        'LOSS', 12, 0, DATEADD(SECOND, -30, @startedUtc), 1);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 2, NULL, 'SYSTEM', N'System',
        'WIN', 52, 0, DATEADD(SECOND, 0, @startedUtc), 0);
    INSERT INTO dbo.GameMove
        (matchId, moveNumber, seatNumber, rowIndex, columnIndex, moveSourceCode, playedAtUtc)
    VALUES
        (@matchId, 1, 1, 5, 4, 'MANUAL', DATEADD(SECOND, 10, @startedUtc)),
        (@matchId, 2, 2, 5, 3, 'SYSTEM', DATEADD(SECOND, 20, @startedUtc)),
        (@matchId, 3, 1, 2, 2, 'MANUAL', DATEADD(SECOND, 30, @startedUtc)),
        (@matchId, 4, 2, 3, 5, 'SYSTEM', DATEADD(SECOND, 40, @startedUtc)),
        (@matchId, 5, 1, 6, 3, 'MANUAL', DATEADD(SECOND, 50, @startedUtc)),
        (@matchId, 6, 2, 4, 2, 'SYSTEM', DATEADD(SECOND, 60, @startedUtc)),
        (@matchId, 7, 1, 3, 6, 'MANUAL', DATEADD(SECOND, 70, @startedUtc)),
        (@matchId, 8, 2, 2, 6, 'SYSTEM', DATEADD(SECOND, 80, @startedUtc)),
        (@matchId, 9, 1, 3, 2, 'MANUAL', DATEADD(SECOND, 90, @startedUtc)),
        (@matchId, 10, 2, 4, 6, 'SYSTEM', DATEADD(SECOND, 100, @startedUtc)),
        (@matchId, 11, 1, 4, 1, 'MANUAL', DATEADD(SECOND, 110, @startedUtc)),
        (@matchId, 12, 2, 6, 2, 'SYSTEM', DATEADD(SECOND, 120, @startedUtc)),
        (@matchId, 13, 1, 4, 5, 'MANUAL', DATEADD(SECOND, 130, @startedUtc)),
        (@matchId, 14, 2, 4, 0, 'SYSTEM', DATEADD(SECOND, 140, @startedUtc)),
        (@matchId, 15, 1, 5, 0, 'MANUAL', DATEADD(SECOND, 150, @startedUtc)),
        (@matchId, 16, 2, 7, 3, 'SYSTEM', DATEADD(SECOND, 160, @startedUtc)),
        (@matchId, 17, 1, 3, 0, 'MANUAL', DATEADD(SECOND, 170, @startedUtc)),
        (@matchId, 18, 2, 6, 5, 'SYSTEM', DATEADD(SECOND, 180, @startedUtc)),
        (@matchId, 19, 1, 5, 5, 'MANUAL', DATEADD(SECOND, 190, @startedUtc)),
        (@matchId, 20, 2, 2, 3, 'SYSTEM', DATEADD(SECOND, 200, @startedUtc)),
        (@matchId, 21, 1, 3, 7, 'MANUAL', DATEADD(SECOND, 210, @startedUtc)),
        (@matchId, 22, 2, 1, 2, 'SYSTEM', DATEADD(SECOND, 220, @startedUtc)),
        (@matchId, 23, 1, 6, 4, 'MANUAL', DATEADD(SECOND, 230, @startedUtc)),
        (@matchId, 24, 2, 2, 4, 'SYSTEM', DATEADD(SECOND, 240, @startedUtc)),
        (@matchId, 25, 1, 5, 6, 'MANUAL', DATEADD(SECOND, 250, @startedUtc)),
        (@matchId, 26, 2, 7, 5, 'SYSTEM', DATEADD(SECOND, 260, @startedUtc)),
        (@matchId, 27, 1, 3, 1, 'MANUAL', DATEADD(SECOND, 270, @startedUtc)),
        (@matchId, 28, 2, 2, 1, 'SYSTEM', DATEADD(SECOND, 280, @startedUtc)),
        (@matchId, 29, 1, 1, 4, 'MANUAL', DATEADD(SECOND, 290, @startedUtc)),
        (@matchId, 30, 2, 4, 7, 'SYSTEM', DATEADD(SECOND, 300, @startedUtc)),
        (@matchId, 31, 1, 5, 1, 'MANUAL', DATEADD(SECOND, 310, @startedUtc)),
        (@matchId, 32, 2, 2, 5, 'SYSTEM', DATEADD(SECOND, 320, @startedUtc)),
        (@matchId, 33, 1, 5, 7, 'MANUAL', DATEADD(SECOND, 330, @startedUtc)),
        (@matchId, 34, 2, 6, 6, 'SYSTEM', DATEADD(SECOND, 340, @startedUtc)),
        (@matchId, 35, 1, 5, 2, 'MANUAL', DATEADD(SECOND, 350, @startedUtc)),
        (@matchId, 36, 2, 6, 0, 'SYSTEM', DATEADD(SECOND, 360, @startedUtc)),
        (@matchId, 37, 1, 1, 3, 'MANUAL', DATEADD(SECOND, 370, @startedUtc)),
        (@matchId, 38, 2, 0, 3, 'SYSTEM', DATEADD(SECOND, 380, @startedUtc)),
        (@matchId, 39, 1, 0, 2, 'MANUAL', DATEADD(SECOND, 390, @startedUtc)),
        (@matchId, 40, 2, 0, 1, 'SYSTEM', DATEADD(SECOND, 400, @startedUtc)),
        (@matchId, 41, 1, 7, 2, 'MANUAL', DATEADD(SECOND, 410, @startedUtc)),
        (@matchId, 42, 2, 1, 1, 'SYSTEM', DATEADD(SECOND, 420, @startedUtc)),
        (@matchId, 43, 1, 6, 7, 'MANUAL', DATEADD(SECOND, 430, @startedUtc)),
        (@matchId, 44, 2, 7, 7, 'SYSTEM', DATEADD(SECOND, 440, @startedUtc)),
        (@matchId, 45, 1, 1, 7, 'MANUAL', DATEADD(SECOND, 450, @startedUtc)),
        (@matchId, 46, 2, 2, 0, 'SYSTEM', DATEADD(SECOND, 460, @startedUtc)),
        (@matchId, 47, 1, 2, 7, 'MANUAL', DATEADD(SECOND, 470, @startedUtc)),
        (@matchId, 48, 2, 0, 7, 'SYSTEM', DATEADD(SECOND, 480, @startedUtc)),
        (@matchId, 49, 1, 1, 5, 'MANUAL', DATEADD(SECOND, 490, @startedUtc)),
        (@matchId, 50, 2, 1, 6, 'SYSTEM', DATEADD(SECOND, 500, @startedUtc)),
        (@matchId, 51, 1, 0, 5, 'MANUAL', DATEADD(SECOND, 510, @startedUtc)),
        (@matchId, 52, 2, 0, 6, 'SYSTEM', DATEADD(SECOND, 520, @startedUtc)),
        (@matchId, 53, 1, 7, 4, 'MANUAL', DATEADD(SECOND, 530, @startedUtc)),
        (@matchId, 54, 2, 7, 6, 'SYSTEM', DATEADD(SECOND, 540, @startedUtc)),
        (@matchId, 55, 1, 1, 0, 'MANUAL', DATEADD(SECOND, 550, @startedUtc)),
        (@matchId, 56, 2, 0, 0, 'SYSTEM', DATEADD(SECOND, 560, @startedUtc)),
        (@matchId, 57, 1, 6, 1, 'MANUAL', DATEADD(SECOND, 570, @startedUtc)),
        (@matchId, 58, 2, 7, 1, 'SYSTEM', DATEADD(SECOND, 580, @startedUtc)),
        (@matchId, 59, 1, 7, 0, 'MANUAL', DATEADD(SECOND, 590, @startedUtc)),
        (@matchId, 60, 2, 0, 4, 'SYSTEM', DATEADD(SECOND, 600, @startedUtc));

    SET @startedUtc = DATEADD(SECOND, 30, DATEADD(HOUR, 5, @baseUtc));
    SET @endedUtc = DATEADD(SECOND, 600, @startedUtc);
    INSERT INTO dbo.GameMatch
        (matchCode, statusCode, turnDurationSeconds, countsTowardStatistics,
         createdAtUtc, startedAtUtc, endedAtUtc, endReasonCode)
    VALUES ('TSTAAAAAAAF', 'FINISHED', 40, 0,
        DATEADD(SECOND, -30, @startedUtc), @startedUtc, @endedUtc, 'BOARD_FULL');
    SET @matchId = CONVERT(bigint, SCOPE_IDENTITY());
    INSERT INTO @matchIds VALUES (6, @matchId);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 1, (SELECT AccountId FROM @accountIds WHERE TestNumber = 5),
        'REGISTERED', N'TestElena',
        'LOSS', 12, 0, DATEADD(SECOND, -30, @startedUtc), 1);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 2, NULL, 'GUEST', N'TestGuest',
        'WIN', 52, 0, DATEADD(SECOND, 0, @startedUtc), 0);
    INSERT INTO dbo.GameMove
        (matchId, moveNumber, seatNumber, rowIndex, columnIndex, moveSourceCode, playedAtUtc)
    VALUES
        (@matchId, 1, 1, 5, 4, 'MANUAL', DATEADD(SECOND, 10, @startedUtc)),
        (@matchId, 2, 2, 5, 3, 'MANUAL', DATEADD(SECOND, 20, @startedUtc)),
        (@matchId, 3, 1, 2, 2, 'MANUAL', DATEADD(SECOND, 30, @startedUtc)),
        (@matchId, 4, 2, 3, 5, 'MANUAL', DATEADD(SECOND, 40, @startedUtc)),
        (@matchId, 5, 1, 6, 3, 'MANUAL', DATEADD(SECOND, 50, @startedUtc)),
        (@matchId, 6, 2, 4, 2, 'MANUAL', DATEADD(SECOND, 60, @startedUtc)),
        (@matchId, 7, 1, 3, 6, 'MANUAL', DATEADD(SECOND, 70, @startedUtc)),
        (@matchId, 8, 2, 2, 6, 'MANUAL', DATEADD(SECOND, 80, @startedUtc)),
        (@matchId, 9, 1, 3, 2, 'MANUAL', DATEADD(SECOND, 90, @startedUtc)),
        (@matchId, 10, 2, 4, 6, 'MANUAL', DATEADD(SECOND, 100, @startedUtc)),
        (@matchId, 11, 1, 4, 1, 'MANUAL', DATEADD(SECOND, 110, @startedUtc)),
        (@matchId, 12, 2, 6, 2, 'MANUAL', DATEADD(SECOND, 120, @startedUtc)),
        (@matchId, 13, 1, 4, 5, 'MANUAL', DATEADD(SECOND, 130, @startedUtc)),
        (@matchId, 14, 2, 4, 0, 'MANUAL', DATEADD(SECOND, 140, @startedUtc)),
        (@matchId, 15, 1, 5, 0, 'MANUAL', DATEADD(SECOND, 150, @startedUtc)),
        (@matchId, 16, 2, 7, 3, 'MANUAL', DATEADD(SECOND, 160, @startedUtc)),
        (@matchId, 17, 1, 3, 0, 'MANUAL', DATEADD(SECOND, 170, @startedUtc)),
        (@matchId, 18, 2, 6, 5, 'MANUAL', DATEADD(SECOND, 180, @startedUtc)),
        (@matchId, 19, 1, 5, 5, 'MANUAL', DATEADD(SECOND, 190, @startedUtc)),
        (@matchId, 20, 2, 2, 3, 'MANUAL', DATEADD(SECOND, 200, @startedUtc)),
        (@matchId, 21, 1, 3, 7, 'MANUAL', DATEADD(SECOND, 210, @startedUtc)),
        (@matchId, 22, 2, 1, 2, 'MANUAL', DATEADD(SECOND, 220, @startedUtc)),
        (@matchId, 23, 1, 6, 4, 'MANUAL', DATEADD(SECOND, 230, @startedUtc)),
        (@matchId, 24, 2, 2, 4, 'MANUAL', DATEADD(SECOND, 240, @startedUtc)),
        (@matchId, 25, 1, 5, 6, 'MANUAL', DATEADD(SECOND, 250, @startedUtc)),
        (@matchId, 26, 2, 7, 5, 'MANUAL', DATEADD(SECOND, 260, @startedUtc)),
        (@matchId, 27, 1, 3, 1, 'MANUAL', DATEADD(SECOND, 270, @startedUtc)),
        (@matchId, 28, 2, 2, 1, 'MANUAL', DATEADD(SECOND, 280, @startedUtc)),
        (@matchId, 29, 1, 1, 4, 'MANUAL', DATEADD(SECOND, 290, @startedUtc)),
        (@matchId, 30, 2, 4, 7, 'MANUAL', DATEADD(SECOND, 300, @startedUtc)),
        (@matchId, 31, 1, 5, 1, 'MANUAL', DATEADD(SECOND, 310, @startedUtc)),
        (@matchId, 32, 2, 2, 5, 'MANUAL', DATEADD(SECOND, 320, @startedUtc)),
        (@matchId, 33, 1, 5, 7, 'MANUAL', DATEADD(SECOND, 330, @startedUtc)),
        (@matchId, 34, 2, 6, 6, 'MANUAL', DATEADD(SECOND, 340, @startedUtc)),
        (@matchId, 35, 1, 5, 2, 'MANUAL', DATEADD(SECOND, 350, @startedUtc)),
        (@matchId, 36, 2, 6, 0, 'MANUAL', DATEADD(SECOND, 360, @startedUtc)),
        (@matchId, 37, 1, 1, 3, 'MANUAL', DATEADD(SECOND, 370, @startedUtc)),
        (@matchId, 38, 2, 0, 3, 'MANUAL', DATEADD(SECOND, 380, @startedUtc)),
        (@matchId, 39, 1, 0, 2, 'MANUAL', DATEADD(SECOND, 390, @startedUtc)),
        (@matchId, 40, 2, 0, 1, 'MANUAL', DATEADD(SECOND, 400, @startedUtc)),
        (@matchId, 41, 1, 7, 2, 'MANUAL', DATEADD(SECOND, 410, @startedUtc)),
        (@matchId, 42, 2, 1, 1, 'MANUAL', DATEADD(SECOND, 420, @startedUtc)),
        (@matchId, 43, 1, 6, 7, 'MANUAL', DATEADD(SECOND, 430, @startedUtc)),
        (@matchId, 44, 2, 7, 7, 'MANUAL', DATEADD(SECOND, 440, @startedUtc)),
        (@matchId, 45, 1, 1, 7, 'MANUAL', DATEADD(SECOND, 450, @startedUtc)),
        (@matchId, 46, 2, 2, 0, 'MANUAL', DATEADD(SECOND, 460, @startedUtc)),
        (@matchId, 47, 1, 2, 7, 'MANUAL', DATEADD(SECOND, 470, @startedUtc)),
        (@matchId, 48, 2, 0, 7, 'MANUAL', DATEADD(SECOND, 480, @startedUtc)),
        (@matchId, 49, 1, 1, 5, 'MANUAL', DATEADD(SECOND, 490, @startedUtc)),
        (@matchId, 50, 2, 1, 6, 'MANUAL', DATEADD(SECOND, 500, @startedUtc)),
        (@matchId, 51, 1, 0, 5, 'MANUAL', DATEADD(SECOND, 510, @startedUtc)),
        (@matchId, 52, 2, 0, 6, 'MANUAL', DATEADD(SECOND, 520, @startedUtc)),
        (@matchId, 53, 1, 7, 4, 'MANUAL', DATEADD(SECOND, 530, @startedUtc)),
        (@matchId, 54, 2, 7, 6, 'MANUAL', DATEADD(SECOND, 540, @startedUtc)),
        (@matchId, 55, 1, 1, 0, 'MANUAL', DATEADD(SECOND, 550, @startedUtc)),
        (@matchId, 56, 2, 0, 0, 'MANUAL', DATEADD(SECOND, 560, @startedUtc)),
        (@matchId, 57, 1, 6, 1, 'MANUAL', DATEADD(SECOND, 570, @startedUtc)),
        (@matchId, 58, 2, 7, 1, 'MANUAL', DATEADD(SECOND, 580, @startedUtc)),
        (@matchId, 59, 1, 7, 0, 'MANUAL', DATEADD(SECOND, 590, @startedUtc)),
        (@matchId, 60, 2, 0, 4, 'MANUAL', DATEADD(SECOND, 600, @startedUtc));

    SET @startedUtc = DATEADD(SECOND, 30, DATEADD(HOUR, 6, @baseUtc));
    SET @endedUtc = DATEADD(SECOND, 85, @startedUtc);
    INSERT INTO dbo.GameMatch
        (matchCode, statusCode, turnDurationSeconds, countsTowardStatistics,
         createdAtUtc, startedAtUtc, endedAtUtc, endReasonCode)
    VALUES ('TSTAAAAAAAG', 'INCONCLUSIVE', 40, 0,
        DATEADD(SECOND, -30, @startedUtc), @startedUtc, @endedUtc, 'CONNECTION_LOST');
    SET @matchId = CONVERT(bigint, SCOPE_IDENTITY());
    INSERT INTO @matchIds VALUES (7, @matchId);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 1, (SELECT AccountId FROM @accountIds WHERE TestNumber = 1),
        'REGISTERED', N'TestAlice',
        NULL, NULL, 0, DATEADD(SECOND, -30, @startedUtc), 1);
    INSERT INTO dbo.MatchParticipant
        (matchId, seatNumber, accountId, participantTypeCode, displayNameSnapshot,
         resultCode, finalPieceCount, consecutiveTimeoutCount, joinedAtUtc, isCreator)
    VALUES (@matchId, 2, (SELECT AccountId FROM @accountIds WHERE TestNumber = 2),
        'REGISTERED', N'TestBruno',
        NULL, NULL, 0, DATEADD(SECOND, 0, @startedUtc), 0);
    INSERT INTO dbo.GameMove
        (matchId, moveNumber, seatNumber, rowIndex, columnIndex, moveSourceCode, playedAtUtc)
    VALUES
        (@matchId, 1, 1, 5, 4, 'MANUAL', DATEADD(SECOND, 10, @startedUtc)),
        (@matchId, 2, 2, 5, 3, 'MANUAL', DATEADD(SECOND, 20, @startedUtc)),
        (@matchId, 3, 1, 2, 2, 'MANUAL', DATEADD(SECOND, 30, @startedUtc)),
        (@matchId, 4, 2, 3, 5, 'MANUAL', DATEADD(SECOND, 40, @startedUtc)),
        (@matchId, 5, 1, 6, 3, 'MANUAL', DATEADD(SECOND, 50, @startedUtc)),
        (@matchId, 6, 2, 4, 2, 'MANUAL', DATEADD(SECOND, 60, @startedUtc)),
        (@matchId, 7, 1, 3, 6, 'MANUAL', DATEADD(SECOND, 70, @startedUtc)),
        (@matchId, 8, 2, 2, 6, 'MANUAL', DATEADD(SECOND, 80, @startedUtc));

    INSERT INTO dbo.Friendship
        (accountIdA, accountIdB, requestedByAccountId, statusCode,
         requestedAtUtc, respondedAtUtc, endedAtUtc)
    SELECT firstAccount.AccountId, secondAccount.AccountId, sender.AccountId,
        sample.StatusCode, @baseUtc,
        CASE WHEN sample.StatusCode = 'PENDING' THEN NULL ELSE DATEADD(MINUTE, 1, @baseUtc) END,
        CASE WHEN sample.StatusCode = 'REMOVED' THEN DATEADD(MINUTE, 2, @baseUtc) ELSE NULL END
    FROM (VALUES
        (1, 2, 1, 'ACCEPTED'), (1, 3, 3, 'ACCEPTED'),
        (1, 5, 5, 'PENDING'), (3, 4, 3, 'PENDING'),
        (3, 5, 3, 'REJECTED'), (2, 4, 2, 'REMOVED')
    ) AS sample(FirstNumber, SecondNumber, SenderNumber, StatusCode)
    JOIN @accountIds AS firstAccount ON firstAccount.TestNumber = sample.FirstNumber
    JOIN @accountIds AS secondAccount ON secondAccount.TestNumber = sample.SecondNumber
    JOIN @accountIds AS sender ON sender.TestNumber = sample.SenderNumber;

    SELECT @matchId = MatchId FROM @matchIds WHERE TestNumber = 1;
    SELECT @startedUtc = startedAtUtc FROM dbo.GameMatch WHERE matchId = @matchId;
    INSERT INTO dbo.ChatMessage
        (matchId, messageNumber, senderSeatNumber, content, sentAtUtc)
    VALUES
        (@matchId, 1, 1, N'Buena partida.', DATEADD(SECOND, 1, @startedUtc)),
        (@matchId, 2, 2, N'Good luck!', DATEADD(SECOND, 2, @startedUtc));

    INSERT INTO dbo.ChatViolation
        (matchId, offenderSeatNumber, ruleCode, detectedLocaleCode, detectedAtUtc)
    VALUES
        (@matchId, 1, 'OFFENSIVE_LANGUAGE', 'es-MX', DATEADD(SECOND, 3, @startedUtc)),
        (@matchId, 1, 'HARASSMENT', 'en-US', DATEADD(SECOND, 4, @startedUtc)),
        (@matchId, 1, 'OFFENSIVE_LANGUAGE', 'es-MX', DATEADD(SECOND, 5, @startedUtc));
    INSERT INTO dbo.ChatMute (triggerViolationId, reasonCode, startsAtUtc, endsAtUtc)
    VALUES (CONVERT(bigint, SCOPE_IDENTITY()), 'REPEATED_VIOLATIONS',
        DATEADD(SECOND, 5, @startedUtc), DATEADD(SECOND, 605, @startedUtc));

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;

SELECT username, statusCode FROM dbo.Account ORDER BY accountId;
SELECT matchId, statusCode, endReasonCode, countsTowardStatistics
FROM dbo.GameMatch ORDER BY matchId;
