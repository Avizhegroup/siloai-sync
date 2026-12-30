# Silo – Product and Product Management Business Concepts (مفاهیم کسب‌وکاری کالا و مدیریت کالا)

## 1. What is a Product? (کالا / محصول چیست؟)

A **کالا / محصول (Product)** in Silo represents a defined type of item that can be registered, identified, tracked, and managed within the system.

Before a سریال (serial) or تگ (tag) can be registered, the corresponding کالا / محصول (Product) must already exist in Silo (تعریف کالا پیش‌نیاز ثبت سریال و رجیستر تگ است).

A Product contains the information needed to identify and classify the item and may also contain information about how that item is measured, packaged, or technically described.

In simple terms:

**Product (کالا / محصول) = The definition and characteristics of an item managed in Silo**

---

## 2. Product Code (کد کالا)

**کد کالا (Product Code)** is the primary identifier (شناسه اصلی) of a Product.

It is used to identify the Product when registering or processing serialized items (اقلام دارای سریال).

The کد کالا (Product Code) connects a registered serial to the corresponding Product definition and its characteristics.

Product-related information may include:

- نوع کالا (Product Type)
- برند (Brand)
- سایز کالا (Size)
- گروه کالا (Group)
- طبقه کالا (Class)
- واحد اندازه‌گیری (Unit of measurement)
- Other Product characteristics

Whenever possible, the کد کالا (Product Code) should be consistent with the code used in the organization's سیستم حسابداری (accounting) or ERP system to maintain consistency between systems.

---

## 3. Product Type (نوع کالا)

**نوع کالا (Product Type)** is used to classify Products into business categories.

For example:

- مواد اولیه
- کالای نیمه‌ساخته
- محصول نهایی

نوع کالا (Product Type) helps distinguish different categories of Products and can also be used to determine which operations (عملیات‌ها) are applicable to a Product.

The exact Product Types available depend on the project configuration.

---

## 4. Product Base Information (اطلاعات پایه کالا)

A Product can have several basic classification attributes (ویژگی‌های پایه کالا).

Common examples include:

- نوع کالا (Product Type)
- برند (Brand)
- گروه کالا (Group)
- طبقه کالا (Class)
- سایز کالا (Size)
- زیرگروه کالا (Subgroup)
- درجه کیفیت (Quality)
- واحد اندازه‌گیری (Unit of measurement)
- وضعیت (Status)

These attributes help users classify, identify, search, and manage Products.

The standard Product structure contains predefined attributes. Project-specific terminology may change how these attributes are presented, but this does not necessarily mean that new standard attributes have been added.

Technical specifications that vary by Product can also be maintained separately as اطلاعات فنی (technical information).

---

## 5. Project-Specific Product Terminology (اصطلاحات اختصاصی کالا در پروژه‌ها)

Silo can use different business terminology for the same underlying Product concept depending on the project.

For example, a concept related to **سایز کالا (Size)** may be displayed as:

- سایز
- عرض کالا
- گراماژ
- نوع سوخت

The appropriate meaning depends on the project. For example, in an automotive project, some standard Product attributes may be presented using vehicle-related terms.

The terminology shown to users does not necessarily change the underlying Product concept or structure.

The assistant must interpret these terms according to the documented configuration of the relevant project.

---

## 6. Product Search (جستجوی کالا)

Silo provides جستجوی کالا (Product search) capabilities so users can find the required Product without manually browsing through all Products.

Depending on the available configuration, Products may be searched using information such as:

- کد کالا (Product Code)
- عنوان کالا (Product Title)
- کد فنی (Technical Code)
- نوع کالا (Product Type)
- برند (Brand)
- Other Product attributes

جستجوی کالا (Product search) is particularly useful when selecting the correct Product during ثبت سریال (serial registration) or other operational processes.

---

## 7. Technical Code (کد فنی)

A **کد فنی (Technical Code)** is an additional identifier (شناسه کمکی / کد اختصاری) used to identify or search for a Product.

It may be shorter or more familiar to employees than the official کد کالا (Product Code).

For example, a Product may have a long official Product Code while employees commonly recognize it using a shorter کد فنی (Technical Code) such as `2142`.

- **کد کالا (Product Code):** The primary identifier of the Product.
- **کد فنی (Technical Code):** An additional identifier that may be more convenient or familiar to users.

The Technical Code's format, required status, and usage depend on the project configuration. It is not necessarily shorter than the Product Code and does not necessarily represent a manufacturer part number or model number.

### Important Distinction: Technical Code vs. Technical Information (تفاوت کد فنی و اطلاعات فنی)

**کد فنی (Technical Code)** identifies or helps users find a Product.

**اطلاعات فنی (Technical Information)** describes the Product's technical characteristics, such as voltage, power, length, width, or other specifications.

For example:

