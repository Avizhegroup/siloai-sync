# Silo AI Knowledge(Rag) - Inventory Reconciliation Discrepancy Report

## System Navigation Path
گزارش مغایرت‌های انبارگردانی ➔ انبارگردانی ➔ عملیات‌های انبار ➔ منو

## Purpose
This report is designed to display and analyze inventory discrepancies based on:
- کد عملیات
- بازه زمانی
- انبار
The primary baseline for comparisons in this report is the items scanned/identified by the handheld device during the inventory counting operation.
The system compares these handheld-identified items against three references:
- RFID inventory recorded in the system (based on registered inbound and outbound documents)
- Accounting inventory
- Physical count (شمارش فیزیکی)

## Inventory Counting Methods and Discrepancy Detection
The system supports three methods for detecting discrepancies:

###  بارگذاری فایل اکسل حسابداری
In this method:
- The inventory اکسل file is extracted from the company’s accounting software using a two-column structure: “کد کالا” and “مقدار” (quantity or measurement/meterage).
- After selecting the target کد عملیات, the file is uploaded through the “بارگذاری اکسل حسابداری” option in the report page.
- The uploaded data is stored per (کد عملیات + کد کالا) and compared against the items scanned by the handheld device.
Important:
- When an اکسل file is uploaded, its data is saved for that specific کد عملیات and کد کالا (if a record for that combination already exists—for example from a prior شمارش فیزیکی upload—it updates the same row without creating duplicates). For future report searches, the system retrieves the stored data for comparison.
- If a discrepancy is detected between the handheld-scanned items and the accounting data, the corresponding record will be highlighted in yellow/orange in the report table.

### انبارگردانی با استفاده از دستگاه هندهلد
In this method:
- At a specific date and time, the operator performs the stocktaking process using a handheld device.
- The handheld device scans the tags (RFID tags or barcodes) of the items available in the warehouse.
- The system records all scanned tags (even if unregistered at scan time, matching them with serials via Tag lookup during reporting) as the موجودی انبارگردانی.
- This موجودی انبارگردانی is then compared against the RFID Inventory registered in the system, as well as the accounting inventory and شمارش فیزیکی, for the same operation.
- Any discrepancies between the موجودی انبارگردانی (resulting from the handheld scan) and these references are calculated and displayed.
**Note**: In this process, the موجودی انبارگردانی is generated exclusively through the handheld device.
- انبارگردانی (performed using the handheld device) is a separate and independent process from شمارش فیزیکی (visual/manual counting by staff).
These two methods must never be described interchangeably.

### شمارش فیزیکی (Visual/Physical Counting by Staff)
In this method:
- Warehouse staff perform a visual/physical count of the items (not scanned with RFID reader devices).
- The counting results are recorded in an Excel file following the same two-column structure as the accounting file: “کد کالا” and “مقدار” (quantity or measurement/meterage).
- The Excel file is uploaded for the target کد عملیات using the physical count Excel upload option.
The system stores the uploaded شمارش فیزیکی per (کد عملیات + کد کالا) and compares it against the items scanned by the handheld device for that operation.

## Report Page Structure
At the top of the page, there are three main filter sections:
- فیلترهای اطلاعات عملیات
- فیلترهای اطلاعات کالا
- فیلتر کالاهای وارد و خارج شده

### فیلترهای اطلاعات عملیات
This section includes the following fields: 
- کد عملیات
- کاربر
- بازه زمانی برای تاریخ
- جانمایی
- توضیحات
- انبار
⚠️ کد عملیات, Date Range, and انبار are mandatory fields.
If any of these are not provided, the system will display an error.

### فیلترهای اطلاعات کالا
If within a specific operation you only need to view discrepancies for particular products, this section can be used.
Available filter fields:
◦ کد کالا
◦ کد فنی
◦ سایز کالا
◦ نوع کالا
◦ درجه کیفیت
- Product Code Search
There are two ways to enter a Product Code:
Manual entry
Using the search button next to the field
By clicking the search button, a Product Search form opens.
You can search by entering at least one of the following:
- نام محصول
- کد محصول
- کد فنی
- سایز کالا
- درجه کیفیت
A list of products will be displayed, and the desired product can be selected.
- Show Only Discrepancies Option
This section includes an option called “فقط نمایش مغایرت‌ها”.
When enabled, shows only products with discrepancies in the results table. Transactions are not affected.

