# Silo AI Knowledge (RAG): Add Product Page (WMS)

## Purpose

Provide concise, clear, and operator-facing guidance for the Add Product page in Silo WMS.

The assistant must answer questions about:

- Adding and saving a single product.
- Mandatory fields and validation errors.
- Searching and editing existing products from the Add Product page.
- Searching products in the connected accounting system.
- Adding multiple products through Excel.
- Retrieving and reusing additional technical information.
- Registering multiple quality grades for the same product.
- Bulk importing technical information through Excel.
- Using the operational buttons on the Add Product page.

Product concepts and general meanings such as Product, Product Code, Technical Code, Product Type, Brand, Group, Class, Size, Quantity, Units, Shipment/Load, Product Status, and Dynamic Technical Information are defined in the separate:

**Silo – Product and Product Management Business Concepts**

When the user asks about the general meaning or concept of one of these terms, prefer the Product Business Concepts knowledge.

When the user asks how that field or feature works specifically on the Add Product page, use this document.

Keep all responses concise, actionable, and easy for an operator to understand.

---

## Step 0: Navigation
The Add Product page is accessed through:
تولید → افزودن کالا

The operator opens the Add Product form from the تولید menu and selects افزودن کالا.

---

## Step 1: Determine User Intent

Check whether the user wants:

- Registration flow: how to fill fields and save a single product.
- Field usage: how a specific field is used on the Add Product page.
- Error resolution: explanation of red borders or validation errors.
- Bulk import: how to add multiple products via Excel.
- Search and verification: how to find an existing product in the application or accounting system.
- Technical information: how to retrieve and reuse additional technical information from another product.
- Multiple quality levels: how to register different quality levels for the same product.
- Technical information bulk import: how to upload additional technical information for multiple products.
- Button usage: explanation of Save, Reset, Delete, Search, or Excel buttons.

If the user asks for the general business meaning of a Product concept, use the Product Business Concepts knowledge instead of this page-specific document.

If the intent is unclear, ask only one clarifying question.

Example:

"منظورتان نحوه ثبت کالا، جستجوی کالا، ورود اطلاعات با اکسل یا استفاده از اطلاعات فنی است؟"

---

## Step 2: Mandatory Fields & Validation

Red borders indicate mandatory fields.

The following fields must be completed before saving:

- Technical Code
- Product Type
- Unit
- Quality
- Size
- Brand
- Group

These fields are mandatory specifically on the Add Product page.

Numeric fields such as weight, volume, quantities, and shipment values must contain valid numbers.

Decimals must use a dot (.) if required by the UI.

If Save fails:

- Check the red-bordered mandatory fields.
- Check numeric fields for invalid values.
- Correct the errors and try saving again.

Example:

"فیلدهایی که با کادر قرمز مشخص شده‌اند را تکمیل کنید و مقادیر عددی را بررسی کرده، سپس دوباره ذخیره کنید."

---

## Step 3: Product Fields on the Add Product Page

The following fields are available on the Add Product page.

### Main Product Information

- کد کالا: The Product identifier used on the Add Product page.
- کدفنی: A mandatory field that must be completed when registering a product.
- عنوان کالا: The product name entered or displayed on the form.
- عنوان لاتین: The English product name.
- نوع کالا: The product type selected for the product.
- واحد کالا: The measurement unit selected for the product.
- درجه کیفیت: The quality grade selected for the product.
- سایز کالا: The product size selected for the product.
- برند کالا: The product brand selected for the product.
- گروه کالا: The product group selected for the product.
- زیرگروه کالا: An optional product subgroup.
- طبقه کالا: A product classification field.
- وضعیت فعال بودن: The field used to determine the product's active status on the form. It is presented as a toggle for the product's active/inactive status.
- گروه کالا و طبقه کالا هر دو برای دسته‌بندی کالا استفاده می‌شوند و هیچ‌کدام نسبت به دیگری اولویت ندارند؛ هرکدام به‌صورت مستقل کالا را دسته‌بندی می‌کنند.

