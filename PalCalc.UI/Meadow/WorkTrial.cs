using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {

    internal static (double Hunger,double San,double? Trust) TrialRates(double seconds,int bars,double food,double san,double? first,double? last,int steps){
        if(seconds<=0||bars<1||food<0||san<0)throw new ArgumentException("Check the trial duration and losses.");
        double? trust=null;
        if(first.HasValue||last.HasValue){
            if(first is not >0||last==null||last<first||steps<1)throw new ArgumentException("Use comparable speed readings with the second at higher Trust.");
            trust=100*(last/first-1)/steps;
        }
        return (3600*food/(seconds*bars),3600*san/seconds,trust);
    }
    FrameworkElement WorkTrial(List<(string Name,TextBox Box,double High,Action<double> Apply)> keys,Action update){
        var panel=Col(Note("Use a baseline worker with no active food or partner modifiers. Measure only active work between meals or breaks. Enter losses as positive numbers."));
        var controls=new List<TextBox>();
        TextBox Add(string name,string fallback=""){
            var box=Edit(SavedOpt("trial-"+name,fallback),12,name);
            box.Tag=name;controls.Add(box);panel.Add(Form(name,box));return box;
        }
        var seconds=Add("Working seconds","300");var bars=Add("Hunger bars","5");
        var capacity=Add("Max satiety");var food=Add("Food lost");var san=Add("SAN lost");var trip=Add("Round trip seconds");
        panel.Add(Note("Use the worker’s capacity in points. A trial updates all three models. Only the selected hunger model is used."));
        var breakTime=Add("Bath seconds");var gain=Add("SAN recovered");
        panel.Add(Note("Optional Trust test. Keep everything else equal. Compare speed at Trust 0 with the same worker after gaining levels."));
        var first=Add("Speed at 0");var last=Add("Speed after");var steps=Add("Trust levels gained","10");
        var msg=Note("",Gold);
        panel.Add(Small("Apply trial",()=>{
            try{
                double? Maybe(TextBox t)=>t.Text.Trim()==""?null:Num(t.Text,0,1000000,"Reading");
                var rates=TrialRates(Num(seconds.Text,1,86400,"Seconds"),Integer(bars.Text,1,10,"Hunger"),Num(food.Text,0,100000,"Food loss"),Num(san.Text,0,100,"SAN loss"),Maybe(first),Maybe(last),Integer(steps.Text,1,10,"Levels"));
                var changes=new Dictionary<string,double?>{{"Food/bar/h",rates.Hunger},{"SAN/h",rates.San},{"Feed trip sec",Maybe(trip)},{"Work % per Trust level",rates.Trust}};
                var observed=rates.Hunger*Integer(bars.Text,1,10,"Hunger")/60;
                changes["Points/min"]=observed;
                if(capacity.Text.Trim()!="")changes["Capacity %/min"]=100*observed/Num(capacity.Text,1,100000,"Max satiety");
                else if(desk.Work.DrainMode==0)throw new ArgumentException("Enter maximum satiety for the percentage model.");
                if(breakTime.Text!=""||gain.Text!="")changes["Sec / 40 SAN"]=Num(breakTime.Text,0,86400,"Bath seconds")*40/Num(gain.Text,.01,100,"SAN recovered");
                foreach(var k in keys)if(changes.GetValueOrDefault(k.Name)>k.High)throw new ArgumentException("Implausible "+k.Name+". Check trial values.");
                foreach(var k in keys)if(changes.GetValueOrDefault(k.Name) is double x)k.Box.Text=x.ToString("0.######",CultureInfo.InvariantCulture);
                foreach(var e in controls)desk.Options["trial-"+e.Tag]=e.Text;
                msg.Text=$"{observed:N2} pts/min   ·   {rates.San:N2} SAN/h";update();
            }catch(ArgumentException ex){msg.Text=ex.Message;}
        },true));panel.Add(msg);return panel;
    }
}

