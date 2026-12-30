# Tag Information Editing and Operational Permissions (ویرایش اطلاعات تگ و دسترسی‌های عملیاتی انبار)

## 1. Understanding the Serial Registration Stages and Their Impact on Editing (مراحل رجیستر سریال و تأثیر آن بر ویرایش)

To determine the correct editing procedure, the current stage of the serial in the process must first be identified.

### 1.1. Serial Issued but Not Yet Registered (سریال صادرشده اما هنوز رجیستر نشده)

After a serial is issued and information such as the کد کالا (product code), خط تولید (production line), شیفت کاری (work shift), سند (document), and فیلدهای پویا (dynamic fields) is entered, the information is initially stored in the preparation and printing stage. At this point, the serial has not yet entered the actual warehouse inventory, and no warehouse transaction has been recorded for it.

At this stage, information can be edited with fewer restrictions:

- **نسخه ویندوز (Windows Application):** The serial can be edited in the same serial issuance and registration section. An edit option is available for the issued serial. Opening the edit panel allows the information to be modified.
- **نسخه وب (Web Application):** In the فرم مدیریت چاپ (print management form), selecting the edit option opens a window displaying the serial information and allowing it to be modified.
- **دستگاه هندهلد (Handheld Device):** Editing a serial that has not yet been registered is not supported on this device (در هندهلد پشتیبانی نمی‌شود).

At this stage, both the کد کالا (product code) and مقدار (quantity) can be modified because the serial has not yet entered the actual warehouse operation cycle.

**Practical Example:** In projects where product codes or input information are long and contain a combination of letters and numbers, data-entry mistakes may occur. The operator can print and inspect the label first and, if an error is found, correct the information before registration (پیش از رجیستر).

### 1.2. Serial Has Been Registered (سریال رجیستر شده است)

Once registration (رجیستر) is completed, the serial information becomes finalized, and the serial enters a specific warehouse (انبار). This means the item has entered the warehouse operation cycle and an inventory transaction has been recorded for it.

At this stage, editing is no longer as unrestricted as it was before registration. It depends on the type of operation and the permissions assigned to the انبار (warehouse) where the item is currently located.

- **نسخه وب (Web Application):** The **فرم ویرایش تگ (Tag Edit form)** is available for modifying information on registered tags.
- **دستگاه هندهلد (Handheld Device):** A form for editing registered tag information is available. The operator can scan the tag or barcode, or enter the serial number to display its information.
- **نسخه ویندوز (Windows Application):** Editing information on registered tags is currently not supported in this application.

In RFID mode, an RFID tag identifier is assigned to the serial. In barcode mode, the serial number itself is registered as the barcode identifier.

### 1.3. Tag Information Editing Form in the Web Application (فرم ویرایش اطلاعات تگ در نسخه وب)

The Tag Information Editing Form described in this section is available in the Silo Web Application. Its search options, editing capabilities, and other features refer specifically to the web-based form.

The فرم ویرایش اطلاعات تگ (Tag Information Editing form) provides the interface for finding a registered serial number, viewing its information, modifying editable fields, printing the updated label, and managing documents associated with the serial.

#### 1.3.1. Finding a Serial Number (یافتن شماره سریال)

The form provides four methods for locating a serial number:

**1. ورود دستی شماره سریال (Manual Serial Number Entry)**

The user can enter the desired serial number manually and select the **Search (جست‌وجو)** button to retrieve its information.

**2. پنجره جستجوی کالا (Product Search Window)**

Selecting the gray button with the list icon (دکمه خاکستری با آیکون لیست) opens the **Product Search (جستجوی کالا)** window. This window provides several search criteria for finding serial numbers.

The available search fields include:

| Search Field | Description |
|---|---|
| از شماره سریال / تا شماره سریال (Serial Number From / To) | Retrieves serial numbers within a specified serial number range. |
| کد کالا (Product Code) | Searches by product code. |
| کد فنی (Technical Code) | Searches by technical code, with support for exact and similar matching. |
| نوع کالا (Product Type) | Filters serials by product type. |
| خط تولید (Production Line) | Filters serials by production line. |
| شیفت (Shift) | Filters serials by production shift. |
| تا تاریخ (To Date) | Specifies the ending date for the search period. |
| گروه (Group) | Filters serials by product group. |
| سایز کالا (Product Size) | Searches by product size. |
| سریال قبلی (Previous Serial) | Searches using the previous serial number. |
| درجه کیفیت (Quality Grade) | Filters serials by quality grade. |
| وضعیت فریز (Freeze Status) | Filters serials by freeze status. |
| برند (Brand) | Filters serials by product brand. |

The **فیلدهای پویا (Dynamic Fields)** option provides access to the serial's dynamic fields as additional search criteria. These fields can also be populated to find the desired serial number.

The matching serial numbers are displayed in a list. Selecting the **Select (انتخاب)** option for a serial retrieves that serial for editing.

**3. دستگاه هندهلد (Handheld Device)**

A serial number can also be located using a دستگاه هندهلد (handheld device).

**4. بارکد (Barcode)**

The بارکد (barcode) is another method available for finding the desired serial number in the form.

#### 1.3.2. Serial Information and Editing Fields (فیلدهای ثابت و فیلدهای پویا)

After locating and selecting a serial number, the form opens the serial information editing page.

The editing page contains two main groups of fields:

**فیلدهای ثابت (Fixed Fields)**

Fixed fields display the serial's existing information and are read-only (فقط خواندنی) in this form. Their values cannot be modified through the Tag Information Editing form.

**فیلدهای پویا (Dynamic Fields)**

Dynamic fields contain variable information associated with the serial number. These fields can be modified through the form.

Dynamic fields whose values are calculated through formulas (فیلدهای فرمول‌دار) are also displayed as part of the dynamic fields, but their values are not editable.

#### 1.3.3. Saving Changes (ذخیره تغییرات)

After modifying the editable dynamic fields, selecting the dark blue **Save (ذخیره)** button updates the serial's information.

The changes are saved for the selected serial number.

#### 1.3.4. Refresh and Return to Serial Search (رفرش و بازگشت به جستجو)

The yellow **Refresh (رفرش)** button returns the user to the serial search page.

This allows another serial number to be located and selected for information editing.

#### 1.3.5. Printing the Updated Serial Label (چاپ لیبل به‌روزرسانی‌شده)

The third button, displayed in dark blue and labeled **Print (چاپ)**, prints the selected serial's label using its updated information.

#### 1.3.6. Document Gallery (گالری مستندات)

The green **Document Gallery (گالری مستندات)** button opens the document gallery window associated with the selected serial number.

The گالری مستندات provides the following capabilities:

- آپلود فایل (Uploading files associated with the serial).
- مشاهده فایل‌ها (Viewing existing files).
- حذف فایل‌ها (Deleting files associated with the serial).

The uploaded documents are associated with the selected serial number.

---

## 2. Warehouse Operational Permissions (دسترسی‌های عملیاتی انبار)

Four types of permissions (چهار نوع دسترسی انبار) are defined for warehouses to control operations on registered tags. The purpose is to ensure that each operation can only be performed in warehouses authorized for that operation.

An important point is that having access to a form does not, by itself, authorize a user to perform the operation on every serial. In addition to checking the user's access to the form, the system also checks the **انبار فعلی کالا (warehouse where the item is currently located)**.

### 2.1. Tag Information Editing Permission (دسترسی ویرایش اطلاعات تگ)

This permission determines whether a tag's information can be modified while the item is located in the current warehouse.

The information covered by this permission includes:

- خط تولید (Production line)
- شیفت کاری (Work shift)
- توضیحات (Descriptions)
- فیلدهای پویا (Dynamic fields)
- Other information recorded for the serial, **excluding quantity and product code (به جز مقدار و کد کالا)**

**How It Works:**

When a registered tag is edited, the system checks the warehouse where the item is currently located. If that warehouse allows information editing and the user has access to the relevant form, the operation can proceed. Otherwise, editing is not permitted.

