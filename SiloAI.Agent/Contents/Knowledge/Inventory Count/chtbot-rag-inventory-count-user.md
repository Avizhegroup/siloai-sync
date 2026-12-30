# Inventory Counting (انبارگردانی با دستگاه هندهلد) — User Guide

## 1. Overview (معرفی انبارگردانی)

انبارگردانی (Inventory Counting) in Silo is performed using the دستگاه هندهلد (handheld application). Each انبارگردانی operation is carried out under a specific کد عملیات انبارگردانی (Inventory Operation Code).

The کد عملیات identifies the scope of an انبارگردانی run and remains associated with the collected information and subsequent گزارش مغایرت‌های انبارگردانی (discrepancy reports).

An انبارگردانی operation includes the following stages:

1. Creating a کد عملیات انبارگردانی (online / با اینترنت).
2. Selecting the انبارها (warehouses) involved in the operation.
3. Configuring the اطلاعات قابل نمایش (information displayed) during انبارگردانی.
4. Scanning tags (اسکن تگ‌های RFID یا بارکد) using the دستگاه هندهلد.
5. Recording اطلاعات تکمیلی (additional information), including جانمایی (warehouse placement) and توضیحات (descriptions).
6. Saving inventory data locally on the دستگاه هندهلد (ذخیره آفلاین / بدون اینترنت).
7. Synchronizing and sending the collected information to the server (ارسال اطلاعات به سرور).
8. Reviewing گزارش عملیات انبارگردانی and گزارش مغایرت‌های انبارگردانی in the web application (نرم‌افزار وب).

## 2. Inventory Operation Code (کد عملیات انبارگردانی)

### 2.1. Purpose of an Operation Code (کاربرد کد عملیات)

Every انبارگردانی run is associated with a کد عملیات انبارگردانی.

Operation codes (کدهای عملیات) can be created to divide an انبارگردانی process into separate scopes. For example, different codes can be assigned to:

- Separate physical areas of an انبار (بخش‌های فیزیکی مختلف انبار).
- Different product groups or categories (گروه‌ها یا دسته‌های کالا).
- Products with different dimensions or sizes (کالاهای با ابعاد و اندازه متفاوت، مثلاً بزرگ، متوسط و کوچک).
- Individual product codes (کدهای کالای مجزا).

For example, if an انبار contains three physically separate areas, three different کد عملیات can be created. Alternatively, separate codes can be assigned to large, medium, and small products.

The توضیحات عملیات (operation description) can identify the intended scope of each code.

### 2.2. Creating a New Operation Code (تعریف کد عملیات جدید — حالت آنلاین)

To create a new کد عملیات:

1. Log in to the دستگاه هندهلد application (وارد نرم‌افزار دستگاه هندهلد شوید).
2. If access to انبارگردانی forms is enabled for your user account, open the **انبارگردانی** (Inventory Counting) section.
3. Select **تعریف کد عملیات جدید** (Define New Operation Code).
4. Select the انبارها (warehouses) involved in the operation.
5. Enter توضیحات (a description) for the operation.
6. Select **دریافت کد عملیات** (Receive Operation Code).

The application generates a new کد عملیات.

The توضیحات can identify the purpose or scope of the operation, such as a particular warehouse area, product category, or group of products.

⚠️ **Online Requirement (نیاز به اینترنت / آنلاین بودن):** Creating a new کد عملیات requires an online internet connection (اتصال به اینترنت / حالت آنلاین). A new کد عملیات **cannot** be generated while the دستگاه هندهلد is offline (در حالت آفلاین یا بدون اینترنت امکان ساخت کد عملیات جدید وجود ندارد).

### 2.3. Preparing Additional Handheld Devices (آماده‌سازی سایر دستگاه‌های هندهلد برای اسکن هم‌زمان)

When the same انبارگردانی operation is performed simultaneously using multiple دستگاه هندهلد (چند دستگاه هندهلد به صورت هم‌زمان), each additional device needs to receive the کد عملیات and operation information before starting.

