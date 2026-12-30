# Silo Knowledge Base — رجیستر تگ RFID (Tag Registration)

## 1. Document Purpose and Scope (هدف و محدوده سند)

This document describes Silo capabilities and concepts related to:

- ایجاد سریال، رزرو و رجیستر (Serial creation, reservation, and registration)
- شناسایی مبتنی بر بارکد و RFID (Barcode-based and RFID-based identification)
- فرم‌های رجیستر اندروید و روش‌های رجیستر (Android registration forms and registration methods)
- حالت‌های چندتایی و تکی (Multi-tag and Single-tag modes)
- قابلیت‌های تگ معادل (Equivalent Tag) و تگ دوگانه (Double Tag)
- چرخه عمر سریال، استفاده مجدد از تگ RFID و وضعیت عملیاتی (Serial lifecycle, RFID tag reuse, and operational status)
- فریز، کنترل کیفیت، انتقال مقدار و جانمایی کالا (Freeze, quality control, quantity transfer, and Product placement)
- عیب‌یابی رجیستر و خطاهای خروج کالا (Troubleshooting registration and Product exit issues)

This document focuses on capability logic, usage conditions, and operational concepts rather than introducing specific projects or industries.

The availability and behavior of some capabilities may depend on the پروژه (project), نسخه سیستم (system version), دسترسی‌های کاربر (user permissions), and پیکربندی (configuration). Such dependencies must be considered when answering users.

---

## 2. Registration, Tagging, and Identification Concepts (مفاهیم رجیستر، تگ‌گذاری و شناسایی)

### 2.1. Difference Between Tag Reading, Registration, and Warehouse Movement (تفاوت قرائت تگ، رجیستر تگ و حرکت انبار)

**قرائت تگ (Tag Reading)** means that a device has read an identifier, such as an EPC.

**رجیستر تگ (Tag Registration)** means that an identification method has been associated with a شماره سریال (serial number) and that this association has been recorded in the system.

**ورود یا حرکت انبار (Warehouse Entry or Movement)** is a separate event that must be performed according to the relevant workflow.

Therefore:

- Successfully قرائت تگ (reading a tag) does not, by itself, prove that رجیستر (registration) has been completed.
- رجیستر تگ (Registering a tag) does not necessarily mean that the Product has entered the انبار (warehouse).
- صدور سریال (Serial issuance), ایجاد رکورد چاپ (creation of a print record), چاپ فیزیکی (physical printing), قرائت RFID (RFID reading), رجیستر تگ (tag registration), and ورود به انبار (warehouse entry) are separate events.

In a typical workflow, the سریال and its required information are prepared, the شناسه شناسایی (identification value) is obtained through a device or another supported method, the corresponding serial is determined, and the association is registered in the system.

The actual steps depend on the فرم (form) and پروژه (project).

### 2.2. Barcode and RFID Identification (شناسایی با بارکد و تگ RFID)

رجیستر (Registration) associates an identification method with a شماره سریال کالا (Product serial number). This method can be one of the following:

- **بارکد (Barcode):** The Product serial number can be used as the شناسه بارکد (barcode identifier). Initially, this number is a text or numeric value and, when required, can be printed as a بارکد خطی (linear barcode) or QR Code.
- **تگ RFID (RFID Tag):** An electronic identifier called **EPC** is assigned to the Product serial number. This identifier is stored on the تراشه تگ RFID (RFID tag chip) and can be read by دستگاه‌های RFID.

Therefore, the term تگ‌گذاری (tagging) does not necessarily mean using RFID. رجیستر (Registration) can be performed using either a بارکد (barcode) or تگ RFID.

In some پروژه‌های بارکدی (barcode-based projects), the شماره سریال (serial number) itself is used as the identification value. This behavior is project-specific and must not be generalized to all پیاده‌سازی‌های RFID.

---

## 3. Serial Creation, Reservation, and Registration (ایجاد سریال، رزرو و رجیستر)

ایجاد شماره سریال (Creating a serial number) and رجیستر کردن آن (registering it) are two separate steps.

### 3.1. Serial Creation and Reservation (ایجاد و رزرو سریال)

When a رکورد کالا (Product record) is issued, its شماره سریال and related information are created.

At this stage:

- یک شماره سریال (serial number) has been assigned to the Product.
- اطلاعات کالا، مقدار، مشخصات و ویژگی‌های پویا (Product information, quantity, specifications, and dynamic attributes) have been recorded.
- برگه مشخصات کالا و لیبل (Product specification sheet and label) can be printed.
- **The serial number has not yet entered Silo's operational and Product movement lifecycle (هنوز وارد چرخه عملیاتی و گردش کالا در انبار نشده است).**

This state can be referred to as **رزرو سریال (serial reservation)**.

### 3.2. Serial Registration and Activation (رجیستر و فعال‌سازی سریال)

During the مرحله رجیستر (Register stage), the شماره سریال enters the system's operational lifecycle (چرخه عملیاتی), and its روش شناسایی (identification method) is determined.

At this stage:

- If the registration method is RFID, یک شناسه EPC (an EPC identifier) is assigned to the Product.
- If the registration method is barcode-based (مبتنی بر بارکد), the شماره سریال itself can be used as the barcode identifier.
- اطلاعات رجیستر و زمان ثبت آن (Registration information and its timestamp) are stored.
- The سریال becomes ready for subsequent operational processes (عملیات‌های بعدی).

**Important Note:** چاپ لیبل یا برگه مشخصات کالا (Printing a label or Product specification sheet) does not, by itself, mean that the سریال has been registered (چاپ به معنای رجیستر شدن نیست).

### 3.3. Why Is a Serial Created Before the Register Stage? (چرا سریال قبل از مرحله رجیستر ایجاد می‌شود؟)

Silo uses an مرحله میانی (intermediate stage) to create and maintain شماره سریال‌ها so that their information can be prepared and reviewed before رجیستر نهایی (final registration).

This structure is useful in various scenarios:

- When شماره سریال‌ها have already been prepared in a فایل اکسل (Excel file).
- When information is received from سیستم دیگر (another system).
- When serial numbers need to be displayed to the اپراتور (operator) before final registration.
- When the operator چاپ لیبل (prints labels) first and registers them at a later stage.
- When the operator intends to رجیستر مستقیم سریال بدون چاپ (register serials directly without printing them).

One advantage of this approach is maintaining **تداوم شماره سریال (serial number continuity)**. If a serial is created but, for any reason, is not registered, the next serial is still generated based on the previously reserved number in the standard serial-generation method. This prevents unused serial numbers from being generated again.

This guarantee depends on the روش تولید سریال (serial-generation method) and its configuration. If serial generation is dynamic and performed outside the standard reservation mechanism, یکتایی (uniqueness) must be guaranteed through another method.

---

## 4. Registration Methods and Android Forms (روش‌های رجیستر و فرم‌های اندروید)

رجیستر (Registration) is performed through various forms on دستگاه‌های هندهلد (handheld devices) and other supported execution platforms.

### 4.1. Android Form «ثبت با کد کالا» (فرم اندروید «ثبت با کد کالا»)

In this form, the operator selects or completes the اطلاعات کالا (Product information) and ویژگی‌های الزامی (required attributes), then reads the تگ‌ها (tags).

If the شماره سریال does not already exist, the system may generate serials according to the defined formula and perform رجیستر, depending on the form's workflow.

The number of tags read (تعداد تگ‌های خوانده‌شده) may determine the تعداد سریال مورد نیاز (number of serials required) for the request. However, this number alone does not guarantee that all serials have been generated or that all tags have been registered.

The form supports two tag-reading modes (دو حالت خواندن تگ):

- **Multi-tag (چندتگ / چندتایی):** Reading چند تگ (multiple tags) in a single process.
- **Single-tag (تک‌تگ / تکی):** Restricting the reading process to یک تگ (one tag).

These modes define the روش خواندن تگ (tag-reading method). They do not determine the روش تولید سریال (serial-generation method) or whether the device is operating آنلاین یا آفلاین (online or offline).

### 4.2. Android Form «ثبت با کد کالا و سریال» (فرم اندروید «ثبت با کد کالا و سریال»)

This form is used when the شماره سریال already exists or is received from an input source (ورودی).

Depending on the project's rules, the مقدار ورودی (input value) may be used unchanged or combined with other information to construct the سریال نهایی (final serial).

In the described form logic, the request is made for یک سریال مشخص (one specific serial). This form is not equivalent to حالت Multi-tag in the «ثبت با کد کالا» form.

### 4.3. Bulk Register (رجیستر گروهی / انبوه)

