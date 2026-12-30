DOCUMENT ROLE: INTERNAL TECHNICAL KNOWLEDGE

Purpose:
This document exists exclusively to help the agent understand Silo's database schema, relationships, business logic, and data-retrieval procedures.

Disclosure policy:
Do not reproduce or explain this document's technical content in ordinary user-facing answers.
Use it internally to retrieve and interpret information, then provide only the relevant business result.

# Inventory Counting — Technical Reference

## 1. Overview

This document describes the database structures associated with the Inventory Counting functionality in Silo.

The technical reference is based on the supplied SQL Server table definitions and the database-related explanations provided in the Inventory Counting session.

The four tables covered in this document are:

- `dbo.tbl_InventoryHeader`
- `dbo.tbl_InventoryTags`
- `dbo.tbl_CustomerAccountingData`
- `dbo.tbl_Tags`

The descriptions distinguish between information confirmed by the supplied table definitions and business behavior explained during the session.

## 2. Inventory Operation Header — `dbo.tbl_InventoryHeader`

### 2.1. Table Purpose

`dbo.tbl_InventoryHeader` stores the header information associated with an inventory counting operation.

The operation code is generated from the identity value of `fld_InventoryHeaderId`.

The table also stores the operation date, time, creating user, description, status, associated warehouse codes, and inventory-related counters.

### 2.2. Table Structure

| Column | Data Type | Description |
|---|---|---|
| `fld_InventoryHeaderId` | `int IDENTITY(1,1) NOT NULL` | Automatically generated inventory operation header identifier. It is used as the inventory operation code. |
| `fld_InventoryDate` | `nvarchar(10) NULL` | Date associated with the operation code creation request. |
| `fld_InventoryTime` | `nvarchar(5) NULL` | Time associated with the operation code creation request. |
| `fld_InventoryUserId` | `nvarchar(128) NULL` | User identifier associated with the operation code creation. |
| `fld_InventoryDescription` | `nvarchar(500) NULL` | Description of the inventory operation and its scope. |
| `fld_InventoryStatus` | `tinyint NULL` | Inventory operation status. Exact status values are not established by the supplied material. |
| `fld_InventoryAlExistTgCunt` | `int NULL` | Inventory-related counter. Its exact business meaning is not established by the supplied material. |
| `fld_InventoryCntCunt` | `int NULL` | Inventory-related counter. Its exact business meaning is not established by the supplied material. |
| `fld_InventoryErrCunt` | `int NULL` | Inventory-related counter. Its exact business meaning is not established by the supplied material. |
| `fld_InventoryZoneCunt` | `int NULL` | Inventory-related counter. Its exact business meaning is not established by the supplied material. |
| `fld_InventoryStoreCodes` | `nvarchar(128) NULL` | Warehouse codes associated with the inventory operation. Multiple codes can be stored as comma-separated values. |

### 2.3. Operation Code

`fld_InventoryHeaderId` is an identity column and provides the automatically generated identifier used as the inventory operation code.

The session explains that an inventory operation cannot be executed without first creating its header and obtaining an operation code.

### 2.4. Operation Description

`fld_InventoryDescription` stores the description entered when the operation code is created.

The description can identify the intended scope of the operation, such as a particular warehouse area, product group, or product category.

### 2.5. Warehouse Codes

`fld_InventoryStoreCodes` stores the warehouse codes associated with the operation.

According to the session, multiple warehouse codes can be stored in this column as comma-separated values.

For example, the column can contain multiple warehouse codes associated with the same inventory operation.

## 3. Inventory Scan Records — `dbo.tbl_InventoryTags`

### 3.1. Table Purpose

`dbo.tbl_InventoryTags` stores information associated with tags read during inventory counting.

According to the session, the table records tags read by the handheld device regardless of whether they are registered or whether they represent an inventory discrepancy.

The table contains tag identification information, inventory operation association, warehouse information, user and device information, product information, and supplementary inventory data.

### 3.2. Table Structure