On each additional دستگاه هندهلد:

1. Connect the device to the network / internet (اتصال به شبکه و اینترنت در حالت آنلاین).
2. Open **تنظیمات** (Settings).
3. Select **دریافت اطلاعات** (Receive Information).
4. Select **دریافت کامل اطلاعات** (Receive Full Information).

This allows the second or additional دستگاه هندهلد to receive the کد عملیات and the information required to perform the انبارگردانی process.

### 2.4. Selecting an Existing Operation (اجرای عملیات انبارگردانی موجود)

To execute an existing انبارگردانی operation:

1. Select **اجرای عملیات انبارگردانی** (Execute Inventory Operation).
2. Review the available operations in the list.
3. Select the required operation by **holding its row for several seconds** (نگه داشتن دست به مدت چند ثانیه روی ردیف عملیات — با یک لمس ساده باز نمی‌شود).
4. Confirm the selection (تأیید انتخاب).

The operation list displays information such as:

- کد عملیات (Operation code).
- توضیحات عملیات (Operation description).
- تاریخ ایجاد (Creation date).
- کاربر ایجادکننده (User who created the operation).
- تعداد انبارها (Number of warehouses associated with the operation).

After selecting the operation, the application asks which انبارها assigned to that operation are involved in the current انبارگردانی run.

The user can select all assigned انبارها or only a subset of them (مثلاً ۲ انبار از ۳ انبار تعریف‌شده). The selected انبارها determine the warehouse scope used for displaying inventory information during the operation.

## 3. Inventory Counting Configuration (تنظیمات انبارگردانی)

### 3.1. Warehouse Selection (انتخاب انبارها)

After selecting a کد عملیات, the user selects the انبارها involved in the current run.

For example, an operation may have been defined for three انبارها, while the current انبارگردانی activity covers only two of them.

The selected انبارها determine the scope of the inventory information displayed during the operation.

کلیدهای ناوبری نارنجی‌رنگ (Orange navigation keys) at the bottom of the screen allow the user to move between the configuration stages.

### 3.2. Display Information (تنظیم اطلاعات قابل نمایش)

The **اطلاعات قابل نمایش** (Display Information) page allows the user to choose which inventory information is displayed during scanning.

The available information includes:

**موجودی سیستمی RFID (RFID System Inventory)**

This represents the inventory expected to be present in the انبار according to registered inbound and outbound documents (اسناد ورود و خروج) in the RFID system.

**موجودی حسابداری (Accounting Inventory)**

This represents the inventory quantity obtained from the سیستم حسابداری and associated with the selected کد عملیات انبارگردانی. It can be provided through a فایل اکسل or another supported method.

**تگ‌های خوانده‌شده (Scanned Tags)**

This represents the tags physically read by the دستگاه هندهلد during the current انبارگردانی operation.

تگ‌های خوانده‌شده are different from the total موجودی سیستمی RFID. For example, the سیستم RFID may show 1,000 units, while the دستگاه هندهلد has scanned only 200 tags so far.

The user can enable the موجودی سیستمی RFID and موجودی حسابداری display options to view these values alongside the scanned results.

### 3.3. Result Segmentation (تفکیک نتایج و نحوه دسته‌بندی)

The **تفکیک نتایج** (Result Segmentation) option determines how scanned results are displayed.

Two display modes are available:

- **سریالی / بر اساس شماره سریال (Serial-based):** Displays individual serial numbers (شماره سریال‌ها).
- **تجمیعی (Aggregated):** Groups scanned results according to selected product attributes.

Aggregated (تجمیعی) results can be grouped by attributes such as:

- کد کالا (Product Code).
- کد فنی (Technical Code).
- ابعاد یا اندازه (Dimensions or size).
- گروه کالا (Product Group).
- برند (Brand).
- نوع محصول (Product Type).
- فیلدهای اطلاعاتی پویا، نظیر کشور سازنده (Dynamic product fields, such as country of manufacture).