In **رجیستر گروهی (bulk registration)**, اطلاعات سریال (serial information) must be recorded in the مرحله آماده‌سازی (preparation stage) before the فرآیند رجیستر (Register process) begins and must be available in the لیست سریال‌های آماده رجیستر (list of serials ready for registration).

**چاپ سریال‌ها الزامی نیست (Printing the serials is not mandatory).** Serial information may have been created in the preparation stage even if its لیبل یا برگه مشخصات has not yet been printed.

The process is as follows:

1. The operator opens the فرم رجیستر گروهی (bulk registration form) on the دستگاه هندهلد.
2. The بارکد یا شماره سریال (barcode or serial number) of a Product is scanned.
3. The شناسه RFID یا EPC (RFID identifier or EPC) associated with that Product is also read.
4. The operator repeats this process for other serials and tags.
5. After collecting the required number of records, for example, 50 serials and tags (۵۰ سریال و تگ), the operator executes the عملیات ثبت نهایی رجیستر (final registration operation).
6. The system processes the collected information for رجیستر (Register).

Therefore, information for multiple serials and tags is collected first, and رجیستر نهایی (final registration) is performed afterward.

**Important Note:** The اطلاعات سریال must already exist in the مرحله آماده‌سازی, but چاپ (printing) is not a requirement for رجیستر گروهی.

### 4.4. Creating a Serial and Performing Register in a Single Process (ایجاد سریال و رجیستر در یک فرآیند واحد)

In some methods, the شماره سریال has not been created in advance (از قبل ساخته نشده است).

For example, the operator selects a Product in the «ثبت با کد کالا» form, specifies a quantity of 5 (تعداد ۵), and enters the required اطلاعات پویا (dynamic information).

In this case:

1. The system detects that no شماره سریال already exists.
2. Serial numbers are generated according to the فرمول تعریف‌شده (defined formula).
3. The اطلاعات اولیه سریال (initial serial information) is prepared.
4. رجیستر (Register) is performed immediately afterward.

Therefore, ایجاد سریال (serial creation) and رجیستر (registration) are two consecutive steps performed as part of a single process from the operator's perspective.

### 4.5. Difference Between Barcode-Based and RFID Registration (تفاوت رجیستر بارکدی و رجیستر RFID)

In **رجیستر مبتنی بر بارکد (barcode-based registration)**, after entering or scanning the required information, there is no need to read a تگ RFID (no need to read an RFID tag). Once the operation is finally confirmed, the شماره سریال is considered the شناسه بارکد (barcode identifier).

In **رجیستر RFID (RFID registration)**, the شناسه EPC stored on the تگ RFID is read and associated with the corresponding شماره سریال.

The selected registration method determines whether the operator must read an RFID identifier or simply confirm the barcode information.

### 4.6. Handheld Devices, Location Information, and Editing Restrictions (دستگاه هندهلد، اطلاعات مکان و محدودیت‌های ویرایش)

In some projects, رجیستر تگ (tag registration) or related operations are performed using a **دستگاه هندهلد** (handheld device).

In addition to reading tags, the device may be used to complete information or record اطلاعات مکانی (location data). For example, a project may require **اطلاعات GPS** (GPS information) during registration. This is not a universal requirement and must be verified in the configuration of the relevant project.

ویرایش اطلاعات اختصاصی سریال (Editing serial-specific information), تغییر شناسه RFID (changing an RFID identifier), چاپ مجدد (reprinting), and ابطال/حذف تگ (canceling a tag) are different actions.

Whether each action is permitted depends on:

- وضعیت فعلی رکورد (The record's current status).
- دسترسی‌های کاربر (The user's access permissions).
- قوانین و پیکربندی پروژه (The project's rules and configuration).

It must not be assumed that every سریال یا تگ can be ویرایش یا ابطال (edited or canceled) at every stage.

### 4.7. Online and Offline Considerations (ملاحظات آنلاین و آفلاین)

**Multi-tag** and **Single-tag** define the روش خواندن تگ (tag-reading method), not the وضعیت اتصال دستگاه (device's connection mode).

Whether رجیستر or related operations can be performed **آفلاین (offline)** depends on the supported application workflow and project configuration.

The availability of an قابلیت آفلاین (offline capability) must be verified for the specific form and version. خواندن تگ به‌صورت آفلاین (Reading tags offline) must not automatically be interpreted as رجیستر موفق یا همگام‌سازی با سرور (successful registration or synchronization with the central system).

### 4.8. Quality Control and Workflow Completion (کنترل کیفیت و تکمیل فرآیند)

Some Products or operations may require **کنترل کیفیت / QC (quality control)**.

For example, ورود کالای تولیدشده به انبار محصول (receiving manufactured goods into the finished-goods warehouse) may require تأیید کنترل کیفیت یا بازرسی (quality approval or inspection), while some مواد اولیه (raw materials) may follow a different workflow.

Therefore, کنترل کیفیت (quality control) must not be assumed to be mandatory for every Product or operation in Silo.

اطلاعات انبار مقصد (Destination warehouse information), اسناد مبنا (source documents), and بررسی‌های کنترل کیفیت (quality-control checks) are mandatory only when required by the workflow and enabled through the relevant settings.

رجیستر تگ (Tag registration), عملیات‌های انبار (warehouse operations), and تأیید کنترل کیفیت (quality approval) may be separate stages.

### 4.9. Differences in Capability Availability Across Versions and Projects (تفاوت قابلیت‌ها در نسخه‌ها و پروژه‌های مختلف)

Some capabilities, such as عملیات‌های رجیستر (registration operations) or قابلیت‌های مرتبط با گیت‌ها (related gate functionality), were provided as **نرم‌افزار ویندوز (Windows applications)** in older versions, while some capabilities have been moved to **نسخه وب (the Web)** in newer architectures.

Moving a capability to the Web, or its existence in an older version, does not by itself prove that the same capability is available in every newer version or every project.

The availability and behavior of a capability must be verified for the specific نسخه (version) and پروژه (project) in use.

---

## 5. Equivalent Tag (تگ معادل)

Sometimes, a Product needs to be identifiable through more than one تگ فیزیکی RFID (physical RFID label).

One way to achieve this is by using the قابلیت **تگ معادل (Equivalent Tag)** feature.

In this method, the تگ اول (first tag) has already been registered, and the operator wants the تگ دوم (second tag) to identify the same Product.

The process is as follows:

1. The operator opens the فرم تگ معادل (Equivalent Tag form) on the دستگاه هندهلد.
2. The operator reads the تگ اول (first tag), which has already been registered.
3. The اطلاعات کالا (Product information) and its associated شماره سریال (serial number) are displayed.
4. The operator presents the تگ دوم (second tag).
5. The device writes the شناسه EPC تگ اول (EPC identifier of the first tag) onto the تراشه تگ دوم (chip of the second tag).
6. After the operation, both tags have the **same EPC identifier (شناسه EPC یکسان)**.

As a result, if either of these two tags is read by an ریدر RFID (RFID reader), the system associates it with the same شماره سریال.

**Important Note:** In the تگ معادل (Equivalent Tag) method, no new serial number is created (سریال جدید ساخته نمی‌شود), and the شناسه فیزیکی تگ دوم (physical identifier of the second tag) is changed to match the first tag's identifier. Therefore, these two tags cannot be distinguished from each other by their EPC identifiers.

### 5.1. When Should Equivalent Tag Be Used? (چه زمانی از تگ معادل استفاده شود؟)

**تگ معادل (Equivalent Tag)** is suitable when the goal is to make دو برچسب فیزیکی (two physical labels) function exactly like یک شناسه واحد (a single identifier).

For example:

- احتمال جدا شدن تگ اصلی (There is a possibility that the original tag may become detached).
- قرار داشتن تگ در معرض آسیب فیزیکی (The tag may be exposed to physical damage).
- دشواری خواندن تگ از برخی زوایا به دلیل شکل کالا (The Product's geometry makes the tag difficult to read from certain angles).
- نیاز به خواندن همان شناسه از چند جهت یا نقطه روی کالا (The same identifier needs to be readable from multiple locations on the Product).

---

## 6. Double Tag (تگ دوگانه) Capability (قابلیت تگ دوگانه)

Another method of identifying a Product using دو تگ RFID (two RFID tags) is available, which differs from تگ معادل (Equivalent Tag).

In this method, both tags retain their own **شناسه EPC مستقل و متفاوت** (independent and different EPC identifiers), but both are associated with the **همان شماره سریال واحد** (same serial number).

To use this capability, the ویژگی **تگ دوگانه (Double Tag)** must be enabled for the relevant Product (فعال بودن روی کالا).

In this case:

1. The operator starts the عملیات رجیستر (Register operation).
2. The system detects that the Product requires دو تگ (two tags).
3. The operator scans the تگ اول (first tag).
4. The operator then scans the تگ دوم (second tag).
5. Both identifiers are associated with the same شماره سریال (serial number).

From that point onward, reading either tag retrieves the information for the same Product.

### 6.1. Difference Between Equivalent Tag and Double Tag (تفاوت تگ معادل و تگ دوگانه)

| ویژگی (Feature) | تگ معادل (Equivalent Tag) | تگ دوگانه (Double Tag) |
|---|---|---|
| تعداد تگ فیزیکی (Number of physical tags) | دو یا بیشتر (Two or more) | حداکثر دو تگ در قابلیت توضیح‌داده‌شده (Maximum of two tags) |
| شناسه EPC (EPC identifier) | یکسان (Identical) | متفاوت (Different) |
| تغییر شناسه تراشه تگ دوم (Changing second tag's chip ID) | بله (Yes) | خیر (No) |
| شماره سریال کالا (Product serial number) | یکسان (Same) | یکسان (Same) |
| روش اجرا (Execution method) | فرم تگ معادل (Equivalent Tag form) | حین عملیات رجیستر (During Register) |
| نیاز به فعال‌سازی روی کالا (Requires enabling on Product) | خیر در فرآیند توضیح‌داده‌شده (No) | بله (Yes) |
| هدف (Purpose) | اشتراک یک شناسه بین دو تگ | حفظ دو شناسه مستقل برای یک کالا |

**Note:** تگ معادل (Equivalent Tag) and تگ دوگانه (Double Tag) are two different capabilities and must not be presented as interchangeable.

---

## 7. Serial Lifecycle and Reusing RFID Tags (چرخه عمر سریال و استفاده مجدد از تگ RFID)

In Silo, the شماره سریال (serial number) and تگ RFID (RFID tag) are two different concepts.

The شماره سریال represents the هویت و تاریخچه (identity and history) of a Product unit, while the تگ RFID is an ابزار شناسایی (identification tool) used to identify that Product.

Some projects use **تگ‌های RFID قابل استفاده مجدد (reusable RFID labels)**.

In these projects:

- An تگ RFID is initially assigned to a شماره سریال.
- The Product goes through its چرخه عمر عملیاتی (operational lifecycle).
- After the lifecycle is completed, the تگ RFID is **آزاد می‌شود (released)**.
- The same tag can then be assigned to another شماره سریال (استفاده مجدد برای سریال جدید).

In this situation, the شماره سریال قبلی حذف نمی‌شود (previous serial number is not deleted) because its تاریخچه تولید، مشخصات و سوابق عملیاتی (production history, specifications, and operational records) must remain traceable (قابل ردیابی).

Only the ارتباط بین تگ و سریال قبلی (association between the tag and the previous serial) is removed so that the tag can be assigned to a new Product.

Therefore, **خالی بودن شناسه RFID یک سریال (an empty RFID identifier for a serial)** does not necessarily mean that the serial has been deleted or was never registered.

### 7.1. Reasons Why a Serial May Have an Empty RFID Identifier (دلایل خالی بودن شناسه RFID یک سریال)

When examining a سریال, it is possible to find that no شناسه RFID (RFID identifier) is currently assigned to it.

This situation can have different causes.

#### 7.1.1. Tag Release After Completion of the Operational Lifecycle (آزاد شدن تگ پس از اتمام چرخه عمر عملیاتی)

In some projects, when a سریال reaches a specific stage of its lifecycle, its تگ RFID is automatically released (به‌صورت خودکار آزاد می‌شود).

In this situation:

- شماره سریال باقی می‌ماند (The serial number remains).
- تاریخچه عملیاتی سریال حفظ می‌شود (The serial's operational history is preserved).
- ارتباط با شناسه RFID حذف می‌شود (The association with the RFID identifier is removed).
- تگ می‌تواند برای سریال دیگری مجدداً استفاده شود (The tag can be reused for another serial).

This does not mean that the سریال has been deleted (حذف نشده است).

#### 7.1.2. Operator Error During Bulk Registration (خطای اپراتور در رجیستر گروهی)

During رجیستر گروهی (bulk registration) of کالاهای کوچک (small Products), several boxes may be placed close to each other (قرارگیری جعبه‌ها کنار هم).

The operator correctly scans the بارکد سریال جعبه دوم (serial barcode of the second box), but because of the برد خوانش ریدر RFID (RFID reader's reading range), the device receives the شناسه تگ از جعبه اول (tag identifier from the first box).

If the operator ignores the هشدار دستگاه (device warning) and confirms the operation, the شناسه تگ may be detached from the first serial and transferred to the second serial.

As a result:

- سریال اول همچنان وجود دارد (The first serial still exists).
- سریال دوم نیز رجیستر شده است (The second serial has also been registered).
- اما یکی از سریال‌ها دیگر شناسه RFID خودش را ندارد (one of the serials no longer has its own RFID identifier).

#### Prevention Measures (اقدامات پیشگیرانه)

- حفظ فاصله مناسب بین کالاها هنگام رجیستر گروهی (Maintain an appropriate distance between Products during bulk registration).
- تنظیم برد یا توان خوانش RFID متناسب با ابعاد کالا و محیط (Adjust the RFID reading range according to Product dimensions and environmental conditions).
- توجه اپراتور به هشدارهای دستگاه (Operators must pay attention to device warnings).
- اطمینان از تطابق بارکد و تگ RFID برای یک کالا پیش از تأیید نهایی (Ensure barcode and RFID tag correspond to the same Product before final confirmation).

---

## 8. Serial Status in the Operational Lifecycle (وضعیت سریال در چرخه عمر عملیاتی)

Each سریال in Silo is assigned to a specific **مقصد عملیاتی (operational destination)**.

The مقصد (destination) can represent different stages of the workflow, for example:

- صدور شناسنامه
- در حال بازسازی
- اتمام بازسازی
- تحویل به مشتری

After each جابه‌جایی موفق (successful movement), the serial's مقصد فعلی (current destination) changes, and its وضعیت (status) is updated according to the نوع مقصد جدید (type of the new destination).

Therefore, وضعیت سریال (serial status) is not merely a general state such as فعال یا غیرفعال (active or inactive); it can indicate the Product's مرحله عملیاتی فعلی (current operational stage).

---

## 9. Freezing a Serial (فریز کردن / مسدودسازی موقت سریال)

The **فریز (Freeze)** capability is used to temporarily block (مسدودسازی موقت) a single سریال or a group of سریال‌ها.

This capability is commonly used in کنترل کیفیت (quality control), بازرسی (inspection), or مدیریت کالاهای دارای مشکل (management of Products with identified issues).

The general process is as follows:

1. یک سریال یا گروهی از سریال‌ها انتخاب می‌شود (A serial or group of serials is selected).
2. دلیل یا توضیحات مسدودسازی ثبت می‌شود (The reason or description for the restriction is recorded).
3. سریال‌ها در وضعیت فریز قرار می‌گیرند (The serials are placed in a frozen state).
4. در صورت فعال بودن کنترل فریز روی یک عملیات، سیستم اجازه جابه‌جایی سریال فریز شده را نمی‌دهد (If Freeze control is enabled for an operation, the system blocks moving a frozen serial).
5. پس از بررسی و رفع مشکل، می‌توان سریال را از حالت فریز خارج یا آنفریز کرد (After resolving the issue, the serial can be unfrozen).

**Important Note:** A سریال فریز شده (frozen serial) is not necessarily prohibited from participating in every operation in the system. Its impact depends on the تنظیمات کنترل‌های نوع عملیات مربوطه (control settings of the relevant Action Type / نوع عملیات).

---

## 10. Quality Control and Product Rejection (کنترل کیفیت و رد شدن کالا)

In Silo, information related to the ارزیابی کیفی یک سریال (quality assessment of a serial) can be recorded through فرآیندهای بازرسی (inspection processes).

If a Product fails a quality assessment (در بازرسی یا کنترل کیفیت رد شود), it may be placed in a **وضعیت قفل (locked state)**.

In this situation, subsequent operations may enforce controls related to the failed quality assessment.

For example, if the **کنترل رد شدن کنترل کیفیت (QC failed / QC faild control)** is enabled for the «ارسال به فروش» operation, a سریال ردشده (rejected serial) will not be allowed to undergo this operation.

A serial may also be inspected multiple times (چندین بار بازرسی شود). In that case, **آخرین نتیجه بازرسی (the latest inspection result)** is available for use in operational controls.

کنترل کیفیت (Quality control) is not necessarily mandatory for every Product or operation. Its requirements depend on the relevant workflow and configuration.

---

## 11. Transferring Part of a Serial's Quantity to Another Serial (انتقال بخشی از مقدار یک سریال به سریال دیگر)

Silo allows بخشی از مقدار یک سریال (part of the quantity associated with one serial) to be transferred to سریال دیگر (another serial).

For example:

- یک بسته شامل ۴۰ عدد کالا است (A package contains 40 items).
- اپراتور قصد دارد ۱۰ عدد از آن را جدا کند (The operator intends to separate 10 items from it).
- این مقدار می‌تواند به یک سریال جدید یا یک سریال موجود منتقل شود (transferred to a new serial or an existing serial).

Another example is a پالت کاشی شامل ۸۰ متر مربع (tile pallet containing 80 square meters), from which ۴۰ متر مربع (40 square meters) are transferred to another serial.

In this situation, the system can preserve the ارتباط بین سریال مبدا و سریال مقصد (relationship between the source serial and destination serial) so that the تاریخچه تفکیک و انتقال مقدار (history of quantity separation and transfer) remains traceable.

This capability is different from سطوح بسته‌بندی (packaging levels) and روابط والد-فرزند (parent-child relationships) between serials.

---

## 12. Product Placement (جانمایی کالا)

In Silo, **جانمایی کالا (Product placement)** can be performed at the سطح سریال (serial level).

This means that the system determines the **مکان فیزیکی یا لوکیشن (physical location or Location)** assigned to each شماره سریال.

This information is used in عملیات‌های انبار (warehouse operations), یافتن محل کالا (Product locating), جمع‌آوری کالا (picking), and کنترل موجودی (inventory control).

اطلاعات لوکیشن / جانمایی (Location information) may also be collected through a دستگاه هندهلد (handheld device) in projects that support this capability. Any additional requirements, such as اطلاعات GPS, depend on the relevant project configuration.

---

## 13. Troubleshooting Product Exit Errors (عیب‌یابی و رفع خطای خروج کالا)

When a user reports that **"سیستم اجازه خروج تگ را نمی‌دهد" (the system does not allow the tag to exit)**, the first step is to determine which عملیات (operation / نوع عملیات) they mean.

The term "خروج" (exit) alone is not sufficient to identify the cause of the error because every movement in Silo is performed through a specific **نوع عملیات (Action Type)**.

For example, the user may be referring to the **«ارسال به فروش»** operation.

After identifying the operation, the following items must be checked:

### 13.1. Product Presence in the Source Warehouse (حضور کالا در انبار مبدا)

Is the سریال located in the انبار مبدا (source warehouse) required by the operation?

If the کنترل حضور در مبدا (source-presence control) is enabled and the Product is located in another warehouse (انبار دیگر), the operation will not be completed.

**راه‌حل (Solution):**

- ابتدا کالا را به انبار مبدا مجاز منتقل کنید (First, move the Product to an authorized source warehouse).
- یا در صورت تأیید، مدیر سیستم کنترل مربوطه را در تنظیمات عملیات بررسی و اصلاح کند (Alternatively, if approved, the system administrator can review and modify the relevant control in the operation settings).

### 13.2. Product Freeze Status (وضعیت فریز کالا)

If the کنترل فریز (Freeze control) is enabled for the operation, a سریال فریز شده (frozen serial) cannot be moved.

**راه‌حل (Solution):**

- علت فریز شدن سریال را بررسی کنید (Investigate the reason for the Freeze).
- در صورت رفع مشکل، سریال را از حالت فریز خارج / آنفریز کنید (If the issue has been resolved, unfreeze the serial).
- در صورت نیاز، مدیر سیستم تنظیمات کنترل عملیات را بررسی کند (If necessary, have the system administrator review the operation control settings).

### 13.3. Quality Control Status (وضعیت کنترل کیفیت / QC)

The Product may not have received تأیید کنترل کیفیت (QC approval) yet, or it may have failed its latest inspection (در آخرین بازرسی رد شده باشد).

If the relevant کنترل QC (QC control) is enabled for the operation, the system will not allow the Product to exit (اجازه خروج نمی‌دهد).

**راه‌حل (Solution):**

- وضعیت بازرسی را بررسی کنید (Check the inspection status).
- فرآیند کنترل کیفیت را تکمیل کنید (Complete the quality-control process).
- در صورت تأیید کالا، نتیجه مناسب را ثبت کنید (If the Product is approved, record the appropriate result).

### 13.4. Other Operational Controls (سایر کنترل‌های عملیاتی)

Each **نوع عملیات (Action Type)** can have its own set of independent controls.

Therefore, the same cause must not be assumed for every خطای خروج (exit error).

The actual cause must be determined from the پیام خطا (error message), وضعیت سریال (serial's status), and کنترل‌های فعال نوع عملیات مربوطه (active controls of the relevant Action Type).

### 13.5. Information Required for Troubleshooting (اطلاعات لازم برای عیب‌یابی)

The following information is important for accurately investigating the issue:

- شماره سریال کالا (Product serial number)
- نام یا کد کالا (Product name or code)
- نام دقیق عملیات موردنظر / نوع عملیات (Exact name of the intended operation)
- انبار مبدا و انبار مقصد (Source and destination warehouses)
- متن دقیق پیام خطای نمایش‌داده‌شده (Exact error message displayed)
- وضعیت فریز و کنترل کیفیت کالا (Product Freeze and quality-control status)

---

## 14. Inference Limitations and Operational Principles for Registration, Tagging, and Serial Lifecycle (محدودیت‌های استنتاج)

The following facts and boundaries apply to رجیستر (registration), تگ‌گذاری (tagging), and مدیریت چرخه عمر سریال (serial lifecycle management):

- **Separation of operational events:** صدور سریال (Serial issuance), ایجاد رکورد چاپ (creation of a print record), چاپ فیزیکی (physical printing), قرائت RFID (RFID reading), رجیستر تگ (tag registration), and ورود به انبار (warehouse entry) are separate events, and completion of each is established only when the result of the relevant operation is verified.

- **Distinction between registration forms:** «ثبت با کد کالا» and «ثبت با کد کالا و سریال» are distinct forms and are not equivalent.

- **Distinction of reading modes:** Multi-tag and Single-tag define روش خواندن تگ (tag-reading behavior), rather than روش‌های تولید سریال or حالت‌های آنلاین/آفلاین.

- **Distinction of identification methods:** رجیستر مبتنی بر بارکد (Barcode-based registration) and رجیستر RFID (RFID registration) are different methods, and not every registration process requires reading an RFID tag.

- **Distinction between Equivalent Tag and Double Tag:** تگ معادل (Equivalent Tag) uses the same EPC identifier on multiple physical tags, whereas تگ دوگانه (Double Tag) associates two different EPC identifiers with one serial number.

- **Distinction between registration and warehouse movement:** Successful رجیستر (registration) does not prove that the Product has entered a warehouse or completed a warehouse operation.

- **Project-specific operational requirements:** Requirements such as دریافت GPS (GPS collection), کنترل کیفیت (quality control), انبار مقصد (destination warehouse information), and اسناد مبنا (source documents) are project-specific rather than universal requirements.

- **Permissions and record status constraints:** Not every سریال یا تگ can be ویرایش، چاپ مجدد، تغییر یا ابطال (edited, reprinted, changed, or canceled) at every stage, as this depends on permissions and record status.

- **Version and configuration dependencies:** When behavior depends on the پروژه (project), نسخه (version), دسترسی‌ها (permissions), or پیکربندی (configuration) and reliable information is unavailable, that limitation remains explicitly unresolved and cannot be filled in by guessing.
 
- **Offline collection versus completed registration:** Reading or collecting tag information آفلاین (offline) does not, by itself, prove that رجیستر (registration) has been completed or همگام‌سازی شده (synchronized) with the central system.
 
- **Basis for identifying exit error causes:** Identifying the cause of an exit error requires knowing the exact نوع عملیات (Action Type); when the cause remains unclear, determining the cause relies on the serial's actual status, the error message, and the active controls of that operation.
 
- **Confirmation based on verified results:** An operation's success is established only when its completion has been confirmed through reliable system information.

---

## 15. Summary of Capabilities

When answering users, the agent must distinguish between:

- An existing system capability.
- A capability whose availability or behavior depends on configuration.
- A technical or operational limitation.
- A capability that is planned for a future enhancement but has not yet been implemented.

Details that have not been confirmed by the available knowledge must not be stated as facts.

The agent must explain the difference between قرائت تگ (tag reading), رجیستر تگ (registration), and حرکت انبار (warehouse movement), identify the relevant روش و فرم رجیستر (registration method and form), and consider the project's workflow and configuration before describing system behavior.