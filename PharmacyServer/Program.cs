using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using System.Linq;
using System.Globalization;

class Program
{
    private const int Port = 8888;
    private const string DbPath = "Data Source=pharmacy.db";

    static void Main(string[] args)
    {
        InitializeDb();
        TcpListener server = new TcpListener(IPAddress.Any, Port);
        server.Start();

        Console.Title = "Pharmacy Network Server v2.0";
        Console.OutputEncoding = Encoding.UTF8;

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("==================================");
        Console.WriteLine("           СЕРВЕР ЗАПУЩЕНО             ");
        Console.WriteLine($"     Час: {DateTime.Now:dd.MM.yyyy HH:mm:ss}");
        Console.WriteLine("==================================");
        Console.ResetColor();

        while (true)
        {
            TcpClient client = server.AcceptTcpClient();
            Task.Run(() => HandleClient(client));
        }
    }

    static void HandleClient(TcpClient client)
    {
        string clientIp = ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();
        try
        {
            using (client)
            using (NetworkStream stream = client.GetStream())
            {
                byte[] buffer = new byte[65536];
                int bytesRead = stream.Read(buffer, 0, buffer.Length);
                if (bytesRead == 0) return;

                string request = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                string response = ProcessCommand(request, clientIp);

                byte[] responseData = Encoding.UTF8.GetBytes(response);
                stream.Write(responseData, 0, responseData.Length);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[!] Помилка зв'язку: {ex.Message}");
        }
    }

    static string ProcessCommand(string request, string ip)
    {
        string[] parts = request.Split('|');
        string command = parts[0];

        try
        {
            using (var connection = new SqliteConnection(DbPath))
            {
                connection.Open();
                using (var cmd = connection.CreateCommand())
                {
                    switch (command)
                    {
                        case "REGISTER":
                            {
                                try
                                {
                                    string username = parts[1].Trim();
                                    string password = parts[2].Trim();

                                    // 1. Перевірка на порожні поля
                                    if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
                                    {
                                        Console.ForegroundColor = ConsoleColor.Red;
                                        Console.WriteLine($"[{DateTime.Now:HH:mm}] [REG_ERR] Спроба порожньої реєстрації від {ip}");
                                        Console.ResetColor();
                                        return "ERROR|Логін та пароль не можуть бути порожніми!";
                                    }

                                    // 2. Перевіряємо, чи не зайняте ім'я
                                    cmd.CommandText = "SELECT COUNT(*) FROM Users WHERE Username = $u";
                                    cmd.Parameters.Clear();
                                    cmd.Parameters.AddWithValue("$u", username);

                                    long userExists = (long)cmd.ExecuteScalar();
                                    if (userExists > 0)
                                    {
                                        Console.ForegroundColor = ConsoleColor.Yellow;
                                        Console.WriteLine($"[{DateTime.Now:HH:mm}] [REG_ERR] Логін '{username}' вже зайнятий (IP: {ip})");
                                        Console.ResetColor();
                                        return "ERROR|Цей логін уже зайнятий!";
                                    }

                                    // 3. Додаємо користувача (роль завжди User)
                                    cmd.CommandText = "INSERT INTO Users (Username, Password, Role) VALUES ($u, $p, 'User')";
                                    cmd.Parameters.Clear();
                                    cmd.Parameters.AddWithValue("$u", username);
                                    cmd.Parameters.AddWithValue("$p", password);
                                    cmd.ExecuteNonQuery();

                                    Console.ForegroundColor = ConsoleColor.Green;
                                    Console.WriteLine($"[{DateTime.Now:HH:mm}] [REG_OK] Новий користувач: {username}");
                                    Console.ResetColor();

                                    return "OK";
                                }
                                catch (Exception ex)
                                {
                                    Console.ForegroundColor = ConsoleColor.Red;
                                    Console.WriteLine($"[{DateTime.Now:HH:mm}] [REG_CRITICAL] Помилка: {ex.Message}");
                                    Console.ResetColor();
                                    return "ERROR|Внутрішня помилка сервера";
                                }
                            }

                        case "LOGIN":
                            {
                                try
                                {
                                    string username = parts[1].Trim();
                                    string password = parts[2].Trim();

                                    cmd.CommandText = "SELECT Role FROM Users WHERE Username = $u AND Password = $p";
                                    cmd.Parameters.Clear();
                                    cmd.Parameters.AddWithValue("$u", username);
                                    cmd.Parameters.AddWithValue("$p", password);

                                    var role = cmd.ExecuteScalar();

                                    if (role != null)
                                    {
                                        // Успішний вхід
                                        Console.ForegroundColor = ConsoleColor.Green;
                                        Console.WriteLine($"[{DateTime.Now:HH:mm}] [AUTH_OK] Користувач: {username} (Роль: {role})");
                                        Console.ResetColor();
                                        return "OK|" + role.ToString();
                                    }
                                    else
                                    {
                                        // Невдала спроба (невірний логін або пароль)
                                        Console.ForegroundColor = ConsoleColor.Yellow;
                                        Console.WriteLine($"[{DateTime.Now:HH:mm}] [AUTH_ERR] Невдала спроба входу: {username} (IP: {ip})");
                                        Console.ResetColor();
                                        return "INVALID";
                                    }
                                }
                                catch (Exception ex)
                                {
                                    // Критична помилка (наприклад, з БД)
                                    Console.ForegroundColor = ConsoleColor.Red;
                                    Console.WriteLine($"[{DateTime.Now:HH:mm}] [AUTH_CRITICAL] Помилка: {ex.Message}");
                                    Console.ResetColor();
                                    return "ERROR|Помилка авторизації";
                                }
                            }

                        case "GET_PHARMACIES":
                            cmd.CommandText = "SELECT Id, Name, Street, Building FROM Pharmacies";
                            StringBuilder sbPh = new StringBuilder("PHARMACIES_DATA");
                            using (var r = cmd.ExecuteReader())
                                while (r.Read()) sbPh.Append($"|{r["Id"]};{r["Name"]};{r["Street"]};{r["Building"]}");
                            return sbPh.ToString();

                        case "ADD_PHARMACY":
                            {
                                string name = parts[1].Trim();
                                string street = parts[2].Trim();
                                string building = parts[3].Trim();

                                // Перевірка на дублікат (співпадіння назви, вулиці та будинку)
                                cmd.CommandText = "SELECT COUNT(*) FROM Pharmacies WHERE Name = $n AND Street = $s AND Building = $b";
                                cmd.Parameters.Clear();
                                cmd.Parameters.AddWithValue("$n", name);
                                cmd.Parameters.AddWithValue("$s", street);
                                cmd.Parameters.AddWithValue("$b", building);

                                long count = (long)cmd.ExecuteScalar();
                                if (count > 0)
                                {
                                    return "ERROR|Така аптека вже зареєстрована в системі (співпадає назва та адреса).";
                                }

                                // Якщо дублікатів немає — додаємо
                                cmd.CommandText = "INSERT INTO Pharmacies (Name, Street, Building) VALUES ($n, $s, $b)";
                                cmd.ExecuteNonQuery();

                                Console.WriteLine($"[ADMIN] Додано нову аптеку: {name}, {street} {building}");
                                return "OK";
                            }

                        case "DELETE_PHARMACY":
                            // Використовуємо транзакцію для безпеки
                            using (var trans = connection.BeginTransaction())
                            {
                                cmd.Transaction = trans;
                                cmd.CommandText = "DELETE FROM Medicines WHERE PharmacyId = $id";
                                cmd.Parameters.AddWithValue("$id", parts[1]);
                                cmd.ExecuteNonQuery();
                                cmd.CommandText = "DELETE FROM Pharmacies WHERE Id = $id";
                                cmd.ExecuteNonQuery();
                                trans.Commit();
                            }
                            Console.WriteLine($"[ADMIN] Видалено аптеку ID: {parts[1]}");
                            return "OK";

                        case "GET_INVENTORY":
                            string filter = parts[1];
                            if (filter == "ALL")
                                cmd.CommandText = "SELECT Name, MAX(Price), SUM(Quantity), Category, Manufacturer FROM Medicines GROUP BY Name, Category, Manufacturer HAVING SUM(Quantity) > 0";
                            else
                            {
                                cmd.CommandText = "SELECT Name, Price, Quantity, Category, Manufacturer FROM Medicines WHERE PharmacyId = $pid AND Quantity > 0";
                                cmd.Parameters.AddWithValue("$pid", filter);
                            }
                            StringBuilder sbInv = new StringBuilder("INVENTORY_DATA");
                            using (var r = cmd.ExecuteReader())
                                while (r.Read()) sbInv.Append($"|{r[0]};{r[1].ToString().Replace(',', '.')};{r[2]};{r[3]};{r[4]}");
                            return sbInv.ToString();

                        case "ADD_MEDICINE":
                            // Назва|Ціна|К-сть|Кат|Вироб|Аптека(Name)
                            cmd.CommandText = "SELECT Id FROM Pharmacies WHERE Name = $pn";
                            cmd.Parameters.AddWithValue("$pn", parts[6]);
                            var phId = cmd.ExecuteScalar();
                            if (phId == null) return "ERROR|Аптеку не знайдено";

                            cmd.CommandText = "INSERT INTO Medicines (Name, Price, Quantity, Category, Manufacturer, PharmacyId) VALUES ($n, $p, $q, $c, $m, $pid)";
                            cmd.Parameters.AddWithValue("$n", parts[1]);
                            cmd.Parameters.AddWithValue("$p", double.Parse(parts[2], CultureInfo.InvariantCulture));
                            cmd.Parameters.AddWithValue("$q", int.Parse(parts[3]));
                            cmd.Parameters.AddWithValue("$c", parts[4]);
                            cmd.Parameters.AddWithValue("$m", parts[5]);
                            cmd.Parameters.AddWithValue("$pid", phId);
                            cmd.ExecuteNonQuery();
                            Console.WriteLine($"[STOCK] Додано товар: {parts[1]} в {parts[6]}");
                            return "OK";

                        case "DELETE_MEDICINE":
                            cmd.CommandText = "DELETE FROM Medicines WHERE Name = $n";
                            cmd.Parameters.AddWithValue("$n", parts[1]);
                            cmd.ExecuteNonQuery();
                            Console.WriteLine($"[ADMIN] Видалено товар звідусіль: {parts[1]}");
                            return "OK";

                        case "UPDATE_PRICE":
                        case "UPDATE_QTY":
                            string col = command == "UPDATE_PRICE" ? "Price" : "Quantity";
                            cmd.CommandText = $"UPDATE Medicines SET {col} = $val WHERE Name = $n";
                            cmd.Parameters.AddWithValue("$val", parts[2]);
                            cmd.Parameters.AddWithValue("$n", parts[1]);
                            cmd.ExecuteNonQuery();
                            return "OK";

                        case "GET_CATS":
                        case "GET_MANS":
                            string table = command == "GET_CATS" ? "Categories" : "Manufacturers";
                            cmd.CommandText = $"SELECT Name FROM {table}";
                            List<string> list = new List<string>();
                            using (var r = cmd.ExecuteReader()) while (r.Read()) list.Add(r.GetString(0));
                            return (command == "GET_CATS" ? "CATS|" : "MANS|") + string.Join(";", list);

                        case "ADD_CAT":
                        case "ADD_MAN":
                            {
                                cmd.Parameters.Clear();
                                bool isCat = command == "ADD_CAT";
                                string tableName = isCat ? "Categories" : "Manufacturers";
                                string label = isCat ? "Категорію" : "Виробника";
                                string name = parts[1].Trim();

                                cmd.CommandText = $"INSERT OR IGNORE INTO {tableName} (Name) VALUES ($n)";
                                cmd.Parameters.AddWithValue("$n", name);
                                int rows = cmd.ExecuteNonQuery();

                                // Якщо rows > 0, значить запис дійсно додано. 
                                // Якщо 0 — значить такий запис уже був (спрацював IGNORE).
                                if (rows > 0)
                                {
                                    Console.ForegroundColor = ConsoleColor.Magenta;
                                    Console.WriteLine($"[{DateTime.Now:HH:mm}] [DB_NEW] Додано {label.ToLower()}: {name}");
                                    Console.ResetColor();
                                }
                                else
                                {
                                    Console.ForegroundColor = ConsoleColor.DarkGray;
                                    Console.WriteLine($"[{DateTime.Now:HH:mm}] [DB_INFO] {label} '{name}' вже існує в базі.");
                                    Console.ResetColor();
                                }

                                return "OK";
                            }

                        case "DELETE_CAT":
                            {
                                string catName = parts[1].Trim();
                                // 1. Спочатку видаляємо всі ліки цієї категорії
                                cmd.CommandText = "DELETE FROM Medicines WHERE Category = $n";
                                cmd.Parameters.Clear();
                                cmd.Parameters.AddWithValue("$n", catName);
                                cmd.ExecuteNonQuery();

                                // 2. Тепер видаляємо саму категорію
                                cmd.CommandText = "DELETE FROM Categories WHERE Name = $n";
                                int affected = cmd.ExecuteNonQuery();

                                Console.WriteLine($"[DB] Видалено категорію '{catName}' та всі пов'язані товари.");
                                return affected > 0 ? "OK" : "ERROR|Категорію не знайдено";
                            }

                        case "DELETE_MAN":
                            {
                                string manName = parts[1].Trim();
                                // 1. Спочатку видаляємо всі ліки цього виробника
                                cmd.CommandText = "DELETE FROM Medicines WHERE Manufacturer = $n";
                                cmd.Parameters.Clear();
                                cmd.Parameters.AddWithValue("$n", manName);
                                cmd.ExecuteNonQuery();

                                // 2. Тепер видаляємо самого виробника
                                cmd.CommandText = "DELETE FROM Manufacturers WHERE Name = $n";
                                int affected = cmd.ExecuteNonQuery();

                                Console.WriteLine($"[DB] Видалено виробника '{manName}' та всі пов'язані товари.");
                                return affected > 0 ? "OK" : "ERROR|Виробника не знайдено";
                            }

                        case "GET_ITEM_AVAILABILITY":
                            cmd.CommandText = "SELECT P.Name, M.Price, M.Quantity FROM Medicines M JOIN Pharmacies P ON M.PharmacyId = P.Id WHERE M.Name = $n AND M.Quantity > 0";
                            cmd.Parameters.AddWithValue("$n", parts[1]);
                            StringBuilder sbAv = new StringBuilder("AVAILABILITY_DATA");
                            using (var r = cmd.ExecuteReader())
                                while (r.Read()) sbAv.Append($"|{r[0]};{r[1].ToString().Replace(',', '.')};{r[2]}");
                            return sbAv.ToString();

                        case "PURCHASE_EXTENDED":
                            using (var trans = connection.BeginTransaction())
                            {
                                try
                                {
                                    string[] items = parts[1].Split(';');
                                    foreach (var item in items)
                                    {
                                        var d = item.Split(':');
                                        cmd.Transaction = trans;
                                        cmd.CommandText = "UPDATE Medicines SET Quantity = Quantity - $q WHERE Name = $n AND PharmacyId = (SELECT Id FROM Pharmacies WHERE Name = $pn) AND Quantity >= $q";
                                        cmd.Parameters.Clear();
                                        cmd.Parameters.AddWithValue("$q", d[1]);
                                        cmd.Parameters.AddWithValue("$n", d[0]);
                                        cmd.Parameters.AddWithValue("$pn", d[2]);
                                        if (cmd.ExecuteNonQuery() == 0) throw new Exception("Мало товару: " + d[0]);
                                    }
                                    trans.Commit();
                                    Console.WriteLine($"[SALE] Успішний продаж: {parts[1]}");
                                    return "OK";
                                }
                                catch (Exception ex) { trans.Rollback(); return "ERROR|" + ex.Message; }
                            }

                        case "EDIT_MEDICINE":
                            {
                                string oldName = parts[1];
                                string newName = parts[2];
                                double price = double.Parse(parts[3], CultureInfo.InvariantCulture);
                                int qty = int.Parse(parts[4]);
                                string cat = parts[5];
                                string man = parts[6];
                                string pharName = parts[7];

                                // 1. Спочатку пробуємо оновити існуючий запис у конкретній аптеці
                                cmd.CommandText = @"
            UPDATE Medicines 
            SET Name = $newName, Price = $p, Quantity = $q, Category = $c, Manufacturer = $m 
            WHERE Name = $oldName 
            AND PharmacyId = (SELECT Id FROM Pharmacies WHERE Name = $pn)";

                                cmd.Parameters.Clear();
                                cmd.Parameters.AddWithValue("$newName", newName);
                                cmd.Parameters.AddWithValue("$p", price);
                                cmd.Parameters.AddWithValue("$q", qty);
                                cmd.Parameters.AddWithValue("$c", cat);
                                cmd.Parameters.AddWithValue("$m", man);
                                cmd.Parameters.AddWithValue("$oldName", oldName);
                                cmd.Parameters.AddWithValue("$pn", pharName);

                                int affected = cmd.ExecuteNonQuery();

                                // 2. Якщо жодного рядка не оновлено (значить в цій аптеці такого товару ще немає)
                                if (affected == 0)
                                {
                                    // Створюємо новий запис для цієї аптеки
                                    cmd.CommandText = @"
                INSERT INTO Medicines (Name, Price, Quantity, Category, Manufacturer, PharmacyId)
                VALUES ($newName, $p, $q, $c, $m, (SELECT Id FROM Pharmacies WHERE Name = $pn))";
                                    cmd.ExecuteNonQuery();
                                    Console.WriteLine($"[STOCK] Створено новий запис для '{newName}' в аптеці '{pharName}'");
                                }
                                else
                                {
                                    Console.WriteLine($"[EDIT] Оновлено '{oldName}' в аптеці '{pharName}'");
                                }

                                return "OK";
                            }
                        default: return "UNKNOWN";
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERR] {ex.Message}");
            return "ERROR|" + ex.Message;
        }
    }

    static void InitializeDb()
    {
        using (var connection = new SqliteConnection(DbPath))
        {
            connection.Open();
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = @"
                    CREATE TABLE IF NOT EXISTS Pharmacies (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT, Street TEXT, Building TEXT);
                    CREATE TABLE IF NOT EXISTS Users (Username TEXT PRIMARY KEY, Password TEXT, Role TEXT);
                    CREATE TABLE IF NOT EXISTS Categories (Name TEXT PRIMARY KEY);
                    CREATE TABLE IF NOT EXISTS Manufacturers (Name TEXT PRIMARY KEY);
                    CREATE TABLE IF NOT EXISTS Medicines (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT, Price REAL, Quantity INTEGER,
                        Category TEXT, Manufacturer TEXT, PharmacyId INTEGER,
                        FOREIGN KEY(PharmacyId) REFERENCES Pharmacies(Id));";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "INSERT OR IGNORE INTO Users VALUES ('admin', 'admin', 'admin')";
                cmd.ExecuteNonQuery();
            }
        }
    }
}