In تجمیعی mode, the application groups the scanned tags and displays the corresponding تعداد و مقدار یا متراژ تجمیعی (count and aggregated quantity or measurement).

## 4. RFID Scanning (خواندن تگ‌ها با دستگاه هندهلد)

### 4.1. Starting the Scan (شروع اسکن و تنظیم توان)

After completing the configuration, the user enters the main قرائت RFID (RFID reading) page.

Pressing the دستگاه هندهلد trigger (**کلید ماشه / گان**) once starts continuous RFID scanning (خواندن پیوسته). The trigger (ماشه) does not need to remain pressed while scanning.

The نشانگر RFID (RFID indicator) at the top of the screen displays the current scanning status.

By touching the نشانگر RFID, the user can adjust the device's reading power (**توان / پاور دستگاه**) from 1 to 100 percent. The power is generally set to 100 percent for انبارگردانی.

Note: In system terminology, a "تگ" (tag) refers to the item's identification medium, which may be either a تگ RFID or a بارکد (barcode).

### 4.2. Stopping the Scan (توقف اسکن و تگ‌های ثبت‌نشده)

Press the ماشه (trigger) again to stop scanning (توقف قرائت).

After scanning stops:

- The نشانگر RFID changes to show that reading has stopped.
- The total number of physically scanned tags (تعداد کل تگ‌های فیزیکی خوانده‌شده) is displayed.

Tags that do not belong to the project's database are separated and displayed under **برچسب‌های ثبت‌نشده / تگ‌های رجیسترنشده** (Unregistered Tags).

### 4.3. Viewing Scanned Results (مشاهده نتایج و اعمال فیلتر)

The دستگاه هندهلد application provides three separate tabs (برگه‌ها / زبانه‌ها):

- **خوانده‌شده‌ها (Read):** Displays information about tags read during the current operation.
- **موجودی RFID (RFID Inventory):** Displays موجودی سیستمی RFID information.
- **حسابداری (Accounting):** Displays موجودی حسابداری information.

Touching the آیکون فیلتر (filter option) displays the product codes (کدهای محصول) represented among the scanned results.

Selecting a کد فنی (technical code) filters all three tabs (خوانده‌شده‌ها، موجودی RFID، حسابداری) simultaneously to the selected product. This allows the user to view the related scanned, موجودی RFID, and موجودی حسابداری information together.

## 5. Additional Information (اطلاعات تکمیلی)

### 5.1. Additional Information Page (صفحه اطلاعات تکمیلی)

After completing the scanning process, the user proceeds to the **اطلاعات تکمیلی** (Additional Information) page.

This page provides options for recording supplementary information associated with the انبارگردانی results.

The available information includes:

- جانمایی / محل قرارگیری کالا در انبار (Warehouse placement).
- توضیحات (Description).

### 5.2. Warehouse Placement (ثبت یا اصلاح جانمایی کالا)

The user can modify or record the جانمایی / محل قرارگیری کالا در انبار during انبارگردانی.

This allows the placement information associated with an item to be corrected when necessary.

### 5.3. Description (ثبت توضیحات)

The user can enter an additional توضیحات (description) for an انبارگردانی record on the اطلاعات تکمیلی page.

## 6. Saving and Synchronizing Inventory Data (ذخیره آفلاین و ارسال اطلاعات به سرور)

### 6.1. Saving Inventory Data (ذخیره آفلاین در دستگاه هندهلد)

After completing the انبارگردانی process and entering any required اطلاعات تکمیلی, the user can save (ذخیره) the operation.

انبارگردانی supports offline data collection (عملیات در حالت آفلاین / بدون اینترنت) **only after** the کد عملیات has been created online (به‌صورت آنلاین) and the required information has been received (دریافت کامل اطلاعات) by the دستگاه هندهلد.