- `2142` → کد فنی (Technical Code)
- Length `100` and Width `50` → اطلاعات فنی (Technical Information)

Features such as «همانند» and «بازیابی اطلاعات فنی» are separate Product-management features and should not be treated as part of the definition of کد فنی (Technical Code).

---

## 8. Product Title (عنوان کالا / نام محصول)

A Product may have an **عنوان کالا / نام محصول (Product Title)** or descriptive name that helps users identify it.

The عنوان کالا (Product Title) can be based on the Product's characteristics and, depending on the project configuration, may be generated automatically (تولید خودکار).

A Product may also have an عنوان انگلیسی (English title) where supported.

---

## 9. Automatic Product Code or Title Generation (تولید خودکار کد کالا یا عنوان کالا)

Silo can support automatic generation (ساخت / تولید خودکار) of کد کالا (Product Codes) or عنوان کالا (Product Titles) based on predefined rules.

Instead of manually entering the complete value, the user may select the required Product characteristics and the system can generate the corresponding code or title.

For example, the generation process may use attributes such as:

- سایز کالا (Size)
- برند (Brand)
- طبقه کالا (Class)
- گروه کالا (Group)
- Other Product attributes

This can help reduce data-entry errors and standardize Product identification and naming.

The exact generation rules depend on the project configuration.

---

## 10. Product Quantity (مقدار کالا / تعداد)

**مقدار (Quantity)** represents the amount associated with a Product or its registered packaging unit.

Depending on the Product and project, quantities may represent:

- A number of pieces (تعداد عدد)
- A number of cartons or other packages (تعداد کارتن یا بسته)
- A measurable amount, such as square meters or weight (مقدار قابل اندازه‌گیری مانند متراژ / متر مربع یا وزن)

Some Products are managed by count only (فقط تعدادی). Others require both a count and a measurable quantity (هم تعداد و هم مقدار/متراژ).

For example, a tile pallet (پالت کاشی) may be tracked by the number of cartons (تعداد کارتن) it contains and the total area (متراژ کل) of the tiles.

The meaning of مقدار (Quantity) depends on how the Product is defined and measured in the project.

---

## 11. Default Quantity (مقدار پیش‌فرض)

A Product can have a configured **مقدار پیش‌فرض (Default Quantity)**.

When a serial or packaging unit is registered, the system may use this value as the initial quantity for that unit.

The operator may adjust/modify the quantity (ویرایش یا تغییر مقدار) when the actual amount differs from the standard value, where the process permits it.

For example, a standard pallet may contain a defined quantity, while a partially filled pallet contains less.

**مقدار پیش‌فرض (Default Quantity) = The standard quantity initially assigned to a registered unit.**

It does not necessarily mean that every registered unit must have exactly that quantity.

---

## 12. Primary Unit, Second Unit, and Packaging Quantity (واحد اصلی، واحد دوم و مقدار بسته)

Some Products need to be represented using two related units of measurement (دو واحد اندازه‌گیری).

For example:

- **واحد اصلی (Primary Unit):** Carton (کارتن)
- **واحد دوم (Second Unit):** Square meter (متر مربع)

A Product may also define how many second units are contained in a standard package or handling unit.

These concepts must be distinguished:

- **مقدار هر واحد دوم (Value per Second Unit):** The amount represented by one second unit.
- **تعداد در بسته (Count in Pack):** The number of second units in the standard package.
- **مقدار بسته (Pack Value):** The total amount represented by one standard package or registered unit.

### Example: Tiles (مثال کاشی)

Suppose one carton contains `1.5 m²` of tiles and a standard pallet contains `45` cartons.

- Value per carton (مقدار هر کارتن / واحد دوم): `1.5 m²`
- Cartons per pallet (تعداد کارتن در بسته / پالت): `45`
- Total standard pallet quantity (مقدار بسته / پالت استاندارد): `67.5 m²`

Calculation:

`1.5 × 45 = 67.5 m²`

The system can use the standard مقدار بسته (Pack Value) as the initial quantity for a newly registered pallet. If the last pallet contains only `20 m²`, its actual quantity may differ from the standard value where the process allows an override.

Other packaging defaults, such as وزن (weight) or حجم (volume), may also be configured where supported.

The availability and meaning of these values depend on the Product and project configuration.

---

## 13. Shipment / Load (محموله / بار و رابطه تعداد سریال با مقدار کالا)

A **محموله / بار (Shipment / Load)** represents the traceable unit (واحد قابل ردیابی) that is registered as a serial and receives a tag.

The physical meaning of this unit may differ between projects.

For example, the registered unit may be:

- A پالت (pallet)
- A جعبه / کارتن (box)
- A رول / طاقه (roll)
- Another packaging or handling unit

A registered unit may contain multiple smaller units and may represent a measurable quantity rather than a single physical item.

