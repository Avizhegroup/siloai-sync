# Tag Value Editing and Serial Stock Transfer

## 1. Overview

In the Silo system, **Value Editing** is a separate operation from tag information editing.

Value editing is highly sensitive because it directly affects inventory, production reports, and warehouse statistics.

There are two types of operations in this area:

1. Correcting an incorrectly recorded quantity.
2. Transferring the inventory of one serial to other serials as a result of product consumption or decomposition.

These two operations differ in both their concepts and how they are recorded in the system.

## 2. Value Editing

Value Editing is used to correct the quantity recorded for a serial.

This operation is controlled by the `امکان ویرایش مقدار تگ` permission, which is defined in the settings of destinations and warehouses.

### 2.1. Importance of Value Editing

Changing an item's quantity can affect production and inventory report results.

For example, suppose an item's quantity is recorded as 80 meters, and the production report is prepared based on this value.

If the quantity is changed to 60 meters without an operational record supporting the change, the current system data will no longer match previous reports.

For this reason, value editing is more sensitive than editing information such as production line, work shift, and descriptions.

### 2.2. AllowEditValue

The `امکان ویرایش مقدار تگ` permission controls whether the quantity can be changed in different destinations.

This permission is generally enabled in the source warehouse where the item is created.

For example, if an item is created in the Production Warehouse and then transferred to the Finished Goods Warehouse, quantity corrections are intended to be performed in the Production Warehouse. This prevents the item's quantity from being changed without an operational justification after it has been delivered to subsequent warehouses.

### 2.3. Example: Correction of an Incorrect Value

Suppose the actual quantity of an item is 70 meters, but the operator enters 80 meters when registering the serial.

In this situation, the recorded quantity must be corrected to reflect the actual quantity.

This is an example of Value Editing because the purpose is to correct an initial data-entry error, not to record consumption or split inventory.

### 2.4. Implementation Status

- The Handheld Device had a dedicated value-editing form.

## 3. Serial Stock Transfer

### 3.1. Concept

Serial Stock Transfer is used when an item is divided into smaller portions or part of its quantity is consumed during a production or consumption process.

In this situation, simply changing the original serial's quantity does not accurately represent what actually happened in the warehouse process.

Therefore, the consumed or transferred quantity is recorded under a new serial, while the remaining quantity is retained under the original serial.

### 3.2. Example: Yarn Consumption

For example, at a company, a pallet of yarn with a quantity of 1,000 kg enters the winding process.

During the operation:

- 700 kg of yarn is consumed.
- The remaining 300 kg is returned to the Raw Materials Warehouse.

The recording process in Silo is as follows:

**Consumed Quantity (New Serial):**

- Generate a new serial number for the 700 kg quantity.
- Issue a consumption document for this quantity.

**Original Serial:**

- Update its remaining quantity to 300 kg.
- Return the remaining inventory to the Raw Materials Warehouse.

As a result, the consumed quantity and the remaining quantity can be distinguished in the system records.

### 3.3. Example: Product Decomposition

Another example is converting a large pallet of yarn into several smaller bobbins during the production process.

In such cases, the inventory of the original serial is transferred to new serials so that each portion of the inventory has its own independent identifier.

In Silo, this operation is referred to as **Serial Stock Transfer**.

### 3.4. Difference Between Value Edit and Serial Stock Transfer

| Aspect | Value Edit | Serial Stock Transfer |
|---|---|---|
| Purpose | Correcting an incorrect quantity | Recording consumption or inventory splitting |
| New serial creation | Not part of this operation | A new serial is created for the transferred quantity |
| Consumption recording | Not applicable | A consumption document may be issued |
| Original serial | Its quantity is corrected | Its remaining quantity is recorded |
| Operation type | Quantity correction | Inventory transfer and separation |

### 3.5. Implementation Status

The Serial Stock Transfer capability is available in both of the following environments:

- Web Application
- Handheld Device

This capability is used in processes such as consuming part of raw materials and converting a large inventory unit into several smaller units.