During the offline stage (مثلاً در سوله یا انبار بدون اینترنت), inventory data is stored locally in the حافظه دستگاه هندهلد. Saving the operation does not immediately transfer the data to the server.

### 6.2. Sending Information to the Server (ارسال اطلاعات به سرور)

After connecting to Wi-Fi (شبکه بی‌سیم) and establishing access to the server:

1. Open the دستگاه هندهلد application in online mode (حالت آنلاین).
2. Return to the صفحه اصلی (main screen).
3. Select **ارسال اطلاعات** (Send Information).

The collected انبارگردانی data is then transferred to the server.

## 7. Inventory Counting Reports in the Web Application (گزارش‌های انبارگردانی در نرم‌افزار وب)

### 7.1. Accessing Inventory Counting Reports (مسیر دسترسی به گزارش‌ها)

In the نرم‌افزار وب (web application), انبارگردانی reports are available under:

**عملیات‌های انبار ← انبارگردانی** (Warehouse Operations → Inventory Counting)

Two report options are available:

1. **گزارش عملیات انبارگردانی** (Inventory Operation Report)
2. **گزارش مغایرت‌های انبارگردانی** (Inventory Discrepancies Report)

The visibility of these report links depends on the user's access permissions (سطح دسترسی). If these options are not visible in your menu, contact your supervisor (سرپرست) to review and enable your access permissions.

### 7.2. Inventory Operation Report (گزارش عملیات انبارگردانی)

The گزارش عملیات انبارگردانی displays information collected during an انبارگردانی operation.

The کد عملیات (operation code) is the main filter.

Additional filters include:

- انبار (Warehouse).
- تاریخ (Date).
- کالا (Product).

For example, when an operation covers multiple انبارها or takes place over several days, the user can select a particular انبار or تاریخ to narrow the results.

The user can also select a کالا and run the جست‌وجو (search) to display only the information and شماره سریال‌ها associated with that product and the selected کد عملیات.

This report focuses on displaying the information collected during the انبارگردانی operation.

## 8. Inventory Discrepancy Report (گزارش مغایرت‌های انبارگردانی)

### 8.1. Purpose of the Report (کاربرد گزارش مغایرت)

The گزارش مغایرت‌های انبارگردانی compares tags identified by دستگاه هندهلد with three inventory references:

1. موجودی سیستمی RFID (RFID System Inventory).
2. موجودی حسابداری (Accounting Inventory).
3. شمارش فیزیکی (Physical Count).

The report identifies discrepancies (مغایرت‌ها) between scanned results and these references. It also provides information about the شماره سریال‌ها associated with the discrepancies.

Unlike the گزارش عملیات انبارگردانی, which displays the information collected during the operation, the گزارش مغایرت‌های انبارگردانی provides comparison and discrepancy identification capabilities.

### 8.2. Searching the Report (جست‌وجو در گزارش مغایرت)

The report can be searched using information such as:

- کد عملیات (Operation code).
- بازه تاریخ (Date range).
- انبار یا انبارها (Warehouse or warehouses).

After selecting the required filters and running the جست‌وجو (search), the results are displayed in an aggregated table grouped by کد کالا (product code).

### 8.3. Aggregated Inventory Results (نمایش اطلاعات تجمیعی موجودی)

The report displays inventory information for each کالا, including:

- موجودی سیستمی RFID.
- موجودی حسابداری.
- شمارش فیزیکی.
- تعداد و مقدار شناسایی‌شده (Number and quantity of identified items).
- مغایرت‌ها (Discrepancies) between scanned results and the three inventory references.

The discrepancy information includes comparisons between identified items and each of the three inventory references (سیستم RFID، حسابداری، شمارش فیزیکی).

### 8.4. Extra Serials (سریال‌های اضافه / مغایرت اضافی)

An extra serial (سریال اضافه) is a شماره سریال that is physically identified during انبارگردانی but is not expected to be present according to موجودی سیستمی RFID.