### فیلتر کالاهای وارد و خارج شده
This section includes an option to consider inbound and outbound transactions.
When this option is enabled:
- All system-registered inbound and outbound transactions
- Within the inventory counting period (e.g., one week)
- For the selected warehouse
are included in the calculations.
The final discrepancy results will reflect these movements.


## Results Table
After entering the required information and clicking “Search,” the results table is displayed.
The table includes the following columns:
- کد کالا
- نام محصول
- کد فنی
- لوکیشن‌ها (Product Location)
- موجودی RFID (Quantity based on registered RFID tags)
- موجودی RFID برحسب متراژ (Based on Length/Meterage)
- موجودی حسابداری (From uploaded فایل اکسل حسابداری)
- شمارش فیزیکی (From بارگذاری اکسل شمارش فیزیکی)
- تعداد شناسایی‌شده (Total items read/identified by the handheld device during the operation)
- مقدار شناسایی‌شده
- تعداد مغایرت RFID (Difference between handheld-identified items and RFID system inventory)
- مغایرت حسابداری (Difference between handheld-identified items and accounting Excel data)
- مغایرت شمارش فیزیکی (Difference between handheld-identified items and شمارش فیزیکی Excel data)
- مغایرت کسری
- مغایرت اضافی

### مغایرت کسری
Definition:
Items that, according to RFID inventory, should exist in the warehouse but were not identified during handheld inventory counting.
By clicking the shortage discrepancy number:
- A new دیالوگ opens.
- A list of affected serial numbers is displayed.
- Records are highlighted in red.
Serial Details Table Fields:
◦ سریال
◦ کد کالا
◦ عنوان کالا
◦ کد فنی
◦ مقدار
◦ سند تولید
◦ تاریخ تولید
◦ انبار
◦ لوکیشن
Available Actions in Shortage دیالوگ:
- Filter serials by date range or specific serial number
- At the bottom of the shortage discrepancy دیالوگ, there is a **انبار مقصد** section.
If we know that a specific serial is located in another warehouse, we can select the checkbox next to that serial,
choose the new destination warehouse, and register it to resolve the discrepancy.
For example, if a serial is recorded in the product warehouse and shows a discrepancy,
but we know it is in the Sold Warehouse, changing the انبار مقصد to the Sold Warehouse will resolve the discrepancy.
- Option to register a discrepancy with specific descriptions/notes explaining the shortage
- “سوابق” option for each serial, which loads the serial's production date, location, complete serial history, and presence in previous inventory counting operations

### مغایرت اضافی
Definition:
Items that, according to RFID inventory, should not exist in the warehouse (for example, an outbound document has already been registered for them in the system), yet their tags were physically scanned during inventory counting.
Available Actions:
- Clicking the surplus number opens the serial discrepancy دیالوگ listing the affected serial numbers.
- Discrepancy descriptions/notes can be recorded, serial history (“سوابق”) can be checked, and the discrepancy can be resolved.

## Row Color Indicators
- Red: Has مغایرت کسری  or مغایرت اضافی between RFID and انبارگردانی
- Orange,Yellow: Has مغایرت حسابداری
- White: No discrepancies

## Summary Section (Bottom of Page)
At the bottom of the report, a summary is displayed in both table and chart formats, including:
- تعداد کل کالاهای یک عملیات انبارگردانی
- تعداد کل موجودی های RFID
- کل موجودی های حسابداری
- کل موجودی های شمارش فیزیکی
- کل مغایرت ها  مربوط به شناسایی توسط هندهلد 
- کل مغایرت های حسابداری
- کل مغایرت های شمارش فیزیکی
This section provides a managerial overview of the overall inventory counting status.

## Terminology and Device Naming

- **Handheld** is the name of a device rather than a term meaning “manual” or «دستی».
- In Persian, this device is referred to as **«دستگاه هندهلد»**, rather than «دستگاه دستی» or «شمارش دستی».
- **«انبارگردانی»** refers to counting performed using the Handheld device, rather than «شمارش دستی».

## Distinction Between Counting Concepts

- **«شمارش فیزیکی»** refers exclusively to visual/physical counting performed by staff and imported via the physical count Excel file, rather than via RFID reader devices.
- **«انبارگردانی»** refers exclusively to counting performed using the Handheld device.
- **«انبارگردانی»** is not a subset of **«شمارش فیزیکی»**.
- The term **«شمارش فیزیکی»** is specific to that method and is not a generic term for all inventory counting methods.
