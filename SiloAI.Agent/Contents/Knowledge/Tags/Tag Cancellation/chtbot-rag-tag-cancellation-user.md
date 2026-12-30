# Tag Cancellation and Serial Number (ابطال تگ و شماره سریال)

## 1. Understanding Tag Cancellation

**ابطال تگ (Tag Cancellation)** is an operation in the Silo system used to remove a registered serial (سریال رجیسترشده) from the normal warehouse operation cycle.

Once a tag has been registered, its warehouse entry history and related transactions are recorded. Therefore, cancellation does not mean that all serial information is permanently deleted (حذف دائمی نمی‌شود). Instead, the serial is removed from the operational cycle, while its issuance and cancellation history is retained for tracking purposes.

**Important:** A canceled serial number (شماره سریال ابطال‌شده) cannot be reused for another product.

## 2. When Is Tag Cancellation Used?

Cancellation (ابطال تگ) is used when a registered tag must no longer remain operational.

For example, the کد کالا (product code) assigned to a serial may have been entered incorrectly, and direct correction may not be available through the application's general functionality. In such cases, the standard procedure is to cancel the incorrect tag and issue and register a new serial for the correct product.

## 3. Cancellation Conditions and Permissions (شرایط و دسترسی ابطال تگ)

The ability to cancel a tag depends on the انبار (warehouse) where the item is currently located.

The permission for this operation is identified by the name `امکان ابطال تگ`.

Having access to the cancellation form alone is not sufficient. The item's current warehouse must also allow this operation.

### Example: Different Permissions Across Warehouses

Suppose an organization has two warehouses:

- **انبار خط تولید** (Production Line Warehouse)
- **انبار محصول** (Finished Goods Warehouse)

The cancellation permission is enabled in the انبار خط تولید (Production Line Warehouse) but disabled in the انبار محصول (Finished Goods Warehouse).

In this situation:

- A tag located in the انبار خط تولید can be canceled, provided the user has the required access.
- A tag located in the انبار محصول cannot be canceled directly.

### Returning to Production Before Cancellation

If a tag is located in the انبار محصول (Finished Goods Warehouse) and needs to be canceled, the item must first be transferred back to the انبار خط تولید (Production Line Warehouse) through an appropriate warehouse transaction using the **برگشت به تولید** operation.

Once the item has been returned to an authorized warehouse, the cancellation operation can be performed.

Therefore, before requesting cancellation, the item's current location and the permissions assigned to that warehouse must be checked.

## 4. Accessing the Cancellation Operation

The registered tag cancellation form (فرم ابطال تگ) is available in all three software environments:

- نسخه وب (Web Application)
- دستگاه هندهلد (Handheld Device)
- نسخه ویندوز (Windows Application)

The user must perform the cancellation through the relevant form and with the required access permissions.

## 5. Tag Cancellation Form (فرم ابطال تگ)

The Tag Cancellation form provides the interface for locating a registered serial number, reviewing its information, and performing the cancellation operation.

### 5.1. Locating and Reviewing a Serial Number

The شماره سریال (serial number) can be located using a دستگاه هندهلد (handheld device) or by entering the serial number manually.

After locating the desired serial number, selecting the **(+)** button displays the information associated with that serial.

The displayed information allows the user to identify and review the serial selected for cancellation.

### 5.2. Performing the Cancellation

The cancellation operation is performed using the red **Cancel Tag (ابطال تگ)** button.

After selecting this button, a confirmation message is displayed. Confirming the operation completes the cancellation of the selected serial number.

### 5.3. Canceling a Pending Operation

The form also provides a yellow **Refresh (رفرش)** button.

When the user decides not to proceed with a pending cancellation, selecting the Refresh button abandons the operation. In this case, the selected tag is not canceled.

---

## 6. Canceled Tag Reports (گزارش تگ‌های ابطال‌شده)

The Web Application provides a **گزارش تگ‌های ابطال‌شده (Canceled Tags Report)** form for viewing and reviewing serial numbers that have undergone the cancellation process.

### 6.1. Report Search Criteria

The report supports three search criteria:

| Search Field | Description |
|---|---|
| بازه تاریخ (Date Range) | Specifies the beginning and ending dates for retrieving tags canceled within a particular period. |
| شماره سریال (Serial Number) | Retrieves the cancellation record associated with a specific serial number, provided that the serial has been canceled. |
| کاربر ابطال‌کننده (Cancellation User) | Retrieves the tags canceled by a specific user. |

One or more of these search fields can be filled in simultaneously.

After entering the desired criteria, selecting the dark blue **Search (جست‌وجو)** button displays the matching report results.

When all search fields are empty, selecting Search displays the complete list of canceled tags without applying any filters.

### 6.2. Report Information

For each canceled serial number, the report displays the following information:

| Column | Description |
|---|---|
| شماره سریال (Serial Number) | The serial number of the canceled tag. |
| کد کالا (Product Code) | The product code associated with the serial. |
| کد فنی (Technical Code) | The technical code associated with the product. |
| نام کالا (Product Name) | The name of the product. |
| مقدار (Quantity) | The quantity assigned to the serial number. |
| کاربر رجیسترکننده (Registration User) | The user who registered the serial. |
| تاریخ رجیستر (Registration Date) | The date and time when the serial was registered. |
| کاربر ابطال‌کننده (Cancellation User) | The user who performed the cancellation. |
| تاریخ ابطال (Cancellation Date) | The date and time when the serial was canceled. |

### 6.3. Refreshing Report Information

The yellow **Refresh (رفرش)** button refreshes the entered search information and the displayed report results.

This allows the search fields to be updated and another report to be retrieved using new criteria.

### 6.4. Excel Export (خروجی اکسل)

The report provides an **خروجی اکسل (Excel Export)** option for downloading the list of canceled tags as an Excel file.

The exported file contains the report information displayed for the canceled serial numbers.

## 7. What Happens After Cancellation?

After a tag is canceled (پس از ابطال تگ):

- The tag is removed from the normal operational cycle.
- The canceled serial number can no longer be used.
- The serial's issuance and cancellation history remains available for tracking.
- The canceled serial number is not assigned to another product.

### Example: Canceled Serial Number

Suppose serial number 1013 is issued and subsequently canceled due to incorrect information.

In this situation:

- Serial 1013 can no longer be used.
- The next serial number will be 1014.
- Serial 1013 will not be assigned to another product again.

This is commonly referred to as **سوختن شماره سریال (serial number burning)**.


## 8. Common Issues and Their Causes (مشکلات رایج ابطال تگ)

| Issue | Explanation |
|---|---|
| The cancellation form is not accessible | The user does not have the required access permission for the فرم ابطال تگ (cancellation form). |
| The form is accessible, but the tag cannot be canceled | The current warehouse does not have the `امکان ابطال تگ` permission enabled. |
| A tag in the انبار محصول (Finished Goods Warehouse) cannot be canceled | Cancellation is disabled for this warehouse. The cancellation operation is available after the item is transferred to a warehouse where cancellation is permitted, such as the انبار خط تولید (Production Line Warehouse). |
| A canceled serial number is not available for reuse | Canceled serial numbers remain permanently excluded from future allocation and cannot be assigned to another product. |
| The history of a canceled tag is required | The serial's issuance and cancellation information is retained in the system and is available through the گزارش تگ‌های ابطال‌شده (Canceled Tags Report) in the نسخه وب (Web Application). |

## 9. Key Information About Tag Cancellation

- ابطال تگ (Tag cancellation) applies to registered tags.
- Cancellation removes a serial from the normal operational cycle while preserving its issuance and cancellation history.
- The `امکان ابطال تگ` permission determines whether cancellation is available in the item's current warehouse.
- When cancellation is not permitted in the current warehouse, the item's transfer to an authorized warehouse (e.g., via برگشت به تولید) is part of the cancellation process.
- A canceled serial number remains permanently excluded from future allocation and is never reused.
- The گزارش تگ‌های ابطال‌شده (Canceled Tags Report) in the Web Application contains information about canceled serial numbers, including their registration and cancellation details.