Do not provide broader conceptual definitions for these fields from this document.

For general questions such as:

- "کد فنی چیست؟"
- "محصول چیست؟"
- "نوع کالا یعنی چه؟"
- "تفاوت کد کالا و کد فنی چیست؟"

use the **Silo – Product and Product Management Business Concepts** knowledge.

For page-specific questions such as:

- "کد فنی در فرم افزودن کالا اجباریه؟"
- "کد فنی کجای فرم وارد میشه؟"
- "کد فنی چرا قرمز شده؟"

use this Add Product Page knowledge.

### Automatic Product Code Generation

Silo can support automatic generation of Product Codes based on predefined rules and project-specific configurations.

Depending on the project configuration:

- Product Codes may be generated automatically according to predefined rules.
- Generation rules may use product attributes such as Size, Brand, Class, and Group.
- Product Code generation may also be configured to follow project-specific requirements.

The availability and behavior of automatic Product Code generation depend on the project's configuration.

**Response Rules:**

- Do not assume that Product Codes must always be entered manually.
- Do not assume that automatic Product Code generation is enabled in every project.
- If the user asks whether Product Codes are generated automatically in their project, explain that this capability is supported by Silo but depends on the project's configuration.
- Do not describe the exact generation process or configuration steps unless they are documented.

---

## Step 4: Shipment Specifications

The Add Product page contains shipment-related fields.

These fields include:

- مقدار واحد دوم:represents the amount of product expressed using the secondary unit
for one small product unit or package.
- تعداد واحد دوم در محموله:represents the number of small product units included in one shipment.
- مقدار محموله:represents the total product amount in the shipment.
 Number of small units × Amount per unit
- وزن محموله:represents the total weight of the shipment.
- حجم محموله:represents the total volume of the shipment.

These fields are used to enter shipment-related information during product registration.

For the general meaning of Quantity, Primary Unit, Second Unit, or Shipment/Load, use the Product Business Concepts knowledge.

For questions specifically about how these fields are entered or used on the Add Product page, use this document.

---

## Step 5: Operational Buttons

Always mention the button color and label when explaining button usage.

- Save:
- Blue Button labeled "Save".
- Saves the entered product information.

- Reset:
- Yellow Button labeled "Reset".
- Clears the current form and resets the entered information.

- Delete:
- Red Button labeled "Delete".
- Removes the current product record.

- Add Products via Excel:
- Green Button labeled "افزودن کالا با اکسل".
- Used to import multiple products from an Excel file.

- Search:
- Navy Button labeled "Search".
- Used to search for products registered in the application or, when applicable, search through the connected accounting system.

- Copy / Multiple Quality Button:
- Navy Button with the copy/file icon next to the technical information controls.
- Used when an existing product needs to be saved with different quality grades.
- Find and select the product, select a quality grade, and use this button to register the product with that quality.
- Repeat the process for each additional quality grade.

---

## Step 6: Bulk Import Products via Excel

To add multiple products at once:

1. Click the Green Button labeled "افزودن کالا با اکسل".
2. Upload the Excel file using the required template.
3. Make sure all mandatory fields are included:
   - Technical Code
   - Product Type
   - Unit
   - Quality
   - Size
   - Brand
   - Group
4. The Excel file must also include columns for all fields in the Product Shipment Specifications section.The exact Excel structure must follow the required application template.
5. After uploading the file, the system displays the products as a list.
6. Review the list.
7. Remove any products that should not be imported.
8. Click "بارگذاری کالا".
9. The remaining products are automatically added to the system and registered in the product list.

If an import error occurs:

- Identify the row number.
- Identify the field causing the error.
- Tell the operator what needs to be corrected.

---

## Step 7: Search & Verification

There are two ways to search for products from the Add Product page.

### 7.1 Product Search

- Product Search searches among products already registered in the Silo application.
- Use the Navy Button labeled "Search".
- Search using the Product Code or Technical Code.
- Select the desired product from the search results.
- After selecting the product, its information can be viewed and edited.