For example, an outbound document (سند خروج) may already have been registered for a شماره سریال. If the corresponding tag is subsequently scanned during انبارگردانی, the serial is identified as a کالای اضافه (extra item).

### 8.5. Missing Serials (سریال‌های کسری / مغایرت کسری)

A missing serial (سریال کسری) is a شماره سریال that is expected to be present according to registered inventory movements (ورود و خروج ثبت‌شده) but is not identified during the انبارگردانی (handheld counting) operation.

For example, an inbound movement (سند ورود) may have been registered without a subsequent outbound movement (سند خروج). The serial is therefore expected to be in the انبار. If its tag is not scanned during انبارگردانی, the serial is identified as کسری (missing).

### 8.6. Serial-Level Discrepancy Information (جزئیات مغایرت در سطح سریال)

The گزارش مغایرت identifies the individual شماره سریال‌ها associated with کالاهای اضافه و کسری.

Consequently, the report does not only display an aggregated discrepancy quantity. It also provides the list of شماره سریال‌ها associated with each discrepancy.

### 8.7. Serial History (مشاهده سوابق و تاریخچه سریال)

The گزارش مغایرت provides a **سوابق** (Records) option for discrepancy records.

Selecting **سوابق** loads information such as:

- تاریخ تولید (Production date).
- موقعیت مکانی / لوکیشن (Location).
- تاریخچه کامل سریال (Serial history).
- انبارگردانی‌های قبلی (Previous انبارگردانی operations in which the serial was present).

This information helps the user investigate the circumstances associated with a discrepancy and identify its possible cause.

The report allows users to document discrepancy details with specific descriptions (ثبت مغایرت با توضیحات مشخص) and supports the process of identifying and resolving inventory discrepancies (رفع مغایرت).

## 9. Importing Accounting Inventory and Physical Count from Excel (ورود موجودی حسابداری و شمارش فیزیکی با اکسل)

### 9.1. Excel File Structure (ساختار فایل‌های اکسل)

موجودی حسابداری and شمارش فیزیکی information can be imported through فایل‌های اکسل (Excel files).

Both files use the same structure and contain two columns:

- **کد کالا** (Product Code).
- **مقدار** (Amount — quantity or measurement, such as length/meterage / تعداد یا متراژ).

The فایل اکسل حسابداری contains the accounting amount or measurement for each کد کالا.

The فایل اکسل شمارش فیزیکی contains the physically counted amount or measurement for each کد کالا.

### 9.2. Uploading the Accounting Inventory File (بارگذاری اکسل حسابداری)

To upload موجودی حسابداری:

1. Enter or select the required کد عملیات انبارگردانی.
2. Select **بارگذاری اکسل حسابداری** (Upload Accounting Excel).
3. Choose the prepared فایل اکسل حسابداری.
4. Wait for the file to be processed.

After successful processing, the application displays a پیام موفقیت عملیات (success message).

### 9.3. Uploading the Physical Count File (بارگذاری اکسل شمارش فیزیکی)

To upload شمارش فیزیکی information:

1. Select the physical count Excel upload option (گزینه بارگذاری فایل شمارش فیزیکی).
2. Choose the prepared فایل اکسل شمارش فیزیکی.
3. Wait for the file to be processed.

The فایل اکسل شمارش فیزیکی follows the same two-column structure (**کد کالا** و **مقدار**) as the accounting inventory file.

After successful processing, the application displays a پیام موفقیت عملیات (success message).

### 9.4. Using Imported Information in Discrepancy Reports (استفاده در گزارش مغایرت)

After uploading the موجودی حسابداری and شمارش فیزیکی Excel files, the user can run the report جست‌وجو (search) again.

The گزارش مغایرت uses the imported موجودی حسابداری and شمارش فیزیکی information alongside the tags scanned by the دستگاه هندهلد.

This allows the user to compare the scanned items with both موجودی حسابداری and شمارش فیزیکی quantities.