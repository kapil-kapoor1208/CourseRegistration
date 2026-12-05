IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    CREATE TABLE [Course] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(20) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        CONSTRAINT [PK_Course] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    CREATE TABLE [Learner] (
        [Id] int NOT NULL IDENTITY,
        [Email] nvarchar(254) NOT NULL,
        [DisplayName] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_Learner] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    CREATE TABLE [CoursePrerequisite] (
        [CourseId] int NOT NULL,
        [PrerequisiteCode] nvarchar(20) NOT NULL,
        CONSTRAINT [PK_CoursePrerequisite] PRIMARY KEY ([CourseId], [PrerequisiteCode]),
        CONSTRAINT [FK_CoursePrerequisite_Course_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Course] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    CREATE TABLE [Offering] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [Term] nvarchar(50) NOT NULL,
        [Capacity] int NOT NULL,
        [NextQueueNumber] bigint NOT NULL,
        [Version] int NOT NULL,
        CONSTRAINT [PK_Offering] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Offering_Capacity] CHECK ([Capacity] BETWEEN 1 AND 1000),
        CONSTRAINT [FK_Offering_Course_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Course] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    CREATE TABLE [LearnerCompletedCourse] (
        [LearnerId] int NOT NULL,
        [CourseCode] nvarchar(20) NOT NULL,
        CONSTRAINT [PK_LearnerCompletedCourse] PRIMARY KEY ([LearnerId], [CourseCode]),
        CONSTRAINT [FK_LearnerCompletedCourse_Learner_LearnerId] FOREIGN KEY ([LearnerId]) REFERENCES [Learner] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    CREATE TABLE [Registration] (
        [Id] int NOT NULL IDENTITY,
        [OfferingId] int NOT NULL,
        [LearnerId] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [QueueNumber] bigint NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [StatusChangedAt] datetimeoffset NOT NULL,
        [StatusReason] nvarchar(500) NULL,
        CONSTRAINT [PK_Registration] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Registration_Learner_LearnerId] FOREIGN KEY ([LearnerId]) REFERENCES [Learner] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Registration_Offering_OfferingId] FOREIGN KEY ([OfferingId]) REFERENCES [Offering] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Course_Code] ON [Course] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Learner_Email] ON [Learner] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Offering_CourseId] ON [Offering] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Registration_LearnerId] ON [Registration] ([LearnerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Registration_Offering_Status_Queue] ON [Registration] ([OfferingId], [Status], [QueueNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Registration_Offering_Learner_Active] ON [Registration] ([OfferingId], [LearnerId]) WHERE [Status] IN (N''Enrolled'', N''Waitlisted'')');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205080946_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261205080946_InitialCreate', N'10.0.15');
END;

COMMIT;
GO

