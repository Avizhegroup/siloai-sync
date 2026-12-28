# Inventory Counting — User Guide

## 1. Overview

Inventory Counting in Silo is performed using the handheld application. Each inventory counting operation is carried out under a specific Inventory Operation Code.

The operation code identifies the scope of an inventory counting run and remains associated with the collected information and subsequent discrepancy reports.

An inventory counting operation includes the following stages:

1. Creating an inventory operation code.
2. Selecting the warehouses involved in the operation.
3. Configuring the information displayed during inventory counting.
4. Scanning tags using the handheld RFID reader.
5. Recording additional information, including warehouse placement and descriptions.
6. Saving inventory data on the handheld device.
7. Synchronizing the collected information with the server.
8. Reviewing inventory operation and discrepancy reports in the web application.

## 2. Inventory Operation Code

### 2.1. Purpose of an Operation Code

Every inventory counting run is associated with an inventory operation code.

Operation codes can be created to divide an inventory counting process into separate scopes. For example, different codes can be assigned to:

- Separate physical areas of a warehouse.
- Different product groups or categories.
- Products with different dimensions or sizes.
- Individual product codes.

For example, if a warehouse contains three physically separate areas, three different operation codes can be created. Alternatively, separate codes can be assigned to large, medium, and small products.

The operation description can identify the intended scope of each code.

### 2.2. Creating a New Operation Code

To create a new operation code:

1. Log in to the handheld application.
1. Log in to the handheld application.
2. If access to inventory counting forms is enabled for your user account, open the **Inventory Counting** section.
3. Select **Define New Operation Code**.
4. Select the warehouses involved in the operation.
5. Enter a description for the operation.
6. Select **Receive Operation Code**.

The application generates a new operation code.

The description can identify the purpose or scope of the operation, such as a particular warehouse area, product category, or group of products.

Creating a new operation code requires an online connection. A new operation code cannot be generated while the handheld application is offline.

### 2.3. Preparing Additional Handheld Devices

When the same inventory operation is performed using multiple handheld devices, each additional device needs to receive the operation information.

On each additional device:

1. Connect the device to the network.
2. Open **Settings**.
3. Select **Receive Information**.
4. Select **Receive Full Information**.

This allows the device to receive the operation code and the information required to perform the inventory counting process.

### 2.4. Selecting an Existing Operation

To execute an existing inventory operation:

1. Select **Execute Inventory Operation**.
2. Review the available operations.
3. Select the required operation by holding its row for several seconds.
4. Confirm the selection.

The operation list displays information such as:

- Operation code.
- Operation description.
- Creation date.
- User who created the operation.
- Number of warehouses associated with the operation.

After selecting the operation, the application asks which warehouses assigned to that operation are involved in the current inventory counting run.

The user can select all assigned warehouses or only a subset of them. The selected warehouses determine the warehouse scope used for displaying inventory information during the operation.

## 3. Inventory Counting Configuration

### 3.1. Warehouse Selection

After selecting an operation code, the user selects the warehouses involved in the current run.

For example, an operation may have been defined for three warehouses, while the current inventory counting activity covers only two of them.

The selected warehouses determine the scope of the inventory information displayed during the operation.

Orange navigation keys at the bottom of the screen allow the user to move between the configuration stages.

### 3.2. Display Information

The **Display Information** page allows the user to choose which inventory information is displayed during scanning.

The available information includes:

**RFID System Inventory**

This represents the inventory expected to be present in the warehouse according to registered inbound and outbound documents in the RFID system.

**Accounting Inventory**

This represents the inventory quantity obtained from the accounting system and associated with the selected inventory operation. It can be provided through an Excel file or another supported method.

**Scanned Tags**

This represents the tags physically read by the handheld device during the current inventory counting operation.

Scanned tags are different from the total RFID system inventory. For example, the RFID system may show 1,000 units, while the handheld device has scanned only 200 tags so far.

The user can enable the RFID System Inventory and Accounting Inventory display options to view these values alongside the scanned results.

### 3.3. Result Segmentation

The **Result Segmentation** option determines how scanned results are displayed.

Two display modes are available:

- **Serial-based:** Displays individual serial numbers.
- **Aggregated:** Groups scanned results according to selected product attributes.

Aggregated results can be grouped by attributes such as:

- Product Code.
- Technical Code.
- Dimensions or size.
- Product Group.
- Brand.
- Product Type.
- Dynamic product fields, such as country of manufacture.

In aggregated mode, the application groups the scanned tags and displays the corresponding count and aggregated quantity or measurement.

## 4. RFID Scanning

### 4.1. Starting the Scan

After completing the configuration, the user enters the main RFID reading page.

Pressing the handheld device's trigger once starts continuous RFID scanning. The trigger does not need to remain pressed while scanning.

The RFID indicator displays the current scanning status.

By touching the RFID indicator, the user can adjust the device's reading power from 1 to 100 percent. The power is generally set to 100 percent for inventory counting.

Note: In system terminology, a "tag" refers to the item's identification medium, which may be either an RFID tag or a barcode.

### 4.2. Stopping the Scan

Press the trigger again to stop scanning.

After scanning stops:

- The RFID indicator changes to show that reading has stopped.
- The total number of physically scanned tags is displayed.

Tags that do not belong to the project's database are separated and displayed under **Unregistered Tags**.

### 4.3. Viewing Scanned Results

The handheld application provides three separate tabs:

- **Read:** Displays information about tags read during the current operation.
- **RFID Inventory:** Displays RFID system inventory information.
- **Accounting:** Displays accounting inventory information.

The filter option displays the product codes represented among the scanned results.

