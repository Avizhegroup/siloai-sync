# Tag Value Editing and Serial Stock Transfer (ویرایش مقدار تگ و انتقال موجودی سریال)

## 1. Overview (نمای کلی)

In the Silo system, **ویرایش مقدار تگ (Value Editing)** is a separate operation from ویرایش اطلاعات تگ (tag information editing).

ویرایش مقدار (Value editing) is highly sensitive because it directly affects موجودی انبار (inventory), گزارش‌های تولید (production reports), and آمار انبار (warehouse statistics).

There are two types of operations in this area:

1. اصلاح مقدار اشتباه ثبت‌شده (Correcting an incorrectly recorded quantity).
2. انتقال موجودی یک سریال به سریال‌های دیگر بر اثر مصرف یا تفکیک کالا (Transferring the inventory of one serial to other serials as a result of product consumption or decomposition).

These two operations differ in both their concepts and how they are recorded in the system.

## 2. Value Editing (ویرایش مقدار تگ)

**ویرایش مقدار تگ (Value Editing)** is used to correct the مقدار (quantity) recorded for a سریال (serial).

This operation is controlled by the `امکان ویرایش مقدار تگ` permission, which is defined in the settings of مقصدها و انبارها (destinations and warehouses).

### 2.1. Importance of Value Editing (اهمیت ویرایش مقدار)

Changing an item's مقدار (quantity) can affect production and inventory report results.

For example, suppose an item's quantity is recorded as 80 meters, and the گزارش تولید (production report) is prepared based on this value.

If the quantity is changed to 60 meters without an operational record supporting the change, the current system data will no longer match previous reports.

For this reason, ویرایش مقدار (value editing) is more sensitive than editing information such as خط تولید (production line), شیفت کاری (work shift), and توضیحات (descriptions).

### 2.2. AllowEditValue (دسترسی ویرایش مقدار تگ)

The `امکان ویرایش مقدار تگ` (`AllowEditValue`) permission controls whether the quantity can be changed in different destinations.

This permission is generally enabled in the **انبار مبدا (source warehouse)** where the item is created.

For example, if an item is created in the **انبار تولید (Production Warehouse)** and then transferred to the **انبار محصول (Finished Goods Warehouse)**, quantity corrections are intended to be performed in the انبار تولید. This prevents the item's quantity from being changed without an operational justification after it has been delivered to subsequent warehouses.

### 2.3. Example: Correction of an Incorrect Value (مثال اصلاح مقدار اشتباه)

Suppose the actual quantity of an item is 70 meters, but the operator enters 80 meters when registering the serial.

In this situation, the recorded quantity must be corrected to reflect the actual quantity.

This is an example of **ویرایش مقدار (Value Editing)** because the purpose is to correct an initial data-entry error (اصلاح خطای ثبت اولیه), not to record consumption or split inventory.

### 2.4. Implementation Status (وضعیت پیاده‌سازی)

- The **دستگاه هندهلد (Handheld Device)** had a dedicated value-editing form (فرم اختصاصی ویرایش مقدار).

## 3. Serial Stock Transfer (انتقال موجودی سریال)

### 3.1. Concept (مفهوم انتقال موجودی سریال)

**انتقال موجودی سریال (Serial Stock Transfer)** is used when an item is divided into smaller portions (تفکیک به بخش‌های کوچک‌تر) or part of its quantity is consumed (مصرف) during a production or consumption process.

In this situation, simply changing the original serial's quantity does not accurately represent what actually happened in the warehouse process.

Therefore, the consumed or transferred quantity (مقدار مصرف‌شده یا منتقل‌شده) is recorded under a **سریال جدید (new serial)**, while the remaining quantity (مقدار باقیمانده) is retained under the **سریال اصلی (original serial)**.

### 3.2. Example: Yarn Consumption (مثال مصرف نخ)

For example, at a company, a pallet of yarn with a quantity of 1,000 kg enters the winding process.

During the operation:

- 700 kg of yarn is consumed.
- The remaining 300 kg is returned to the **انبار مواد اولیه (Raw Materials Warehouse)**.

The recording process in Silo is as follows:

**مقدار مصرف‌شده — سریال جدید (Consumed Quantity — New Serial):**

- Generate a new serial number (شماره سریال جدید) for the 700 kg quantity.
- Issue a **سند مصرف (consumption document)** for this quantity.

**سریال اصلی (Original Serial):**

- Update its remaining quantity (مقدار باقیمانده) to 300 kg.
- Return the remaining inventory to the انبار مواد اولیه (Raw Materials Warehouse).

As a result, the consumed quantity and the remaining quantity can be distinguished in the system records.

### 3.3. Example: Product Decomposition (مثال تفکیک یا تبدیل کالا)

Another example is converting a large pallet of yarn into several smaller bobbins during the production process.

In such cases, the inventory of the original serial is transferred to new serials so that each portion of the inventory has its own independent identifier.

In Silo, this operation is referred to as **انتقال موجودی سریال (Serial Stock Transfer)**.

### 3.4. Difference Between Value Edit and Serial Stock Transfer (تفاوت ویرایش مقدار و انتقال موجودی سریال)

| Aspect | ویرایش مقدار (Value Edit) | انتقال موجودی سریال (Serial Stock Transfer) |
|---|---|---|
| هدف (Purpose) | اصلاح مقدار اشتباه ثبت‌شده (Correcting an incorrect quantity) | ثبت مصرف یا تفکیک موجودی (Recording consumption or inventory splitting) |
| ایجاد سریال جدید (New serial creation) | جزئی از این عملیات نیست (Not part of this operation) | یک سریال جدید برای مقدار منتقل‌شده ایجاد می‌شود |
| ثبت مصرف (Consumption recording) | کاربرد ندارد (Not applicable) | ممکن است سند مصرف صادر شود |
| سریال اصلی (Original serial) | مقدار آن اصلاح می‌شود | مقدار باقیمانده آن ثبت می‌شود |
| نوع عملیات (Operation type) | اصلاح مقدار (Quantity correction) | انتقال و جداسازی موجودی (Inventory transfer and separation) |

### 3.5. Implementation Status (وضعیت پیاده‌سازی)

The **انتقال موجودی سریال (Serial Stock Transfer)** capability is available in both of the following environments:

- نسخه وب (Web Application)
- دستگاه هندهلد (Handheld Device)

This capability is used in processes such as consuming part of raw materials (مصرف بخشی از مواد اولیه) and converting a large inventory unit into several smaller units (تفکیک یک واحد موجودی بزرگ به چند واحد کوچک‌تر).