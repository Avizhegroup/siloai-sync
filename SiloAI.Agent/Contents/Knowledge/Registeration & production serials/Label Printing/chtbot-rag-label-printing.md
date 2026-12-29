# Silo Knowledge Base — چاپ لیبل و قالب‌های چاپ (Label Printing & Print Templates)

## 1. Document Purpose and Scope (هدف و محدوده سند)

This document describes Silo capabilities in the following areas:

- چاپ اولیه (Initial printing), چاپ مجدد (reprinting), and انتخاب قالب چاپ (print template selection)
- پشتیبانی از قالب‌های FastReport (فست‌ریپورت), ZPL, and ZMin
- انتخاب پرینتر / چاپگر (Printer selection), محل ذخیره فایل قالب‌های چاپ (print template file storage), and فیلتر کردن قالب‌های مرتبط (filtering of relevant templates)

This document focuses on capability logic and usage conditions, rather than introducing implemented projects or specific industries.

---

## 2. Initial Printing and Reprinting (چاپ اولیه و چاپ مجدد)

### 2.1. Initial Printing (چاپ اولیه)

چاپ اولیه (Initial printing) is part of the صدور سریال (serial issuance) workflow. During this process, the سریال (serial) and its associated information are sent to an appropriate قالب چاپ (template) for printing.

In the described architecture, چاپ اولیه (initial printing) is performed through two main paths:

- نسخه ویندوز (Windows application)
- نسخه وب (Web application), through the «مدیریت عملیات چاپ» form

### 2.2. Reprinting (چاپ مجدد / چاپ دوباره)

چاپ مجدد (Reprinting) takes place when a سریال (serial) has already been created or registered and the user wants to print its لیبل (label) or برگه مشخصات (specification sheet) again.

چاپ مجدد (Reprinting) is provided in both the نسخه ویندوز (Windows) and نسخه وب (Web) versions.

In the نسخه ویندوز (Windows version), the گزینه چاپ مجدد (reprint option) receives the شماره سریال (serial number), after which the قالب چاپ (print template) is selected and the printing operation is performed.

In the نسخه وب (Web version), the «مدیریت عملیات چاپ» form allows users to search by شماره سریال (serial number). The system identifies the کد عملیات (operation code) associated with that serial and then makes the relevant templates available to the user.

The قالب چاپ مجدد (reprint template) does not necessarily have to be the same as the original print template. Other templates may also be selected, provided they are available for the relevant form and scenario.

### 2.3. Print Status and Number of Prints (وضعیت چاپ و تعداد دفعات چاپ)

In some workflows, the وضعیت چاپ (print status) and the تعداد دفعات چاپ (number of print attempts) can also be tracked. However, a distinction must be made between **صدور سریال (serial issuance)**, **آماده‌سازی عملیات چاپ (print operation preparation)**, and **چاپ فیزیکی موفق (successful physical printing)**. Preparing a print operation or recording a print request does not, by itself, prove that the لیبل (label) was actually printed.

---

## 3. Print Templates in the Windows Version (قالب‌های چاپ در نسخه ویندوز)

### 3.1. Concept of a Print Template (مفهوم قالب چاپ)

A قالب چاپ (print template) defines how data and printable elements are arranged on a لیبل (label) or برگه (sheet) and how they are converted into a printable output.

Three main template structures were discussed for the نسخه ویندوز (Windows application):

- FastReport (فست‌ریپورت)
- ZPL
- ZMin

These templates differ in their design methods, command delivery mechanisms, and output types.

### 3.2. FastReport (قالب فست‌ریپورت)

FastReport (فست‌ریپورت) is a tool for visually designing print templates (طراحی بصری / گرافیکی قالب چاپ).

With this approach, the designer can place report or label elements in the design environment and define their layout.

According to the session explanations, FastReport templates in the نسخه ویندوز (Windows application) can be used for two output paths:

- ارسال مستقیم به پرینتر / چاپگر (Sending output directly to a printer)
- تولید فایل PDF (Generating a PDF file)

In the PDF workflow, FastReport generates the document structure, and the resulting فایل PDF is made available to the user for viewing or printing.

### 3.3. ZPL and Zebra Printers (قالب ZPL و پرینترهای زبرا)

**ZPL is a زبان دستور چاپ (print command language) used by پرینترهای زبرا (Zebra printers) and devices compatible with this language.**

