DOCUMENT ROLE: INTERNAL TECHNICAL KNOWLEDGE

Purpose:
This document exists exclusively to help the agent understand Silo's database schema, relationships, business logic, and data-retrieval procedures.

Disclosure policy:
Do not reproduce or explain this document's technical content in ordinary user-facing answers.
Use it internally to retrieve and interpret information, then provide only the relevant business result.

# Serial Issuance and Pre-Registration Table (tbl_Print)

## 1. Table Overview

The `dbo.tbl_Print` table stores information related to serial number issuance and pre-registration. It contains product information, the quantity assigned to each serial number, packaging details, label printing information, registration status, and the product's initial destination warehouse.

Each serial number is inserted into this table before the registration process. After registration, certain information, such as the tag identifier and the registering user's details, is also updated in this table.

## 2. Record Identifier and Basic Product Information

| Column | Description |
|---|---|
| `Id` | The record identifier, automatically generated as an Identity value. |
| `ProductSerial` | The serial number assigned to the product. |
| `ProductCode` | The product code associated with the serial number. |
| `ProductName` | The product name. In the current structure, it stores the product's name. Using a custom name for label printing has also been considered. |
| `ProductDescription` | The product's description in English. |
| `ProductType` | The product type, derived from the product code information. |

The `ProductName` and `ProductDescription` fields depend on product-level information and, from a structural perspective, could be retrieved directly from the product table. However, they are currently stored in the print table. One of the reasons discussed for storing the product name here is the possibility of applying a custom name for label printing.

## 3. Product Quantity and Packaging Structure

### 3.1. Serial Quantity — ProductCount

`ProductCount` is one of the most important columns in the table. It specifies the quantity assigned to each serial number.

This quantity is determined at the beginning of the serial issuance process and stored in this column. The same concept also exists in the `tbl_Tags` table.

Logically, the `ProductCount` value in the print table and the tag table should be identical, unless operations such as direct quantity editing or transferring part of one serial's quantity to another serial have taken place after tag registration.

**Example:**

Suppose a truck carrying 20 jumbo bags of raw materials arrives at a warehouse. After weighing the vehicle before and after unloading, the net shipment weight is calculated as 19 tons and 800 kilograms.

Dividing the net weight by the number of bags gives a weight of 990 kilograms per bag. This quantity is entered into the system during serial issuance and stored in the `ProductCount` column.

Therefore, `ProductCount` represents the quantity assigned to each serial number. Depending on the product type, this quantity may represent weight, area, length, or another measurement.

### 3.2. Packaging Information

The `ProductCountInPack` and `ProductItemCount` columns are related to the product's packaging structure.

A product definition may include multiple packaging levels. When a tag is attached to a specific packaging level, such as a pallet, these two fields describe the lower packaging levels:

- `ProductCountInPack`: The number of lower-level packaging units contained in the unit to which the tag is attached.
- `ProductItemCount`: The quantity of product contained in each lower-level packaging unit.

**Example:**

Suppose a tile pallet contains 40 cartons, with each carton containing 2 square meters of tiles.

| Column | Value | Description |
|---|---:|---|
| `ProductCount` | 80 | Total quantity of tiles on the pallet, in square meters |
| `ProductCountInPack` | 40 | Number of cartons on the pallet |
| `ProductItemCount` | 2 | Quantity of tiles in each carton, in square meters |

In this example, the total pallet quantity is calculated by multiplying the number of cartons by the quantity in each carton:

`40 × 2 = 80`

## 4. Additional Product Specifications

| Column | Description |
|---|---|
| `ProductUnit` | The product's unit of measurement, retrieved from the product table. |
| `ProductSize` | The product's dimensions or size, retrieved from the product table. |
| `ProductRegCode` | The product's technical code or abbreviated code. This specification is known as `TechnicalCode` in the product table and `RegCode` in the tag table. |
| `ProductWeight` | The product's weight. If a default weight is defined in the product table, that value is retrieved from there; however, the weight associated with the specific serial number is stored in this table. |
| `ProductVolume` | The product's volume. If a default volume is defined in the product table, that value is retrieved from there; however, the volume associated with the specific serial number is stored in this table. |
| `ProductStatus` | The product's status at the product-definition level. |
| `ProjectCode` | Currently has no operational use in the Silo system. |

## 5. Production Information

| Column | Description |
|---|---|
| `ProductProductionShift` | Specifies the production shift associated with the product. |
| `ProductProductionLine` | Specifies the production line associated with the product. |

These two fields store the production shift and production line information, respectively.

## 6. Tag Information

| Column | Description |
|---|---|
| `TagEpc` | The tag identifier associated with the serial number. After registration, this field is also updated in the print table. |
| `TagEpc2` | Related to equivalent-tag processing or products that use dual tags. Information about the second tag is stored in both the tag table and the print table. |

## 7. Printing and Serial Issuance Information

| Column | Description |
|---|---|
| `PrintActionId` | The operation identifier assigned by the system for each batch serial issuance and generation operation. |
| `PrintType` | Currently has no operational use. |
| `PrintActionDateTime` | Specifies the exact date and time when the printing operation was performed. |
| `PrintUser` | Identifies the user who performed the printing operation. |
| `PrintFlag` | Indicates the label printing status. A value of zero means not printed, while a value of one means printed. |

### Difference Between PrintFlag and RegisterFlag

These two fields represent different statuses:

- `PrintFlag`: Indicates whether the physical label has been printed at least once.
- `RegisterFlag`: Indicates whether the serial number has been fully registered in the system.

Printing a label does not necessarily mean that the serial number has been registered. Therefore, `PrintFlag` may be one while `RegisterFlag` remains zero.

If both fields are set to one, it means that the label has been printed at least once and the serial number has also been registered.

