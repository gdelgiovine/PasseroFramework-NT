CREATE TABLE [PASSERO_CUSTOMERS] ([ID] int PRIMARY KEY, [DISPLAY_NAME] nvarchar(120) NOT NULL, [CITY] nvarchar(100) NULL)
-- batch
CREATE TABLE [VERSIONED_RECORD] ([ID] int IDENTITY PRIMARY KEY, [VERSION] bigint NOT NULL, [NAME] nvarchar(120) NOT NULL)
-- batch
CREATE TABLE [COMPOSITE_RECORD] ([TENANT] int NOT NULL, [CODE] int NOT NULL, [LABEL] nvarchar(120) NULL, PRIMARY KEY ([TENANT], [CODE]))
-- batch
CREATE TABLE [ANNOTATED_MODEL] ([Id] int PRIMARY KEY, [Code] varchar(4) NOT NULL UNIQUE, [Mandatory] nvarchar(120) NOT NULL, [Optional] nvarchar(120) NULL, [Amount] decimal(5,2) NOT NULL, [Quantity] int NOT NULL)
-- batch
CREATE TABLE [LIVE_GENERATED_LINE] ([Line ID] int IDENTITY PRIMARY KEY, [Unit-Qty] int NOT NULL, [Price Value] int NOT NULL, [Total Value] AS ([Unit-Qty]*[Price Value]), [Line Label] AS ('Line '+CONVERT(varchar(10),[Unit-Qty])), [Row Token] rowversion NOT NULL)
-- batch
CREATE TABLE [MUTABLE_KEY_RECORD] ([Tenant ID] int NOT NULL, [Code-Number] int NOT NULL, [Order] int NOT NULL, [Revision No] bigint NOT NULL, [Total Value] AS ([Order]*2), PRIMARY KEY ([Tenant ID],[Code-Number]))
