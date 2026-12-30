-- PasseroDemo isolated synthetic schema. Execute only against a new, empty database/schema.
CREATE TABLE `publishers` (
    `pub_id` VARCHAR(4) NOT NULL,
    `pub_name` VARCHAR(40),
    `city` VARCHAR(20),
    `state` VARCHAR(2),
    `country` VARCHAR(30),
    `phone` VARCHAR(50),
    `email` VARCHAR(50),
    PRIMARY KEY (`pub_id`)
);
CREATE TABLE `authors` (
    `au_id` VARCHAR(11) NOT NULL,
    `au_lname` VARCHAR(40) NOT NULL,
    `au_fname` VARCHAR(20) NOT NULL,
    `phone` VARCHAR(12) NOT NULL,
    `address` VARCHAR(40),
    `city` VARCHAR(20),
    `state` VARCHAR(2),
    `zip` VARCHAR(5),
    `contract` BOOLEAN NOT NULL,
    `email` VARCHAR(50),
    PRIMARY KEY (`au_id`)
);
CREATE TABLE `titles` (
    `title_id` VARCHAR(10) NOT NULL,
    `title` VARCHAR(80) NOT NULL,
    `type` VARCHAR(12) NOT NULL,
    `pub_id` VARCHAR(4),
    `price` DECIMAL(10,2),
    `advance` DECIMAL(10,2),
    `royalty` INTEGER,
    `ytd_sales` INTEGER,
    `notes` VARCHAR(200),
    `pubdate` DATE NOT NULL,
    PRIMARY KEY (`title_id`),
    FOREIGN KEY (`pub_id`) REFERENCES `publishers` (`pub_id`)
);
CREATE TABLE `titleauthor` (
    `au_id` VARCHAR(11) NOT NULL,
    `title_id` VARCHAR(10) NOT NULL,
    `au_ord` TINYINT UNSIGNED,
    `royaltyper` INTEGER,
    PRIMARY KEY (`au_id`, `title_id`),
    FOREIGN KEY (`au_id`) REFERENCES `authors` (`au_id`),
    FOREIGN KEY (`title_id`) REFERENCES `titles` (`title_id`)
);
CREATE TABLE `roysched` (
    `title_id` VARCHAR(10) NOT NULL,
    `lorange` INTEGER NOT NULL,
    `hirange` INTEGER NOT NULL,
    `royalty` INTEGER,
    PRIMARY KEY (`title_id`, `lorange`, `hirange`),
    FOREIGN KEY (`title_id`) REFERENCES `titles` (`title_id`)
);
CREATE TABLE `stores` (
    `stor_id` VARCHAR(4) NOT NULL,
    `stor_name` VARCHAR(40),
    `stor_address` VARCHAR(40),
    `city` VARCHAR(20),
    `state` VARCHAR(2),
    `zip` VARCHAR(5),
    PRIMARY KEY (`stor_id`)
);
CREATE TABLE `salesmaster` (
    `ord_num` INT AUTO_INCREMENT NOT NULL,
    `stor_id` VARCHAR(4) NOT NULL,
    `ord_date` DATE NOT NULL,
    `payterms` VARCHAR(20),
    `stor_ord_num` VARCHAR(20),
    `stor_ord_date` DATE,
    PRIMARY KEY (`ord_num`),
    FOREIGN KEY (`stor_id`) REFERENCES `stores` (`stor_id`)
);
CREATE TABLE `salesdetails` (
    `ord_num` INTEGER NOT NULL,
    `title_id` VARCHAR(10) NOT NULL,
    `qty` SMALLINT NOT NULL,
    `price` DECIMAL(10,2) NOT NULL,
    PRIMARY KEY (`ord_num`, `title_id`),
    FOREIGN KEY (`ord_num`) REFERENCES `salesmaster` (`ord_num`),
    FOREIGN KEY (`title_id`) REFERENCES `titles` (`title_id`)
);
CREATE TABLE `pub_info` (
    `pub_id` VARCHAR(4) NOT NULL,
    `logo` BLOB,
    `pr_info` TEXT,
    PRIMARY KEY (`pub_id`),
    FOREIGN KEY (`pub_id`) REFERENCES `publishers` (`pub_id`)
);
CREATE TABLE `discounts` (
    `discount_id` VARCHAR(10) NOT NULL,
    `discounttype` VARCHAR(40),
    `stor_id` VARCHAR(4),
    `lowqty` SMALLINT,
    `highqty` SMALLINT,
    `discount` DECIMAL(10,2),
    PRIMARY KEY (`discount_id`),
    FOREIGN KEY (`stor_id`) REFERENCES `stores` (`stor_id`)
);
CREATE TABLE `jobs` (
    `job_id` INT AUTO_INCREMENT NOT NULL,
    `job_desc` VARCHAR(50) NOT NULL,
    `min_lvl` TINYINT UNSIGNED NOT NULL,
    `max_lvl` TINYINT UNSIGNED NOT NULL,
    PRIMARY KEY (`job_id`)
);
CREATE TABLE `employee` (
    `emp_id` VARCHAR(9) NOT NULL,
    `fname` VARCHAR(20) NOT NULL,
    `minit` VARCHAR(1),
    `lname` VARCHAR(30) NOT NULL,
    `job_id` INTEGER NOT NULL,
    `job_lvl` TINYINT UNSIGNED,
    `pub_id` VARCHAR(4) NOT NULL,
    `hire_date` DATE NOT NULL,
    `phone` VARCHAR(50),
    `email` VARCHAR(50),
    PRIMARY KEY (`emp_id`),
    FOREIGN KEY (`job_id`) REFERENCES `jobs` (`job_id`),
    FOREIGN KEY (`pub_id`) REFERENCES `publishers` (`pub_id`)
);
INSERT INTO `publishers` (`pub_id`, `pub_name`, `city`, `state`, `country`, `phone`, `email`) VALUES ('P001', 'North Press', 'Boston', 'MA', 'USA', NULL, NULL);
INSERT INTO `publishers` (`pub_id`, `pub_name`, `city`, `state`, `country`, `phone`, `email`) VALUES ('P002', 'South Press', 'Rome', NULL, 'Italy', NULL, NULL);
INSERT INTO `authors` (`au_id`, `au_lname`, `au_fname`, `phone`, `address`, `city`, `state`, `zip`, `contract`, `email`) VALUES ('100-10-0001', 'Rossi', 'Anna', '555-0101', NULL, 'Rome', NULL, NULL, TRUE, NULL);
INSERT INTO `authors` (`au_id`, `au_lname`, `au_fname`, `phone`, `address`, `city`, `state`, `zip`, `contract`, `email`) VALUES ('100-10-0002', 'Verdi', 'Marco', '555-0102', NULL, 'Teramo', NULL, NULL, FALSE, NULL);
INSERT INTO `titles` (`title_id`, `title`, `type`, `pub_id`, `price`, `advance`, `royalty`, `ytd_sales`, `notes`, `pubdate`) VALUES ('T00001', 'Database systems', 'business', 'P001', 19.5, 0, 10, 4, NULL, '2026-01-01');
INSERT INTO `titles` (`title_id`, `title`, `type`, `pub_id`, `price`, `advance`, `royalty`, `ytd_sales`, `notes`, `pubdate`) VALUES ('T00002', 'Software design', 'business', 'P002', 25, 0, 12, 8, NULL, '2026-02-01');
INSERT INTO `titleauthor` (`au_id`, `title_id`, `au_ord`, `royaltyper`) VALUES ('100-10-0001', 'T00001', 1, 100);
INSERT INTO `titleauthor` (`au_id`, `title_id`, `au_ord`, `royaltyper`) VALUES ('100-10-0002', 'T00002', 1, 100);
INSERT INTO `roysched` (`title_id`, `lorange`, `hirange`, `royalty`) VALUES ('T00001', 0, 999, 10);
INSERT INTO `roysched` (`title_id`, `lorange`, `hirange`, `royalty`) VALUES ('T00002', 0, 999, 12);
INSERT INTO `stores` (`stor_id`, `stor_name`, `stor_address`, `city`, `state`, `zip`) VALUES ('S001', 'Central Books', NULL, 'Rome', NULL, NULL);
INSERT INTO `stores` (`stor_id`, `stor_name`, `stor_address`, `city`, `state`, `zip`) VALUES ('S002', 'Coastal Books', NULL, 'Teramo', NULL, NULL);
INSERT INTO `salesmaster` (`stor_id`, `ord_date`, `payterms`, `stor_ord_num`, `stor_ord_date`) VALUES ('S001', '2026-03-01', 'Net 30', 'EXT-1', NULL);
INSERT INTO `salesmaster` (`stor_id`, `ord_date`, `payterms`, `stor_ord_num`, `stor_ord_date`) VALUES ('S002', '2026-03-02', 'Net 60', 'EXT-2', NULL);
INSERT INTO `salesdetails` (`ord_num`, `title_id`, `qty`, `price`) VALUES (1, 'T00001', 2, 19.5);
INSERT INTO `salesdetails` (`ord_num`, `title_id`, `qty`, `price`) VALUES (2, 'T00002', 4, 25);
INSERT INTO `pub_info` (`pub_id`, `logo`, `pr_info`) VALUES ('P001', NULL, 'North Press profile');
INSERT INTO `discounts` (`discount_id`, `discounttype`, `stor_id`, `lowqty`, `highqty`, `discount`) VALUES ('D001', 'Volume', 'S001', 10, 99, 5);
INSERT INTO `jobs` (`job_desc`, `min_lvl`, `max_lvl`) VALUES ('Editor', 10, 100);
INSERT INTO `employee` (`emp_id`, `fname`, `minit`, `lname`, `job_id`, `job_lvl`, `pub_id`, `hire_date`, `phone`, `email`) VALUES ('E00000001', 'Laura', NULL, 'Bianchi', 1, 20, 'P001', '2026-01-01', NULL, NULL);
