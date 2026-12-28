using System;
using System.Collections.Generic;
using System.Windows.Media;

partial class Board {
    // Pędzle są wspólne i niezamrożone, więc zmiana motywu przemalowuje istniejące kontrolki.
    static readonly Dictionary<string,SolidColorBrush> palette=new();
    static bool lightTheme;
    static readonly Dictionary<string,string> LightColors=new(StringComparer.OrdinalIgnoreCase){
        {"#0C1626","#EEF2F8"},{"#F1F6FF","#14233A"},{"#A8BBD2","#45586F"},{"#AEC1D8","#45586F"},
        {"#68E3C0","#0B6B55"},{"#092B2A","#FFFFFF"},{"#263951","#DCE5F1"},{"#203248","#FFFFFF"},
        {"#CE0C192B","#E6F4F7FC"},{"#DE0C192B","#EEF4F7FC"},{"#305466","#BFE6DB"},{"#2A4059","#D5E2F2"},
        {"#102037","#F7F9FD"},{"#122138","#F7F9FD"},{"#1D344B","#E6EDF7"},{"#397770","#5C9E8D"},
        {"#293D55","#C9D5E6"},{"#7268E3C0","#720B6B55"},{"#FFD693","#8A5300"},{"#FFD28B","#8A5300"},
        {"#A7BEFF","#2F4FB0"},{"#79D2FF","#0A6290"},{"#F0AECC","#A02E66"},{"#CAA9FF","#6438B0"},
        {"#72E4D8","#0C6E66"},{"#A2D8AF","#2C6B3C"},{"#FF8A80","#B3261E"}
    };
    static Color Shade(string hex){
        if(lightTheme){
            if(LightColors.TryGetValue(hex,out var light))hex=light;
            else if(hex.Length==9&&hex.EndsWith("102037",StringComparison.OrdinalIgnoreCase))hex=hex.Substring(0,3)+"FFFFFF";
        }
        return (Color)ColorConverter.ConvertFromString(hex);
    }
    static Brush B(string hex){
        if(!palette.TryGetValue(hex,out var brush))palette[hex]=brush=new SolidColorBrush(Shade(hex));
        return brush;
    }
    static void ApplyTheme(bool light){
        if(light==lightTheme)return;
        lightTheme=light;
        foreach(var pair in palette)pair.Value.Color=Shade(pair.Key);
    }
}
