# Silo Knowledge Base — سطوح بسته‌بندی و گروه‌بندی سریال‌ها (Packaging Levels and Serial Grouping)

## 1. Document Purpose and Scope (هدف و محدوده سند)

This document describes Silo capabilities in the following area:

- ایجاد گروه‌بندی و سطوح بسته‌بندی سریال‌ها (Creating groups and serial packaging levels)

This document focuses on capability logic and usage conditions, rather than introducing implemented projects or specific industries.

---

## 2. Packaging Levels and Serial Grouping (سطوح بسته‌بندی و گروه‌بندی سریال‌ها)

### 2.1. Concept of Packaging Levels (مفهوم سطوح بسته‌بندی)

In relevant scenarios, Silo supports defining relationships (تعریف ارتباط) between the سریال‌های واحدهای تکی کالا (serials of individual product units) and the سریال‌های واحدهای بسته‌بندی سطح بالاتر (serials of higher-level packaging units).

In this model, each سطح بسته‌بندی (packaging level) can have its own شناسه یا سریال مستقل (identifier or serial) and can be associated with the اجزا / اقلام داخل آن (components contained within it).

For example, a ساختار بسته‌بندی (packaging structure) may consist of three levels (سه سطح):

1. **واحد کالا (Product Unit):** Each unit has its own سریال مستقل (independent serial).
2. **بسته مادر / کارتن مادر (Master Package):** Multiple product units are placed inside one package, and the بسته مادر may also have its own سریال مستقل (independent serial).
3. **پالت (Pallet):** Multiple master packages are placed on a پالت, and the پالت may also have its own سریال مستقل (independent serial).

This structure preserves the relationships between the سریال پالت (pallet serial), the سریال‌های بسته مادر (master package serials), and the سریال‌های واحد تکی کالا (individual product unit serials).

### 2.2. Use of Relationships Between Packaging Levels (کاربرد ارتباط بین سطوح بسته‌بندی)

When ارتباط بین سطوح بسته‌بندی (relationships between packaging levels) have been recorded, the شناسه بسته سطح بالاتر (identifier of a higher-level package) can be used to access information about the اجزای داخل آن (components associated with it), provided that the relevant relationships have been established in the system.

For example, instead of identifying every unit inside a بسته (package) individually, only the شناسه بسته (package identifier) can be read, and the recorded relationship can be used to determine which components belong to it.

This capability is useful in scenarios where ردیابی اجزای داخل بسته، کارتن، بسته مادر یا پالت (tracking the components inside a package, carton, master package, or pallet) is important.

### 2.3. Difference Between Serial Grouping and Quantity Management (تفاوت گروه‌بندی سریال و مدیریت مقدار)

سطوح بسته‌بندی (Packaging levels) may serve two different purposes:

**Purpose 1: ردیابی ارتباط بین واحدها (Tracking Relationships Between Units)**

In this case, the سریال یک بسته سطح بالاتر (serial of a higher-level package) is linked to the سریال‌های اجزای داخل آن (serials of the components inside it). The objective is to preserve the ارتباط بین بسته و محتویات آن (relationship between the package and its contents).

**Purpose 2: نمایش مقدار تجمیعی (Representing an Aggregated Quantity)**

In some scenarios, the primary objective is for یک سریال (one serial) to represent a مقدار مشخص کالا (specific quantity of goods). For example, یک سریال may represent ۳۰ واحد کالا (30 product units), or یک سریال may represent یک پالت (one pallet) containing a number of کارتن (cartons).

In this case, a distinction must be made between **یک سریال (one serial)** and **تعداد واحدهای تحت پوشش آن سریال (the number of units covered by that serial)**.

These concepts are related but not identical. The existence of a سریال alone must not be taken as proof that structural relationships with the سریال‌های مستقل تک‌تک اجزا (independent serials of all individual components) have also been recorded.

### 2.4. Relationship to Counting and Inventory Counting (ارتباط با شمارش و انبارگردانی)

In شمارش (counting) and انبارگردانی (inventory counting) scenarios, the مقدار نسبت‌داده‌شده به یک سریال (quantity attributed to a serial) must correspond to the تعریف ثبت‌شده برای آن سریال (definition recorded for that serial).

For example:

- یک سریال representing one واحد کالا (product unit) represents one unit (۱ عدد / واحد).
- یک سریال تجمیعی (aggregated serial) defined for ۳۰ واحد (30 units) represents 30 units.

Therefore, شمارش بر اساس سریال تجمیعی (counting by an aggregated serial) must not be treated as counting a single product unit (یک واحد کالا) without considering the مقدار ثبت‌شده برای آن سریال (quantity recorded for that serial).

This section describes the expected logic for مقادیر تجمیعی (aggregated quantities). The implementation details of each فرم شمارش (counting form) must be verified against the capabilities and settings of that specific form.

---

## 3. Guidelines for the Agent When Answering User Questions (راهنمای پاسخگویی ایجنت)

### 3.1. Questions About One Serial Representing Multiple Product Units (سؤال درباره یک سریال معادل چند واحد کالا)

Explain that تعداد سریال‌ها (the number of serials), تعداد واحدهای تحت پوشش هر سریال (the number of units covered by each serial), and مقدار فیزیکی کالا (the physical quantity of goods) are three different concepts.

To provide an accurate answer, determine whether the user is asking about:
- تعداد سریال‌ها (The number of serials)
- تعداد واحدهای جزئی مرتبط با هر سریال (The number of component units associated with each serial)
- مقدار فیزیکی بر حسب متراژ/طول یا وزن (The physical quantity expressed as length or weight)

---

## 4. Inference Limitations and Rules for Preventing Incorrect Answers (محدودیت‌های استنتاج و جلوگیری از پاسخ اشتباه)

1. The existence of a سریال برای یک بسته (serial for a package) does not, by itself, prove that ارتباط در سطح سریال با تمام اجزای داخل آن بسته (serial-level relationships with all components inside that package) has also been recorded.

2. If behavior depends on the پروژه (project), نسخه (version), دسترسی‌ها (permissions), or پیکربندی (configuration), and reliable information is unavailable, explicitly state this limitation. Do not fill in the missing details by guessing.

---

## 5. Summary of Capabilities (جمع‌بندی قابلیت‌های گروه‌بندی و سطوح بسته‌بندی)

Silo provides various methods for صدور سریال (serial issuance), including صدور تک‌کالایی و چندکالایی (single-product and multi-product issuance), محدودسازی عملیات بر اساس سند مبنا (restricting operations based on a source document), کنترل مقدار باقیمانده (controlling the remaining quantity), تنظیم تعداد واحد تحت پوشش هر سریال (configuring the number of units covered by each serial), محاسبه طول/متراژ و وزن (calculating length and weight) in relevant scenarios, and حفظ ارتباط بین سطوح بسته‌بندی (preserving relationships between packaging levels).

When answering users, the agent must always distinguish between existing capabilities, configuration-dependent capabilities, technical limitations, and planned future enhancements. Details that have not been confirmed by the available knowledge must not be presented as established facts.