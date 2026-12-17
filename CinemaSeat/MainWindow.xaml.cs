using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cinema.Core;
using Microsoft.Win32;

namespace CinemaSeat
{
    public partial class MainWindow : Window
    {
        private Store db = new Store();
        private bool registration, ready, profile;
        private Show active;
        private DataTable data;
        private string table;
        private int recordId;
        private decimal total;
        private readonly Dictionary<string,TextBox> inputs = new Dictionary<string,TextBox>();
        private readonly PasswordBox password = new PasswordBox();
        private const string Hint = "Для входа укажите почту или телефон и пароль.";
        public MainWindow() { InitializeComponent(); }
        private void InitializeStore(object sender, RoutedEventArgs e)
        {
            var poster=Store.Poster("ProductImages/orbit.png");
            if(poster!=null) Cover.Source=new BitmapImage(new Uri(poster));
            db.Initialize(); ready=true; Status.Text=Hint;
        }
        public void Report(string message) { Status.Text=message; Status.Foreground=Brushes.Firebrick; }
        private void OpenPage(FrameworkElement page, string message="")
        {
            foreach(UIElement view in Pages.Children) view.Visibility=view==page ? Visibility.Visible : Visibility.Collapsed;
            NavBar.Visibility=page==AuthPage ? Visibility.Collapsed : Visibility.Visible;
            NavAdmin.Visibility=db.Role>=2 ? Visibility.Visible : Visibility.Collapsed;
            Status.Foreground=(Brush)FindResource("Accent");
            Status.Text=message=="" ? db.Name+"   /   "+db.RoleName : message;
        }
        private void SwitchAuth(object sender, RoutedEventArgs e)
        {
            registration=!registration;
            AuthTitle.Text=registration?"Регистрация":"Вход";
            Submit.Content=registration?"Создать аккаунт":"Войти";
            LoginLabel.Text=registration?"Электронная почта":"Электронная почта или телефон";
            ExtraFields.Visibility=registration?Visibility.Visible:Visibility.Collapsed;
            SwitchMode.Content=registration?"Уже есть аккаунт":"Регистрация";
            Secret.Clear(); OpenPage(AuthPage,registration?"Пароль: минимум 8 символов, буква и цифра.":Hint);
        }
        private void Authenticate(object sender, RoutedEventArgs e)
        {
            if (!ready) InitializeStore(sender,e);
            if (registration) db.Register(Person.Text,LoginBox.Text,Mobile.Text,Secret.Password);
            db.Login(LoginBox.Text,Secret.Password);
            Secret.Clear(); Person.Clear(); Mobile.Clear(); LoginBox.Clear();
            if(registration)SwitchAuth(sender,e);
            CatalogPage(sender,e);
        }
        private void Logout(object sender, RoutedEventArgs e)
        {
            db=new Store(); Rows.ItemsSource=null; Catalog.DataContext=null;
            data=null; Fields.Children.Clear(); password.Clear(); inputs.Clear(); SeatRows.Children.Clear();
            OpenPage(AuthPage,Hint);
        }
        private void CatalogPage(object sender, RoutedEventArgs e)
        {
            Catalog.DataContext=new CatalogViewModel(db,ShowHall);
            CatalogScroll.ScrollToTop(); OpenPage(Catalog);
        }
        private void InvalidDay(object sender, DatePickerDateValidationErrorEventArgs e)
        { e.ThrowException=false;Report("Проверьте дату показа."); }
        private void ShowHall(Show show)
        {
            active=show; MovieTitle.Text=show.Title;
            ShowTime.Text=show.Time+"    /    "+show.Details+"    /    "+show.Amount+" за место";
            SeatRows.Children.Clear(); int count=0;
            foreach(var group in db.Seats(show.Id).Rows.Cast<DataRow>().GroupBy(row=>(int)row["RowNo"]))
            {
                var line=new StackPanel { Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center };
                line.Children.Add(new TextBlock {Text="Ряд "+group.Key,Width=68,VerticalAlignment=VerticalAlignment.Center});
                foreach(var item in group)
                {
                    int state=(int)item["State"], id=(int)item["Id"];
                    if(state==1) count++;
                    var seat=new Button {Content=state==2?"×":item["SeatNo"].ToString(), Width=49, Height=39,
                        Padding=new Thickness(1), Tag=id, IsEnabled=state!=2,
                        ToolTip="Ряд "+group.Key+", место "+item["SeatNo"],
                        Style=(Style)FindResource(state==1? (object)"Primary":typeof(Button))};
                    if(state==2){seat.Background=Brushes.LightGray;seat.Foreground=Brushes.Black;}
                    seat.Click+=(s,e)=>{db.Toggle(active.Id,id);ShowHall(active);};
                    line.Children.Add(seat);
                }
                SeatRows.Children.Add(line);
            }
            SeatTotal.Text=$"Выбрано мест: {count}     /     {show.Price*count:0.##} ₽";
            OpenPage(Hall,"Нажмите свободное место, чтобы добавить его в корзину. Повторное нажатие снимает выбор.");
        }
        private void ListPage(string title,DataTable rows, bool cart=false,bool staff=false)
        {
            data=rows; TableTitle.Text=title;
            AdminTools.Visibility=staff ? Visibility.Visible:Visibility.Collapsed;
            CartTools.Visibility=cart ? Visibility.Visible:Visibility.Collapsed;
            Rows.ItemsSource=rows.DefaultView;
            OpenPage(Records,rows.Rows.Count==0?"Здесь пока нет записей.":"");
        }
        private void CartPage(object sender, RoutedEventArgs e)
        {
            ListPage("Корзина",db.Cart(),true);total=Store.Total(data);
            CartTotal.Text=$"Мест: {data.Rows.Count}     /     Итого: {total:0.##} ₽";
            Checkout.IsEnabled=RemoveSeat.IsEnabled=data.Rows.Count>0;
        }
        private DataRow Selected()
        {
            var item=Rows.SelectedItem as DataRowView;
            if(item==null) throw new InvalidOperationException("Выберите строку в таблице.");
            return item.Row;
        }
        private void RemoveFromCart(object sender, RoutedEventArgs e)
        {
            var row=Selected();db.Remove((int)row["SessionId"],(int)row["SeatId"]);CartPage(sender,e);
        }
        private void HistoryPage(object sender,RoutedEventArgs e) => ListPage("Мои брони",db.History());
        private void ConfirmCart(object sender,RoutedEventArgs e)
        {
            int id=db.Checkout(total);HistoryPage(sender,e);Status.Text=$"Бронь № {id} оформлена. Назовите номер в кассе.";
        }
        private void FormatColumn(object sender,DataGridAutoGeneratingColumnEventArgs e)
        {
            if(CartTools.Visibility==Visibility.Visible && e.PropertyName.EndsWith("Id"))e.Cancel=true;
            if(e.PropertyType==typeof(DateTime) && e.Column is DataGridTextColumn col)col.Binding.StringFormat="dd.MM.yyyy HH:mm";
            e.Column.Width=new DataGridLength(1,DataGridLengthUnitType.Auto);
            if(e.Column is DataGridTextColumn text)
            {
                var cell=new Style(typeof(TextBlock));
                cell.Setters.Add(new Setter(MarginProperty,new Thickness(6,0,9,0)));
                cell.Setters.Add(new Setter(VerticalAlignmentProperty,VerticalAlignment.Center));
                text.ElementStyle=cell;
            }
            if(e.PropertyName=="Фильм" || e.PropertyName=="Title")e.Column.Width=new DataGridLength(1,DataGridLengthUnitType.Star);
            if(e.PropertyName=="Сеанс" || e.PropertyName=="StartsAt")e.Column.MinWidth=158;
        }
        private void AdminPage(object sender,RoutedEventArgs e)
        {
            if(TableBox.ItemsSource==null)TableBox.ItemsSource=Store.Tables;
            if(TableBox.SelectedIndex<0) TableBox.SelectedIndex=0; else RefreshTable(sender,e);
        }
        private void LoadTable(object sender,SelectionChangedEventArgs e) {if(TableBox.SelectedItem!=null)RefreshTable(sender,e);}
        private void RefreshTable(object sender,RoutedEventArgs e)
        {
            table=TableBox.SelectedItem.ToString();ListPage("Управление данными",db.Rows(table),false,true);
            AddRow.IsEnabled=ChangeRow.IsEnabled=Rules.CanWrite(db.Role,table,false);
            DeleteRow.Visibility=db.Role==3?Visibility.Visible:Visibility.Collapsed;
        }
        private void RemoveRecord(object sender,RoutedEventArgs e)
        {
            int id=(int)Selected()["Id"];
            if(MessageBox.Show(this,$"Удалить запись № {id} из {table}?","Подтверждение",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            db.Delete(table,id);RefreshTable(sender,e);Status.Text="Запись удалена.";
        }
        private static readonly Dictionary<string,string> Labels=new Dictionary<string,string> {
            {"FullName","Имя"},{"Phone","Телефон"},{"Email","Электронная почта"},{"Name","Название"},
            {"Title","Название фильма"},{"Age","Возраст (0, 6, 12, 16, 18)"},{"Minutes","Длительность, мин"},
            {"GenreId","Жанр"},{"ImagePath","Постер"},{"RowNo","Ряд"},{"SeatNo","Номер места"},
            {"StartsAt","Начало (дд.мм.гггг чч:мм)"},{"Price","Цена без акции, ₽"},{"OldPrice","Старая цена, ₽ (для акции)"},
            {"Discount","Скидка, % (для акции)"},{"RoleId","Роль"},{"HallId","Зал"},{"MovieId","Фильм"},
            {"StatusId","Статус"},{"UserId","Пользователь"},{"CreatedAt","Дата создания (дд.мм.гггг чч:мм)"},
            {"OrderId","Номер брони"},{"CartId","Корзина"},{"SeatId","Место"},{"SessionId","Сеанс"},{"UnitPrice","Цена за место, ₽"}};
        private void Field(string key,string value)
        {
            Fields.Children.Add(new TextBlock {Text=Labels[key]+(profile?"":"  ·  "+key)});
            var input=new TextBox {Text=value, Name="Edit"+key};inputs.Add(key,input);Fields.Children.Add(input);
            if(key=="ImagePath")
            {
                input.IsReadOnly=true;
                var choose=new Button {Content="Загрузить постер…"};choose.Click+=ChooseImage; Fields.Children.Add(choose);
            }
            if(key.EndsWith("Id"))
            {
                string target=key.Substring(0,key.Length-2)+"s";
                if(key=="StatusId")target="Statuses";
                var picker=new ComboBox { DisplayMemberPath="Value",SelectedValuePath="Key" };
                var options=db.Rows(target).Rows.Cast<DataRow>().Select(r=>new KeyValuePair<int,string>((int)r[0],
                    r[0]+"   /   "+string.Join("  ·  ",r.ItemArray.Skip(1).Take(3)))).ToList();
                picker.ItemsSource=options;
                if(int.TryParse(value,out int n))picker.SelectedValue=n;
                picker.SelectionChanged+=(s,e)=>input.Text=picker.SelectedValue?.ToString()??"";
                input.Visibility=Visibility.Collapsed;Fields.Children.Add(picker);
            }
        }
        private void PasswordField(bool required)
        {
            Fields.Children.Add(new TextBlock {Text=required?"Пароль":"Новый пароль (пусто — без изменений)"});
            password.Clear(); Fields.Children.Add(password);
        }
        private void ProfilePage(object sender,RoutedEventArgs e)
        {
            profile=true; Fields.Children.Clear();inputs.Clear();EditorTitle.Text="Профиль   /   "+db.RoleName;
            Field("FullName",db.Name);Field("Email",db.Email);Field("Phone",db.Phone);PasswordField(false);OpenPage(Editor);
        }
        private void EditRecord(object sender,RoutedEventArgs e)
        {
            var row=sender==AddRow?null:Selected(); recordId=row==null?0:(int)row["Id"];
            profile=false;Fields.Children.Clear();inputs.Clear();EditorTitle.Text=table+(recordId==0?"   /   Новая запись":"   /   Запись № "+recordId);
            foreach(DataColumn c in data.Columns)
            {
                if(c.ColumnName=="Id")continue;
                var v=row?[c.ColumnName];
                Field(c.ColumnName,v is DateTime time?time.ToString("dd.MM.yyyy HH:mm:ss"):v?.ToString()??"");
            }
            if(table=="Users")PasswordField(recordId==0);OpenPage(Editor);
        }
        private void ChooseImage(object sender,RoutedEventArgs e)
        {
            var file=new OpenFileDialog{ Filter="Изображение|*.png;*.jpg;*.jpeg" };
            if(file.ShowDialog(this)!=true)return;
            if(new FileInfo(file.FileName).Length>8000000) throw new InvalidOperationException("Максимум 8 МБ.");
            using(var stream=File.OpenRead(file.FileName))
            {
                var frame=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                if(frame.PixelWidth>6000 || frame.PixelHeight>6000)throw new InvalidOperationException("Размер изображения до 6000 × 6000.");
            }
            var root=AppDomain.CurrentDomain.BaseDirectory;
            Directory.CreateDirectory(Path.Combine(root,"ProductImages"));
            string path="ProductImages/"+Guid.NewGuid().ToString("N")+Path.GetExtension(file.FileName);
            File.Copy(file.FileName,Path.Combine(root,path));inputs["ImagePath"].Text=path;
        }
        private void SaveChanges(object sender,RoutedEventArgs e)
        {
            var values=inputs.ToDictionary(p=>p.Key,p=>p.Value.Text);
            if(profile) db.UpdateProfile(values["FullName"],values["Email"],values["Phone"],password.Password);
            else db.Save(table,recordId,values,password.Password);
            password.Clear();CloseEditor(sender,e);Status.Text="Изменения сохранены.";
        }
        private void CloseEditor(object sender,RoutedEventArgs e)
        { if(profile)CatalogPage(sender,e);else RefreshTable(sender,e); }
    }
}
