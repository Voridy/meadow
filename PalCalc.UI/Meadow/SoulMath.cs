using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;

namespace Meadow;

// Tier order is always Small, Medium, Large, Giant. Upgrade order is HP, Attack, Defense, Work Speed.
internal sealed class SoulPlan
{
    // Each entry is the number charged for entering that rank, not its running total.
    internal static readonly int[] Price={0,1,2,3,4,1,2,3,1,2,3,1,2,2,3,3,3,4,4,4,4};
    internal static int Tier(int rank)=>rank<=4?0:rank<=7?1:rank<=10?2:3;
    public long[] Direct {get;}=new long[4];
    public long[] Left {get;}=new long[4];
    public long[] Crush {get;}=new long[4]; // source count
    public long[] Combine {get;}=new long[4]; // output count
    public long Additional {get; private set;}
    public long Count {get;private set;}
    public long Upgrades {get;private set;}
    public static bool Number(string raw,int max,out int n){
        n=0;var s=raw?.Trim()??"";
        if(s.Length==0||s.Length>15||!Regex.IsMatch(s,@"\A(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)\z",RegexOptions.CultureInvariant))return false;
        return int.TryParse(s.Replace(",",""),NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n<=max;
    }
    public void Add(int[] from,int[] to,int amount=1){
        if(from?.Length!=4||to?.Length!=4||from.Concat(to).Any(v=>v<0||v>20)||amount<1||amount>9999)
            throw new ArgumentOutOfRangeException(nameof(from),"Use four enhancement ranks between 0 and 20.");
        Count+=amount;
        for(int stat=0;stat<4;stat++){
            // A lower target means leave this stat alone. It never credits a refund.
            for(int r=from[stat]+1;r<=to[stat];r++){
                Direct[Tier(r)]+=(long)Price[r]*amount;
                Upgrades+=amount;
            }
        }
    }
    public void Solve(int[] inventory,bool combine){
        if(inventory?.Length!=4||inventory.Any(x=>x<0))throw new ArgumentOutOfRangeException(nameof(inventory));
        Array.Clear(Crush);Array.Clear(Combine);
        for(int i=0;i<4;i++)Left[i]=(long)inventory[i]-Direct[i];
        Additional=0;
        if(combine){
            // Value is conserved at 1:2:4:8. With both recipes available this bound is attainable.
            long shortage=0;
            for(int i=0;i<4;i++)shortage-=Left[i]<<i;
            Additional=Math.Max(0,(shortage+7)/8);
            Left[3]+=Additional;
        }
        for(int i=0;i<3;i++){
            if(Left[i]<0){
                long units=(1-Left[i])/2;
                Crush[i+1]=units;
                Left[i+1]-=units;
                Left[i]+=2*units;
            }else if(combine&&Left[i]>=2){
                // Avoid combining stock that would only have to be broken back down.
                long need=0;
                for(int j=i+1;j<4;j++)need-=Left[j]<<(j-i-1);
                long units=Math.Min(Left[i]/2,Math.Max(0,need));
                Combine[i]=units;
                Left[i]-=2*units;
                Left[i+1]+=units;
            }
        }
        if(!combine){Additional=Math.Max(0,-Left[3]);Left[3]+=Additional;}
        if(Left.Any(v=>v<0))throw new InvalidOperationException("Insufficient soul balance");
    }
}
