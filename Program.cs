using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Spectre.Console;

namespace Pharmacy_Medicine_Inventory_And_Expiration_Tracker
{
    // Medicine type: over-the-counter or needs a doctor's prescription

    enum MedicineType
    {
        OTC,
        Prescription
    }

    // Medicine brand: generic or branded
    enum MedicineBrand
    {
        Generic,
        Branded
    }

    // Medicine: data of one medicine

    class Medicine
    {
        // a medicine is "expiring soon" when it expires within this many days
        public const int ExpiryWarningDays = 30;
        // a medicine is "low on stock" when this many or fewer are left
        public const int LowStockLimit = 10;

        private int id;
        private string name;
        private string category;
        private MedicineType type;
        private MedicineBrand brand;
        private int quantity;
        private decimal price;
        private DateTime expiryDate;

        public Medicine(int id, string name, string category, MedicineType type, MedicineBrand brand, int quantity, decimal price, DateTime expiryDate)
        {
            this.id = id;
            this.name = name;
            this.category = category;
            this.type = type;
            this.brand = brand;
            this.quantity = quantity;
            this.price = price;
            this.expiryDate = expiryDate;
        }

        public int Id { get { return id; } }
        public string Name { get { return name; } set { name = value; } }
        public string Category { get { return category; } set { category = value; } }
        public MedicineType Type { get { return type; } set { type = value; } }
        public MedicineBrand Brand { get { return brand; } set { brand = value; } }
        public int Quantity { get { return quantity; } set { quantity = value; } }
        public decimal Price { get { return price; } set { price = value; } }
        public DateTime ExpiryDate { get { return expiryDate; } set { expiryDate = value; } }

        public string TypeText()
        {
            if (type == MedicineType.Prescription)
            {
                return "Prescription";
            }
            return "OTC";
        }

        public string BrandText()
        {
            if (brand == MedicineBrand.Branded)
            {
                return "Branded";
            }
            return "Generic";
        }

        public bool IsExpired()
        {
            return expiryDate.Date < DateTime.Today;
        }

        public bool IsExpiringSoon()
        {
            return !IsExpired() && expiryDate.Date <= DateTime.Today.AddDays(ExpiryWarningDays);
        }

        public int DaysLeft()
        {
            return (int)(expiryDate.Date - DateTime.Today).TotalDays;
        }

        public bool IsLowStock()
        {
            return quantity <= LowStockLimit;
        }

        // text shown in the Status column of the tables
        public string StatusText()
        {
            string text = "";
            if (IsExpired())
            {
                text = "EXPIRED";
            }
            else if (IsExpiringSoon())
            {
                int days = DaysLeft();
                if (days == 0)
                {
                    text = "Expiring today";
                }
                else if (days == 1)
                {
                    text = "Expiring in 1 day";
                }
                else
                {
                    text = "Expiring in " + days + " days";
                }
            }

            if (IsLowStock())
            {
                string stock = "LOW STOCK";
                if (quantity == 0)
                {
                    stock = "OUT OF STOCK";
                }
                if (text == "")
                {
                    text = stock;
                }
                else
                {
                    text = text + ", " + stock;
                }
            }

            if (text == "")
            {
                text = "OK";
            }
            return text;
        }

        // convert medicine data to a CSV line for file storage
        public string ToCsvLine()
        {
            return id + "," + name + "," + category + "," + type + "," + brand + "," + quantity + ","
                + price.ToString(CultureInfo.InvariantCulture) + ","
                + expiryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        // create a Medicine object from a CSV line
        public static Medicine FromCsvLine(string csvLine)
        {
            string[] p = csvLine.Split(',');
            if (p.Length == 8)
            {
                MedicineType t = (MedicineType)Enum.Parse(typeof(MedicineType), p[3]);
                MedicineBrand b = (MedicineBrand)Enum.Parse(typeof(MedicineBrand), p[4]);
                return new Medicine(int.Parse(p[0]), p[1], p[2], t, b, int.Parse(p[5]),
                    decimal.Parse(p[6], CultureInfo.InvariantCulture),
                    DateTime.ParseExact(p[7], "yyyy-MM-dd", CultureInfo.InvariantCulture));
            }
            if (p.Length == 7)
            {
                // older format without the brand column: treated as generic
                MedicineType t = (MedicineType)Enum.Parse(typeof(MedicineType), p[3]);
                return new Medicine(int.Parse(p[0]), p[1], p[2], t, MedicineBrand.Generic, int.Parse(p[4]),
                    decimal.Parse(p[5], CultureInfo.InvariantCulture),
                    DateTime.ParseExact(p[6], "yyyy-MM-dd", CultureInfo.InvariantCulture));
            }
            if (p.Length == 6)
            {
                // oldest format without type and brand: treated as OTC and generic
                return new Medicine(int.Parse(p[0]), p[1], p[2], MedicineType.OTC, MedicineBrand.Generic, int.Parse(p[3]),
                    decimal.Parse(p[4], CultureInfo.InvariantCulture),
                    DateTime.ParseExact(p[5], "yyyy-MM-dd", CultureInfo.InvariantCulture));
            }
            return null;
        }
    }

    // PharmacyInventory: list of medicines + categorized file saving
    // (one file for each type and brand, for example medicines_OTC_Generic.txt)
 
    class PharmacyInventory
    {
        private List<Medicine> items = new List<Medicine>();
        private const string legacyFile = "pharmacy_data.txt";

        public PharmacyInventory()
        {
            LoadFromFile();
        }

        public static string FileNameFor(MedicineType type, MedicineBrand brand)
        {
            return "medicines_" + type + "_" + brand + ".txt";
        }

        public void LoadFromFile()
        {
            items.Clear();
            bool foundCategoryFiles = false;

            foreach (MedicineType t in Enum.GetValues(typeof(MedicineType)))
            {
                foreach (MedicineBrand b in Enum.GetValues(typeof(MedicineBrand)))
                {
                    string path = FileNameFor(t, b);
                    if (File.Exists(path))
                    {
                        foundCategoryFiles = true;
                        LoadLines(path);
                    }
                }
            }

            // first run after the update: read the old single file once
            if (!foundCategoryFiles && File.Exists(legacyFile))
            {
                LoadLines(legacyFile);
                SaveToFile();
            }
        }

        private void LoadLines(string path)
        {
            string[] lines = File.ReadAllLines(path);
            foreach (string line in lines)
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    try
                    {
                        Medicine m = Medicine.FromCsvLine(line);
                        if (m != null)
                        {
                            items.Add(m);
                        }
                    }
                    catch (Exception)
                    {
                        // skip this line if it is damaged
                    }
                }
            }
        }

        public void SaveToFile()
        {
            foreach (MedicineType t in Enum.GetValues(typeof(MedicineType)))
            {
                foreach (MedicineBrand b in Enum.GetValues(typeof(MedicineBrand)))
                {
                    List<string> lines = new List<string>();
                    foreach (Medicine m in items)
                    {
                        if (m.Type == t && m.Brand == b)
                        {
                            lines.Add(m.ToCsvLine());
                        }
                    }
                    File.WriteAllLines(FileNameFor(t, b), lines);
                }
            }
        }

        public bool AddMedicine(Medicine m)
        {
            if (SearchById(m.Id) != null)
            {
                return false;
            }
            items.Add(m);
            SaveToFile();
            return true;
        }

        public List<Medicine> GetAll()
        {
            return items;
        }

        public List<Medicine> SearchByName(string name)
        {
            List<Medicine> results = new List<Medicine>();
            foreach (Medicine m in items)
            {
                if (m.Name.ToLower().Contains(name.ToLower()))
                {
                    results.Add(m);
                }
            }
            return results;
        }

        public Medicine SearchById(int id)
        {
            foreach (Medicine m in items)
            {
                if (m.Id == id)
                {
                    return m;
                }
            }
            return null;
        }

        // combine several filters. An empty text, a null type or brand,
        // a price of 0 to decimal.MaxValue, and the status "any" mean "do not filter".
        // status can be any, low, out, expiring, expired
        public List<Medicine> Filter(string name, string category, MedicineType? type, MedicineBrand? brand, decimal minPrice, decimal maxPrice, string status)
        {
            List<Medicine> results = new List<Medicine>();
            foreach (Medicine m in items)
            {
                if (name != "" && !m.Name.ToLower().Contains(name.ToLower()))
                {
                    continue;
                }
                if (category != "" && !m.Category.ToLower().Contains(category.ToLower()))
                {
                    continue;
                }
                if (type.HasValue && m.Type != type.Value)
                {
                    continue;
                }
                if (brand.HasValue && m.Brand != brand.Value)
                {
                    continue;
                }
                if (m.Price < minPrice || m.Price > maxPrice)
                {
                    continue;
                }
                if (status == "low" && !m.IsLowStock())
                {
                    continue;
                }
                if (status == "out" && m.Quantity > 0)
                {
                    continue;
                }
                if (status == "expiring" && !m.IsExpiringSoon())
                {
                    continue;
                }
                if (status == "expired" && !m.IsExpired())
                {
                    continue;
                }
                results.Add(m);
            }
            return results;
        }