Selecting a technical code filters all three tabs to the selected product. This allows the user to view the related scanned, RFID inventory, and accounting information together.

## 5. Additional Information

### 5.1. Additional Information Page

After completing the scanning process, the user proceeds to the **Additional Information** page.

This page provides options for recording supplementary information associated with the inventory counting results.

The available information includes:

- Warehouse placement.
- Description.

### 5.2. Warehouse Placement

The user can modify or record the warehouse placement of an item during inventory counting.

This allows the placement information associated with an item to be corrected when necessary.

### 5.3. Description

The user can enter an additional description for an inventory record on the Additional Information page.

## 6. Saving and Synchronizing Inventory Data

### 6.1. Saving Inventory Data

After completing the inventory counting process and entering any required additional information, the user can save the operation.

Inventory counting supports offline data collection after the operation code has been created online and the required information has been received by the handheld device.

During the offline stage, inventory data is stored locally on the handheld device. Saving the operation does not immediately transfer the data to the server.

### 6.2. Sending Information to the Server

After connecting to Wi-Fi and establishing access to the server:

1. Open the handheld application in online mode.
2. Return to the main screen.
3. Select **Send Information**.

The collected inventory counting data is then transferred to the server.

## 7. Inventory Counting Reports in the Web Application

### 7.1. Accessing Inventory Counting Reports

In the web application, inventory counting reports are available under:

**Warehouse Operations → Inventory Counting**

Two report options are available:

1. **Inventory Operation Report**
2. **Inventory Discrepancies Report**

The visibility of these report links depends on the user's access permissions. If these options are not visible in your menu, contact your supervisor to review and enable your access permissions.

### 7.2. Inventory Operation Report

The Inventory Operation Report displays information collected during an inventory counting operation.

The operation code is the main filter.

Additional filters include:

- Warehouse.
- Date.
- Product.

For example, when an operation covers multiple warehouses or takes place over several days, the user can select a particular warehouse or date to narrow the results.

The user can also select a product and run the search to display only the information and serial numbers associated with that product and the selected operation.

This report focuses on displaying the information collected during the inventory counting operation.

## 8. Inventory Discrepancy Report

### 8.1. Purpose of the Report

The Inventory Discrepancy Report compares tags identified by handheld devices with three inventory references:

1. RFID System Inventory.
2. Accounting Inventory.
3. Physical Count.

The report identifies discrepancies between scanned results and these references. It also provides information about the serial numbers associated with the discrepancies.

Unlike the Inventory Operation Report, which displays the information collected during the operation, the discrepancy report provides comparison and discrepancy identification capabilities.

### 8.2. Searching the Report

The report can be searched using information such as:

- Operation code.
- Date range.
- Warehouse or warehouses.

After selecting the required filters and running the search, the results are displayed in an aggregated table grouped by product code.

### 8.3. Aggregated Inventory Results

The report displays inventory information for each product, including:

- RFID system inventory.
- Accounting inventory.
- Physical count.
- Number and quantity of identified items.
- Discrepancies between scanned results and the inventory references.

The discrepancy information includes comparisons between identified items and each of the three inventory references.

### 8.4. Extra Serials

An extra serial is a serial number that is physically identified during inventory counting but is not expected to be present according to RFID system inventory.

For example, an outbound document may already have been registered for a serial number. If the corresponding tag is subsequently scanned during inventory counting, the serial is identified as an extra item.

### 8.5. Missing Serials

A missing serial is a serial number that is expected to be present according to registered inventory movements but is not identified during the physical inventory counting operation.

For example, an inbound movement may have been registered without a subsequent outbound movement. The serial is therefore expected to be in the warehouse. If its tag is not scanned during inventory counting, the serial is identified as missing.

### 8.6. Serial-Level Discrepancy Information

The discrepancy report identifies the individual serial numbers associated with extra and missing items.

Consequently, the report does not only display an aggregated discrepancy quantity. It also provides the list of serial numbers associated with each discrepancy.

### 8.7. Serial History

The discrepancy report provides a **Records** (سوابق) option for discrepancy records.

Selecting this option loads information such as:

- Production date.
- Location.
- Serial history.
- Previous inventory counting operations in which the serial was present.

This information helps the user investigate the circumstances associated with a discrepancy and identify its possible cause.

The report allows users to document discrepancy details with specific descriptions and supports the process of identifying and resolving inventory discrepancies.

## 9. Importing Accounting Inventory and Physical Count from Excel

### 9.1. Excel File Structure

Accounting inventory and physical count information can be imported through Excel files.

Both files use the same structure and contain two columns:

- Product Code.
- Amount (quantity or measurement, such as length/meterage).

The accounting inventory file contains the accounting amount or measurement for each product code.

The physical count file contains the physically counted amount or measurement for each product code.

### 9.2. Uploading the Accounting Inventory File

To upload accounting inventory:

1. Enter or select the required inventory operation code.
2. Select **Upload Accounting Excel**.
3. Choose the prepared accounting Excel file.
4. Wait for the file to be processed.

After successful processing, the application displays a success message.

### 9.3. Uploading the Physical Count File

To upload physical count information:

1. Select the physical count upload option.
2. Choose the prepared physical count Excel file.
3. Wait for the file to be processed.

The physical count file follows the same two-column structure as the accounting inventory file.

After successful processing, the application displays a success message.

### 9.4. Using Imported Information in Discrepancy Reports

After uploading the accounting inventory and physical count files, the user can run the report search again.

The discrepancy report uses the imported accounting inventory and physical count information alongside the tags scanned by the handheld RFID reader.

This allows the user to compare the scanned items with both accounting inventory and physical count quantities.