ZPL stands for Zebra Programming Language. With this approach, the قالب چاپ (print template) is defined as دستورات متنی (text-based commands). Unlike the طراحی بصری (visual design) approach used by FastReport, the position and properties of printable elements are specified through دستورات زبان چاپ (print-language commands).

Elements that can be defined in a ZPL template include:

- موقعیت عناصر روی لیبل (Element positions on the label)
- ابعاد و چیدمان عناصر (Element dimensions and layout)
- متن قابل چاپ (Printable text)
- بارکد (Barcodes)
- تصاویر و سایر عناصر پشتیبانی‌شده توسط پرینتر (Images and other elements supported by the printer)

In the نسخه ویندوز (Windows application), ZPL template files are stored in a folder named `ZPLFormats`. These files usually contain text-based printing commands.

To use a ZPL template, the پرینتر (printer) must support ZPL or the relevant commands. سازگاری پرینتر و قالب (Printer and template compatibility) must be verified; not every printer can necessarily execute every ZPL template.

**Important:** ZPL is the name of a زبان دستور چاپ / فرمت قالب (print command language/template format), not a generic name for all printers. Zebra (زبرا) is a manufacturer and a family of printers. Compatibility with ZPL must be verified based on the مدل دستگاه (device model) and its supported capabilities.

### 3.4. ZMin (قالب ZMin)

ZMin is another قالب چاپ (print template) structure discussed for the نسخه ویندوز (Windows application).

Like ZPL, this template is stored as دستورات متنی (text-based commands) and is used with پرینترهایی که از این پروتکل پشتیبانی می‌کنند (printers that support the relevant protocol or command structure).

Files for this template type are stored in the `ZMinFormats` folder.

During the session, ZMin was described as similar to ZPL in that its templates are text-based and define printable elements through commands. The exact command syntax and compatibility with different printer models must be verified against the actual ZMin implementation.

It must not be assumed that every printer compatible with ZPL also supports ZMin (پشتیبانی از ZPL به معنای پشتیبانی از ZMin نیست).

### 3.5. Differences Between FastReport, ZPL, and ZMin (تفاوت قالب‌های FastReport، ZPL و ZMin)

**FastReport (فست‌ریپورت):** A template designed using a ابزار طراحی بصری (visual design tool). In supported workflows, it can produce خروجی مستقیم پرینتر (direct printer output) or a فایل PDF (PDF file).

**ZPL:** A قالب متنی (text-based template) containing دستورات چاپ (print commands) for printers that support ZPL, including compatible پرینترهای زبرا (Zebra printers).

**ZMin:** A قالب متنی (text-based template) based on دستورات چاپ (print commands) for devices or implementations that support ZMin.

انتخاب قالب (Template selection) depends on the نوع پرینتر (printer type), its capabilities, the required label structure, and the روش خروجی (output method).

### 3.6. Difference Between a Print Template File and a Report Template (تفاوت فایل قالب چاپ و قالب گزارش)

A قالب چاپ (print template) and a قالب گزارش (report template) are different concepts and must not be confused.

A قالب چاپ (print template) may be a فایل FastReport, a فایل Stimulsoft (استیمول‌سافت), or a collection of text-based commands such as ZPL or ZMin.

These templates are defined as files or storable content. A گزارش (report), by contrast, may have a different purpose and structure.

When documenting or troubleshooting an issue, it must be clarified which type of template is meant.

---

## 4. Storage Locations for Print Template Files (محل ذخیره فایل‌های قالب چاپ)

### 4.1. FastReport Files (فایل‌های FastReport)

In the نسخه ویندوز (Windows application), فایل‌های FastReport are stored in the `PrintFormats` folder at the application's root directory (پوشه اصلی برنامه).

### 4.2. ZPL Files (فایل‌های ZPL)

Text files containing دستورات ZPL are stored in the `ZPLFormats` folder.

### 4.3. ZMin Files (فایل‌های ZMin)

Text files containing دستورات ZMin are stored in the `ZMinFormats` folder.

### 4.4. Stimulsoft Files in the Web Version (فایل‌های Stimulsoft در نسخه وب)

In the نسخه وب (Web version), قالب‌های چاپ (print templates) are designed using Stimulsoft (استیمول‌سافت) and registered or uploaded through the «مدیریت قالب‌های چاپ» form in the system.

According to the session explanations, the system stores template files in a folder named `Reports`.

