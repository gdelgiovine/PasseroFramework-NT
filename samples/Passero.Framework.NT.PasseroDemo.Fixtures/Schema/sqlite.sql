-- PasseroDemo isolated synthetic schema. Execute only against a new, empty database/schema.
PRAGMA foreign_keys = ON;
CREATE TABLE "publishers" (
    "pub_id" TEXT NOT NULL,
    "pub_name" TEXT,
    "city" TEXT,
    "state" TEXT,
    "country" TEXT,
    "phone" TEXT,
    "email" TEXT,
    PRIMARY KEY ("pub_id")
);
CREATE TABLE "authors" (
    "au_id" TEXT NOT NULL,
    "au_lname" TEXT NOT NULL,
    "au_fname" TEXT NOT NULL,
    "phone" TEXT NOT NULL,
    "address" TEXT,
    "city" TEXT,
    "state" TEXT,
    "zip" TEXT,
    "contract" INTEGER NOT NULL,
    "email" TEXT,
    PRIMARY KEY ("au_id")
);
CREATE TABLE "titles" (
    "title_id" TEXT NOT NULL,
    "title" TEXT NOT NULL,
    "type" TEXT NOT NULL,
    "pub_id" TEXT,
    "price" TEXT,
    "advance" TEXT,
    "royalty" INTEGER,
    "ytd_sales" INTEGER,
    "notes" TEXT,
    "pubdate" TEXT NOT NULL,
    PRIMARY KEY ("title_id"),
    FOREIGN KEY ("pub_id") REFERENCES "publishers" ("pub_id")
);
CREATE TABLE "titleauthor" (
    "au_id" TEXT NOT NULL,
    "title_id" TEXT NOT NULL,
    "au_ord" INTEGER,
    "royaltyper" INTEGER,
    PRIMARY KEY ("au_id", "title_id"),
    FOREIGN KEY ("au_id") REFERENCES "authors" ("au_id"),
    FOREIGN KEY ("title_id") REFERENCES "titles" ("title_id")
);
CREATE TABLE "roysched" (
    "title_id" TEXT NOT NULL,
    "lorange" INTEGER NOT NULL,
    "hirange" INTEGER NOT NULL,
    "royalty" INTEGER,
    PRIMARY KEY ("title_id", "lorange", "hirange"),
    FOREIGN KEY ("title_id") REFERENCES "titles" ("title_id")
);
CREATE TABLE "stores" (
    "stor_id" TEXT NOT NULL,
    "stor_name" TEXT,
    "stor_address" TEXT,
    "city" TEXT,
    "state" TEXT,
    "zip" TEXT,
    PRIMARY KEY ("stor_id")
);
CREATE TABLE "salesmaster" (
    "ord_num" INTEGER PRIMARY KEY AUTOINCREMENT,
    "stor_id" TEXT NOT NULL,
    "ord_date" TEXT NOT NULL,
    "payterms" TEXT,
    "stor_ord_num" TEXT,
    "stor_ord_date" TEXT,
    FOREIGN KEY ("stor_id") REFERENCES "stores" ("stor_id")
);
CREATE TABLE "salesdetails" (
    "ord_num" INTEGER NOT NULL,
    "title_id" TEXT NOT NULL,
    "qty" INTEGER NOT NULL,
    "price" TEXT NOT NULL,
    PRIMARY KEY ("ord_num", "title_id"),
    FOREIGN KEY ("ord_num") REFERENCES "salesmaster" ("ord_num"),
    FOREIGN KEY ("title_id") REFERENCES "titles" ("title_id")
);
CREATE TABLE "pub_info" (
    "pub_id" TEXT NOT NULL,
    "logo" BLOB,
    "pr_info" TEXT,
    PRIMARY KEY ("pub_id"),
    FOREIGN KEY ("pub_id") REFERENCES "publishers" ("pub_id")
);
CREATE TABLE "discounts" (
    "discount_id" TEXT NOT NULL,
    "discounttype" TEXT,
    "stor_id" TEXT,
    "lowqty" INTEGER,
    "highqty" INTEGER,
    "discount" TEXT,
    PRIMARY KEY ("discount_id"),
    FOREIGN KEY ("stor_id") REFERENCES "stores" ("stor_id")
);
CREATE TABLE "jobs" (
    "job_id" INTEGER PRIMARY KEY AUTOINCREMENT,
    "job_desc" TEXT NOT NULL,
    "min_lvl" INTEGER NOT NULL,
    "max_lvl" INTEGER NOT NULL
);
CREATE TABLE "employee" (
    "emp_id" TEXT NOT NULL,
    "fname" TEXT NOT NULL,
    "minit" TEXT,
    "lname" TEXT NOT NULL,
    "job_id" INTEGER NOT NULL,
    "job_lvl" INTEGER,
    "pub_id" TEXT NOT NULL,
    "hire_date" TEXT NOT NULL,
    "phone" TEXT,
    "email" TEXT,
    PRIMARY KEY ("emp_id"),
    FOREIGN KEY ("job_id") REFERENCES "jobs" ("job_id"),
    FOREIGN KEY ("pub_id") REFERENCES "publishers" ("pub_id")
);
INSERT INTO "publishers" ("pub_id", "pub_name", "city", "state", "country", "phone", "email") VALUES ('P001', 'North Press', 'Boston', 'MA', 'USA', NULL, NULL);
INSERT INTO "publishers" ("pub_id", "pub_name", "city", "state", "country", "phone", "email") VALUES ('P002', 'South Press', 'Rome', NULL, 'Italy', NULL, NULL);
INSERT INTO "authors" ("au_id", "au_lname", "au_fname", "phone", "address", "city", "state", "zip", "contract", "email") VALUES ('100-10-0001', 'Rossi', 'Anna', '555-0101', NULL, 'Rome', NULL, NULL, 1, NULL);
INSERT INTO "authors" ("au_id", "au_lname", "au_fname", "phone", "address", "city", "state", "zip", "contract", "email") VALUES ('100-10-0002', 'Verdi', 'Marco', '555-0102', NULL, 'Teramo', NULL, NULL, 0, NULL);
INSERT INTO "titles" ("title_id", "title", "type", "pub_id", "price", "advance", "royalty", "ytd_sales", "notes", "pubdate") VALUES ('T00001', 'Database systems', 'business', 'P001', '19.50', '0.00', 10, 4, NULL, '2026-01-01');
INSERT INTO "titles" ("title_id", "title", "type", "pub_id", "price", "advance", "royalty", "ytd_sales", "notes", "pubdate") VALUES ('T00002', 'Software design', 'business', 'P002', '25.00', '0.00', 12, 8, NULL, '2026-02-01');
INSERT INTO "titleauthor" ("au_id", "title_id", "au_ord", "royaltyper") VALUES ('100-10-0001', 'T00001', 1, 100);
INSERT INTO "titleauthor" ("au_id", "title_id", "au_ord", "royaltyper") VALUES ('100-10-0002', 'T00002', 1, 100);
INSERT INTO "roysched" ("title_id", "lorange", "hirange", "royalty") VALUES ('T00001', 0, 999, 10);
INSERT INTO "roysched" ("title_id", "lorange", "hirange", "royalty") VALUES ('T00002', 0, 999, 12);
INSERT INTO "stores" ("stor_id", "stor_name", "stor_address", "city", "state", "zip") VALUES ('S001', 'Central Books', NULL, 'Rome', NULL, NULL);
INSERT INTO "stores" ("stor_id", "stor_name", "stor_address", "city", "state", "zip") VALUES ('S002', 'Coastal Books', NULL, 'Teramo', NULL, NULL);
INSERT INTO "salesmaster" ("stor_id", "ord_date", "payterms", "stor_ord_num", "stor_ord_date") VALUES ('S001', '2026-03-01', 'Net 30', 'EXT-1', NULL);
INSERT INTO "salesmaster" ("stor_id", "ord_date", "payterms", "stor_ord_num", "stor_ord_date") VALUES ('S002', '2026-03-02', 'Net 60', 'EXT-2', NULL);
INSERT INTO "salesdetails" ("ord_num", "title_id", "qty", "price") VALUES (1, 'T00001', 2, '19.50');
INSERT INTO "salesdetails" ("ord_num", "title_id", "qty", "price") VALUES (2, 'T00002', 4, '25.00');
INSERT INTO "pub_info" ("pub_id", "logo", "pr_info") VALUES ('P001', NULL, 'North Press profile');
INSERT INTO "discounts" ("discount_id", "discounttype", "stor_id", "lowqty", "highqty", "discount") VALUES ('D001', 'Volume', 'S001', 10, 99, '5.00');
INSERT INTO "jobs" ("job_desc", "min_lvl", "max_lvl") VALUES ('Editor', 10, 100);
INSERT INTO "employee" ("emp_id", "fname", "minit", "lname", "job_id", "job_lvl", "pub_id", "hire_date", "phone", "email") VALUES ('E00000001', 'Laura', NULL, 'Bianchi', 1, 20, 'P001', '2026-01-01', NULL, NULL);
