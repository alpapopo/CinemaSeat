-- Выполнять в базе CinemaSeat. Метаданные без содержимого учётных записей.
SELECT t.name AS [Tbl],c.name AS [Col],ty.name+CASE WHEN ty.name in ('varchar','nvarchar') THEN '('+convert(varchar,c.max_length/(CASE WHEN ty.name='nvarchar' THEN 2 ELSE 1 END))+')' WHEN ty.name='decimal' THEN '(10,2)' WHEN ty.name='datetime2' THEN '(0)' ELSE '' END AS [Typ], c.is_nullable AS Nulls, c.is_identity AS IsId, f.name AS TargetTable
FROM sys.tables t
 JOIN sys.columns c ON c.object_id=t.object_id
 JOIN sys.types ty ON c.user_type_id=ty.user_type_id LEFT
 JOIN sys.foreign_key_columns fk ON c.object_id=fk.parent_object_id AND fk.parent_column_id=c.column_id LEFT
 JOIN sys.tables f ON f.object_id=fk.referenced_object_id
WHERE t.is_ms_shipped=0 ORDER BY t.object_id,c.column_id;

SELECT o.Id AS [Бронь], m.Title AS [Фильм], s.StartsAt AS [Сеанс], h.Name AS [Зал],
       p.RowNo AS [Ряд], p.SeatNo AS [Место], i.UnitPrice AS [Цена]
FROM Orders o JOIN OrderItems i ON o.Id=i.OrderId
JOIN Sessions s ON i.SessionId=s.Id JOIN Halls h ON s.HallId=h.Id
JOIN Movies m ON s.MovieId=m.Id JOIN Seats p ON p.Id=i.SeatId
ORDER BY o.Id, p.RowNo, p.SeatNo;
