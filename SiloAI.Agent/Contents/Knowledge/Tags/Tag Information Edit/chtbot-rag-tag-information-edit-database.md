DOCUMENT ROLE: INTERNAL TECHNICAL KNOWLEDGE

Purpose:
This document exists exclusively to help the agent understand Silo's database schema, relationships, business logic, and data-retrieval procedures.

Disclosure policy:
Do not reproduce or explain this document's technical content in ordinary user-facing answers.
Use it internally to retrieve and interpret information, then provide only the relevant business result.


# Tag Information Editing - Technical Documentation

## 1. Database Structure

The tag information editing process involves two main tables:

### 1.1. tbl_Print

This table stores the initial serial information after serial generation.

After selecting a product, generating a serial number, specifying the production line and shift, entering document information, and completing dynamic fields, the information is initially stored in this table.

At this stage:

- The serial number is reserved.
- It has not yet been added to warehouse inventory.
- It has no warehouse transaction history.
- The registered information, including the product code and quantity, can be edited.

### 1.2. tbl_Tags

This table stores serial information after registration.

When information is transferred from `tbl_Print` to `tbl_Tags`, the serial enters the warehouse management process and is assigned to a specific destination.

At this stage, the serial has warehouse transaction history, and editing its information is subject to destination permissions.

## 2. Registration Data Lifecycle

From a data structure perspective, the serial registration lifecycle consists of two stages:

| Stage | Table | Data Status |
|---|---|---|
| Before registration | `tbl_Print` | Initial and reserved serial information |
| After registration | `tbl_Tags` | Registered serial information included in warehouse inventory |

The transfer of information from `tbl_Print` to `tbl_Tags` marks the transition of a serial from the reserved state to the registered state.

## 3. Destination and Permission Fields

The destination configuration structure includes four fields related to tag operations:

| Field | Description |
|---|---|
| `AllowCancelTag` | Permission to cancel a tag |
| `AllowEditInformation` | Permission to edit tag information |
| `AllowEditTagValue` | Permission to edit tag value |
| `AllowRePrintTag` | Permission to reprint a tag |

These fields determine whether the corresponding operation is permitted for each destination.

### 3.1. AllowEditInformation

This field specifies whether editing tag information is permitted at a particular destination.

When editing a registered serial, the system identifies its current destination through the `DestinationID` field and checks the value of `AllowEditInformation` configured for that destination.

Possible values:

- `True`: Information editing is permitted at the destination.
- `False`: Information editing is not permitted at the destination.

### 3.2. DestinationId

The `DestinationId` field identifies the serial's current destination.

This identifier is used when checking editing permissions because permissions are evaluated based on the destination where the serial is currently located.

### 3.3. Permission Override

The web application provides a special permission level that bypasses destination-based restrictions.

This capability operates alongside the standard `AllowEditInformation` permission and allows tag information to be edited regardless of the destination's permission setting.

This override capability is not available in the handheld application.

## 4. Editable Information Fields

The information that can be edited through the tag information editing process includes:

- Production line
- Work shift
- Description
- Dynamic fields
- Other serial-related information

The `TagEdit` form is designed specifically for editing these fields.

Product quantity (`Value`) is not included in this category and is managed through a separate process controlled by the `AllowEditTagValue` permission.

## 5. ProductCode Modification

The product code (`ProductCode`) can be edited before registration.

After a serial has been registered, this field cannot be directly modified through the application's general-purpose functionality.

The standard procedure for correcting an incorrect product code after registration is to cancel the serial and generate a new one with the correct product code.

In exceptional cases, the technical team can apply changes directly to the database using its dedicated tools.

## 6. Future Data Consistency Design

Currently, edits to registered tag information are applied directly.

As part of the planned future enhancement to the editing module, the following process has been proposed to maintain consistency between tag information and warehouse transactions:

1. Issue the item from the warehouse with its original information.
2. Register the item back into the same warehouse with its updated information.

This approach was discussed as a future enhancement during the meeting and does not represent the system's current behavior.