Therefore, محموله / بار (Shipment / Load) should be understood as the **traceable registered unit (واحد ثبت‌شده قابل ردیابی)**, rather than assuming that it always represents a specific type of package.

### Relationship Between Serial Count and Product Quantity (رابطه تعداد سریال و مقدار کالا)

The number of registered serials (تعداد سریال‌های ثبت‌شده) is not necessarily equal to the number of physical product units.

Each unique serial (سریال یکتا) represents one traceable registered unit, which may contain or represent a specific quantity of the Product.

For example:

- One tile pallet may have one serial representing 80 square meters (۸۰ متر مربع).
- One stone block may have one serial representing 24 tons (۲۴ تن).
- One box of blades may have one serial representing 40 pieces (۴۰ عدد).
- One pump may have one serial representing one piece (۱ عدد).

Therefore:

- **تعداد سریال یکتا (Unique Serial Count)** represents the number of individually identified and traceable units.
- **مقدار کالا (Product Quantity)** represents the actual amount of Product associated with each serial.
- **مقدار کل کالا (Total Product Quantity)** is calculated by adding the quantities associated with the relevant serials.

Depending on the project, a registered serial may represent a measurable quantity, or it may correspond to exactly one Product unit.

The display of quantity and measurement fields may be configured according to project requirements.

---

## 14. Dynamic Technical Information (اطلاعات فنی پویا)

In addition to standard Product attributes, Silo can support **اطلاعات فنی پویا (Dynamic Technical Information)** for technical characteristics that vary between Products or projects.

Examples include:

- ولتاژ (Voltage)
- توان (Power)
- رنگ بدنه (Body color)
- طول و عرض (Length and width)
- Other technical specifications

These characteristics describe the Product and may be used without making every possible technical characteristic part of the standard Product structure.

**اطلاعات فنی در سطح کالا (Product-level technical information)** describes the Product definition and generally applies to units of that Product.

This is different from information recorded for an individual serial or package (اطلاعات اختصاصی سریال). For example, a Product may have a standard manufacturing specification, while a particular serial may need to record which furnace (کوره) produced it.

The assistant must not assume that every technical characteristic belongs to the Product definition; some information may be specific to an individual registered unit.

---

## 15. Serial-Specific Information (اطلاعات اختصاصی سریال)

Each registered serial may contain **اطلاعات اختصاصی سریال (information specific to that individual unit)**. Unlike Product-level attributes, these values may differ between serials belonging to the same Product.

Examples include:

- خط تولید و شیفت تولید (Production line and production shift)
- مقدار واقعی کالا (Actual product quantity)
- وزن و حجم واقعی (Actual weight and volume)
- اطلاعات بازرسی و کنترل کیفیت (Inspection and quality-control information)

### Actual Weight and Volume (وزن و حجم واقعی)

The default weight and volume defined for a Product or its packaging may differ from the actual values of an individual serial.

Where supported by the project, وزن و حجم واقعی (actual weight and volume) can be recorded separately for each serial.

These actual values may be used in warehouse processes such as جانمایی کالا (Product placement) and جمع‌آوری کالا (collection).

---

## 16. Product Technical Information in Operations and Reports (کاربرد اطلاعات فنی کالا در عملیات و گزارش‌ها)

Product technical information (اطلاعات فنی کالا) may be used in different parts of Silo, depending on the project configuration.

Examples include:

- Displaying information on لیبل / برچسب (labels)
- Searching for or filtering Products (جستجو و فیلتر کالاها)
- Generating گزارش‌ها و داشبوردها (reports and dashboards)
- Identifying Products based on technical characteristics

Some technical information may also be used in operational processes (فرآیندهای عملیاتی) where supported.

The exact usage depends on the configuration and capabilities available in the project.

---

## 17. Active and Inactive Products (کالای فعال و کالای غیرفعال)

A Product can be **کالای فعال (active)** or **کالای غیرفعال (inactive)**.

An **کالای فعال (Active Product)** is available for operational use and selection where applicable.

An **کالای غیرفعال (Inactive Product)** is no longer intended for new operational use.

Deactivating a Product (غیرفعال کردن کالا) is different from deleting it (حذف کالا).

When a Product becomes inactive (غیرفعال می‌شود):

- The Product and its previous information are not deleted (اطلاعات قبلی حذف نمی‌شوند).
- Existing records and historical information are preserved (سوابق و تاریخچه حفظ می‌شوند).
- The Product should not be assumed to be available for new registration or other operations.

### Deactivation Rule (قانون غیرفعال‌سازی کالا)

If the user asks whether deactivating a Product (غیرفعال کردن کالا) deletes its previous information, the answer is **No (خیر)**.

Deactivation preserves existing information and history (حفظ اطلاعات و سوابق); it is not deletion.

---

## 18. Products Requiring Double Tags (کالاهای نیازمند تگ دوگانه / تگ دوتایی)