        public bool UpdateMedicine(int id, Medicine updated)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Id == id)
                {
                    items[i] = updated;
                    SaveToFile();
                    return true;
                }
            }
            return false;
        }

        public bool DeleteMedicine(int id)
        {
            Medicine m = SearchById(id);
            if (m == null)
            {
                return false;
            }
            items.Remove(m);
            SaveToFile();
            return true;
        }

        public bool AddStock(int id, int amount)
        {
            Medicine m = SearchById(id);
            if (m == null)
            {
                return false;
            }
            m.Quantity = m.Quantity + amount;
            SaveToFile();
            return true;
        }

        public bool ReduceStock(int id, int amount)
        {
            Medicine m = SearchById(id);
            if (m == null || m.Quantity < amount)
            {
                return false;
            }
            m.Quantity = m.Quantity - amount;
            SaveToFile();
            return true;
        }

        // medicines that are expired or expiring soon
        public List<Medicine> GetExpiringSoon()
        {
            List<Medicine> results = new List<Medicine>();
            foreach (Medicine m in items)
            {
                if (m.IsExpired() || m.IsExpiringSoon())
                {
                    results.Add(m);
                }
            }
            return results;
        }

        // medicines with a low quantity (including out of stock)
        public List<Medicine> GetLowStock()
        {
            List<Medicine> results = new List<Medicine>();
            foreach (Medicine m in items)
            {
                if (m.IsLowStock())
                {
                    results.Add(m);
                }
            }
            return results;
        }
    }

    // User accounts: Admin, Staff, Customer (inheritance)

    abstract class User
    {
        private string username;
        private string password;
        private string fullName;

        public User(string username, string password, string fullName)
        {
            this.username = username;
            this.password = password;
            this.fullName = fullName;
        }

        public string Username { get { return username; } }
        public string Password { get { return password; } }
        public string FullName { get { return fullName; } }

        public abstract string Role { get; }

        public string ToCsvLine()
        {
            return Role + "," + username + "," + password + "," + fullName;
        }

        public static User FromCsvLine(string csvLine)
        {
            string[] p = csvLine.Split(',');
            if (p.Length != 4)
            {
                return null;
            }
            switch (p[0])
            {
                case "Admin": return new Admin(p[1], p[2], p[3]);
                case "Staff": return new Staff(p[1], p[2], p[3]);
                case "Customer": return new Customer(p[1], p[2], p[3]);
            }
            return null;
        }
    }

    class Admin : User
    {
        public Admin(string username, string password, string fullName)
            : base(username, password, fullName)
        {
        }

        public override string Role { get { return "Admin"; } }
    }

    class Staff : User
    {
        public Staff(string username, string password, string fullName)
            : base(username, password, fullName)
        {
        }

        public override string Role { get { return "Staff"; } }
    }

    class Customer : User
    {
        public Customer(string username, string password, string fullName)
            : base(username, password, fullName)
        {
        }

        public override string Role { get { return "Customer"; } }
    }

    // UserManager: all accounts + file saving

    class UserManager
    {
        private List<User> users = new List<User>();
        private const string filePath = "users.txt";

        public UserManager()
        {
            LoadFromFile();
            if (users.Count == 0)
            {
                // default admin account for the first run
                users.Add(new Admin("admin", "admin123", "Store Owner"));
                SaveToFile();
            }
        }

        public void LoadFromFile()
        {
            if (File.Exists(filePath))
            {
                users.Clear();
                string[] lines = File.ReadAllLines(filePath);
                foreach (string line in lines)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        User u = User.FromCsvLine(line);
                        if (u != null)
                        {
                            users.Add(u);
                        }
                    }
                }
            }
        }

        public void SaveToFile()
        {
            List<string> lines = new List<string>();
            foreach (User u in users)
            {
                lines.Add(u.ToCsvLine());
            }
            File.WriteAllLines(filePath, lines);
        }

        public User FindByUsername(string username)
        {
            foreach (User u in users)
            {
                if (string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase))
                {
                    return u;
                }
            }
            return null;
        }

        public User Login(string username, string password)
        {
            User u = FindByUsername(username);
            if (u != null && u.Password == password)
            {
                return u;
            }
            return null;
        }

        public bool AddUser(User u)
        {
            if (FindByUsername(u.Username) != null)
            {
                return false;
            }
            users.Add(u);
            SaveToFile();
            return true;
        }

        public bool RemoveUser(string username)
        {
            User u = FindByUsername(username);
            if (u == null)
            {
                return false;
            }
            users.Remove(u);
            SaveToFile();
            return true;
        }

        public List<User> GetAll()
        {
            return users;
        }
    }

    // SaleItem and Sale: one line of a sale and one whole sale

    class SaleItem
    {
        private int medicineId;
        private string medicineName;
        private decimal unitPrice;
        private int quantity;
        private MedicineType type;
        private MedicineBrand brand;

        public SaleItem(int medicineId, string medicineName, decimal unitPrice, int quantity, MedicineType type, MedicineBrand brand)
        {
            this.medicineId = medicineId;
            this.medicineName = medicineName;
            this.unitPrice = unitPrice;
            this.quantity = quantity;
            this.type = type;
            this.brand = brand;
        }

        public int MedicineId { get { return medicineId; } }
        public string MedicineName { get { return medicineName; } }
        public decimal UnitPrice { get { return unitPrice; } }
        public int Quantity { get { return quantity; } set { quantity = value; } }
        public MedicineType Type { get { return type; } }
        public MedicineBrand Brand { get { return brand; } }

        public string TypeText()
        {
            if (type == MedicineType.Prescription)
            {
                return "Rx";
            }
            return "OTC";
        }

        public decimal Subtotal()
        {
            return unitPrice * quantity;
        }
    }

    class Sale
    {
        private int saleId;
        private DateTime saleDate;
        private string staffUsername;
        private string customerName;
        private decimal amountPaid;
        private List<SaleItem> items = new List<SaleItem>();

        public Sale(int saleId, DateTime saleDate, string staffUsername, string customerName)
        {
            this.saleId = saleId;
            this.saleDate = saleDate;
            this.staffUsername = staffUsername;
            this.customerName = customerName;
        }

        public int SaleId { get { return saleId; } }
        public DateTime SaleDate { get { return saleDate; } }
        public string StaffUsername { get { return staffUsername; } }
        public string CustomerName { get { return customerName; } }
        public decimal AmountPaid { get { return amountPaid; } set { amountPaid = value; } }
        public List<SaleItem> Items { get { return items; } }

        // if the medicine is already in the sale, add to its quantity
        public void AddItem(SaleItem newItem)
        {
            foreach (SaleItem item in items)
            {
                if (item.MedicineId == newItem.MedicineId)
                {
                    item.Quantity = item.Quantity + newItem.Quantity;
                    return;
                }
            }
            items.Add(newItem);
        }

        public int QuantityOf(int medicineId)
        {
            foreach (SaleItem item in items)
            {
                if (item.MedicineId == medicineId)
                {
                    return item.Quantity;
                }
            }
            return 0;
        }

        public decimal Total()
        {
            decimal total = 0;
            foreach (SaleItem item in items)
            {
                total = total + item.Subtotal();
            }
            return total;
        }

        public int ItemCount()
        {
            int count = 0;
            foreach (SaleItem item in items)
            {
                count = count + item.Quantity;
            }
            return count;
        }
    }

    // SalesManager: all sales + file saving + report filters

    class SalesManager
    {
        private List<Sale> sales = new List<Sale>();
        private const string filePath = "sales.txt";

        public SalesManager()
        {
            LoadFromFile();
        }

        public void LoadFromFile()
        {
            if (!File.Exists(filePath))
            {
                return;
            }

            sales.Clear();
            Dictionary<int, Sale> lookup = new Dictionary<int, Sale>();
            string[] lines = File.ReadAllLines(filePath);
            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }
                try
                {
                    // saleId,dateTime,staff,customer,amountPaid,medId,medName,unitPrice,qty,type,brand
                    // (older files have no brand column)
                    string[] p = line.Split(',');
                    if (p.Length != 10 && p.Length != 11)
                    {
                        continue;
                    }
                    int saleId = int.Parse(p[0]);
                    Sale s;
                    if (!lookup.TryGetValue(saleId, out s))
                    {
                        DateTime date = DateTime.ParseExact(p[1], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                        s = new Sale(saleId, date, p[2], p[3]);
                        s.AmountPaid = decimal.Parse(p[4], CultureInfo.InvariantCulture);
                        lookup[saleId] = s;
                        sales.Add(s);
                    }
                    MedicineType t = (MedicineType)Enum.Parse(typeof(MedicineType), p[9]);
                    MedicineBrand b = MedicineBrand.Generic;
                    if (p.Length == 11)
                    {
                        b = (MedicineBrand)Enum.Parse(typeof(MedicineBrand), p[10]);
                    }
                    s.AddItem(new SaleItem(int.Parse(p[5]), p[6], decimal.Parse(p[7], CultureInfo.InvariantCulture), int.Parse(p[8]), t, b));
                }
                catch (Exception)
                {
                    // skip this line if it is damaged
                }
            }
        }

        public void SaveToFile()
        {
            List<string> lines = new List<string>();
            foreach (Sale s in sales)
            {
                foreach (SaleItem i in s.Items)
                {
                    lines.Add(s.SaleId + ","
                        + s.SaleDate.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + ","
                        + s.StaffUsername + ","
                        + s.CustomerName + ","
                        + s.AmountPaid.ToString(CultureInfo.InvariantCulture) + ","
                        + i.MedicineId + ","
                        + i.MedicineName + ","
                        + i.UnitPrice.ToString(CultureInfo.InvariantCulture) + ","
                        + i.Quantity + ","
                        + i.Type + ","
                        + i.Brand);
                }
            }
            File.WriteAllLines(filePath, lines);
        }

        public int NextSaleId()
        {
            int max = 0;
            foreach (Sale s in sales)
            {
                if (s.SaleId > max)
                {
                    max = s.SaleId;
                }
            }
            return max + 1;
        }

        public void AddSale(Sale s)
        {
            sales.Add(s);
            SaveToFile();
        }

        public Sale FindById(int saleId)
        {
            foreach (Sale s in sales)
            {
                if (s.SaleId == saleId)
                {
                    return s;
                }
            }
            return null;
        }

        public List<Sale> GetByDate(DateTime day)
        {
            List<Sale> results = new List<Sale>();
            foreach (Sale s in sales)
            {
                if (s.SaleDate.Date == day.Date)
                {
                    results.Add(s);
                }
            }
            return results;
        }

        public List<Sale> GetByMonth(int year, int month)
        {
            List<Sale> results = new List<Sale>();
            foreach (Sale s in sales)
            {
                if (s.SaleDate.Year == year && s.SaleDate.Month == month)
                {
                    results.Add(s);
                }
            }
            return results;
        }

        public List<Sale> GetByYear(int year)
        {
            List<Sale> results = new List<Sale>();
            foreach (Sale s in sales)
            {
                if (s.SaleDate.Year == year)
                {
                    results.Add(s);
                }
            }
            return results;
        }

        public List<Sale> GetByCustomer(string username)
        {
            List<Sale> results = new List<Sale>();
            foreach (Sale s in sales)
            {
                if (string.Equals(s.CustomerName, username, StringComparison.OrdinalIgnoreCase))
                {
                    results.Add(s);
                }
            }
            return results;
        }
    }

    // Util: money format and category names

    static class Util
    {
        public static string Money(decimal value)
        {
            return value.ToString("N2", CultureInfo.InvariantCulture);
        }

        // for example "OTC Generic" or "Rx Branded"
        public static string Category(MedicineType type, MedicineBrand brand)
        {
            string typeText = "OTC";
            if (type == MedicineType.Prescription)
            {
                typeText = "Rx";
            }
            return typeText + " " + brand;
        }
    }

    // ConsoleTable: draws a table using Spectre.Console

    static class ConsoleTable
    {
        public static void Print(string[] headers, List<string[]> rows)
        {
            Table table = new Table();
            table.Border(TableBorder.Rounded);

            foreach (string header in headers)
            {
                table.AddColumn("[bold]" + Markup.Escape(header) + "[/]");
            }

            foreach (string[] row in rows)
            {
                string[] cells = new string[row.Length];
                for (int c = 0; c < row.Length; c++)
                {
                    cells[c] = Colorize(row[c]);
                }
                table.AddRow(cells);
            }

            AnsiConsole.Write(table);
        }

        // colors the status words so they are easy to notice
        private static string Colorize(string text)
        {
            if (text.StartsWith("EXPIRED"))
            {
                return "[red bold]" + Markup.Escape(text) + "[/]";
            }
            if (text.StartsWith("Expiring"))
            {
                return "[yellow]" + Markup.Escape(text) + "[/]";
            }
            if (text.StartsWith("LOW") || text.StartsWith("OUT OF"))
            {
                return "[red]" + Markup.Escape(text) + "[/]";
            }
            if (text == "OK")
            {
                return "[green]OK[/]";
            }
            return Markup.Escape(text);
        }
    }

    // Receipt: prints the receipt of a sale

    class Receipt
    {
        public static void Print(Sale sale)
        {
            Console.WriteLine();
            Console.WriteLine("========================================");
            Console.WriteLine("            PHARMACY RECEIPT");
            Console.WriteLine("========================================");
            Console.WriteLine("Receipt No. : " + sale.SaleId.ToString("D5"));
            Console.WriteLine("Date        : " + sale.SaleDate.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            Console.WriteLine("Cashier     : " + sale.StaffUsername);
            Console.WriteLine("Customer    : " + sale.CustomerName);
            Console.WriteLine();

            string[] headers = { "Item", "Type", "Qty", "Price", "Subtotal" };
            List<string[]> rows = new List<string[]>();
            foreach (SaleItem i in sale.Items)
            {
                rows.Add(new string[] { i.MedicineName, i.TypeText(), i.Quantity.ToString(),
                    Util.Money(i.UnitPrice), Util.Money(i.Subtotal()) });
            }
            ConsoleTable.Print(headers, rows);

            Console.WriteLine("TOTAL       : PHP " + Util.Money(sale.Total()));
            Console.WriteLine("AMOUNT PAID : PHP " + Util.Money(sale.AmountPaid));
            Console.WriteLine("CHANGE      : PHP " + Util.Money(sale.AmountPaid - sale.Total()));
            Console.WriteLine();
            Console.WriteLine("Rx = prescription medicine");
            Console.WriteLine("     Thank you for your purchase!");
            Console.WriteLine("========================================");
        }
    }

    // Program: menus for each role
   
    class Program
    {
        private static PharmacyInventory inventory = new PharmacyInventory();
        private static UserManager userManager = new UserManager();
        private static SalesManager salesManager = new SalesManager();
        private static User currentUser = null;

        static void Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            bool running = true;
            while (running)
            {
                running = LoginMenu();
            }
        }

        // login

        static bool LoginMenu()
        {
            Console.WriteLine();
            Console.WriteLine("=== Pharmacy Management System ===");
            Console.WriteLine("1. Login");
            Console.WriteLine("2. Register as customer");
            Console.WriteLine("0. Exit");
            Console.Write("Choose an option: ");
            string choice = ReadLineSafe();
            Console.WriteLine();

            switch (choice)
            {
                case "1":
                    if (LoginScreen())
                    {
                        RunRoleMenu();
                    }
                    break;
                case "2":
                    RegisterCustomerScreen();
                    break;
                case "0":
                    Console.WriteLine("Exiting program. Goodbye!");
                    return false;
                default:
                    Console.WriteLine("Invalid choice. Please enter 0, 1, or 2.");
                    break;
            }
            return true;
        }

        static bool LoginScreen()
        {
            Console.WriteLine("--- Login ---");
            Console.Write("Username: ");
            string username = ReadLineSafe().Trim();
            string password = ReadMasked("Password: ").Trim();

            User user = userManager.Login(username, password);
            if (user == null)
            {
                Console.WriteLine("Incorrect username or password.");
                return false;
            }

            currentUser = user;
            Console.WriteLine("Welcome, " + user.FullName + " (" + user.Role + ")!");
            return true;
        }

        static void RegisterCustomerScreen()
        {
            Console.WriteLine("--- Register as customer ---");
            string username = ReadUsername("Username: ");
            string password = ReadPassword("Password (at least 4 characters): ");
            string fullName = ReadText("Full name: ");

            userManager.AddUser(new Customer(username, password, fullName));
            Console.WriteLine("Account created. You can now log in.");
        }

        static void RunRoleMenu()
        {
            if (currentUser.Role == "Admin")
            {
                ShowNotifications(false);
                AdminMenu();
            }
            else if (currentUser.Role == "Staff")
            {
                ShowNotifications(false);
                StaffMenu();
            }
            else
            {
                CustomerMenu();
            }
            currentUser = null;
        }

        // notifs

        // shows a box with the medicines that are expired, about to expire, or low on stock.
        // when showWhenEmpty is false, nothing is shown if there is nothing to report.
        static void ShowNotifications(bool showWhenEmpty)
        {
            List<string> lines = new List<string>();

            foreach (Medicine m in inventory.GetExpiringSoon())
            {
                string name = Markup.Escape(m.Name);
                if (m.IsExpired())
                {
                    lines.Add("[red bold]EXPIRED[/]    " + name + " (ID " + m.Id + ") expired on "
                        + m.ExpiryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                }
                else
                {
                    int days = m.DaysLeft();
                    string when = "in " + days + " days";
                    if (days == 0)
                    {
                        when = "today";
                    }
                    else if (days == 1)
                    {
                        when = "in 1 day";
                    }
                    lines.Add("[yellow]EXPIRING[/]   " + name + " (ID " + m.Id + ") expires " + when);
                }
            }

            foreach (Medicine m in inventory.GetLowStock())
            {
                string name = Markup.Escape(m.Name);
                if (m.Quantity == 0)
                {
                    lines.Add("[red]OUT OF STOCK[/] " + name + " (ID " + m.Id + ")");
                }
                else
                {
                    lines.Add("[red]LOW STOCK[/]   " + name + " (ID " + m.Id + ") only " + m.Quantity + " left");
                }
            }

            if (lines.Count == 0)
            {
                if (showWhenEmpty)
                {
                    Console.WriteLine("No notifications. Stock and expiry dates are fine.");
                }
                return;
            }

            Console.WriteLine();
            AnsiConsole.Write(new Panel(string.Join("\n", lines)).Header("Notifications").BorderColor(Color.Yellow));
        }

        // after a sale, warn about the medicines that are now low on stock
        static void ShowLowStockAfterSale(Sale sale)
        {
            foreach (SaleItem item in sale.Items)
            {
                Medicine m = inventory.SearchById(item.MedicineId);
                if (m != null && m.IsLowStock())
                {
                    AnsiConsole.MarkupLine("[red]LOW STOCK:[/] " + Markup.Escape(m.Name) + " only " + m.Quantity + " left. Please restock.");
                }
            }
        }

        // admin

        static void AdminMenu()
        {
            bool loggedIn = true;
            while (loggedIn)
            {
                Console.WriteLine();
                Console.WriteLine("=== Admin Menu (" + currentUser.FullName + ") ===");
                Console.WriteLine("1. View all medicines");
                Console.WriteLine("2. Add medicine");
                Console.WriteLine("3. Search and filter medicines");
                Console.WriteLine("4. Update medicine");
                Console.WriteLine("5. Delete medicine");
                Console.WriteLine("6. Notifications (expiry and low stock)");
                Console.WriteLine("7. Expiration alert (table)");
                Console.WriteLine("8. Inventory dashboard (charts)");
                Console.WriteLine("9. Manage accounts");
                Console.WriteLine("10. Sales reports");
                Console.WriteLine("11. View receipt by number");
                Console.WriteLine("0. Logout");
                Console.Write("Choose an option: ");
                string choice = ReadLineSafe();
                Console.WriteLine();

                switch (choice)
                {
                    case "1": ViewScreen(false); break;
                    case "2": AddMedicineScreen(); break;
                    case "3": SearchScreen(false); break;
                    case "4": UpdateMedicineScreen(); break;
                    case "5": DeleteMedicineScreen(); break;
                    case "6": ShowNotifications(true); break;
                    case "7": ExpirationScreen(); break;
                    case "8": DashboardScreen(); break;
                    case "9": ManageAccountsMenu(); break;
                    case "10": ReportsMenu(); break;
                    case "11": ReceiptScreen(false); break;
                    case "0":
                        Console.WriteLine("Logged out.");
                        loggedIn = false;
                        break;
                    default:
                        Console.WriteLine("Invalid choice. Please enter a number from 0 to 11.");
                        break;
                }
            }
        }

        static void AddMedicineScreen()
        {
            Console.WriteLine("--- Add medicine ---");
            int id = ReadInt("ID: ", 1);
            if (inventory.SearchById(id) != null)
            {
                Console.WriteLine("A medicine with that ID already exists.");
                return;
            }
            string name = ReadText("Name: ");
            string category = ReadText("Category (for example Antibiotic): ");
            MedicineType type = ReadType();
            MedicineBrand brand = ReadBrand();
            int quantity = ReadInt("Quantity: ", 0);
            decimal price = ReadDecimal("Price: ");
            DateTime expiry = ReadDate("Expiry date (yyyy-MM-dd): ");

            inventory.AddMedicine(new Medicine(id, name, category, type, brand, quantity, price, expiry));
            Console.WriteLine("Medicine added and saved to " + PharmacyInventory.FileNameFor(type, brand) + ".");
        }

        static void UpdateMedicineScreen()
        {
            Console.WriteLine("--- Update medicine ---");
            int id = ReadInt("ID of the medicine to update: ", 1);
            Medicine existing = inventory.SearchById(id);
            if (existing == null)
            {
                Console.WriteLine("No medicine found with that ID.");
                return;
            }

            Console.WriteLine("Current details:");
            PrintMedicineTable(new List<Medicine> { existing });
            Console.WriteLine("Enter the new details:");

            string name = ReadText("Name: ");
            string category = ReadText("Category: ");
            MedicineType type = ReadType();
            MedicineBrand brand = ReadBrand();
            int quantity = ReadInt("Quantity: ", 0);
            decimal price = ReadDecimal("Price: ");
            DateTime expiry = ReadDate("Expiry date (yyyy-MM-dd): ");

            inventory.UpdateMedicine(id, new Medicine(id, name, category, type, brand, quantity, price, expiry));
            Console.WriteLine("Medicine updated and changes saved to file.");
        }

        static void DeleteMedicineScreen()
        {
            Console.WriteLine("--- Delete medicine ---");
            int id = ReadInt("ID of the medicine to delete: ", 1);
            if (inventory.DeleteMedicine(id))
            {
                Console.WriteLine("Medicine deleted and file updated.");
            }
            else
            {
                Console.WriteLine("No medicine found with that ID.");
            }
        }

        // inventory dashboard (charts)

        static void DashboardScreen()
        {
            List<Medicine> all = inventory.GetAll();
            AnsiConsole.Write(new Rule("[bold]Inventory dashboard[/]"));
            if (all.Count == 0)
            {
                Console.WriteLine("No medicines recorded yet.");
                return;
            }

            Color[] colors = { Color.Green, Color.Blue, Color.Yellow, Color.Fuchsia };

            // medicines by category (type and brand)
            AnsiConsole.MarkupLine("[bold]Medicines by category[/]");
            BreakdownChart byCategory = new BreakdownChart().Width(60);
            int colorIndex = 0;
            foreach (MedicineType t in Enum.GetValues(typeof(MedicineType)))
            {
                foreach (MedicineBrand b in Enum.GetValues(typeof(MedicineBrand)))
                {
                    int count = 0;
                    foreach (Medicine m in all)
                    {
                        if (m.Type == t && m.Brand == b)
                        {
                            count++;
                        }
                    }
                    if (count > 0)
                    {
                        byCategory.AddItem(Util.Category(t, b), count, colors[colorIndex % colors.Length]);
                    }
                    colorIndex++;
                }
            }
            AnsiConsole.Write(byCategory);
            Console.WriteLine();

            // medicines by status
            int expired = 0;
            int expiring = 0;
            int low = 0;
            int ok = 0;
            foreach (Medicine m in all)
            {
                if (m.IsExpired())
                {
                    expired++;
                }
                else if (m.IsExpiringSoon())
                {
                    expiring++;
                }
                else if (m.IsLowStock())
                {
                    low++;
                }
                else
                {
                    ok++;
                }
            }

            AnsiConsole.MarkupLine("[bold]Medicines by status[/]");
            BreakdownChart byStatus = new BreakdownChart().Width(60);
            if (expired > 0)
            {
                byStatus.AddItem("Expired", expired, Color.Red);
            }
            if (expiring > 0)
            {
                byStatus.AddItem("Expiring soon", expiring, Color.Yellow);
            }
            if (low > 0)
            {
                byStatus.AddItem("Low stock", low, Color.Fuchsia);
            }
            if (ok > 0)
            {
                byStatus.AddItem("OK", ok, Color.Green);
            }
            AnsiConsole.Write(byStatus);
            Console.WriteLine();

            // the medicines with the lowest stock
            List<Medicine> sorted = new List<Medicine>(all);
            sorted.Sort((x, y) => x.Quantity.CompareTo(y.Quantity));
            int limit = Math.Min(8, sorted.Count);

            BarChart lowest = new BarChart().Width(60).Label("[bold]Lowest stock (quantity left)[/]").CenterLabel();
            for (int i = 0; i < limit; i++)
            {
                Color barColor = Color.Green;
                if (sorted[i].IsLowStock())
                {
                    barColor = Color.Red;
                }
                lowest.AddItem(sorted[i].Name, sorted[i].Quantity, barColor);
            }
            AnsiConsole.Write(lowest);
        }

        // accounts 

        static void ManageAccountsMenu()
        {
            bool back = false;
            while (!back)
            {
                Console.WriteLine();
                Console.WriteLine("--- Manage accounts ---");
                Console.WriteLine("1. Add staff account");
                Console.WriteLine("2. View all accounts");
                Console.WriteLine("3. Remove staff account");
                Console.WriteLine("0. Back");
                Console.Write("Choose an option: ");
                string choice = ReadLineSafe();
                Console.WriteLine();

                switch (choice)
                {
                    case "1": AddStaffScreen(); break;
                    case "2": ViewAccountsScreen(); break;
                    case "3": RemoveStaffScreen(); break;
                    case "0": back = true; break;
                    default: Console.WriteLine("Invalid choice."); break;
                }
            }
        }

        static void AddStaffScreen()
        {
            Console.WriteLine("--- Add staff account ---");
            string username = ReadUsername("Username: ");
            string password = ReadPassword("Password (at least 4 characters): ");
            string fullName = ReadText("Full name: ");

            userManager.AddUser(new Staff(username, password, fullName));
            Console.WriteLine("Staff account created.");
        }

        static void ViewAccountsScreen()
        {
            Console.WriteLine("--- All accounts ---");
            string[] headers = { "Role", "Username", "Full name" };
            List<string[]> rows = new List<string[]>();
            foreach (User u in userManager.GetAll())
            {
                rows.Add(new string[] { u.Role, u.Username, u.FullName });
            }
            ConsoleTable.Print(headers, rows);
        }

        static void RemoveStaffScreen()
        {
            Console.WriteLine("--- Remove staff account ---");
            string username = ReadText("Username of the staff to remove: ");
            User u = userManager.FindByUsername(username);
            if (u == null || u.Role != "Staff")
            {
                Console.WriteLine("No staff account found with that username.");
                return;
            }
            userManager.RemoveUser(username);
            Console.WriteLine("Staff account removed.");
        }

        // reports

        static void ReportsMenu()
        {
            bool back = false;
            while (!back)
            {
                Console.WriteLine();
                Console.WriteLine("--- Sales reports ---");
                Console.WriteLine("1. Daily report");
                Console.WriteLine("2. Monthly report");
                Console.WriteLine("3. Yearly report");
                Console.WriteLine("0. Back");
                Console.Write("Choose an option: ");
                string choice = ReadLineSafe();
                Console.WriteLine();

                switch (choice)
                {
                    case "1": DailyReport(); break;
                    case "2": MonthlyReport(); break;
                    case "3": YearlyReport(); break;
                    case "0": back = true; break;
                    default: Console.WriteLine("Invalid choice."); break;
                }
            }
        }

        static void DailyReport()
        {
            DateTime day = ReadDayOrToday("Date (yyyy-MM-dd, press Enter for today): ");
            List<Sale> list = salesManager.GetByDate(day);

            Console.WriteLine();
            AnsiConsole.Write(new Rule("[bold]Daily sales report: " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "[/]"));
            if (list.Count == 0)
            {
                Console.WriteLine("No sales recorded for this date.");
                return;
            }

            PrintSalesTable(list);
            Console.WriteLine();
            PrintItemsSold(list);
            PrintSalesCharts(list);
            PrintSalesSummary(list);
        }

        static void MonthlyReport()
        {
            int year = ReadInt("Year (for example 2026): ", 2000, 2100);
            int month = ReadInt("Month (1-12): ", 1, 12);
            List<Sale> list = salesManager.GetByMonth(year, month);

            Console.WriteLine();
            AnsiConsole.Write(new Rule("[bold]Monthly sales report: " + new DateTime(year, month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture) + "[/]"));
            if (list.Count == 0)
            {
                Console.WriteLine("No sales recorded for this month.");
                return;
            }

            string[] headers = { "Date", "Transactions", "Total sales (PHP)" };
            List<string[]> rows = new List<string[]>();
            BarChart perDay = new BarChart().Width(60).Label("[bold]Sales per day (PHP)[/]").CenterLabel();

            int days = DateTime.DaysInMonth(year, month);
            for (int d = 1; d <= days; d++)
            {
                int count = 0;
                decimal total = 0;
                foreach (Sale s in list)
                {
                    if (s.SaleDate.Day == d)
                    {
                        count++;
                        total = total + s.Total();
                    }
                }
                if (count > 0)
                {
                    DateTime theDay = new DateTime(year, month, d);
                    rows.Add(new string[] {
                        theDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        count.ToString(), Util.Money(total) });
                    perDay.AddItem(theDay.ToString("MM-dd", CultureInfo.InvariantCulture), (double)total, Color.Blue);
                }
            }
            ConsoleTable.Print(headers, rows);
            Console.WriteLine();
            AnsiConsole.Write(perDay);
            Console.WriteLine();
            PrintItemsSold(list);
            PrintSalesCharts(list);
            PrintSalesSummary(list);
        }

        static void YearlyReport()
        {
            int year = ReadInt("Year (for example 2026): ", 2000, 2100);
            List<Sale> list = salesManager.GetByYear(year);

            Console.WriteLine();
            AnsiConsole.Write(new Rule("[bold]Yearly sales report: " + year + "[/]"));
            if (list.Count == 0)
            {
                Console.WriteLine("No sales recorded for this year.");
                return;
            }

            string[] headers = { "Month", "Transactions", "Total sales (PHP)" };
            List<string[]> rows = new List<string[]>();
            BarChart perMonth = new BarChart().Width(60).Label("[bold]Sales per month (PHP)[/]").CenterLabel();

            for (int m = 1; m <= 12; m++)
            {
                int count = 0;
                decimal total = 0;
                foreach (Sale s in list)
                {
                    if (s.SaleDate.Month == m)
                    {
                        count++;
                        total = total + s.Total();
                    }
                }
                if (count > 0)
                {
                    string monthName = new DateTime(year, m, 1).ToString("MMMM", CultureInfo.InvariantCulture);
                    rows.Add(new string[] { monthName, count.ToString(), Util.Money(total) });
                    perMonth.AddItem(monthName, (double)total, Color.Blue);
                }
            }
            ConsoleTable.Print(headers, rows);
            Console.WriteLine();
            AnsiConsole.Write(perMonth);
            Console.WriteLine();
            PrintItemsSold(list);
            PrintSalesCharts(list);
            PrintSalesSummary(list);
        }

        static void PrintSalesTable(List<Sale> list)
        {
            string[] headers = { "Receipt No.", "Date & Time", "Cashier", "Customer", "Items", "Total (PHP)" };
            List<string[]> rows = new List<string[]>();
            foreach (Sale s in list)
            {
                rows.Add(new string[] { s.SaleId.ToString("D5"),
                    s.SaleDate.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                    s.StaffUsername, s.CustomerName, s.ItemCount().ToString(), Util.Money(s.Total()) });
            }
            ConsoleTable.Print(headers, rows);
        }

        static void PrintItemsSold(List<Sale> list)
        {
            Dictionary<string, int> qty = new Dictionary<string, int>();
            Dictionary<string, decimal> revenue = new Dictionary<string, decimal>();
            foreach (Sale s in list)
            {
                foreach (SaleItem i in s.Items)
                {
                    if (!qty.ContainsKey(i.MedicineName))
                    {
                        qty[i.MedicineName] = 0;
                        revenue[i.MedicineName] = 0;
                    }
                    qty[i.MedicineName] = qty[i.MedicineName] + i.Quantity;
                    revenue[i.MedicineName] = revenue[i.MedicineName] + i.Subtotal();
                }
            }

            Console.WriteLine("Medicines sold:");
            string[] headers = { "Medicine", "Qty sold", "Sales (PHP)" };
            List<string[]> rows = new List<string[]>();
            foreach (string name in qty.Keys)
            {
                rows.Add(new string[] { name, qty[name].ToString(), Util.Money(revenue[name]) });
            }
            ConsoleTable.Print(headers, rows);
        }

        // Charts: sales per medicine and sales per category (type and brand)
        static void PrintSalesCharts(List<Sale> list)
        {
            Dictionary<string, decimal> byMedicine = new Dictionary<string, decimal>();
            Dictionary<string, decimal> byCategory = new Dictionary<string, decimal>();
            foreach (Sale s in list)
            {
                foreach (SaleItem i in s.Items)
                {
                    string category = Util.Category(i.Type, i.Brand);
                    if (!byMedicine.ContainsKey(i.MedicineName))
                    {
                        byMedicine[i.MedicineName] = 0;
                    }
                    if (!byCategory.ContainsKey(category))
                    {
                        byCategory[category] = 0;
                    }
                    byMedicine[i.MedicineName] = byMedicine[i.MedicineName] + i.Subtotal();
                    byCategory[category] = byCategory[category] + i.Subtotal();
                }
            }

            Console.WriteLine();
            BarChart bars = new BarChart().Width(60).Label("[bold]Sales per medicine (PHP)[/]").CenterLabel();
            foreach (string name in byMedicine.Keys)
            {
                bars.AddItem(name, (double)byMedicine[name], Color.Green);
            }
            AnsiConsole.Write(bars);

            Console.WriteLine();
            AnsiConsole.MarkupLine("[bold]Sales by category[/]");
            Color[] colors = { Color.Green, Color.Blue, Color.Yellow, Color.Fuchsia };
            BreakdownChart pie = new BreakdownChart().Width(60);
            int colorIndex = 0;
            foreach (string category in byCategory.Keys)
            {
                pie.AddItem(category, (double)byCategory[category], colors[colorIndex % colors.Length]);
                colorIndex++;
            }
            AnsiConsole.Write(pie);
        }

        static void PrintSalesSummary(List<Sale> list)
        {
            decimal total = 0;
            foreach (Sale s in list)
            {
                total = total + s.Total();
            }
            Console.WriteLine();
            Console.WriteLine("Total transactions : " + list.Count);
            Console.WriteLine("Total sales        : PHP " + Util.Money(total));
        }

        // staff

        static void StaffMenu()
        {
            bool loggedIn = true;
            while (loggedIn)
            {
                Console.WriteLine();
                Console.WriteLine("=== Staff Menu (" + currentUser.FullName + ") ===");
                Console.WriteLine("1. View all medicines");
                Console.WriteLine("2. Search and filter medicines");
                Console.WriteLine("3. Notifications (expiry and low stock)");
                Console.WriteLine("4. Expiration alert (table)");
                Console.WriteLine("5. POS - new sale");
                Console.WriteLine("6. Restock medicine");
                Console.WriteLine("7. Reprint receipt");
                Console.WriteLine("0. Logout");
                Console.Write("Choose an option: ");
                string choice = ReadLineSafe();
                Console.WriteLine();

                switch (choice)
                {
                    case "1": ViewScreen(false); break;
                    case "2": SearchScreen(false); break;
                    case "3": ShowNotifications(true); break;
                    case "4": ExpirationScreen(); break;
                    case "5": PosScreen(); break;
                    case "6": RestockScreen(); break;
                    case "7": ReceiptScreen(false); break;
                    case "0":
                        Console.WriteLine("Logged out.");
                        loggedIn = false;
                        break;
                    default:
                        Console.WriteLine("Invalid choice. Please enter a number from 0 to 7.");
                        break;
                }
            }
        }

        static void RestockScreen()
        {
            Console.WriteLine("--- Restock medicine ---");
            int id = ReadInt("Medicine ID: ", 1);
            Medicine m = inventory.SearchById(id);
            if (m == null)
            {
                Console.WriteLine("No medicine found with that ID.");
                return;
            }
            Console.WriteLine("Selected: " + m.Name + " (current stock: " + m.Quantity + ")");
            int amount = ReadInt("Quantity to add: ", 1);
            inventory.AddStock(id, amount);
            Console.WriteLine("Stock updated. New stock: " + m.Quantity);
        }

        static void PosScreen()
        {
            Console.WriteLine("--- Point of Sale ---");
            Console.Write("Customer username (press Enter for walk-in): ");
            string customer = ReadLineSafe().Trim();
            if (customer == "")
            {
                customer = "Walk-in";
            }
            else
            {
                User found = userManager.FindByUsername(customer);
                if (found == null || found.Role != "Customer")
                {
                    Console.WriteLine("Customer account not found. Sale cancelled.");
                    return;
                }
                customer = found.Username;
            }

            Sale cart = new Sale(salesManager.NextSaleId(), DateTime.Now, currentUser.Username, customer);

            bool adding = true;
            while (adding)
            {
                Console.WriteLine();
                int id = ReadInt("Medicine ID to add (0 to finish): ", 0);
                if (id == 0)
                {
                    adding = false;
                }
                else
                {
                    AddToCart(cart, id);
                }
            }

            if (cart.Items.Count == 0)
            {
                Console.WriteLine("No items in the cart. Sale cancelled.");
                return;
            }

            Console.WriteLine();
            Console.WriteLine("--- Order summary ---");
            PrintCart(cart);

            if (!ReadYesNo("Proceed to payment? (y/n): "))
            {
                Console.WriteLine("Sale cancelled.");
                return;
            }

            decimal paid = ReadPayment(cart.Total());
            if (paid < 0)
            {
                Console.WriteLine("Sale cancelled.");
                return;
            }
            cart.AmountPaid = paid;

            foreach (SaleItem item in cart.Items)
            {
                inventory.ReduceStock(item.MedicineId, item.Quantity);
            }
            salesManager.AddSale(cart);

            Console.WriteLine("Sale completed.");
            Receipt.Print(cart);
            ShowLowStockAfterSale(cart);
        }

        static void AddToCart(Sale cart, int id)
        {
            Medicine m = inventory.SearchById(id);
            if (m == null)
            {
                Console.WriteLine("No medicine found with that ID.");
                return;
            }
            if (m.IsExpired())
            {
                Console.WriteLine("This medicine is expired and cannot be sold.");
                return;
            }

            int available = m.Quantity - cart.QuantityOf(id);
            if (available <= 0)
            {
                Console.WriteLine("Out of stock.");
                return;
            }

            Console.WriteLine("Selected: " + m.Name + " (" + Util.Category(m.Type, m.Brand) + ") - PHP " + Util.Money(m.Price) + ", available: " + available);
            if (m.IsExpiringSoon())
            {
                AnsiConsole.MarkupLine("[yellow]Warning:[/] this medicine expires in " + m.DaysLeft() + " day(s).");
            }

            if (m.Type == MedicineType.Prescription)
            {
                if (!ReadYesNo("This medicine needs a doctor's prescription. Prescription presented? (y/n): "))
                {
                    Console.WriteLine("Cannot sell a prescription medicine without a prescription.");
                    return;
                }
            }

            int qty = ReadInt("Quantity: ", 1);
            if (qty > available)
            {
                Console.WriteLine("Only " + available + " available.");
                return;
            }

            cart.AddItem(new SaleItem(m.Id, m.Name, m.Price, qty, m.Type, m.Brand));
            Console.WriteLine("Added to cart.");
            PrintCart(cart);
        }

        static void PrintCart(Sale cart)
        {
            string[] headers = { "No.", "Item", "Type", "Qty", "Price", "Subtotal" };
            List<string[]> rows = new List<string[]>();
            int number = 1;
            foreach (SaleItem i in cart.Items)
            {
                rows.Add(new string[] { number.ToString(), i.MedicineName, i.TypeText(),
                    i.Quantity.ToString(), Util.Money(i.UnitPrice), Util.Money(i.Subtotal()) });
                number++;
            }
            ConsoleTable.Print(headers, rows);
            Console.WriteLine("Total: PHP " + Util.Money(cart.Total()));
        }

        static decimal ReadPayment(decimal total)
        {
            while (true)
            {
                Console.Write("Amount paid (PHP, 0 to cancel): ");
                decimal value;
                if (decimal.TryParse(ReadLineSafe().Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value >= 0)
                {
                    if (value == 0)
                    {
                        return -1;
                    }
                    if (value >= total)
                    {
                        return value;
                    }
                    Console.WriteLine("Amount is not enough. Total is PHP " + Util.Money(total) + ".");
                }
                else
                {
                    Console.WriteLine("Please enter a valid amount.");
                }
            }
        }

        static void ReceiptScreen(bool ownOnly)
        {
            Console.WriteLine("--- View receipt ---");
            int id = ReadInt("Receipt number: ", 1);
            Sale s = salesManager.FindById(id);
            if (s == null || (ownOnly && !string.Equals(s.CustomerName, currentUser.Username, StringComparison.OrdinalIgnoreCase)))
            {
                Console.WriteLine("Receipt not found.");
                return;
            }
            Receipt.Print(s);
        }

        // customer

        static void CustomerMenu()
        {
            bool loggedIn = true;
            while (loggedIn)
            {
                Console.WriteLine();
                Console.WriteLine("=== Customer Menu (" + currentUser.FullName + ") ===");
                Console.WriteLine("1. View available medicines");
                Console.WriteLine("2. Search and filter medicines");
                Console.WriteLine("3. My purchase history");
                Console.WriteLine("4. View a receipt");
                Console.WriteLine("0. Logout");
                Console.Write("Choose an option: ");
                string choice = ReadLineSafe();
                Console.WriteLine();

                switch (choice)
                {
                    case "1": ViewScreen(true); break;
                    case "2": SearchScreen(true); break;
                    case "3": PurchaseHistoryScreen(); break;
                    case "4": ReceiptScreen(true); break;
                    case "0":
                        Console.WriteLine("Logged out.");
                        loggedIn = false;
                        break;
                    default:
                        Console.WriteLine("Invalid choice. Please enter a number from 0 to 4.");
                        break;
                }
            }
        }

        static void PurchaseHistoryScreen()
        {
            Console.WriteLine("--- My purchase history ---");
            List<Sale> list = salesManager.GetByCustomer(currentUser.Username);
            if (list.Count == 0)
            {
                Console.WriteLine("You have no purchases yet.");
                return;
            }
            PrintSalesTable(list);
        }

        // shared screens

        static void ViewScreen(bool forCustomer)
        {
            Console.WriteLine("--- Medicines ---");
            List<Medicine> list = inventory.GetAll();
            if (forCustomer)
            {
                list = FilterAvailable(list);
            }
            if (list.Count == 0)
            {
                Console.WriteLine("No medicines available.");
                return;
            }
            if (forCustomer)
            {
                PrintCustomerTable(list);
            }
            else
            {
                PrintMedicineTable(list);
            }
        }

        static void SearchScreen(bool forCustomer)
        {
            Console.WriteLine("--- Search and filter medicines ---");
            Console.WriteLine("1. Search by name");
            Console.WriteLine("2. Search by ID");
            Console.WriteLine("3. Filter by type (OTC or Prescription)");
            Console.WriteLine("4. Filter by brand (Branded or Generic)");
            Console.WriteLine("5. Filter by category");
            Console.WriteLine("6. Filter by price range");
            if (!forCustomer)
            {
                Console.WriteLine("7. Filter by stock and expiry status");
            }
            Console.WriteLine("8. Combine several filters");
            Console.Write("Choose: ");
            string option = ReadLineSafe();

            List<Medicine> results = new List<Medicine>();
            if (option == "1")
            {
                string name = ReadText("Name: ");
                results = inventory.SearchByName(name);
            }
            else if (option == "2")
            {
                int id = ReadInt("ID: ", 1);
                Medicine m = inventory.SearchById(id);
                if (m != null)
                {
                    results.Add(m);
                }
            }
            else if (option == "3")
            {
                MedicineType type = ReadType();
                results = inventory.Filter("", "", type, null, 0, decimal.MaxValue, "any");
            }
            else if (option == "4")
            {
                MedicineBrand brand = ReadBrand();
                results = inventory.Filter("", "", null, brand, 0, decimal.MaxValue, "any");
            }
            else if (option == "5")
            {
                string category = ReadText("Category (for example Antibiotic): ");
                results = inventory.Filter("", category, null, null, 0, decimal.MaxValue, "any");
            }
            else if (option == "6")
            {
                decimal min = ReadDecimal("Minimum price: ");
                decimal max = ReadDecimal("Maximum price: ");
                if (max < min)
                {
                    Console.WriteLine("The maximum price must not be lower than the minimum price.");
                    return;
                }
                results = inventory.Filter("", "", null, null, min, max, "any");
            }
            else if (option == "7" && !forCustomer)
            {
                string status = ReadStatus(false);
                results = inventory.Filter("", "", null, null, 0, decimal.MaxValue, status);
            }
            else if (option == "8")
            {
                Console.WriteLine("Combine filters (press Enter to skip any filter)");
                string name = ReadOptionalText("Name contains: ");
                string category = ReadOptionalText("Category contains: ");
                MedicineType? type = ReadOptionalType();
                MedicineBrand? brand = ReadOptionalBrand();
                decimal min = ReadOptionalDecimal("Minimum price", 0);
                decimal max = ReadOptionalDecimal("Maximum price", decimal.MaxValue);
                string status = "any";
                if (!forCustomer)
                {
                    status = ReadStatus(true);
                }
                results = inventory.Filter(name, category, type, brand, min, max, status);
            }
            else
            {
                Console.WriteLine("Invalid choice.");
                return;
            }

            if (forCustomer)
            {
                results = FilterAvailable(results);
            }

            if (results.Count == 0)
            {
                Console.WriteLine("No medicine found.");
            }
            else
            {
                Console.WriteLine(results.Count + " medicine(s) found.");
                if (forCustomer)
                {
                    PrintCustomerTable(results);
                }
                else
                {
                    PrintMedicineTable(results);
                }
            }
        }

        static void ExpirationScreen()
        {
            Console.WriteLine("--- Expiration alert (expired or within " + Medicine.ExpiryWarningDays + " days) ---");
            List<Medicine> list = inventory.GetExpiringSoon();
            if (list.Count == 0)
            {
                Console.WriteLine("No expired or soon-to-expire medicines.");
                return;
            }
            PrintMedicineTable(list);
        }

        // tables

        static List<Medicine> FilterAvailable(List<Medicine> list)
        {
            List<Medicine> results = new List<Medicine>();
            foreach (Medicine m in list)
            {
                if (!m.IsExpired() && m.Quantity > 0)
                {
                    results.Add(m);
                }
            }
            return results;
        }

        static List<Medicine> FilterByType(List<Medicine> list, MedicineType type)
        {
            List<Medicine> results = new List<Medicine>();
            foreach (Medicine m in list)
            {
                if (m.Type == type)
                {
                    results.Add(m);
                }
            }
            return results;
        }

        static void PrintSectionTitle(string title, int count)
        {
            Console.WriteLine();
            AnsiConsole.MarkupLine("[bold underline]" + Markup.Escape(title) + "[/] (" + count + ")");
        }

        // Staff and admin view: one table for OTC, one for prescription medicines
        static void PrintMedicineTable(List<Medicine> list)
        {
            PrintMedicineSection(FilterByType(list, MedicineType.OTC), "Over-the-counter (OTC) medicines");
            PrintMedicineSection(FilterByType(list, MedicineType.Prescription), "Prescription (Rx) medicines");
        }

        static void PrintMedicineSection(List<Medicine> section, string title)
        {
            if (section.Count == 0)
            {
                return; // nothing to show for this type
            }

            PrintSectionTitle(title, section.Count);
            string[] headers = { "ID", "Name", "Category", "Brand", "Qty", "Price", "Expiry", "Status" };
            List<string[]> rows = new List<string[]>();
            foreach (Medicine m in section)
            {
                rows.Add(new string[] { m.Id.ToString(), m.Name, m.Category, m.BrandText(),
                    m.Quantity.ToString(), Util.Money(m.Price),
                    m.ExpiryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), m.StatusText() });
            }
            ConsoleTable.Print(headers, rows);
        }

        // Customer view: same split, fewer columns
        static void PrintCustomerTable(List<Medicine> list)
        {
            List<Medicine> otc = FilterByType(list, MedicineType.OTC);
            List<Medicine> rx = FilterByType(list, MedicineType.Prescription);

            PrintCustomerSection(otc, "Over-the-counter (OTC) medicines");
            PrintCustomerSection(rx, "Prescription (Rx) medicines");

            if (rx.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Prescription medicines need a doctor's prescription at the counter.");
            }
        }

        static void PrintCustomerSection(List<Medicine> section, string title)
        {
            if (section.Count == 0)
            {
                return;
            }

            PrintSectionTitle(title, section.Count);
            string[] headers = { "ID", "Name", "Category", "Brand", "Price", "In stock" };
            List<string[]> rows = new List<string[]>();
            foreach (Medicine m in section)
            {
                rows.Add(new string[] { m.Id.ToString(), m.Name, m.Category, m.BrandText(),
                    Util.Money(m.Price), m.Quantity.ToString() });
            }
            ConsoleTable.Print(headers, rows);
        }

        // input helpers

        static string ReadLineSafe()
        {
            string input = Console.ReadLine();
            if (input == null)
            {
                return "";
            }
            return input;
        }

        // Reads a password and shows * for each character typed
        static string ReadMasked(string prompt)
        {
            Console.Write(prompt);

            // if input is redirected (not a real keyboard), fall back to normal reading
            if (Console.IsInputRedirected)
            {
                return ReadLineSafe();
            }

            string password = "";
            while (true)
            {
                ConsoleKeyInfo key = Console.ReadKey(true); // true = do not show the key

                if (key.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    return password;
                }

                if (key.Key == ConsoleKey.Backspace)
                {
                    if (password.Length > 0)
                    {
                        password = password.Substring(0, password.Length - 1);
                        Console.Write("\b \b"); // erase the last asterisk
                    }
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    password = password + key.KeyChar;
                    Console.Write("*");
                }
            }
        }

        static string ReadText(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                string input = ReadLineSafe();
                if (string.IsNullOrWhiteSpace(input))
                {
                    Console.WriteLine("This cannot be empty. Try again.");
                    continue;
                }
                if (input.Contains(","))
                {
                    Console.WriteLine("Commas are not allowed. Try again.");
                    continue;
                }
                if (input.Contains("[") || input.Contains("]"))
                {
                    Console.WriteLine("Square brackets are not allowed. Try again.");
                    continue;
                }
                return input.Trim();
            }
        }

        static string ReadOptionalText(string prompt)
        {
            Console.Write(prompt);
            return ReadLineSafe().Trim();
        }

        static string ReadUsername(string prompt)
        {
            while (true)
            {
                string input = ReadText(prompt);
                if (input.Contains(" "))
                {
                    Console.WriteLine("Username cannot contain spaces.");
                    continue;
                }
                if (input.Length < 3)
                {
                    Console.WriteLine("Username must be at least 3 characters.");
                    continue;
                }
                if (userManager.FindByUsername(input) != null)
                {
                    Console.WriteLine("That username is already taken.");
                    continue;
                }
                return input;
            }
        }

        static string ReadPassword(string prompt)
        {
            while (true)
            {
                string input = ReadMasked(prompt).Trim();
                if (input == "")
                {
                    Console.WriteLine("This cannot be empty. Try again.");
                    continue;
                }
                if (input.Contains(","))
                {
                    Console.WriteLine("Commas are not allowed. Try again.");
                    continue;
                }
                if (input.Contains("[") || input.Contains("]"))
                {
                    Console.WriteLine("Square brackets are not allowed. Try again.");
                    continue;
                }
                if (input.Length < 4)
                {
                    Console.WriteLine("Password must be at least 4 characters.");
                    continue;
                }
                return input;
            }
        }

        static int ReadInt(string prompt, int min = 0, int max = int.MaxValue)
        {
            while (true)
            {
                Console.Write(prompt);
                int value;
                if (int.TryParse(ReadLineSafe().Trim(), out value) && value >= min && value <= max)
                {
                    return value;
                }
                Console.WriteLine("Please enter a whole number from " + min + (max == int.MaxValue ? " and up." : " to " + max + "."));
            }
        }

        static decimal ReadDecimal(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                decimal value;
                if (decimal.TryParse(ReadLineSafe().Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value >= 0)
                {
                    return value;
                }
                Console.WriteLine("Please enter a valid price (0 or higher, for example 5.50).");
            }
        }

        // Returns defaultValue when the user just presses Enter
        static decimal ReadOptionalDecimal(string label, decimal defaultValue)
        {
            while (true)
            {
                Console.Write(label + " (Enter to skip): ");
                string input = ReadLineSafe().Trim();
                if (input == "")
                {
                    return defaultValue;
                }
                decimal value;
                if (decimal.TryParse(input, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value >= 0)
                {
                    return value;
                }
                Console.WriteLine("Please enter a valid price (for example 5.50) or press Enter.");
            }
        }

        static DateTime ReadDate(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                DateTime value;
                if (DateTime.TryParseExact(ReadLineSafe().Trim(), "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
                {
                    return value;
                }
                Console.WriteLine("Please use the format yyyy-MM-dd, for example 2027-03-15.");
            }
        }

        static DateTime ReadDayOrToday(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                string input = ReadLineSafe().Trim();
                if (input == "")
                {
                    return DateTime.Today;
                }
                DateTime value;
                if (DateTime.TryParseExact(input, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
                {
                    return value;
                }
                Console.WriteLine("Please use the format yyyy-MM-dd, for example 2026-11-08.");
            }
        }

        static MedicineType ReadType()
        {
            while (true)
            {
                Console.WriteLine("Type: 1. Over-the-counter (OTC)   2. Prescription required");
                Console.Write("Choose type: ");
                string input = ReadLineSafe().Trim();
                if (input == "1")
                {
                    return MedicineType.OTC;
                }
                if (input == "2")
                {
                    return MedicineType.Prescription;
                }
                Console.WriteLine("Please enter 1 or 2.");
            }
        }

        static MedicineBrand ReadBrand()
        {
            while (true)
            {
                Console.WriteLine("Brand: 1. Generic   2. Branded");
                Console.Write("Choose brand: ");
                string input = ReadLineSafe().Trim();
                if (input == "1")
                {
                    return MedicineBrand.Generic;
                }
                if (input == "2")
                {
                    return MedicineBrand.Branded;
                }
                Console.WriteLine("Please enter 1 or 2.");
            }
        }

        static MedicineType? ReadOptionalType()
        {
            while (true)
            {
                Console.Write("Type (1 = OTC, 2 = Prescription, Enter to skip): ");
                string input = ReadLineSafe().Trim();
                if (input == "")
                {
                    return null;
                }
                if (input == "1")
                {
                    return MedicineType.OTC;
                }
                if (input == "2")
                {
                    return MedicineType.Prescription;
                }
                Console.WriteLine("Please enter 1, 2, or press Enter.");
            }
        }

        static MedicineBrand? ReadOptionalBrand()
        {
            while (true)
            {
                Console.Write("Brand (1 = Generic, 2 = Branded, Enter to skip): ");
                string input = ReadLineSafe().Trim();
                if (input == "")
                {
                    return null;
                }
                if (input == "1")
                {
                    return MedicineBrand.Generic;
                }
                if (input == "2")
                {
                    return MedicineBrand.Branded;
                }
                Console.WriteLine("Please enter 1, 2, or press Enter.");
            }
        }

        // Returns: low, out, expiring, expired (or "any" when optional and the user presses Enter)
        static string ReadStatus(bool optional)
        {
            while (true)
            {
                Console.WriteLine("Status: 1. Low stock   2. Out of stock   3. Expiring soon   4. Expired");
                if (optional)
                {
                    Console.Write("Choose status (Enter to skip): ");
                }
                else
                {
                    Console.Write("Choose status: ");
                }
                string input = ReadLineSafe().Trim();
                if (input == "" && optional)
                {
                    return "any";
                }
                if (input == "1")
                {
                    return "low";
                }
                if (input == "2")
                {
                    return "out";
                }
                if (input == "3")
                {
                    return "expiring";
                }
                if (input == "4")
                {
                    return "expired";
                }
                Console.WriteLine("Please enter a number from 1 to 4.");
            }
        }

        static bool ReadYesNo(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                string input = ReadLineSafe().Trim().ToLower();
                if (input == "y" || input == "yes")
                {
                    return true;
                }
                if (input == "n" || input == "no")
                {
                    return false;
                }
                Console.WriteLine("Please enter y or n.");
            }
        }
    }
}