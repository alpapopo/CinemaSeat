using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Globalization;

namespace Cinema.Core
{
    public sealed partial class Store
    {
        public static readonly string[] Tables = { "Movies","Sessions","Genres","Halls","Seats","Users",
            "Roles","Carts","CartItems","Orders","OrderItems","Statuses" };
        private void Permit(SqlTransaction tx, string table, bool change, bool delete=false)
        {
            Require(Tables.Contains(table), "Неизвестная таблица.");
            int role=Count(tx, "SELECT ISNULL(MAX(RoleId),0) FROM Users WHERE Id=@p0",Owner);
            Require(change ? Rules.CanWrite(role,table,delete) : role==2 || role==3,"Недостаточно прав.");
        }
        private static string Projection(string table) => table=="Users" ? "Id,RoleId,FullName,Email,Phone" : "*";
        public DataTable Rows(string table) => Atomic(tx => {
            Permit(tx,table,false);
            return Query(tx, "SELECT "+Projection(table)+" FROM ["+table+"] ORDER BY Id");
        },false);
        public void Delete(string table, int id)
        {
            Atomic(tx => {
                Permit(tx,table,true,true);
                Require(table!="Users" || id!=Owner,"Нельзя удалить текущую учётную запись.");
                Require((table!="Roles" || id>3) && (table!="Statuses" || id!=1),"Эта запись нужна системе.");
                if (table=="Sessions" || table=="Movies")
                {
                    var match=table=="Sessions" ? "s.Id" : "s.MovieId";
                    Require(Count(tx,"SELECT COUNT(*) FROM OrderItems i JOIN Sessions s ON i.SessionId=s.Id WHERE "+match+"=@p0",id)==0,
                        "Невозможно удалить товар, так как он присутствует в одном или нескольких заказах.");
                }
                if (table=="Users") Query(tx,"DELETE FROM Carts WHERE UserId=@p0",id);
                return Query(tx,"DELETE FROM ["+table+"] WHERE Id=@p0",id);
            });
        }
        private static object ConvertField(DataColumn c, string text)
        {
            text=text.Trim();
            var field=c.ColumnName;
            if (text=="" && (field=="OldPrice" || field=="Discount" || field=="ImagePath")) return DBNull.Value;
            Require(text!="","Обязательное поле: "+field);
            if (c.DataType==typeof(int))
            {
                int value;
                Require(int.TryParse(text,out value) && value >= (field=="Age"?0:1),"Проверьте целое число: "+field);
                return value;
            }
            if (c.DataType==typeof(decimal))
            {
                decimal value;
                Require(decimal.TryParse(text.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value)
                    && value>0 && value<100000000 && decimal.Round(value,2)==value, "Проверьте сумму: "+field);
                return value;
            }
            if (c.DataType==typeof(DateTime))
            {
                DateTime value;
                Require(DateTime.TryParseExact(text,new[]{"dd.MM.yyyy HH:mm","dd.MM.yyyy HH:mm:ss"},CultureInfo.InvariantCulture,
                    DateTimeStyles.None,out value),"Нужна дата с временем: дд.мм.гггг чч:мм.");
                return value;
            }
            Require(c.MaxLength==-1 || text.Length<=c.MaxLength,"Слишком длинное значение: "+field);
            switch(field)
            {
                case "FullName":return FullName(text);
                case "Email":return Rules.Email(text);
                case "Phone":return Rules.Phone(text);
                case "ImagePath":Require(Poster(text)!=null,"Выберите файл постера.");break;
            }
            return text;
        }
        public void Save(string table, int id, Dictionary<string,string> input, string password="")
        {
            Atomic(tx=> {
                Permit(tx,table,true);
                var schema=Query(tx,"SELECT TOP 0 "+Projection(table)+" FROM ["+table+"]");
                var fields=new Dictionary<string,object>();
                foreach (DataColumn column in schema.Columns)
                    if (column.ColumnName!="Id") fields[column.ColumnName]=ConvertField(column,input[column.ColumnName]);
                if (table=="Users")
                {
                    var role=(int)fields["RoleId"];
                    Require(id!=Owner || role==3,"Нельзя изменить собственную роль.");
                    if(id==0) return AddUser(tx,input["FullName"],input["Email"],input["Phone"],password,role);
                    if(password.Length>0) fields["PasswordHash"]=Hash(password);
                }
                if (table=="Sessions")
                {
                    Rules.Price((decimal)fields["Price"],fields["OldPrice"] as decimal?,fields["Discount"] as int?);
                    Require(Count(tx,@"SELECT COUNT(*) FROM Sessions s JOIN Movies m ON s.MovieId=m.Id
                            JOIN Movies f ON f.Id=@p3 WHERE s.HallId=@p0 AND s.Id<>@p1 AND
                            s.StartsAt<DATEADD(minute,f.Minutes,@p2) AND DATEADD(minute,m.Minutes,s.StartsAt)>@p2",
                        fields["HallId"],id,fields["StartsAt"],fields["MovieId"])==0,"В это время в зале уже идёт фильм.");
                }
                if (table=="Movies" && id>0)
                {
                    // Увеличение хронометража не должно перекрыть следующий показ.
                    Require(Count(tx,@"SELECT COUNT(*) FROM Sessions a JOIN Sessions b
                        ON a.HallId=b.HallId AND a.StartsAt < b.StartsAt
                        WHERE a.MovieId=@p0 AND DATEADD(minute,@p1,a.StartsAt)>b.StartsAt",
                        id,fields["Minutes"])==0,"Фильм закончится после начала следующего сеанса в этом зале.");
                }
                if (table=="OrderItems" || table=="CartItems")
                    Require(Count(tx,@"SELECT COUNT(*) FROM Sessions s JOIN Seats p ON p.HallId=s.HallId
                        WHERE s.Id=@p0 AND p.Id=@p1",fields["SessionId"],fields["SeatId"])==1,"Место из другого зала.");
                var values=fields.Values.ToList();
                var columns=fields.Keys.Select(key=>"["+key+"]").ToArray();
                var parameters=columns.Select((key,index)=>"@p"+index).ToArray();
                string sql;
                if(id==0) sql="INSERT INTO ["+table+"] ("+string.Join(",",columns)+") VALUES ("+string.Join(",",parameters)+")";
                else
                {
                    sql="UPDATE ["+table+"] SET "+string.Join(",",columns.Select((name,i)=>name+"="+parameters[i]))+" WHERE Id=@p"+values.Count;
                    values.Add(id);
                }
                Query(tx,sql,values.ToArray());
                if (table=="Sessions" || table=="Seats")
                    foreach (var lines in new[]{"OrderItems","CartItems"})
                        Require(Count(tx,"SELECT COUNT(*) FROM "+lines+" a JOIN Sessions s ON s.Id=a.SessionId JOIN Seats p ON p.Id=a.SeatId WHERE p.HallId<>s.HallId")==0,
                            "Изменение нарушит привязку места к залу.");
                return id;
            });
        }
    }
}
