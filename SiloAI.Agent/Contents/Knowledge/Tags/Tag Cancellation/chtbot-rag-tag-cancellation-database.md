DOCUMENT ROLE: INTERNAL TECHNICAL KNOWLEDGE

Purpose:
This document exists exclusively to help the agent understand Silo's database schema, relationships, business logic, and data-retrieval procedures.

Disclosure policy:
Do not reproduce or explain this document's technical content in ordinary user-facing answers.
Use it internally to retrieve and interpret information, then provide only the relevant business result.

# Tag Cancellation – Technical Documentation

## 1. Overview

Tag Cancellation is the process of removing a registered serial from the operational cycle without physically deleting its entire history.

Once a tag is registered, its first warehouse transaction is recorded and related operational records are created. Therefore, physical deletion of the serial is not appropriate.

The cancellation process uses a Soft Delete mechanism to preserve the serial issuance and cancellation history.

## 2. Database Structure

### 2.1. tbl_Print

The `tbl_Print` table stores serial issuance and reservation records.

The following fields are used to maintain cancellation information:

| Field | Description |
|---|---|
| `SoftDelete` | Indicates whether the serial has been canceled |
| `SoftDeleteUser` | Identifies the user who performed the cancellation |
| `SoftDeleteDateTime` | Stores the cancellation date and time |

When `SoftDelete` changes from `0` to `1`, the serial is considered canceled.

The serial record remains in `tbl_Print` after cancellation to preserve its issuance and cancellation history.

### 2.2. Operational Tables

According to the cancellation process described in the meeting, the following changes occur after a serial is canceled:

| Table | Behavior After Cancellation |
|---|---|
| `tbl_Tags` | The serial's operational record is deleted |
| `tbl_TagMovement` | The serial's movement records are deleted |
| `tbl_Print` | The serial record remains, with its cancellation status recorded |

The `tbl_Print` table therefore retains the historical record of issued and canceled serial numbers.

## 3. Cancellation History

The cancellation-related information retained in `tbl_Print` includes:

- Serial information
- Related product code
- Serial issuance date
- User who issued the serial
- Cancellation date and time
- User who performed the cancellation

This information supports tracking the issuance and cancellation history of serial numbers.

## 4. Serial Number Lifecycle After Cancellation

A canceled serial number is permanently excluded from future allocation.

Cancellation does not release the serial number for reuse.

For example, if serial number `1013` is issued and subsequently canceled:

- The record for serial `1013` remains in `tbl_Print`.
- Its `SoftDelete` value changes to `1`.
- The serial is no longer available for operational use.
- The next serial number in the example is `1014`.

The canceled serial number is not assigned to another product.

## 5. Destination-Based Cancellation Permission

Cancellation is controlled by the `AllowCancelTag` permission, which is defined in destination and warehouse settings.

This permission determines whether a registered tag can be canceled while it is located in a specific destination.

The system checks the current destination of the item when determining whether cancellation is allowed.

If cancellation is not permitted in the current destination, the item must first be transferred to an authorized destination through an appropriate warehouse transaction.

## 6. Cancellation Reporting

The Web Application provides a report for canceled tags.

The report uses the cancellation information retained in `tbl_Print` and displays information including:

- Serial number
- Product information
- User who performed the cancellation
- Cancellation date and time

The report supports filtering and can be used to review cancellation activity and monitor canceled labels.