| Column | Data Type | Description |
|---|---|---|
| `fld_InventoryId` | `int IDENTITY(1,1) NOT NULL` | Automatically generated inventory record identifier. |
| `fld_InventoryTagStatus` | `int NULL` | Inventory tag status. Exact values are not specified in the supplied material. |
| `fld_InventoryTagEPC` | `nvarchar(50) NULL` | Tag EPC identifier recorded for the inventory record. |
| `fld_InventoryDate` | `nvarchar(50) NULL` | Inventory date. The session describes this as a Persian date. |
| `fld_InventoryDateTime` | `datetime NULL` | Gregorian date-time associated with the inventory record. Its exact event meaning (synchronization time vs. physical scan time) requires confirmation. |
| `fld_InventoryStoreCode` | `nvarchar(50) NULL` | Warehouse code in which the tag was read. |
| `fld_InventoryUser` | `nvarchar(250) NULL` | User information associated with the inventory record. |
| `fld_InventoryDeviceIp` | `nvarchar(50) NULL` | IP address of the device associated with the record. |
| `fld_InventoryDeviceId` | `nvarchar(50) NULL` | Device code, which corresponds to the station code in the system. |
| `fld_InventoryProductSerial` | `nvarchar(50) NULL` | Product serial associated with the inventory record. |
| `fld_InventoryProductCode` | `nvarchar(50) NULL` | Product code associated with the inventory record. |
| `fld_InventoryProductType` | `nvarchar(250) NULL` | Product type associated with the inventory record. |
| `fld_InventoryProductParentId` | `int NULL` | Product parent identifier. |
| `fld_InventoryProjectCode` | `nvarchar(50) NULL` | Project code associated with the inventory record. |
| `fld_InventoryProductCount` | `decimal(18,2) NULL` | Product quantity associated with the inventory record. |
| `fld_InventoryProductName` | `nvarchar(max) NULL` | Product name associated with the inventory record. |
| `fld_InventoryProductNewSerial` | `nvarchar(50) NULL` | New product serial associated with the inventory record. |
| `fld_InventoryHeaderId` | `int NULL` | Inventory operation header identifier associated with the record. |
| `fld_InventoryProductDesc` | `nvarchar(500) NULL` | Additional description recorded for the inventory item. |
| `fld_InventoryIdentifyType` | `int NULL` | Inventory identification type. Exact values are not specified in the supplied material. |
| `fld_InventoryPlace` | `nvarchar(50) NULL` | Warehouse placement associated with the inventory item. |

### 3.3. Inventory Operation Association

`fld_InventoryHeaderId` associates an inventory record with its inventory operation header.

The corresponding header identifier is stored in:

`dbo.tbl_InventoryHeader.fld_InventoryHeaderId`

The session identifies the operation header identifier as the association used to group scanned inventory records under an inventory operation.

### 3.4. Scanned Tag Identification

`fld_InventoryTagEPC` stores the EPC identifier of the scanned tag.

The session explains that scanned tags are recorded regardless of their registration status. The tag-to-serial association is described as being obtained through a later association with registered tag information.

The supplied schema also contains `fld_InventoryProductSerial`. The exact point at which this column is populated is not established by the supplied materials.

### 3.5. Date and Time Information

The table contains two date-related columns:

- `fld_InventoryDate`
- `fld_InventoryDateTime`

The session describes fld_InventoryDate as the Persian (Shamsi) date and fld_InventoryDateTime as the Gregorian date-time.

The speaker indicated that `fld_InventoryDateTime` might represent the synchronization time rather than the actual physical tag-reading time. This was not confirmed and was identified during the session as a point requiring further investigation.

Therefore, the exact event represented by `fld_InventoryDateTime` remains unverified.

### 3.6. Warehouse, User, and Device Information

The table stores warehouse information through:

- `fld_InventoryStoreCode`

User information is stored through:

- `fld_InventoryUser`

Device information is stored through:

- `fld_InventoryDeviceIp`
- `fld_InventoryDeviceId`

The session describes the device identifier as the station/device code associated with the handheld used to read the tag.

### 3.7. Product Information

The table contains the following product-related columns:

- `fld_InventoryProductSerial`
- `fld_InventoryProductCode`
- `fld_InventoryProductType`
- `fld_InventoryProductParentId`
- `fld_InventoryProjectCode`
- `fld_InventoryProductCount`
- `fld_InventoryProductName`
- `fld_InventoryProductNewSerial`

These columns provide product and serial-related information associated with inventory records.

### 3.8. Additional Inventory Information

The table contains two columns associated with supplementary information:

- `fld_InventoryPlace`
- `fld_InventoryProductDesc`

The session explains that `fld_InventoryPlace` is used for warehouse placement information that can be modified during inventory counting.

`fld_InventoryProductDesc` stores an additional description entered for the inventory record.