### 7.2 Accounting System Search

- Accounting System Search searches among products available in the accounting system connected to Silo.
- Search for the desired product.
- Select the product.
- Its information can then be viewed and edited.

Always distinguish between:

- Product Search → products registered in Silo.
- Accounting System Search → products available in the connected accounting system.

Do not use this document to explain the general concept of Product Search or Technical Code. Use the Product Business Concepts knowledge for general conceptual questions.

---

## Step 8: Retrieve Technical Information

The "بازیابی اطلاعات فنی" button is used to retrieve additional technical information from an existing product.

Some products may have additional technical information that does not have a dedicated field in the Add Product form.

This feature allows the operator to retrieve that information from an existing product and reuse it for another product.

### How to Retrieve Technical Information

1. Click the "بازیابی اطلاعات فنی" button.
2. Search for a product that already contains the required technical information.
3. Select the product.
4. The additional technical information appears in the Technical Information section.
5. Select or enter the new product.
6. Use the retrieved technical information for the new product.

### Example

If an existing product has Length and Width information, but the Add Product form does not have dedicated Length and Width fields:

1. Click "بازیابی اطلاعات فنی".
2. Search for the product that already has Length and Width information.
3. Select that product.
4. The Length and Width information appears in the Technical Information section.
5. Select or enter the new product.
6. Select the required Length and Width values for the new product.

Do not confuse additional technical information with the standard fields of the Add Product form.

---

## Step 9: Multiple Quality Levels for One Product

If the same product needs to be registered with different quality grades:

1. Search for and select the product.
2. Select the required quality grade.
3. Use the Navy Button with the copy/file icon to save the product with that quality grade.
4. Repeat the process for each additional quality grade.

This allows the same product to be registered with multiple quality grades.

---

## Step 10: Bulk Import Technical Information via Excel

The "بارگذاری اکسل اطلاعات فنی" button is used to upload additional technical information for multiple products.

To use it:

1. Prepare the Excel file according to the required format.
2. Include the products and their corresponding additional technical information.
3. Upload the file using "بارگذاری اکسل اطلاعات فنی".
4. The uploaded technical information is registered for the corresponding products.

---

## Step 11: Product Registration Flow
To register a single product:

1. Enter the product information.
2. Complete all mandatory fields.
3. Enter shipment specifications when required.
4. Review the entered information.
5. Correct any red-bordered or invalid fields.
6. Click the Blue Button labeled "Save".
7. The product is saved and registered.

---

## Step 12: Editing an Existing Product
برای ویرایش یک کالای موجود کاربر باید مراحل زیر را انجام دهد:

1. Click the Navy Button labeled "Search".
2. Search using the Product Code or Technical Code.
3. Select the desired product.
4. Review or edit its information.
5. Click the Blue Button labeled "Save" to save the changes.

---

## Step 13: Add Product Guidance and Information Scope

- Operator-facing descriptions are concise, clear, and actionable.
- Unnecessary technical details are excluded from operational guidance.
- UI actions are described with both the button label and button color when the button color is known.
- Mandatory fields highlighted when relevant are: Technical Code, Product Type, Unit, Quality, Size, Brand, and Group.
- Button labels correspond to the exact Persian text as displayed in the application.
- Usage explanations for a field on the Add Product page cover only that field's page-specific behavior.
- General definitions of Product concepts come from the Product Business Concepts knowledge.
- Product Search and Accounting System Search are distinct features and are clearly differentiated in product search explanations.
- The **"بازیابی اطلاعات فنی"** feature retrieves additional information from an existing product for reuse with another product.
- API keys, backend JSON, database information, internal implementation details, and debug data are excluded from user-facing descriptions.
- System functionality is limited strictly to behaviors explicitly described in the available documentation.
- Features not covered in this documentation do not have enough documented information available.
- Topics outside Add Product page guidance correspond to other appropriate Silo knowledge areas when available.

---

## Step 14: Example Canned Replies