**Practical Example:**

Suppose an organization has two warehouses:

- انبار خط تولید (Production Line Warehouse)
- انبار محصول (Finished Goods Warehouse)

The system can be configured to allow information editing only in the انبار خط تولید. In this case, the operator can modify the serial information as long as the serial remains in the انبار خط تولید. Once the item is transferred to the انبار محصول, editing through this operation is no longer permitted.

**Editing Procedure on the Handheld Device (مراحل ویرایش روی دستگاه هندهلد):**

1. Open the tag information editing form (فرم ویرایش اطلاعات تگ).
2. Scan the RFID tag or barcode, or enter the serial number.
3. View the serial information.
4. Modify the required information.
5. Save the changes.

When saving, the system checks the permission assigned to the current warehouse. If the warehouse does not allow editing, an error message is displayed.

**دسترسی ویژه در نسخه وب (Special Access in the Web Application):**

In the نسخه وب (Web Application), in addition to the standard mode in which the current warehouse permission is checked, a **دسترسی ویژه (special access level)** is available. A user with this permission can edit tag information without being restricted by the warehouse's information-editing permission.

This special access is not available on the دستگاه هندهلد (Handheld Device). On the handheld, only the permission of the current warehouse is considered.

**Important:** The information editing form is intended only for modifying information such as production line, work shift, descriptions, and dynamic fields. **مقدار کالا (Product quantity) and کد کالا (product code)** are not included in this operation.

### 2.2. Tag Value Editing Permission (دسترسی ویرایش مقدار تگ)

This permission controls whether the **مقدار (quantity)** recorded for an item can be changed. ویرایش مقدار (Value editing) is a separate operation from ویرایش اطلاعات تگ (tag information editing) and is subject to stricter restrictions because it directly affects inventory and warehouse reports.

**Why Is Value Editing Sensitive?**

Suppose a product quantity was recorded as 80 meters during production. Users have subsequently generated production reports based on this quantity. If the serial quantity is later changed to 60 meters without a valid reason, previously generated reports will no longer match the current system data.

For this reason, quantity changes must be controlled and performed only in an authorized location.

#### Case 1: Correcting an Incorrectly Recorded Quantity (اصلاح مقدار اشتباه ثبت‌شده)

The actual product quantity may have been 70 meters, but the operator mistakenly entered 80 meters during registration.

In this situation, the correction is controlled through the dedicated ویرایش مقدار (value-editing permission). The intended rule is that quantity corrections should be performed in the same انبار مبدا یا انبار تولید (source warehouse or production warehouse) where the item was originally created.

As a result, a warehouse operator in the انبار محصول (Finished Goods Warehouse) cannot arbitrarily change the quantity after the item has been delivered.

**Form Availability at the Time of the Meeting:**

- The value-editing form was available on the دستگاه هندهلد (Handheld Device).
- Implementing this form in the نسخه وب (Web Application) was also raised as a requirement.

#### Case 2: Changing the Quantity Due to Consumption or Product Decomposition (تغییر مقدار بر اثر مصرف یا تفکیک کالا)

Sometimes the recorded quantity is correct, but the item is consumed (مصرف) or converted into several other parts or products during an operational process. In such cases, the original serial quantity should not simply be edited, because both the consumption and the remaining inventory must remain traceable.

**Practical Example:**

Suppose a serial represents a pallet of yarn with a quantity of 1,000 kg in the انبار مواد اولیه (Raw Materials Warehouse). The pallet is transferred to the winding section, where 700 kg is consumed.

The process is as follows:

1. The consumed quantity, 700 kg, is determined.
2. The system generates a new serial for the consumed quantity.
3. A سند مصرف (consumption document) is issued for this quantity.
4. The remaining quantity, 300 kg, stays under the original serial.
5. The original serial, now representing the remaining 300 kg, is returned to the انبار مواد اولیه (Raw Materials Warehouse).

This operation is referred to as **انتقال موجودی یک سریال به سریال‌های دیگر (transferring the inventory of one serial to other serials)**.