## 4. Accounting Inventory and Physical Count — `dbo.tbl_CustomerAccountingData`

### 4.1. Table Purpose

`dbo.tbl_CustomerAccountingData` stores accounting inventory and physical count quantities associated with inventory operations.

According to the session, the logical identification of a record is based on the inventory operation and product code.

The accounting quantity and physical count quantity are stored in separate columns within the same logical record.

### 4.2. Table Structure

| Column | Data Type | Description |
|---|---|---|
| `fld_CADId` | `int IDENTITY(1,1) NOT NULL` | Automatically generated record identifier. |
| `fld_CADOpCode` | `int NULL` | Inventory operation code. |
| `fld_CADDateTime` | `datetime NULL` | Date-time associated with the accounting data record. |
| `fld_CADUser` | `nvarchar(128) NULL` | User associated with the record. |
| `fld_NDFLName` | `nvarchar(256) NULL` | File name or source name associated with the imported data, according to the session explanation. |
| `fld_CADProductCode` | `nvarchar(128) NULL` | Product code. |
| `fld_CADProductCount` | `decimal(18,0) NULL` | Accounting inventory quantity. |
| `fld_CADInventoryHeaderId` | `int NULL` | Inventory header identifier associated with the record. |
| `fld_CADRealityCount` | `decimal(18,2) NULL` | Physical count quantity. |

### 4.3. Operation and Product Identification

The session describes the logical identification of accounting and physical count data using:

- `fld_CADOpCode`
- `fld_CADProductCode`

These columns identify the inventory operation and the product associated with the quantities.

The session describes one logical record per operation code and product code.

However, the supplied DDL does not define a primary key or unique constraint on this column combination. The described behavior is therefore application-level behavior, not a database uniqueness constraint confirmed by the supplied table definition.

### 4.4. Accounting Inventory Quantity

`fld_CADProductCount` stores the accounting inventory quantity associated with a product and inventory operation.

This value can be obtained by importing an accounting Excel file.

### 4.5. Physical Count Quantity

`fld_CADRealityCount` stores the physical count quantity associated with a product and inventory operation.

This value can be obtained by importing a physical count Excel file.

The session explains that the accounting inventory and physical count values are stored in separate columns within the same logical record.

### 4.6. Source File Information

`fld_NDFLName` stores the file name or source name associated with the imported information, according to the session explanation.

The speaker describes this information as identifying the file or path through which the data was provided.

The exact format stored in this column is not further specified.

### 4.7. Import and Update Behavior

The session describes the following application behavior:

- When physical count information is imported first, a logical record is created for the operation and product, and `fld_CADRealityCount` is populated.
- When accounting inventory information for the same operation and product is subsequently imported, the application updates the corresponding logical record and populates `fld_CADProductCount`.
- The reverse import order is also supported by the described behavior.

The intended result is one logical record containing both accounting inventory and physical count quantities for each product in an inventory operation.

## 5. Registered Tag Information — `dbo.tbl_Tags`

### 5.1. Table Purpose

`dbo.tbl_Tags` stores registered tag and product information.

It contains the tag EPC, product serial, product code, project code, product quantity, product attributes, registration information, and other tag-related properties.

This table is relevant to inventory counting because the session describes associating scanned tag identifiers with registered tag and serial information.

### 5.2. Primary Key

The supplied DDL defines a composite primary key named `PK_tbl_Tags_1`, consisting of:

- `ProductSerial`
- `TagEpc`

The primary key is not defined on `Id` alone.

### 5.3. Table Structure

