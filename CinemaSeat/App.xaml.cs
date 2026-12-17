using System;
using System.Data.SqlClient;
using System.Windows;
using System.Windows.Threading;

namespace CinemaSeat
{
    public partial class App : Application
    {
        public static string Explain(Exception error)
        {
            var sql = error as SqlException;
            if (sql!=null)
            {
                switch(sql.Number)
                {
                    case 2601: case 2627:return "Такая запись уже есть. Проверьте e-mail, телефон или уникальность места.";
                    case 547:return "Проверьте диапазон значений и связи с другими таблицами.";
                    case 1205:return "Данные изменились одновременно. Обновите список и повторите операцию.";
                    default:return "Операция SQL Server не выполнена. Проверьте подключение к LocalDB. Код: "+sql.Number;
                }
            }
            if(error is InvalidOperationException || error is ArgumentException) return error.Message;
            return "Действие не выполнено. Проверьте данные и доступ к файлам.";
        }
        private void OnError(object sender, DispatcherUnhandledExceptionEventArgs args)
        {
            args.Handled=true;
            var window=MainWindow as CinemaSeat.MainWindow;
            if(window!=null) window.Report(Explain(args.Exception));
            else MessageBox.Show(Explain(args.Exception),"CinemaSeat");
        }
    }
}
