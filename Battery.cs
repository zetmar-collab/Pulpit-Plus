using System;
using System.Windows;
using System.Windows.Controls;
using Forms=System.Windows.Forms;

record BatteryState(bool Present,int Percent,string Status,bool Low){
    public static BatteryState From(Forms.BatteryChargeStatus flags,float level,Forms.PowerLineStatus line){
        // Brak baterii (komputer stacjonarny) albo nieznany odczyt: nic nie pokazujemy.
        if(flags==Forms.BatteryChargeStatus.Unknown||flags.HasFlag(Forms.BatteryChargeStatus.NoSystemBattery)||level<0||level>1)
            return new(false,0,"",false);
        int percent=(int)Math.Round(level*100);
        string status=flags.HasFlag(Forms.BatteryChargeStatus.Charging)?"ładowanie":line==Forms.PowerLineStatus.Online?"zasilacz":"bateria";
        return new(true,percent,status,percent<=20&&line!=Forms.PowerLineStatus.Online);
    }
}
partial class Board {
    const double BatteryWidth=34;
    readonly StackPanel batteryPanel=new(){Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
    readonly Border batteryFill=new(){HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(2)};
    readonly TextBlock batteryPercent=Label("",21,white,true);
    readonly TextBlock batteryStatus=Label("",13,muted);

    FrameworkElement MakeBattery(){
        var shell=new Border{Width=BatteryWidth+8,Height=21,BorderThickness=new Thickness(2),BorderBrush=B(muted),
            CornerRadius=new CornerRadius(5),Padding=new Thickness(2),Child=batteryFill};
        var icon=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0)};
        icon.Children.Add(shell);
        icon.Children.Add(new Border{Width=4,Height=9,Background=B(muted),CornerRadius=new CornerRadius(0,2,2,0),VerticalAlignment=VerticalAlignment.Center});
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        text.Children.Add(batteryPercent);text.Children.Add(batteryStatus);
        batteryPanel.Children.Add(icon);batteryPanel.Children.Add(text);
        batteryPanel.Children.Add(new Border{Width=2,Height=46,Background=B("#7268E3C0"),Margin=new Thickness(19,0,19,0)});
        return batteryPanel;
    }
    void ShowBattery(BatteryState state){
        batteryPanel.Visibility=state.Present?Visibility.Visible:Visibility.Collapsed;
        if(!state.Present)return;
        batteryPercent.Text=state.Percent+"%";batteryStatus.Text=state.Status;
        batteryFill.Width=BatteryWidth*state.Percent/100;
        batteryFill.Background=B(state.Low?"#FF8A80":mint);
        batteryPanel.ToolTip="Bateria "+state.Percent+"% • "+state.Status;
    }
    void UpdateBattery(){
        var power=Forms.SystemInformation.PowerStatus;
        ShowBattery(BatteryState.From(power.BatteryChargeStatus,power.BatteryLifePercent,power.PowerLineStatus));
    }
}