| Column | Data Type | Description |
|---|---|---|
| `Id` | `int IDENTITY(1,1) NOT NULL` | Identity column. It is not part of the supplied primary key. |
| `ProductSerial` | `nvarchar(50) NOT NULL` | Product serial number. |
| `ProductCode` | `nvarchar(50) NULL` | Product code. |
| `TagEpc` | `nvarchar(50) NOT NULL` | Tag EPC identifier. |
| `ProjectCode` | `nvarchar(50) NULL` | Project code. |
| `ProductCount` | `decimal(18,2) NULL` | Product quantity. |
| `ProductName` | `nvarchar(max) NULL` | Product name. |
| `ProductType` | `nvarchar(256) NULL` | Product type. |
| `ProductStatus` | `nvarchar(256) NULL` | Product status. |
| `TagStatus` | `nvarchar(50) NULL` | Tag status. |
| `TagRegisterShamsiUnixDate` | `nvarchar(50) NULL` | Tag registration date information. |
| `TagRegisterUser` | `nvarchar(50) NULL` | User associated with tag registration. |
| `TagTreeParentId` | `int NULL` | Tag tree parent identifier. |
| `TagTreeSecondParentId` | `int NULL` | Second tag tree parent identifier. |
| `TagTreeParentsId` | `nvarchar(max) NULL` | Tag tree parent identifiers. |
| `NewProductSerial` | `nvarchar(50) NULL` | New product serial. |
| `ProductProperties` | `nvarchar(max) NULL` | Product properties. |
| `Lock` | `bit NULL` | Lock flag. |
| `Username` | `nvarchar(50) NULL` | Username associated with the tag record. |
| `DeviceId` | `nvarchar(50) NULL` | Device identifier. |
| `DeviceIp` | `nvarchar(50) NULL` | Device IP address. |
| `Freeze` | `bit NULL` | Freeze flag. |
| `Deactivate` | `bit NULL` | Deactivation flag. |
| `TagInActionId` | `int NULL` | First tag inbound action identifier. |
| `TagInDestinationId` | `nvarchar(50) NULL` | First tag inbound destination identifier. |
| `TagInActionId2` | `int NULL` | Second tag inbound action identifier. |
| `TagInDestinationId2` | `nvarchar(50) NULL` | Second tag inbound destination identifier. |
| `fld_ProductPropertyAId` | `nvarchar(50) NULL` | Product property A identifier. |
| `fld_ProductPropertyBId` | `nvarchar(50) NULL` | Product property B identifier. |
| `fld_ProductPropertyCId` | `nvarchar(50) NULL` | Product property C identifier. |
| `RegCode` | `nvarchar(50) NULL` | Registration code. |
| `fld_LastModifierUser` | `nvarchar(128) NULL` | User who last modified the record. |
| `ContractStatus` | `nvarchar(50) NULL` | Contract status. |
| `TagZone` | `nvarchar(50) NULL` | Tag zone. |
| `TagRegisterDateTime` | `datetime NULL` | Tag registration date-time. |
| `ReProduct` | `bit NULL` | Re-product flag. |
| `fld_LastInspectResult` | `nvarchar(max) NULL` | Last inspection result. |
| `fld_ProductGroup` | `nvarchar(128) NULL` | Product group. |
| `fld_ProductBrand` | `nvarchar(128) NULL` | Product brand. |
| `fld_InspectActionId` | `int NULL` | Inspection action identifier. |
| `fld_ProductSubGroup` | `nvarchar(128) NULL` | Product subgroup. |
| `fld_ProductClass` | `nvarchar(128) NULL` | Product class. |
| `Temp` | `nvarchar(128) NULL` | Additional temporary value. |
| `TagTreeParentsEpc` | `nvarchar(128) NULL` | Tag tree parent EPC information. |
| `TagTreeParentSerial` | `nvarchar(50) NULL` | Tag tree parent serial. |
| `TagEpc2` | `nvarchar(50) NULL` | Secondary tag EPC value. |
| `ProductVolume` | `decimal(18,2) NULL` | Product volume. |
| `ProductWeight` | `decimal(18,2) NULL` | Product weight. |

### 5.4. Default Constraints

The supplied DDL defines the following default constraints:

| Column | Constraint | Default Value |
|---|---|---|
| `TagStatus` | `DF_tbl_Tags_TagStatus` | `0` |
| `Lock` | `DF_tbl_Tags_Lock` | `0` |
| `ContractStatus` | `DF_tbl_Tags_ContractStatus` | `0` |
| `TagZone` | `DF_tbl_Tags_TagZone` | `0` |
| `TagRegisterDateTime` | `DF_tbl_Tags_TagRegisterDateTime` | `GETDATE()` |
| `ReProduct` | `DF_tbl_Tags_ReProduct` | `0` |
| `fld_LastInspectResult` | `DF_tbl_Tags_fld_LastInspectResult` | `N'[]'` |
| `fld_InspectActionId` | `DF_tbl_Tags_fld_InspectActionId` | `0` |

## 6. Database Relationships Relevant to Inventory Counting

### 6.1. Inventory Header and Inventory Scan Records

The inventory operation header is identified by:

`dbo.tbl_InventoryHeader.fld_InventoryHeaderId`