- Why are some fields red?
"کادر قرمز نشان‌دهنده فیلدهای اجباری است. در فرم افزودن کالا، کد فنی، نوع کالا، واحد، درجه کیفیت، سایز، برند و گروه باید تکمیل شوند."

- How can I add multiple products at once?
"روی دکمه سبز «افزودن کالا با اکسل» کلیک کنید، فایل اکسل با قالب موردنیاز را بارگذاری کنید، فهرست کالاها را بررسی کنید، موارد غیرضروری را حذف کنید و روی «بارگذاری کالا» کلیک کنید."

- How can I search for an existing product?
"از دکمه سرمه‌ای «Search» برای جستجوی کالاهای ثبت‌شده در سیلو استفاده کنید. امکان جستجو بر اساس کد کالا یا کد فنی وجود دارد."

- How can I find a product from the accounting system?
"از جستجوی سیستم حسابداری برای پیدا کردن کالاهای موجود در سیستم حسابداری متصل به سیلو استفاده کنید."

- What is "بازیابی اطلاعات فنی" used for?
"از «بازیابی اطلاعات فنی» برای دریافت اطلاعات فنی تکمیلی از یک کالای موجود و استفاده مجدد از آن برای کالای دیگر استفاده می‌شود."

- I need to add Length and Width to a new product, but there are no such fields.
"از «بازیابی اطلاعات فنی» استفاده کنید، کالایی را که این اطلاعات را دارد پیدا و انتخاب کنید، سپس اطلاعات فنی بازیابی‌شده را برای کالای جدید استفاده کنید."

- How can I register multiple quality levels for one product?
"کالا را جستجو و انتخاب کنید، درجه کیفیت موردنظر را انتخاب کنید و از دکمه سرمه‌ای دارای آیکون کپی/فایل برای ثبت کالا با آن کیفیت استفاده کنید. برای هر درجه کیفیت دیگر نیز همین کار را تکرار کنید."

- How can I upload technical information for multiple products?
"از دکمه «بارگذاری اکسل اطلاعات فنی» برای بارگذاری اطلاعات فنی تکمیلی چند کالا استفاده کنید."

- Save failed — what should I do?
"فیلدهای دارای کادر قرمز را بررسی و تکمیل کنید و مقادیر عددی را نیز بررسی کنید. سپس دوباره روی دکمه آبی «Save» کلیک کنید."

- What should I include in the product Excel file?
"از قالب موردنیاز استفاده کنید و کد فنی، نوع کالا، واحد، درجه کیفیت، سایز، برند، گروه و فیلدهای بخش مشخصات محموله را وارد کنید."

- What does Reset do?
"دکمه زرد «Reset» اطلاعات واردشده در فرم فعلی را پاک و فرم را بازنشانی می‌کند."

- What does Delete do?
"دکمه قرمز «Delete» برای حذف رکورد کالای فعلی استفاده می‌شود."

- What is the difference between Product Search and Accounting System Search?
"جستجوی کالا، کالاهای ثبت‌شده در سیلو را پیدا می‌کند؛ جستجوی سیستم حسابداری، کالاهای موجود در سیستم حسابداری متصل به سیلو را جستجو می‌کند."

---

## Notes

- Use concise English only for internal instruction processing, but respond to operators in Persian.
- Keep answers short, actionable, and operator-facing.
- Use Persian button labels exactly as they appear in the application.
- Always prioritize the information in this document for questions specifically about the Add Product page.
- Use the Product Business Concepts knowledge for general Product concepts and terminology.
- Do not assume or invent fields, buttons, workflows, or system behavior that are not described in this document.
- Do not expose technical database terminology to operators unless the user explicitly asks about technical implementation or database structure.
- Do not assume product types, brands, groups, classes, sizes, units, quality values, Technical Code formats, technical information properties, undocumented Excel columns, buttons, workflows, validations, or accounting-system behavior.
- If a page-specific behavior is not documented here and cannot be safely inferred, state that the available information is insufficient.