The physical storage location (مسیر فیزیکی ذخیره‌سازی) must be verified for each environment based on its installation structure and configuration.

---

## 5. Printer Selection in the Windows Version (انتخاب پرینتر / چاپگر در نسخه ویندوز)

### 5.1. Default Printer (پرینتر پیش‌فرض)

A پرینتر پیش‌فرض (default printer) can be specified in the نسخه ویندوز (Windows application's) settings.

If no پرینتر اختصاصی (dedicated printer) has been assigned to the selected قالب (template), the system can use the پرینتر پیش‌فرض (default printer).

### 5.2. Dedicated Printer for Each Template (پرینتر اختصاصی برای هر قالب)

A پرینتر اختصاصی (dedicated printer) can also be assigned to each قالب چاپ (print template).

For example, if several پرینترها (printers) are available, different templates can be associated with different printers so that each template is sent to an appropriate device.

### 5.3. Printer Selection Conditions (شرایط انتخاب پرینتر)

انتخاب پرینتر (Printer selection) must be compatible with the نوع قالب (template type) and the قابلیت‌های دستگاه (device's capabilities).

For example, a قالب ZPL must be sent to a پرینتر (printer) that supports the relevant commands. Selecting an incompatible printer may result in an incorrectly printed label or misinterpreted commands.

---

## 6. Multiple Templates for One Serial (چند قالب چاپ برای یک سریال)

Silo supports scenarios in which more than one قالب چاپ (print template) is required for a single شماره سریال (serial number).

For example, a single سریال (serial) may require:

- A لیبل / برچسب (label) containing اطلاعات شناسایی (identification information)
- A برگه مشخصات در سایز A4 (specification sheet in A4 format)
- Another sheet in A5 format (برگه A5) with a different template or different information

Therefore, one شماره سریال (serial number) is not necessarily limited to a single قالب چاپ (print template).

In the نسخه ویندوز (Windows application), available templates may include FastReport, ZPL, and ZMin. The اپراتور (operator) can select the required template, and چاپ (printing) is performed through the پرینتر پیش‌فرض (default printer) or the پرینتر اختصاصی (printer assigned to that template).

The availability of each template depends on the تنظیمات سیستم (system settings) and its association with the relevant workflow.

---

## 7. Relationship Between Print Templates and Serial Information (ارتباط قالب‌های چاپ با اطلاعات سریال و کالا)

### 7.1. Filtering Templates Based on Product or Serial Information (فیلتر قالب‌ها بر اساس اطلاعات کالا یا سریال)

The system can be configured to display قالب‌های مرتبط (templates relevant) to the سریال (serial) or اطلاعات کالا (product information).

For example, if a template is defined for a specific برند (brand) or دسته‌بندی (category), the associated information can be used to restrict the list of templates displayed.

As a result, instead of displaying every available template, the system can suggest only templates relevant to the data associated with that serial, provided that the corresponding template association and filtering rules have been implemented.

### 7.2. Association Through the Template Name (اتصال از طریق نام قالب)

During the session, it was explained that this association can be implemented through کلیدها، شناسه‌ها یا نمادها (keys, identifiers, or symbols) defined in the نام قالب (template name).

With this approach, the internal content of the فایل قالب (template file) does not necessarily need to be changed. Association information may be included in the نام فایل یا عنوان قالب (file name or template title), allowing the system to identify relevant templates based on that information.

The exact naming conventions and identification rules must be determined from the actual system configuration and implementation. A specific naming pattern must not be presented as a definitive system standard without verification.

---

## 8. Print Management in the Web Version (مدیریت عملیات چاپ در نسخه وب)

### 8.1. «مدیریت عملیات چاپ» Form (فرم مدیریت عملیات چاپ)

In the نسخه وب (Web version), the «مدیریت عملیات چاپ» form is available for selecting a سریال (serial) and executing the فرآیند چاپ (printing workflow).

The کلید سیستمی (system key) for this form is `Print Management`. The عنوان نمایشی (title displayed to users) may be configurable; therefore, the displayed title and the system key must not automatically be assumed to be identical.

### 8.2. Stimulsoft Templates (قالب‌های استیمول‌سافت)

In the نسخه وب (Web version), قالب‌های چاپ (print templates) are designed using Stimulsoft Reports (استیمول‌سافت).

Designing a template file alone is not sufficient to make it available for use. The قالب (template) must be registered in the system through the «مدیریت قالب‌های چاپ» form and associated with the relevant form, such as `Print Management` («مدیریت عملیات چاپ»).

During this process, information such as the فایل قالب (template file) and its فرم هدف (target form) is specified.

Once the template is associated with the form, the system can display templates linked to that form when the عملیات چاپ (printing operation) is executed.

#### 8.2.1. Accessing the Print Template Management Form (دسترسی به فرم مدیریت قالب‌های چاپ)

In the نسخه وب (Web version), قالب‌های چاپ (print templates) are registered and managed through a dedicated form used for storing and accessing print templates.

The displayed name of this form may differ between projects. Therefore, the form must not be identified by one fixed title across all Silo projects.

#### 8.2.2. Registering a Print Template (ثبت قالب چاپ جدید)

To register a new قالب چاپ (print template), the user must complete the following information:

- **عنوان قالب (Template Title):** A title must be assigned to the print template. This title is used to identify the template in the system.
- **آدرس فایل (File Address):** The address of the template file must be entered in the آدرس فایل (File Address) field. The template file is stored in the `Reports` folder.
- **نوع عملیات (Operation Type):** An نوع عملیات (operation type) can be specified for each print template.
- **فرم‌ها / صفحات هدف (Target Forms / Pages):** The user must select the pages or forms in which the print template should be displayed. This determines where the template is available for selection.

After completing the required information, the user clicks **ذخیره (Save)** to register the print template.

#### 8.2.3. Form Controls (دکمه‌ها و کنترل‌های فرم)

The فرم مدیریت قالب‌های چاپ (print template management form) provides the following controls:

- **بروزرسانی / رفرش (Refresh):** Refreshes the information entered in the form.
- **ذخیره (Save):** Saves the entered print template information.
- **لیست قالب‌ها (Template List):** A دکمه خاکستری با آیکون لیست (gray button with a list icon) allows the user to view previously registered print templates.

#### 8.2.4. Viewing and Editing Registered Templates (مشاهده، ویرایش و حذف قالب‌های ثبت‌شده)

By clicking the gray **لیست قالب‌ها (Template List)** button with the list icon, users can view the قالب‌های چاپ (print templates) that have already been registered in the system.

Users can select an existing template and ویرایش (edit) its information when necessary.

The available templates and their visibility depend on the forms or pages associated with each template.

Users can also حذف (delete) an existing print template when necessary.

### 8.3. Printing Workflow in the Web Version (مراحل چاپ در نسخه وب)

The general workflow is as follows:

1. The required سریال (serial) is selected or searched for.
2. Templates registered and associated with the «مدیریت عملیات چاپ» form are displayed.
3. The user selects the required قالب (template).
4. A خروجی PDF (PDF output) is generated.
5. The user views and prints the فایل PDF using standard document viewing and printing tools.

### 8.4. Limitations on Direct Printer Connectivity in the Web Version (محدودیت اتصال مستقیم به پرینتر در نسخه وب)

In the state described during the session, the نسخه وب (Web version) does not communicate directly with the پرینتر / چاپگر (printer) to perform physical printing. Instead, the print output is provided as a **فایل PDF (PDF)**.

Therefore, ارسال مستقیم دستورات ZPL یا ZMin به پرینتر (direct transmission of ZPL or ZMin commands to a printer) must not be assumed to be supported by the Web form. Direct printing and these template formats were described for the نسخه ویندوز (Windows version), whereas the Web workflow uses قالب‌های Stimulsoft (Stimulsoft templates) and تولید PDF (PDF generation).

---

## 9. Bluetooth Jet Printers and Printing from Android (جت پرینتر بلوتوثی و چاپ از اندروید)

A **جت پرینتر (jet printer)** is a device used for direct printing on various surfaces, such as کاشی، سنگ یا شیشه (tiles, stone, or glass). Some models support **اتصال بلوتوث (Bluetooth connectivity)**.

During the session, the need to send print commands for a serial generated on اندروید (Android) directly to a جت پرینتر بلوتوثی (Bluetooth jet printer) was discussed.

This capability was described as a **شکاف فنی و برنامه توسعه آینده (technical gap and planned future enhancement)**, rather than a generally operational capability in the current state (در وضعیت فعلی به‌صورت عمومی عملیاتی نیست).

Therefore:

- Generating or receiving a سریال on اندروید (Android) must not be treated as equivalent to supporting چاپ لیبل در اندروید (label printing on Android).
- چاپ مستقیم روی جت پرینتر بلوتوثی (Direct printing to a Bluetooth jet printer) is not a completed, generally available capability in the state described.
- For چاپ مستقیم از اندروید (direct printing from Android), the development status and compatibility with the specific device must be verified separately.

---

## 10. Differences Between the Windows, Web, and Android Versions in Printing (تفاوت نسخه‌های ویندوز، وب و اندروید در چاپ)

### نسخه ویندوز (Windows Version)

- Support for قالب‌های FastReport، ZPL و ZMin (FastReport-, ZPL-, and ZMin-based printing workflows) in relevant scenarios
- تولید فایل PDF through FastReport
- Ability to select a پرینتر پیش‌فرض (default printer)
- Ability to assign a پرینتر اختصاصی (dedicated printer) to each template
- Ability to use چند قالب برای یک سریال (multiple templates for one serial)
- قابلیت چاپ مجدد (Reprinting capability)
- Storage of templates in designated application folders (`PrintFormats`، `ZPLFormats`، `ZMinFormats`)

### نسخه وب (Web Version)

- Use of Stimulsoft Reports (استیمول‌سافت) to design print templates
- Registration of templates («مدیریت قالب‌های چاپ») and association with the «مدیریت عملیات چاپ» form
- تولید خروجی PDF (PDF output generation) for printing
- چاپ مجدد (Reprinting) through the «مدیریت عملیات چاپ» form
- عدم اتصال مستقیم به پرینتر (No direct printer connectivity) in the state described during the session

### نسخه اندروید (Android Version)

- Support for سناریوهای صدور سریال آنلاین و آفلاین (online and offline serial issuance scenarios) according to configuration
- Ability to record requests for later transmission to the server in حالت آفلاین (offline mode)
- Ability to generate serials locally (تولید محلی سریال) in scenarios using SQLite formulas
- عدم پشتیبانی تکمیل‌شده و عمومی از چاپ لیبل (No generally available, completed label-printing support) in the state described
- چاپ مستقیم روی جت پرینتر بلوتوثی (Direct printing to Bluetooth jet printers) identified as a برنامه توسعه آینده (planned future enhancement)

This comparison reflects the capabilities described during the session. Any subsequent software changes must be verified against the actual version in use.

---

## 11. Guidelines for the Agent When Answering User Questions (راهنمای پاسخگویی ایجنت)

### 11.1. Questions About Zebra Printers (سؤال درباره پرینتر زبرا)

If the user asks about a پرینتر زبرا (Zebra printer) or a قالب ZPL (ZPL template), explain that ZPL is a زبان دستور چاپ (print command language) used by پرینترهای زبرا and compatible devices. In the نسخه ویندوز (Windows version), ZPL template files are stored in the `ZPLFormats` folder.

If a specific مدل پرینتر (printer model) is mentioned, do not definitively confirm پشتیبانی از ZPL (ZPL support) without reliable information about that model and its compatibility.

### 11.2. Questions About the Difference Between ZPL and FastReport (تفاوت ZPL و FastReport)

Explain that FastReport (فست‌ریپورت) is a ابزار طراحی بصری قالب (visual template design tool) that supports چاپ مستقیم (direct printing) or تولید PDF (PDF generation) in supported workflows. ZPL, by contrast, is a قالب متنی دستوری (text-based template format built around print commands) for compatible printers.

These approaches differ in طراحی قالب (template design), سازگاری پرینتر (printer compatibility), and تولید خروجی (output generation).

### 11.3. Questions About Print Template File Locations (محل ذخیره فایل‌های قالب چاپ)

- FastReport in the نسخه ویندوز: `PrintFormats`
- ZPL in the نسخه ویندوز: `ZPLFormats`
- ZMin in the نسخه ویندوز: `ZMinFormats`
- Stimulsoft templates in the نسخه وب: `Reports`, according to the session explanations

If the question concerns the exact installation path (مسیر دقیق نصب) or an actual file in a specific environment, inspect that environment's configuration rather than guessing the full path.

### 11.4. Questions About Printing from the Web Version (چاپ از نسخه وب)

Explain that, in the state described, the نسخه وب (Web version) uses قالب‌های Stimulsoft (Stimulsoft templates) and generates خروجی PDF (PDF output). Physical printing is performed using standard PDF viewing and printing tools.

Do not confirm ارسال مستقیم دستورات به پرینتر (direct command transmission to the printer) unless there is evidence of a subsequent implementation change.

### 11.5. Questions About Printing from Android (چاپ از نسخه اندروید)

Generating a سریال on اندروید (Android) does not mean that چاپ مستقیم (direct printing) is supported. In the state described, printing is available through the نسخه ویندوز (Windows) and نسخه وب (Web) versions, while ارسال مستقیم دستورات چاپ به جت پرینتر بلوتوثی در اندروید (direct transmission of print commands to a Bluetooth jet printer on Android) was identified as a برنامه توسعه آینده (planned future enhancement).

### 11.10. Questions About Reprinting (سؤال درباره چاپ مجدد)

Explain that چاپ مجدد (reprinting) is used for a سریال (serial) that has already been created or registered. Reprinting workflows have been described for both the نسخه ویندوز (Windows) and نسخه وب (Web) versions, and the user can select an available قالب (template).

---

## 12. Inference Limitations and Rules for Preventing Incorrect Answers (محدودیت‌های استنتاج و جلوگیری از پاسخ اشتباه)

1. آماده‌سازی عملیات چاپ (Preparing a print operation) does not, by itself, mean that چاپ فیزیکی (physical printing) has succeeded.

2. تولید سریال در اندروید (Generating a serial on Android) does not, by itself, mean that چاپ مستقیم در اندروید (direct printing on Android) is supported.

3. The existence of a قالب ZPL does not mean that all مدل‌های پرینتر (printer models) are compatible with ZPL.

4. A printer's support for ZPL does not imply support for ZMin (پشتیبانی از ZPL به معنای پشتیبانی از ZMin نیست).

5. The paths and folder names listed in this document (`PrintFormats`، `ZPLFormats`، `ZMinFormats`، `Reports`) are those mentioned during the session. To provide the complete path on a specific server, the installation environment must be inspected.

6. Capabilities that are planned or have known technical gaps, such as چاپ مستقیم از اندروید به جت پرینتر بلوتوثی (direct printing from Android to a Bluetooth jet printer), must not be presented as definitively operational.

7. Implementation details not specified in this document, such as the exact file-naming convention used for فیلتر هوشمند قالب‌ها (intelligent template filtering), must not be filled in by guessing.

8. صدور سریال (Serial issuance), ایجاد رکورد چاپ (creation of a print record), چاپ فیزیکی (physical printing), قرائت تگ RFID (RFID reading), رجیستر تگ (tag registration), and ورود به انبار (warehouse entry) are separate events. Completion must be confirmed only on the basis of a reliable result for the relevant operation.

9. If behavior depends on the پروژه (project), نسخه (version), دسترسی‌ها (permissions), or پیکربندی (configuration), and reliable information is unavailable, explicitly state this limitation. Do not fill in the missing details by guessing.

---

## 13. Summary of Capabilities (جمع‌بندی قابلیت‌های چاپ)

For چاپ (printing), the نسخه ویندوز (Windows version) supports قالب‌های FastReport، ZPL و ZMin. ZPL is a زبان دستور چاپ (print command language) for پرینترهای زبرا (Zebra printers) and compatible devices. Template files are stored in the `PrintFormats`, `ZPLFormats`, and `ZMinFormats` folders. Other capabilities discussed include selecting a پرینتر پیش‌فرض (default printer) or assigning a پرینتر اختصاصی (dedicated printer) to a template, using چند قالب برای یک سریال (multiple templates for one serial), and چاپ مجدد (reprinting).

The نسخه وب (Web version) uses قالب‌های Stimulsoft (Stimulsoft templates) and, in the state described, provides خروجی PDF (PDF output). اتصال مستقیم به پرینتر (Direct printer connectivity) is not available in this version as described. چاپ لیبل از طریق اندروید (Label printing through Android) is also not considered a generally operational capability in the state covered by the session; چاپ مستقیم روی جت پرینتر بلوتوثی (direct printing to a Bluetooth jet printer) was identified as a برنامه توسعه آینده (planned future enhancement).

When answering users, the agent must always distinguish between existing capabilities, configuration-dependent capabilities, technical limitations, and planned future enhancements. Details that have not been confirmed by the available knowledge must not be presented as established facts.