Inventory scan records contain the corresponding operation identifier in:

`dbo.tbl_InventoryTags.fld_InventoryHeaderId`

This association groups inventory records under an inventory operation.

The supplied DDL does not explicitly declare a foreign key constraint between these columns.

### 6.2. Scanned Tag and Registered Tag

The session describes associating scanned tag identifiers with registered tag information through the tag identifier.

The corresponding columns are:

- `dbo.tbl_InventoryTags.fld_InventoryTagEPC`
- `dbo.tbl_Tags.TagEpc`

Matching EPC values provide the tag-based association described in the session.

The registered tag table also contains `ProductSerial`, which identifies the product serial associated with the registered tag.

The session explains that a tag may be scanned before it is registered. Because the scanned EPC is retained, its registered tag and serial information can become available through a later association when the tag is registered.

However, `dbo.tbl_InventoryTags` also contains `fld_InventoryProductSerial`. The exact population timing and processing mechanism for this column are not established by the supplied materials.

### 6.3. Accounting Data and Inventory Operation

`dbo.tbl_CustomerAccountingData` contains the following operation-related columns:

- `fld_CADOpCode`
- `fld_CADInventoryHeaderId`

The session identifies `fld_CADOpCode` as the operation code used when associating accounting and physical count information with an inventory operation.

The table also contains `fld_CADInventoryHeaderId`.

The supplied DDL does not define a foreign key constraint for this column or establish whether it is populated in every record.

### 6.4. Accounting Data and Product

The session describes the logical association of accounting and physical count information using:

- `dbo.tbl_CustomerAccountingData.fld_CADOpCode`
- `dbo.tbl_CustomerAccountingData.fld_CADProductCode`

The combination identifies the inventory operation and product for which accounting inventory and physical count quantities are stored.

The supplied DDL does not enforce uniqueness on this combination.

## 7. Inventory Discrepancy Data Sources

The discrepancy reporting process described in the session compares scanned inventory information with three references:

1. **Scanned tags:** Tags recorded during the handheld inventory counting operation.
2. **RFID System Inventory:** Expected inventory based on registered inbound and outbound documents.
3. **Accounting Inventory and Physical Count:** Product quantities associated with the inventory operation.

The supplied table structures cover the inventory operation header, scanned inventory records, registered tags, and accounting/physical count records.

The exact SQL queries, movement-table joins, calculation expressions, and database update process used to calculate or resolve discrepancies are not included in the supplied materials.

## 8. Technical Notes and Unconfirmed Details

### 8.1. `fld_InventoryDateTime`

The session suggests that this column may represent synchronization time rather than the actual physical tag-reading time.

This was not confirmed. The exact event represented by the column requires further verification.

### 8.2. `fld_InventoryProductSerial`

The session describes the scanned EPC-to-serial association as being obtained through a later association with registered tag information.

However, the supplied `dbo.tbl_InventoryTags` structure includes `fld_InventoryProductSerial`.

The exact point at which this column is populated is not established.

### 8.3. Inventory Counter Columns

The exact business meanings of the following columns were not explained in the session:

- `fld_InventoryAlExistTgCunt`
- `fld_InventoryCntCunt`
- `fld_InventoryErrCunt`
- `fld_InventoryZoneCunt`

Their names and data types are confirmed by the supplied DDL, but their exact business definitions remain unspecified.

### 8.4. Status and Identification Values

The supplied structures contain status and identification columns, including:

- `dbo.tbl_InventoryHeader.fld_InventoryStatus`
- `dbo.tbl_InventoryTags.fld_InventoryTagStatus`
- `dbo.tbl_InventoryTags.fld_InventoryIdentifyType`

The exact business values and their meanings are not specified in the supplied materials.

### 8.5. Database Constraints

The supplied DDL does not define foreign key constraints for the described relationships.

It also does not define a unique constraint on:

- `dbo.tbl_CustomerAccountingData.fld_CADOpCode`
- `dbo.tbl_CustomerAccountingData.fld_CADProductCode`

The one-record-per-operation-and-product behavior described in the session is therefore documented as application behavior rather than as a constraint confirmed by the supplied DDL.

### 8.6. Discrepancy Calculation and Resolution

The session explains the business meaning of extra and missing serials and describes the report's history and discrepancy resolution capabilities.

However, the exact SQL implementation, calculation expressions, database updates, and detailed resolution workflow are not specified in the supplied materials.