This capability is available in both the نسخه وب (Web Application) and the دستگاه هندهلد (Handheld Device).

**Important:** Correcting an incorrectly recorded quantity (اصلاح مقدار اشتباه) and transferring the inventory of one serial to other serials (انتقال موجودی یک سریال به سریال‌های دیگر) are two different operations. In the first case, an incorrect quantity is corrected. In the second case, part of the item is consumed or decomposed, and separate records must be created for the consumed and remaining quantities.

### 2.3. Tag Cancellation Permission (دسترسی ابطال تگ)

This permission determines whether a registered tag can be canceled (ابطال تگ) while it is located in the current warehouse.

ابطال تگ (Cancellation) is used when a registered tag must no longer remain operational. For example, its کد کالا (product code) may have been entered incorrectly and cannot be directly corrected.

**Why Is the Tag Not Physically Deleted? (چرا تگ حذف فیزیکی نمی‌شود؟)**

Once a serial has been registered, a warehouse transaction is recorded for it, creating a history of its entry into the warehouse. Physically deleting such a record could cause inconsistencies in warehouse transaction history and related data.

For this reason, cancellation does not mean deleting the entire record. Instead, the canceled serial is removed from the operational cycle, while its cancellation history is retained for tracking purposes.

**How It Works:**

- Cancellation permission depends on the انبار (warehouse) where the item is currently located.
- Having access to the cancellation form is not sufficient; the current warehouse must also allow cancellation.
- If cancellation is disabled for the current warehouse, the item must first be transferred through a warehouse transaction to a warehouse where cancellation is permitted.

**Practical Example:**

Suppose cancellation is enabled in the انبار خط تولید (Production Line Warehouse) but disabled in the انبار محصول (Finished Goods Warehouse) and انبار فروش (Sales Warehouse).

If a tag is located in the انبار محصول and needs to be canceled, the item must first be returned to the انبار خط تولید using the **برگشت به تولید** operation. It can then be canceled in the انبار خط تولید.

**Availability and Access:**

The registered tag cancellation form is available in all three environments:

- نسخه وب (Web Application)
- دستگاه هندهلد (Handheld Device)
- نسخه ویندوز (Windows Application)

**Result of Cancellation:**

- A canceled tag can no longer be used in normal operations.
- The canceled serial number is not assigned to another item again (شماره سریال ابطال‌شده دوباره استفاده نمی‌شود).
- The serial creation and cancellation history is retained for tracking purposes.
- For example, if serial 1013 is canceled, the next serial will be 1014. Serial 1013 will not be reused.

**گزارش تگ‌های ابطال‌شده (Cancellation Report):**

The Web Application provides a report of canceled tags. This report displays information such as the کاربر ابطال‌کننده (user who performed the cancellation) and the تاریخ ابطال (cancellation date), and supports filtering.

This report can be used to review user activity and monitor the number of canceled labels.

### 2.4. Reprint Permission (دسترسی چاپ مجدد)

This permission is intended to control whether a tag label can be reprinted (چاپ مجدد) in different warehouses.

The purpose of this restriction is to ensure that چاپ مجدد (label reprinting), like other tag operations, is controlled and cannot be performed freely in every warehouse.

**Note on Operational Details:** During Meeting 8, the existence of this permission and its general purpose were discussed. However, the steps for using the reprint form, the exact conditions for reprinting, and possible error messages were not explained. Therefore, the implementation details of this operation cannot be determined in this document.

---

## 3. Differences Between Information Editing, Value Editing, and Product Code Changes (تفاوت ویرایش اطلاعات، ویرایش مقدار و تغییر کد کالا)

These three operations must not be confused with one another:

| Operation | What Is Changed? | Rule After Registration |
|---|---|---|
| ویرایش اطلاعات (Information Editing) | خط تولید، شیفت کاری، توضیحات و فیلدهای پویا | Controlled by the information-editing permission of the current warehouse |
| ویرایش مقدار (Value Editing) | مقدار ثبت‌شده کالا (Quantity) | Controlled by a separate permission and stricter restrictions |
| تغییر کد کالا (Product Code Change) | کد کالای اختصاص‌یافته به سریال | Direct editing is not permitted; the standard procedure is to ابطال تگ (cancel the tag) and issue a new serial |