## 8. Registration Information

| Column | Description |
|---|---|
| `RegisterActionDateTime` | Currently not used. |
| `RegisterFlag` | Indicates the final registration status of the serial number. A value of zero means not registered, while a value of one means registered. |
| `RegisterType` | Specifies the type of tool or device used to perform the registration, such as a handheld device or kiosk. This field represents the device type using values of zero and one. |
| `RegisterUser` | Identifies the user who performed the registration process. |
| `RegisterDate` | Stores the registration date and time. According to the meeting explanation, its value is stored as a string containing the Persian calendar date and registration time; for example, the date `14041114` followed by six digits representing hours, minutes, and seconds. |

**Note about RegisterType:** The meeting refers to values of zero and one, but does not specify which value corresponds to the kiosk and which corresponds to the handheld device. Therefore, the exact mapping must be verified by examining the stored data or the application code.

## 9. Data Import and Error Information

| Column | Description |
|---|---|
| `InputFileName` | Used when records are imported into the print table through an Excel file or a web service (API). In this case, the name of the source file is stored in this column. |
| `ErrorTime` | Stores information related to the time of an error. |
| `ErrorDesc` | Intended to store the error description. |

## 10. Serial Cancellation Status

| Column | Description |
|---|---|
| `SoftDelete` | Indicates the record's cancellation status. A value of zero means active, while a value of one means canceled. |
| `SoftDeleteUser` | Identifies the user who performed the cancellation. |
| `SoftDeleteDate` | Stores the cancellation date and time. |

When a label or serial number is canceled, `SoftDelete` is set to one, and the cancellation user's information and cancellation time are stored in the corresponding columns.

## 11. Initial Destination Warehouse

### DestinationCode

`DestinationCode` is one of the important columns in the print table. It specifies the product's initial destination warehouse at the time of registration.

This warehouse is determined before the registration process. In other words, the product's initial destination is specified when its information is first inserted into the print table, so that after registration, the product is directly recorded as inventory in that warehouse.

For example, the initial destination may be a production-line warehouse or a raw materials warehouse.

Therefore, `DestinationCode` represents the product's initial destination at registration time and should not necessarily be considered the same as its current location after subsequent warehouse movements.

## 12. Document and Packaging Information

| Column | Description |
|---|---|
| `DocumentId` | The identifier of the production document, warehouse issue document, or commercial file based on which the serial number was issued. |
| `DocumentItemId` | Currently not used. |
| `ProductContractType` | Currently not used. |
| `PackageId` | Currently not used. |
| `Location` | Currently not used. |

## 13. Product Grouping and Classification Information

The following columns store information associated with the product definition. Conceptually, these values can also be retrieved directly from the product table.

| Column | Description |
|---|---|
| `fld_ProductGroup` | The product's group. |
| `fld_ProductSubGroup` | The product's subgroup. |
| `fld_ProductBrand` | The product's brand. |
| `fld_ProductClass` | The product's class or classification. |

## 14. Dynamic Serial Fields

### ProductProperties

The `ProductProperties` column is used to store dynamic fields associated with a serial number.

These fields hold additional and variable information specific to each serial number and are distinct from the fixed specifications defined at the product level.

## 15. Other Columns and Their Usage Status

According to the meeting explanation and the additional information provided, the usage status of the following columns is as follows:

| Column | Status |
|---|---|
| `ProjectCode` | Currently has no operational use. |
| `ProductContractType` | Currently not used. |
| `PackageId` | Currently not used. |
| `Location` | Currently not used. |
| `PrintType` | Currently has no operational use. |
| `RegisterActionDateTime` | Currently not used. |
| `ReRegister` | Currently not used. |
| `PrintQueue` | Currently not used. |
| `DocumentItemId` | Currently not used. |
| `offline_epc` | Currently not used. |
| `offline_reg_status` | Currently not used. |
| `offline_regDate` | Currently not used. |
| `Manufacturer` | Currently not used. |
| `AntiFire` | Currently not used. |
| `JackingLoad` | Not used. |

## 16. Summary of Table Information

The `tbl_Print` table contains the information associated with serial issuance and the period before and after registration. Its data includes several related categories:

- **Serial and product information:** `ProductSerial`, `ProductCode`, `ProductName`, `ProductDescription`, and `ProductType`.
- **Quantity and packaging information:** `ProductCount`, `ProductCountInPack`, and `ProductItemCount`.
- **Product specifications:** `ProductUnit`, `ProductSize`, `ProductRegCode`, `ProductWeight`, and `ProductVolume`.
- **Production information:** `ProductProductionShift` and `ProductProductionLine`.
- **Tag information:** `TagEpc` and `TagEpc2`.
- **Printing information:** `PrintActionId`, `PrintActionDateTime`, `PrintUser`, and `PrintFlag`.
- **Registration information:** `RegisterFlag`, `RegisterType`, `RegisterUser`, and `RegisterDate`.
- **Initial warehouse assignment:** `DestinationCode`.
- **Document information:** `DocumentId`.
- **Product classification:** `fld_ProductGroup`, `fld_ProductSubGroup`, `fld_ProductBrand`, and `fld_ProductClass`.
- **Dynamic serial information:** `ProductProperties`.
- **Cancellation information:** `SoftDelete`, `SoftDeleteUser`, and `SoftDeleteDate`.

The relationship between the main status fields is as follows: `PrintFlag` represents label printing, `RegisterFlag` represents serial registration, and `SoftDelete` represents record cancellation. These fields describe separate aspects of a serial record.

`ProductCount` represents the quantity assigned to a serial number, while `ProductCountInPack` and `ProductItemCount` describe its packaging structure. `DestinationCode` identifies the initial destination warehouse, and `TagEpc` and `TagEpc2` contain the associated tag identifiers.