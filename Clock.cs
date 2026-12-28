using System;
using System.Globalization;
using System.Windows.Documents;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Board {
    static readonly CultureInfo Polish = CultureInfo.GetCultureInfo("pl-PL");
    readonly TextBlock timeText = Label("", 52, white, true);
    readonly TextBlock weekday = Label("", 17, mint, true);
    readonly TextBlock dateText = Label("", 21, white, true);
    readonly DispatcherTimer clockTimer = new(){Interval=TimeSpan.FromSeconds(1)};

    void UpdateClock(DateTime now) {
        string time = now.ToString("HH:mm", Polish);
        if(timeText.Text != time) timeText.Text = time;
        string date = now.ToString("d MMMM yyyy", Polish);
        if(dateText.Text == date) return;
        dateText.Text = date;
        weekday.Text = Polish.TextInfo.ToTitleCase(now.ToString("dddd", Polish));
    }

    FrameworkElement MakeClock() {
        var row = new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var calendar = new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        weekday.TextAlignment = dateText.TextAlignment = TextAlignment.Right;
        calendar.Children.Add(weekday);
        calendar.Children.Add(dateText);
        row.Children.Add(MakeBattery());
        row.Children.Add(calendar);
        row.Children.Add(new Border{Width=2,Height=46,Background=B("#7268E3C0"),Margin=new Thickness(19,0,19,0)});
        Typography.SetNumeralAlignment(timeText,FontNumeralAlignment.Tabular);
        timeText.MinWidth=132;
        timeText.TextAlignment=TextAlignment.Right;
        row.Children.Add(timeText);
        UpdateClock(DateTime.Now);UpdateBattery();
        clockTimer.Tick+=(_,_)=>{UpdateClock(DateTime.Now);UpdateBattery();};
        clockTimer.Start();
        Closed+=(_,_)=>clockTimer.Stop();
        return new Viewbox{Child=row,StretchDirection=StretchDirection.DownOnly,MaxHeight=72,
            HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(12,0,0,0)};
    }
}