Some Products may require two tags (دو تگ) for each registered serial.

Silo supports this requirement through the **تگ دوگانه (Double Tag)** Product configuration.

When the تگ دوگانه (double-tag) requirement is enabled for a Product, its registration process (فرآیند رجیستر) may require two tags for the corresponding serial.

This capability is intended for Products or processes where a single registered unit requires more than one identification tag.

The exact behavior depends on the project's configuration.

---

## 19. Product and Serial/Tag Registration (ارتباط کالا با ثبت سریال و رجیستر تگ)

A Product must exist (کالا باید قبلاً تعریف شده باشد) before a serial or tag can be registered for that Product.

The general relationship is:

**تعریف کالا (Product Definition) → کد کالا (Product Code) → ثبت سریال (Serial Registration) → رجیستر تگ (Tag Registration)**

The Product provides the identity and characteristics associated with the registered serial or tag.

The کد کالا (Product Code) connects the registered unit to the appropriate Product definition.

Therefore, مدیریت کالا (Product management) is one of the foundations of serial and tag management in Silo.

---

## 20. Product Management in Different Projects (مدیریت کالا در پروژه‌های مختلف و ورود با اکسل یا ERP)

The Product concept is consistent across Silo, but the way Products are represented can vary between projects.

Different projects may use different:

- نوع کالا (Product Types)
- برندها (Brands)
- گروه‌ها و زیرگروه‌ها (Groups and Subgroups)
- سایز و درجه‌بندی کیفیت (Sizes and quality classifications)
- واحدهای اندازه‌گیری (Units of measurement)
- مقادیر بسته‌بندی (Packaging quantities)
- ویژگی‌های فنی (Technical characteristics)
- اصطلاحات کالا (Product terminology)
- قوانین تولید کد کالا و عنوان کالا (Product-code and title generation rules)

Products may be created manually (تعریف دستی), imported from an accounting or ERP system (سیستم حسابداری یا ERP) through an available integration, or imported from Excel (ورود از فایل اکسل) where that capability is enabled.

When integration is configured, Product information may be supplied by the external system rather than entered manually in Silo.

The assistant must not assume that every project supports the same integration or import method.

---

## 21. Product Concepts at a Glance (خلاصه مفاهیم کالا)

| Concept | Simple Meaning |
|---|---|
| محصول/کالا | The definition of an item managed in Silo |
| کد کالا | The primary identifier of a Product |
| عنوان کالا | The descriptive name of a Product |
| کد فنی | An additional identifier for a Product |
| نوع کالا | The business category of a Product |
| برند | The Product's brand |
| گروه کالا | A broader classification of Products |
| طبقه کالا | A Product classification attribute |
| سایز کالا | A size-related Product attribute whose displayed meaning may vary by project |
| زیرگروه کالا | A more specific Product classification |
| درجه کیفیت | A Product quality classification |
| واحد اصلی | The main unit used to represent a Product |
| واحد دوم | An additional unit used when two measurements are required |
| مقدار هر واحد دوم | The measurable amount represented by one second unit |
| تعداد در بسته | The number of second units in a standard package |
| مقدار بسته | The total standard quantity represented by a package or registered unit |
| مقدار پیش‌فرض | The standard initial quantity assigned during registration |
| محموله / بار | The traceable unit registered as a serial/tag |
| اطلاعات فنی کالا | Technical characteristics describing a Product |
| اطلاعات اختصاصی سریال | Information specific to an individual registered unit |
| کالای فعال | A Product available for operational use where applicable |
| کالای غیرفعال | A Product not intended for new operational use; its history is preserved |
| تگ دوگانه (Double Tag) | A requirement for two tags for a registered serial |

---

## 22. Product Configuration Variability and Accuracy Boundaries

The exact Product structure and behavior depend on the configuration of the Silo project. The following aspects vary by configuration and are not assumed by default:

- Whether a specific Product or نوع کالا (Product Type) exists.
- Whether a specific برند، گروه، طبقه، سایز یا درجه کیفیت value exists.
- Whether a Product supports a واحد دوم (second unit) or مقدار بسته (packaging quantity).
- Whether a Product is measured by quantity rather than count only.
- Whether every registered package has the standard quantity.
- Whether a کد کالا (Product Code) or عنوان کالا (Product Title) is generated automatically.
- Whether a کد فنی (Technical Code) exists for every Product.
- Whether every technical characteristic belongs to the Product definition rather than an individual serial.
- Whether a Product requires تگ دوگانه (two tags).
- Whether a specific import (ورود از اکسل) or integration (اتصال ERP/حسابداری) method is enabled.
- Whether a کالای غیرفعال (inactive Product) can be used in a specific operation.

Accurate descriptions rely strictly on documented facts rather than speculation. When required Product information is not available in the knowledge base, there is not enough documented information to provide an accurate answer.