# AdventureWorksWeb: storefront and staff counter requirements

The next release must let a lab operator answer two questions without opening SQL Server: “What did this customer order?” and “Why did stock change at this location?”

This document defines proposed work, not features already delivered. Each requirement ID is a separate work item. Deliver ORD-01 first. It closes the gap between placing a sale and verifying the saved result.

## Starting point and delivery order

The public catalog already supports search and paging. The staff counter accepts one product per order, deducts stock at one location, and supports count corrections. The current SQL integration test covers a successful sale, its total, and rejection of a stale count correction.

| ID | Current gap | Deliverable | Depends on |
| --- | --- | --- | --- |
| ORD-01 | The confirmation shows an order number, but staff cannot reopen it. | Recent orders, order lookup, and read-only detail | Existing sales tables |
| CUS-01 | Staff must know the account number. The app silently uses the lowest address ID. | Individual customer search and explicit address selection | Existing customer and address tables |
| ORD-02 | Each product requires its own order. | One order with multiple product lines | ORD-01, CUS-01 |
| INV-01 | A correction overwrites the count without recording why. | Stock correction history by product and location | Reviewed database extension |
| INV-02 | Staff must misuse corrections to record deliveries or move stock. | Stock receipts and transfers | INV-01 |
| QA-01 | The existing test does not cover repeat requests or competing orders. | Automated SQL and access-control tests | Deliver alongside each affected feature |

## ORD-01: Find and verify a saved order

Add **Orders** to the staff counter. Show recent orders, newest first, with stable paging. Support exact order-number lookup and filtering by customer account. Link the sale confirmation to the saved order.

Acceptance criteria:

1. After a successful sale, staff can follow the confirmation link, refresh the page, and see the same order without submitting it again.
2. The detail page shows order number, date, status, account, billing and shipping addresses, and shipping method. Each line shows product number, quantity, saved unit price, discount, and line total.
3. Show the stored subtotal, tax, freight, and total due. A later catalog price change must not change the displayed order amount.
4. An existing sample order can be opened even if its product is no longer for sale. An unknown order number shows a not-found message and a way back to search.

## CUS-01: Select the customer and addresses

Let staff search existing individual customers by account number or name. Show the name and account number so staff can distinguish customers with the same name. Do not add a public customer directory.

Acceptance criteria:

1. Selecting a customer shows only that customer's saved addresses. Staff can choose separate billing and shipping addresses or explicitly use the same address for both.
2. If the customer has no saved address, explain why the order cannot proceed. Changing the customer clears both previous address selections.
3. On submission, the server verifies that both addresses still belong to the selected customer. An invalid selection creates no order and changes no stock.
4. After a valid sale, ORD-01 shows the selected addresses. Customer and address creation are outside this release.

## ORD-02: Place a multi-product order

Give staff an order draft. Let them add or remove lines, change quantities, and select a stock location for each line. Show the customer, addresses, shipping method, quantities, and expected total before submission. A draft does not reserve stock.

Acceptance criteria:

1. A bike and an accessory submitted together create one `Sales.SalesOrderHeader` row. The saved details account for every unit sold. A one-product order still works.
2. The server validates positive whole quantities and checks combined demand for repeated product and location selections. Two lines must not claim the same last unit.
3. Use current database prices at submission. If a price changed after review, show the revised total and require confirmation before saving.
4. Save the header, all details, and all stock deductions in one transaction. If any line is unavailable, save nothing. Identify the affected line and retain the draft for correction.
5. A repeated submission of the same order ticket must not create another sale or deduct stock twice. Direct staff to the original order when it already exists.

## INV-01: Explain a stock correction

Keep the existing count correction workflow, but require a reason. Add a staff-only history view that filters by product and location. History starts when this feature is installed; do not invent entries for earlier changes.

Acceptance criteria:

1. Correcting a count from 8 to 5 creates one history entry showing the product, location, previous count, new count, change of -3, reason, operation type, and UTC time.
2. Record the authenticated lab operator identity. The shared login identifies the staff account, not the individual person.
3. Save the correction and its history together. If another operation changed the displayed count, reject the correction, show the current count, and create no history entry.
4. Staff can read but cannot edit or delete history in the app. Record future app-originated sale deductions in the same history and link them to the sales order.

## INV-02: Receive or transfer stock

A receipt adds units to an existing product location. A transfer moves units of the same product between two existing locations. Keep these operations separate from setting a physical count.

Acceptance criteria:

1. Receiving 4 units at a location with 6 produces a count of 10 and one receipt entry. Require a delivery reference or reason.
2. Transferring 3 units from a location with 8 to one with 2 produces counts of 5 and 5. Both history entries share one transfer reference. Total stock for the product stays at 10.
3. Reject zero, negative, or fractional units, identical locations, insufficient source stock, and counts above the database column limit. A rejected operation changes neither location nor history.
4. Commit both sides of a transfer and their history together. Repeating the same receipt or transfer submission must not move stock again.

## QA-01: Prove the write rules

Use a disposable AdventureWorks2025 database for tests that commit writes or need independent connections. Do not run these scenarios against a shared lab database. Assert the saved SQL rows and quantities, not just the page message.

| Scenario | Required result |
| --- | --- |
| Submit the same order ticket twice, including overlapping requests. | One order, one set of details, and one stock deduction per affected location. |
| Two operators submit separate tickets for the last unit. | Exactly one succeeds. The losing order has no saved header or detail; final stock is zero. |
| The first line has stock, but a later line does not. | No header, detail, deduction, or sale history remains for either line. |
| An order changes stock after staff opens a count correction. | The correction fails without overwriting the sale or adding a correction entry. |
| A transfer cannot update its destination. | Both original counts remain; neither side has a history entry. |
| A signed-out visitor requests staff data or submits a write directly. | No staff data is returned and no rows change. Public catalog search still works. |

## Engineering constraints and definition of done

- Keep the Blazor and Fluent UI frontend, C# backend, SQL Server database, and Azure App Service deployment path. Keep passwords and connection strings outside source control.
- Treat `..\AdventureWorks2025` as the schema reference. Preserve its order triggers and computed totals. Do not replace them with a second implementation in C#.
- Before INV-01, submit the proposed history schema, permissions, and installation steps for review. Apply approved changes explicitly to the lab database; never change its schema on app startup.
- Keep order and inventory operations behind server-side staff authorization. Validate submitted identifiers and quantities on the server. Keep customer addresses out of public pages, URLs, and logs.
- Each work item must include its acceptance tests and any new setup steps in `README.md`. Before release, run the SQL tests with `AW_TEST_CONNECTION` configured and produce a Release publish package. An inconclusive SQL test is not a pass.

Payment collection, tax and freight calculation, promotions, returns, purchase-order receiving, and individual staff sign-in are outside this release. Historical orders must still display their stored charges and discounts.
