using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Cinema.Core
{
    public sealed class Show
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Genre { get; set; }
        public string Details { get; set; }
        public string Image { get; set; }
        public DateTime StartsAt { get; set; }
        public decimal Price { get; set; }
        public string Old { get; set; }
        public string Time => StartsAt.ToString("dd.MM   HH:mm");
        public string Amount => Price.ToString("0.##") + " ₽";
        public bool Premium => Rules.Premium(Price);
    }

    public sealed partial class Store
    {
        private readonly string catalog = Environment.GetEnvironmentVariable("CINEMA_DB") ?? "CinemaSeat";
        private readonly string server = Environment.GetEnvironmentVariable("CINEMA_SERVER") ?? @"(localdb)\MSSQLLocalDB";
        public int UserId { get; private set; }
        public int Role { get; private set; }
        public string Name { get; private set; }
        public string Email { get; private set; }
        public string Phone { get; private set; }
        public string RoleName { get; private set; }

        private SqlConnection Connect(string db = null)
        {
            var builder = new SqlConnectionStringBuilder { DataSource = server,
                InitialCatalog = db ?? catalog, IntegratedSecurity = true, ConnectTimeout = 20 };
            var connection = new SqlConnection(builder.ConnectionString);
            connection.Open();
            return connection;
        }

        // Все данные передаются параметрами. Имена объектов берутся только из схемы.
        private static DataTable Query(SqlTransaction tx, string sql, params object[] args)
        {
            using (var cmd = new SqlCommand(sql, tx.Connection, tx))
            {
                for (int i = 0; i < args.Length; i++)
                    cmd.Parameters.AddWithValue("@p" + i, args[i] ?? DBNull.Value);
                var result = new DataTable();
                using (var reader = cmd.ExecuteReader()) result.Load(reader);
                return result;
            }
        }
        private T Atomic<T>(Func<SqlTransaction,T> work, bool write = true)
        {
            using (var connection = Connect())
            using (var tx = connection.BeginTransaction(write ? IsolationLevel.Serializable : IsolationLevel.ReadCommitted))
            {
                var result = work(tx);
                tx.Commit(); // Dispose откатывает незавершённую транзакцию при исключении.
                return result;
            }
        }
        private DataTable Read(string sql, params object[] args) => Atomic(tx => Query(tx, sql, args), false);
        private static void Require(bool ok, string error)
        {
            if (!ok) throw new InvalidOperationException(error);
        }
        private static int Count(SqlTransaction tx, string sql, params object[] args) =>
            Convert.ToInt32(Query(tx, sql, args).Rows[0][0]);

        public void Initialize()
        {
            Require(Regex.IsMatch(catalog, @"^CinemaSeat[A-Za-z0-9_]{0,40}$"), "Проверьте имя базы CinemaSeat.");
            using (var con = Connect("master"))
            using (var cmd = new SqlCommand("IF DB_ID(@db) IS NULL CREATE DATABASE [" + catalog + "]", con))
            {
                cmd.Parameters.AddWithValue("@db", catalog);
                cmd.ExecuteNonQuery();
            }
            Atomic(tx => {
                if (Count(tx,"SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0") == 0)
                {
                    using (var input = typeof(Store).Assembly.GetManifestResourceStream("Cinema.Core.Schema.sql"))
                    using (var file = new StreamReader(input)) Query(tx, file.ReadToEnd());
                }
                if (Count(tx, "SELECT COUNT(*) FROM Users") == 0)
                {
                    AddUser(tx, "Алексей", "user@cinema.test", "79000000001", "Cinema2026", 1);
                    AddUser(tx, "Вера", "manager@cinema.test", "79000000002", "Cinema2026", 2);
                    AddUser(tx, "Антон", "admin@cinema.test", "79000000003", "Cinema2026", 3);
                }
                return true;
            });
        }
        private static string Hash(string password, byte[] salt = null)
        {
            Require(password.Length >= 8 && password.Length <= 100 && password.Any(char.IsLetter) && password.Any(char.IsDigit),
                "Пароль: от 8 до 100 символов, нужны буква и цифра.");
            if (salt == null)
            {
                salt = new byte[16];
                using (var random = RandomNumberGenerator.Create()) random.GetBytes(salt);
            }
            using (var kdf = new Rfc2898DeriveBytes(password, salt, 120000, HashAlgorithmName.SHA256))
                return Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(kdf.GetBytes(32));
        }
        private static string FullName(string text)
        {
            text = text.Trim();
            Require(text.Length <= 100 && Regex.IsMatch(text, @"^\p{L}+([ -]\p{L}+)*$") && text.Count(char.IsLetter)>=2,
                "Введите имя: от двух букв, допустимы пробел и дефис.");
            return text;
        }
        private static int AddUser(SqlTransaction tx, string name, string email, string phone, string password, int role)
        {
            int id = Count(tx, @"INSERT INTO Users(FullName,Email,Phone,PasswordHash,RoleId)
                OUTPUT INSERTED.Id VALUES(@p0,@p1,@p2,@p3,@p4)",FullName(name),Rules.Email(email),Rules.Phone(phone),Hash(password),role);
            Query(tx, "INSERT INTO Carts(UserId) VALUES(@p0)", id);
            return id;
        }
        public void Register(string name, string email, string phone, string password) =>
            Atomic(tx => AddUser(tx, name, email, phone, password, 1));
        public void Login(string login, string password)
        {
            UserId = Role = 0;
            string key = login.Contains("@") ? Rules.Email(login) : Rules.Phone(login);
            var rows = Read(@"SELECT u.*,r.Name FROM Users u JOIN Roles r ON r.Id=u.RoleId
                        WHERE u.Email=@p0 OR u.Phone=@p0",key).Rows;
            const string error = "Неверный логин или пароль.";
            Require(rows.Count == 1, error);
            var row = rows[0];
            var stored = (string)row["PasswordHash"];
            Require(Hash(password, Convert.FromBase64String(stored.Split(':')[0])) == stored, error);
            UserId = (int)row["Id"]; Role = (int)row["RoleId"]; Name = (string)row["FullName"];
            Email = (string)row["Email"]; Phone = (string)row["Phone"]; RoleName = (string)row["Name"];
        }
        private int Owner { get { Require(UserId > 0, "Сначала войдите в систему."); return UserId; } }
        public void UpdateProfile(string name, string email, string phone, string password)
        {
            name = FullName(name); email = Rules.Email(email); phone = Rules.Phone(phone);
            Atomic(tx => Query(tx, @"UPDATE Users SET FullName=@p0,Email=@p1,Phone=@p2,
                PasswordHash=COALESCE(@p4,PasswordHash) WHERE Id=@p3",name,email,phone,Owner,
                password.Length == 0 ? null : Hash(password)));
            Name = name; Email = email; Phone = phone;
        }
        public static string Poster(string path)
        {
            if (!Regex.IsMatch(path, @"^ProductImages/[a-zA-Z0-9_-]+\.(png|jpe?g)$",RegexOptions.IgnoreCase)) return null;
            var full = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,path);
            return File.Exists(full) ? full : null;
        }
        public List<Show> Catalog()
        {
            Require(Owner>0,"Войдите в систему.");
            var list = new List<Show>();
            foreach (DataRow r in Read(@"SELECT s.*,m.Title,m.Minutes,m.Age,m.ImagePath,g.Name Genre,h.Name Hall
                    FROM Sessions s JOIN Movies m ON s.MovieId=m.Id JOIN Genres g ON m.GenreId=g.Id
                    JOIN Halls h ON s.HallId=h.Id WHERE StartsAt>SYSDATETIME() ORDER BY StartsAt,s.Id").Rows)
            {
                var old = r["OldPrice"] as decimal?;
                list.Add(new Show { Id=(int)r["Id"], Title=(string)r["Title"], Genre=(string)r["Genre"],
                    StartsAt=(DateTime)r["StartsAt"], Image=Poster(r["ImagePath"].ToString()),
                    Details=$"{r["Hall"]}  ·  {r["Minutes"]} мин  ·  {r["Age"]}+",
                    Price=Rules.Price((decimal)r["Price"],old,r["Discount"] as int?),
                    Old=old.HasValue ? old.Value.ToString("0.##") + " ₽" : "" });
            }
            return list;
        }
        public DataTable Seats(int show) => Read(@"SELECT p.Id,p.RowNo,p.SeatNo,
            CASE WHEN o.Id IS NOT NULL THEN 2 WHEN a.Id IS NOT NULL THEN 1 ELSE 0 END AS State
            FROM Seats p JOIN Sessions s ON p.HallId=s.HallId
            LEFT JOIN OrderItems o ON o.SeatId=p.Id AND o.SessionId=s.Id
            LEFT JOIN CartItems a ON a.SeatId=p.Id AND a.SessionId=s.Id AND a.CartId=(SELECT Id FROM Carts WHERE UserId=@p1)
            WHERE s.Id=@p0 ORDER BY p.RowNo,p.SeatNo",show,Owner);
        public void Remove(int show, int seat)
        {
            // Повторное удаление из другого окна не создаёт новую позицию.
            Atomic(tx => Query(tx, @"DELETE a FROM CartItems a
                JOIN Carts c ON c.Id=a.CartId
                WHERE c.UserId=@p0 AND a.SessionId=@p1 AND a.SeatId=@p2",
                Owner,show,seat));
        }
        public void Toggle(int show, int seat)
        {
            Atomic(tx => {
                int cart=Count(tx,@"IF NOT EXISTS(SELECT 1 FROM Carts WHERE UserId=@p0) INSERT Carts VALUES(@p0);
                            SELECT Id FROM Carts WHERE UserId=@p0",Owner);
                if (Count(tx,"SELECT COUNT(*) FROM CartItems WHERE CartId=@p0 AND SessionId=@p1 AND SeatId=@p2",cart,show,seat)>0)
                    return Query(tx,"DELETE FROM CartItems WHERE CartId=@p0 AND SessionId=@p1 AND SeatId=@p2",cart,show,seat);
                CheckSeat(tx,show,seat);
                return Query(tx,"INSERT INTO CartItems VALUES(@p0,@p1,@p2)",cart,show,seat);
            });
        }
        private static void CheckSeat(SqlTransaction tx, int show, int seat)
        {
            Require(Count(tx,@"SELECT COUNT(*) FROM Sessions s JOIN Seats p ON s.HallId=p.HallId
                WHERE s.Id=@p0 AND p.Id=@p1 AND s.StartsAt>SYSDATETIME()",show,seat)==1,
                "Сеанс уже начался или место не относится к этому залу.");
            Require(Count(tx,"SELECT COUNT(*) FROM OrderItems WHERE SessionId=@p0 AND SeatId=@p1",show,seat)==0,
                "Место уже занято. Удалите его из корзины и выберите другое.");
        }
        private const string CartSql = @"SELECT a.SessionId,a.SeatId,m.Title AS [Фильм],s.StartsAt AS [Сеанс],
            h.Name AS [Зал],p.RowNo AS [Ряд],p.SeatNo AS [Место],
            CAST(COALESCE(ROUND(s.OldPrice*(100-s.Discount)/100.0,2),s.Price) AS decimal(10,2)) AS [Цена]
            FROM CartItems a JOIN Carts c ON c.Id=a.CartId JOIN Sessions s ON a.SessionId=s.Id
            JOIN Movies m ON m.Id=s.MovieId JOIN Seats p ON a.SeatId=p.Id JOIN Halls h ON h.Id=s.HallId
            WHERE c.UserId=@p0 ORDER BY a.Id";
        public DataTable Cart() => Read(CartSql,Owner);
        public static decimal Total(DataTable cart) => cart.Rows.Cast<DataRow>().Sum(r => (decimal)r["Цена"]);
        public int Checkout(decimal expectedTotal)
        {
            // Состав и цены читаются в той же транзакции, что и запись брони.
            return Atomic(tx => {
                var cart = Query(tx, CartSql, Owner);
                Require(cart.Rows.Count > 0, "Добавьте места в корзину.");
                Require(Total(cart) == expectedTotal, "Стоимость изменилась. Откройте корзину заново.");
                int order = Count(tx, "INSERT Orders(UserId) OUTPUT INSERTED.Id VALUES(@p0)", Owner);
                foreach (DataRow item in cart.Rows)
                {
                    int show = (int)item["SessionId"], seat = (int)item["SeatId"];
                    CheckSeat(tx, show, seat);
                    Query(tx, "INSERT OrderItems VALUES(@p0,@p1,@p2,@p3)", order, show, seat, item["Цена"]);
                }
                Query(tx, "DELETE FROM CartItems WHERE CartId IN (SELECT Id FROM Carts WHERE UserId=@p0)", Owner);
                return order;
            });
        }
        public DataTable History() => Read(@"SELECT o.Id [Бронь], t.Name [Статус],m.Title [Фильм],s.StartsAt [Сеанс],
            h.Name [Зал],p.RowNo [Ряд],p.SeatNo [Место],a.UnitPrice [Цена]
            FROM Orders o JOIN OrderItems a ON a.OrderId=o.Id JOIN Statuses t ON o.StatusId=t.Id
            JOIN Sessions s ON a.SessionId=s.Id JOIN Movies m ON s.MovieId=m.Id
            JOIN Seats p ON a.SeatId=p.Id JOIN Halls h ON h.Id=s.HallId
            WHERE o.UserId=@p0 ORDER BY o.Id DESC,a.Id",Owner);
    }
}
