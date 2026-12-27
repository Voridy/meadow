using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.IO;
using System.Text.Json;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {

    sealed record Rotation(double Total,int Casts,double Idle);
    static Rotation Timeline(Strike[] hits,double cast,double window){
        if(hits.Length==0||cast<=0||window<=0)return new(0,0,Math.Max(0,window));
        double[] next=new double[hits.Length];
        int count=0;double at=0,total=0;
        while(at+cast<=window+1e-8){
            int use=-1;double available=double.PositiveInfinity;
            for(int j=0;j<hits.Length;j++){
                if(next[j]<=at+1e-9&&(use<0||hits[j].Damage>hits[use].Damage))use=j;
                available=Math.Min(available,next[j]);
            }
            if(use<0){at=available;continue;}
            total+=hits[use].Damage;count++;next[use]=at+Math.Max(hits[use].Time,cast);at+=cast;
        }
        return new(total,count,Math.Max(0,window-count*cast));
    }
    static int RaidHealth(string key,int level){
        (int hp,int multiple)=key switch{
            "DarkMechaDragon_2"=>(130,420),"DarkMechaDragon"=>(130,280),
            "NightLady" or "NightLady_Dark"=>(120,120),"NightLady_Dark_2"=>(120,420),
            "KingBahamut_Dragon"=>(105,140),"KingBahamut_Dragon_2"=>(105,500),
            "YakushimaBoss002"=>(100,130),"YakushimaBoss002_2"=>(100,480),
            "LegendDeer"=>(130,180),"LegendDeer_2"=>(130,320),_=>(0,0)};
        return (500+(hp+10)*level/2)*multiple;
    }
}

