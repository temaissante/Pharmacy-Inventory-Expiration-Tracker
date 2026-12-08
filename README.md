# Pharmacy Medicine Inventory and Expiration Tracker

A C# (.NET 10.0) console application that manages a pharmacy's medicines,
stock levels, expiry dates, user accounts and sales. All data is saved in
text files using System.IO.

## Features
- Add, view, search, filter, update, delete and restock medicines
- Alerts for expired, expiring (30 days), low stock and out of stock medicines
- Point of sale with prescription check, payment, change and receipt
- Daily, monthly and yearly sales reports and an inventory dashboard
- Admin, Staff and Customer accounts with their own menus

## Requirements
- .NET 10.0 SDK
- Visual Studio (or any editor with the .NET CLI)
- Spectre.Console NuGet package

## How to run
1. Clone or download this repository.
2. Open the solution in Visual Studio, or run `dotnet run` in the project folder.
3. Log in with the default admin account:
   - Username: admin
   - Password: admin123

## Data files
The program creates these text files in its working folder:
medicines_OTC_Generic.txt, medicines_OTC_Branded.txt,
medicines_Prescription_Generic.txt, medicines_Prescription_Branded.txt,
users.txt and sales.txt.

## Author
Padilla, Josh Van Lee B. | BSCPE-2 | CPE261-H2

Instructor: Engr. Julian N. Semblante
