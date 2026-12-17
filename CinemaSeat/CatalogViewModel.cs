using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using Cinema.Core;

namespace CinemaSeat
{
    public class ActionCommand : ICommand
    {
        private readonly Action<object> action;
        public ActionCommand(Action<object> execute) { action = execute; }
        public bool CanExecute(object parameter) => true;
        public void Execute(object parameter) => action(parameter);
        public event EventHandler CanExecuteChanged { add {} remove {} }
    }

    public sealed class CatalogViewModel : INotifyPropertyChanged
    {
        private readonly List<Show> source;
        private string query = "", genre = "Все жанры";
        private int sort;
        private DateTime? day;
        public event PropertyChangedEventHandler PropertyChanged;
        public ICommand Pick { get; }
        public ICommand Reset { get; }
        public string Search { get => query; set {query=value??""; Refresh();} }
        public string Genre { get => genre; set {genre=value; Refresh();} }
        public DateTime? Day { get => day; set {day=value; Refresh();} }
        public int Sort { get => sort; set {sort=value; Refresh();} }
        public List<string> Genres { get; }
        public List<Show> Results { get; private set; }
        public string CountText => Results.Count==0 ? "Ничего не найдено. Измените фильтры." : "Сеансов: "+Results.Count;
        public CatalogViewModel(Store store, Action<Show> pick)
        {
            source=store.Catalog();
            Genres=new List<string>{"Все жанры"};
            Genres.AddRange(source.Select(s=>s.Genre).Distinct().OrderBy(x=>x));
            Pick=new ActionCommand(s=>pick((Show)s));
            Reset=new ActionCommand(x=>{
                query="";genre=Genres[0];day=null;sort=0;
                Refresh(); Changed(string.Empty);
            });
            Refresh();
        }
        private void Changed(string key) => PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(key));
        private void Refresh()
        {
            var items=source.Where(s=>s.Title.IndexOf(query.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0
                && (genre==null || genre==Genres[0] || genre==s.Genre) && (!day.HasValue || s.StartsAt.Date==day.Value.Date));
            Results=(sort==1 ? items.OrderBy(s=>s.Price) : sort==2 ? items.OrderByDescending(s=>s.Price) : items.OrderBy(s=>s.StartsAt)).ToList();
            Changed(nameof(Results)); Changed(nameof(CountText));
        }
    }
}