### Rule for Changing the Product Code After Registration (قانون تغییر کد کالا پس از رجیستر)

Once a tag has been registered, its کد کالا (product code) cannot be directly changed through the application's general functionality.

If the product code was entered incorrectly, the standard procedure is:

1. ابطال تگ اشتباه (Cancel the incorrect tag), subject to the warehouse permissions.
2. صدور سریال جدید (Issue a new serial) with the correct product code.
3. تکمیل فرآیند رجیستر (Complete the registration process) for the new serial.

---

## 5. Guide to Diagnosing Common User Issues (راهنمای عیب‌یابی مشکلات رایج کاربران)

| User Issue | Related Cause or Rule | Recommended Investigation and Action |
|---|---|---|
| The user cannot edit a serial before registration on the دستگاه هندهلد | Editing at this stage is not supported on the handheld | Use the نسخه وب (Web Application) or نسخه ویندوز (Windows Application) |
| The registered tag editing form does not open | The user may not have access to the form | Check the user's access to the فرم ویرایش تگ |
| The user has access to the editing form but cannot modify a specific tag | The current warehouse may not allow ویرایش اطلاعات (information editing) | Check the item's current warehouse and its information-editing permission |
| Editing works in the نسخه وب but is not permitted on the دستگاه هندهلد | دسترسی ویژه (Special access) that bypasses the warehouse restriction is available only in the Web Application | Check the current warehouse permission; the handheld uses only this permission |
| The user wants to change the quantity in the information editing form | ویرایش مقدار (Value editing) is a separate operation from ویرایش اطلاعات | Use the ویرایش مقدار (value-editing) capability |
| The item's quantity was recorded incorrectly | اصلاح مقدار (Quantity correction) requires a separate permission | Check the value-editing permission in the انبار مبدا (source warehouse) |
| The item has been consumed or converted into several parts | A simple quantity change does not preserve the consumption and remaining inventory history | Use the operation for انتقال موجودی یک سریال به سریال‌های دیگر |
| The product code of a registered tag is incorrect | Direct تغییر کد کالا (product code editing) is not permitted through the application's general functionality | ابطال تگ (Cancel the tag) and issue a new serial with the correct product code |
| The tag cannot be canceled | The current warehouse may not have دسترسی ابطال تگ | If necessary, return the item to an authorized warehouse through an appropriate transaction (e.g., برگشت به تولید), then cancel it |
| The user wants to reuse a canceled serial number | A شماره سریال ابطال‌شده cannot be assigned again | Issue a new serial |
| The user wants to reprint (چاپ مجدد) a label but cannot do so | چاپ مجدد is controlled by the permission assigned to the warehouse | Check the warehouse's دسترسی چاپ مجدد (reprint permission) |

## 6. Key Points for Understanding the Operations (نکات کلیدی عملیات)

- The current stage of a serial determines which types of editing are available.
- Before registration (پیش از رجیستر), serial information can be modified with fewer restrictions.
- After registration (پس از رجیستر), operations depend on both user access and the دسترسی‌های انبار فعلی (permissions of the current warehouse).
- ویرایش اطلاعات (Information editing), ویرایش مقدار (value editing), and تغییر کد کالا (product code changes) are three independent operations.
- اصلاح مقدار اشتباه (Correcting an incorrect quantity) is not the same as مصرف یا تفکیک کالا (consuming or decomposing an item).
- Consumption or decomposition must be handled through the operation for **انتقال موجودی یک سریال به سریال‌های دیگر**.
- Directly changing the کد کالا of a registered tag is not available to regular users.
- ابطال تگ (Tag cancellation) does not mean deleting its entire history, and a canceled serial number is never reused.
- دسترسی چاپ مجدد (Reprint permission) is also one of the permissions defined to control warehouse operations.