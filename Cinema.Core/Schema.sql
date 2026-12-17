-- CinemaSeat. Выполнять в новой пустой базе; демо-аккаунты создаёт Store.Initialize.
CREATE TABLE Roles(Id int IDENTITY PRIMARY KEY, Name nvarchar(60) NOT NULL UNIQUE);
CREATE TABLE Users(
 Id int IDENTITY PRIMARY KEY, RoleId int NOT NULL DEFAULT 1 REFERENCES Roles(Id),
 FullName nvarchar(100) NOT NULL, Email nvarchar(120) NOT NULL UNIQUE,
 Phone varchar(11) NOT NULL UNIQUE CHECK(LEN(Phone)=11 AND Phone NOT LIKE '%[^0-9]%'),
 PasswordHash varchar(160) NOT NULL);
CREATE TABLE Genres(Id int IDENTITY PRIMARY KEY, Name nvarchar(60) NOT NULL UNIQUE);
CREATE TABLE Movies(
 Id int IDENTITY PRIMARY KEY, GenreId int NOT NULL REFERENCES Genres(Id),
 Title nvarchar(100) NOT NULL, Minutes int NOT NULL CHECK(Minutes BETWEEN 1 AND 600),
 Age int NOT NULL CHECK(Age IN(0,6,12,16,18)), ImagePath nvarchar(255) NULL);
CREATE TABLE Halls(Id int IDENTITY PRIMARY KEY, Name nvarchar(60) NOT NULL UNIQUE);
CREATE TABLE Seats(
 Id int IDENTITY PRIMARY KEY, HallId int NOT NULL REFERENCES Halls(Id),
 RowNo int NOT NULL CHECK(RowNo BETWEEN 1 AND 40), SeatNo int NOT NULL CHECK(SeatNo BETWEEN 1 AND 60),
 UNIQUE(HallId,RowNo,SeatNo));
CREATE TABLE Sessions(
 Id int IDENTITY PRIMARY KEY, MovieId int NOT NULL REFERENCES Movies(Id), HallId int NOT NULL REFERENCES Halls(Id),
 StartsAt datetime2(0) NOT NULL, Price decimal(10,2) NOT NULL CHECK(Price>=1),
 OldPrice decimal(10,2) NULL, Discount int NULL,
 CHECK((OldPrice IS NULL AND Discount IS NULL) OR
 (OldPrice IS NOT NULL AND Discount IS NOT NULL AND OldPrice>=1 AND Discount BETWEEN 1 AND 99)),
 UNIQUE(HallId,StartsAt));
CREATE TABLE Carts(Id int IDENTITY PRIMARY KEY, UserId int NOT NULL UNIQUE REFERENCES Users(Id));
CREATE TABLE CartItems(
 Id int IDENTITY PRIMARY KEY, CartId int NOT NULL REFERENCES Carts(Id),
 SessionId int NOT NULL REFERENCES Sessions(Id), SeatId int NOT NULL REFERENCES Seats(Id),
 UNIQUE(CartId,SessionId,SeatId));
CREATE TABLE Statuses(Id int IDENTITY PRIMARY KEY, Name nvarchar(60) NOT NULL UNIQUE);
CREATE TABLE Orders(Id int IDENTITY PRIMARY KEY, UserId int NOT NULL REFERENCES Users(Id),
 StatusId int NOT NULL DEFAULT 1 REFERENCES Statuses(Id), CreatedAt datetime2(0) NOT NULL DEFAULT SYSDATETIME());
CREATE TABLE OrderItems(
 Id int IDENTITY PRIMARY KEY, OrderId int NOT NULL REFERENCES Orders(Id),
 SessionId int NOT NULL REFERENCES Sessions(Id), SeatId int NOT NULL REFERENCES Seats(Id),
 UnitPrice decimal(10,2) NOT NULL CHECK(UnitPrice>0),
 CONSTRAINT UQ_BookedSeat UNIQUE(SessionId,SeatId));
CREATE INDEX IX_OrderOwner ON Orders(UserId,CreatedAt);
INSERT INTO Roles VALUES(N'Пользователь'),(N'Менеджер'),(N'Администратор');
INSERT INTO Statuses VALUES(N'Забронирован'),(N'Билет выдан');
INSERT INTO Genres VALUES(N'Фантастика'),(N'Приключения'),(N'Драма'),(N'Анимация');
INSERT INTO Movies VALUES
(1,N'Орбита тишины',112,12,N'ProductImages/orbit.png'),
(2,N'Маяк на краю',96,6,N'ProductImages/light.png'),
(3,N'Ночной экспресс',107,16,N'ProductImages/train.png'),
(4,N'Выше облаков',82,0,N'ProductImages/cloud.png'),
(2,N'Перевал',101,12,N'ProductImages/peak.png'),
(3,N'Белые ночи',115,12,N'ProductImages/white.png');
INSERT INTO Halls VALUES(N'Зал 1'),(N'Зал 2'),(N'Зал 3');
DECLARE @i int=0;
WHILE @i<144 BEGIN
 INSERT INTO Seats VALUES(@i/48+1, (@i%48)/8+1, @i%8+1);
 SET @i+=1;
END;
-- Две недели показов с завтрашнего дня.
DECLARE @day datetime2(0)=CONVERT(date,GETDATE()); SET @i=0;
WHILE @i<14 BEGIN
 SET @day=DATEADD(day,1,@day);
 INSERT INTO Sessions VALUES
 (1,1,DATEADD(hour,11,@day),900,900,20),(2,2,DATEADD(hour,13,@day),550,NULL,NULL),
 (3,3,DATEADD(hour,15,@day),1250,NULL,NULL),(4,1,DATEADD(hour,16,@day),400,NULL,NULL),
 (5,2,DATEADD(hour,18,@day),1000,NULL,NULL),(6,3,DATEADD(hour,20,@day),1500,1500,10);
 SET @i+=1;
END;
