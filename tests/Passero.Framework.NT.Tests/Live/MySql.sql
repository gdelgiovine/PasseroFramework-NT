CREATE TABLE `PASSERO_CUSTOMERS` (`ID` int PRIMARY KEY, `DISPLAY_NAME` varchar(120) NOT NULL, `CITY` varchar(100)) ENGINE=InnoDB
-- batch
CREATE TABLE `VERSIONED_RECORD` (`ID` int AUTO_INCREMENT PRIMARY KEY, `VERSION` bigint NOT NULL, `NAME` varchar(120) NOT NULL) ENGINE=InnoDB
-- batch
CREATE TABLE `COMPOSITE_RECORD` (`TENANT` int NOT NULL, `CODE` int NOT NULL, `LABEL` varchar(120), PRIMARY KEY (`TENANT`,`CODE`)) ENGINE=InnoDB
-- batch
CREATE TABLE `ANNOTATED_MODEL` (`Id` int PRIMARY KEY, `Code` varchar(4) NOT NULL UNIQUE, `Mandatory` varchar(120) NOT NULL, `Optional` varchar(120), `Amount` decimal(5,2) NOT NULL, `Quantity` int NOT NULL) ENGINE=InnoDB
-- batch
CREATE TABLE `LIVE_GENERATED_LINE` (`Line ID` int AUTO_INCREMENT PRIMARY KEY, `Unit-Qty` int NOT NULL, `Price Value` int NOT NULL, `Total Value` int GENERATED ALWAYS AS (`Unit-Qty`*`Price Value`) STORED, `Line Label` varchar(20) GENERATED ALWAYS AS (CONCAT('Line ',`Unit-Qty`)) STORED, `Row Token` binary(16) NOT NULL DEFAULT (UUID_TO_BIN(UUID()))) ENGINE=InnoDB
-- batch
CREATE TRIGGER passero_token BEFORE UPDATE ON `LIVE_GENERATED_LINE` FOR EACH ROW SET NEW.`Row Token` = UUID_TO_BIN(UUID())
-- batch
CREATE TABLE `MUTABLE_KEY_RECORD` (`Tenant ID` int NOT NULL, `Code-Number` int NOT NULL, `Order` int NOT NULL, `Revision No` bigint NOT NULL, `Total Value` int GENERATED ALWAYS AS (`Order`*2) STORED, PRIMARY KEY (`Tenant ID`,`Code-Number`)) ENGINE=InnoDB
