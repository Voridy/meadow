using System;
using System.Threading;
using System.Threading.Tasks;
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

    CancellationTokenSource pendingBattle;
    FrameworkElement BattlePage(){
        var left=TitleBar("Combat planner","Compare raid crews and tower parties.");
        var right=Col();var scroll=Scroll(right);
        var bosses=Encounters();int idx=0,phase=0,pool=save==null?0:1,preset=0,style=0,page=0,limit=0;
        bool fruit=false,free=false,teamView=false,weak=false,stockOnly=false,direct=false,awaken=false,alphaHealth=true;
        var size=Edit("50",2,"Maximum deployed at once");
        var overrideGuard=Edit("",5,"Optional damage reduction (%) for a different game balance");
        var contact=Edit("80",5,"Percentage of casts that connect");
        var delay=Edit("2",5,"Estimated seconds per animation");
        var hp=Edit("",10,"Boss HP in this phase");
        var window=Edit("600",4,"Seconds remaining");var observed=Edit("",11,"HP removed in a timed run");var sample=Edit("30",5,"Observed seconds");
        var level=Edit("80",2,"Projected level");
        var trust=Edit("10",2,"Projected Trust rank from 0 to 10");
        var stab=Edit("1.5",4,"Same-type attack multiplier");
        string query="",lastKey="";
        List<Combatant> scores=null;
        CheckBox ready=null,individual=null;ComboBox builds=null;TextBlock teamLabel=null;
        var swap=Pick(new[]{"Opening","After the shift"},0,i=>{phase=i;hp.Clear();observed.Clear();Refresh();});swap.IsEnabled=false;
        builds=Pick(new[]{"Best legal set","Element specialist","No combat stat penalties","Life steal","Rank 1–3 traits","Attack boosts only"},0,i=>{preset=i;Refresh();});
        teamLabel=T("",12,Dim,false,true);
        left.Add(Form("Encounter",Pick(bosses.Select(x=>x.Name),0,i=>{
            hp.Clear();observed.Clear();idx=i;swap.IsEnabled=bosses[i].Shift!="";phase=0;size.Text=bosses[i].Tower?"5":"50";swap.SelectedIndex=0;Refresh();
        })));
        left.Add(Form("Boss phase",swap));
        left.Add(Form("Build source",Pick(new[]{"All species • projected","My Pals • current","My Pals • projected"},pool,i=>{pool=i;Refresh();})));
        left.Add(Form("Passive search",builds));
        ready=Tick("Use my passive sources only",false,b=>{stockOnly=b;Refresh();});
        ready.Tip("Allow learned traits, available donor lines, stocked implants and gold-only surgery. Checks one Pal at a time. Solver exclusions and gold limits still apply to breeding.");
        left.Add(ready);
        individual=Tick("Upgrade this individual only",false,b=>{direct=b;Refresh();});
        individual.Tip("Only learned traits and Surgery Table options, with no replacement by breeding.");
        left.Add(individual);
        left.Add(Form("Rank by",Pick(new[]{"Damage × √durability","Sustained damage","Survival first","Opening burst"},0,i=>{style=i;Refresh();})));
        left.Add(Cells(Form("Team slots",size),Form("Species cap",Pick(new[]{"No cap","1","2","5","10","20","25"},0,i=>{limit=new[]{0,1,2,5,10,20,25}[i];Refresh();}))));
        left.Add(Tick("Include teachable fruits",fruit,b=>{fruit=b;Refresh();}));
        left.Add(Tick("Idle Palbox only",free,b=>{free=b;Refresh();}));
        left.Add(ExpandArea("Damage assumptions",Col(Cells(Form("Hit rate %",contact),Form("Cast sec",delay)),Cells(Form("Level",level),Form("Trust",trust)),Cells(Form("Same type ×",stab),Form("Reduction %",overrideGuard)),
            Tick("Estimate owned Alpha HP (+20%)",true,b=>{alphaHealth=b;Refresh();}),
            Tick("Awaken projections (+10% base)",false,b=>{awaken=b;Refresh();}),
            Tick("Weak point hits ×1.5",false,b=>{weak=b;Refresh();}),Note("Projection assumes 100 IVs, four stars and +20 souls. Current uses saved Trust when available. Missing ranks count as zero. Alpha HP is an optional estimate for owned Alphas. Food and temporary buffs are excluded."))));
        left.Add(ExpandArea("Fight timer and live sample",Col(Cells(Form("Phase HP",hp),Form("Seconds left",window)),
            Note("Time a clean segment with your intended lineup and enter the HP removed to compare your pace against the timer. Leave blank to see only the rotation index."),
            Cells(Form("HP removed",observed),Form("Sample sec",sample)))));
        left.Add(Small("Recalculate team",Refresh,true));
        left.Add(teamLabel);
        var search=Field("Filter by Pal, move or passive",q=>{query=Fold(q);page=0;Show();},out var box);
        left.Add(box.Sp(0,7));left.Add(Note("Filtering restricts the team pool. Imported expeditions are always excluded."));
        void Refresh(){page=0;lastKey="";Show();}
        async void Show(){
            pendingBattle?.Cancel();
            using var request=CancellationTokenSource.CreateLinkedTokenSource(closing.Token);
            pendingBattle=request;
            var token=request.Token;
            right.Children.Clear();scroll.ScrollToTop();
            var enemy=bosses[idx];bool changed=phase==1&&enemy.Shift!="";
            string type=changed?enemy.Shift:enemy.Types;
            builds.IsEnabled=level.IsEnabled=trust.IsEnabled=pool!=1;
            ready.IsEnabled=save!=null&&pool!=1;individual.IsEnabled=pool==2;
            try{
                int n=Math.Min(Integer(size.Text,1,50,"Team size"),enemy.Tower?5:50);
                var top=pool==1?80:Integer(level.Text,1,80,"Projected level");
                int projectedTrust=pool==1?0:Integer(trust.Text,0,10,"Trust");
                double same=Num(stab.Text,.1,5,"Same-type multiplier");
                var fraction=Num(contact.Text,1,100,"Hit rate")/100*(weak?1.5:1);
                double reduction=overrideGuard.Text.Trim()==""?enemy.Guard:Num(overrideGuard.Text,0,99.99,"Reduction");
                var cast=Num(delay.Text,.1,20,"Animation time");
                double seconds=Num(window.Text,.1,3600,"Window");
                double health=hp.Text.Trim()==""?changed?0:RaidHealth(enemy.Slab,enemy.Level):Num(hp.Text,1,1e10,"Health");
                double measured=observed.Text.Trim()==""?0:Num(observed.Text,0,1e10,"HP removed")/Num(sample.Text,.1,3600,"Sample time");
                if(pool!=0&&roster.Count==0){right.Add(Banner("No roster loaded","Choose All species for theorycrafting or open your world to use the imported roster.",Gold));return;}
                var key=$"{idx}:{phase}:{pool}:{preset}:{style}:{fruit}:{free}:{top}:{fraction}:{cast}:{reduction}:{projectedTrust}:{awaken}:{same}:{stockOnly}:{direct}:{alphaHealth}";
                if(key!=lastKey||scores==null){
                    var wait=Note("Comparing move sets and compatible passives…",Blue);
                    right.Add(wait);
                    if(!Entry.testing)await Task.Delay(60,token);
                    var calculate=PrepareCombat(type,pool,preset,style,fruit,free,top,reduction,fraction,cast,stockOnly,direct,projectedTrust,awaken,same,alphaHealth?1.2:1);
                    var result=Entry.testing?calculate(token):await Task.Run(()=>calculate(token),token);
                    if(token.IsCancellationRequested)return;
                    right.Children.Remove(wait);
                    scores=result;lastKey=key;
                }
                var filtered=scores.Where(x=>!enemy.Tower||x.Card.Id!="KingWhale").Where(x=>query.Length==0||Fold(x.Card.Name+" "+x.Row?.Name+" "+string.Join(" ",x.Build)+" "+string.Join(" ",x.Moves.Select(m=>m.Name))).Contains(query)).ToList();
                var team=Assemble(filtered,n,limit==0?n:limit,pool==0,enemy.Tower);
                var groups=team.GroupBy(c=>c.Card.Id).ToArray();
                teamLabel.Text=pool==1?"Current passives, moves, IVs, stars and known souls.":pool==0?"Repeated species allowed up to your cap.":direct?"Keep this Pal. Only learned traits and surgery qualify.":"Projected builds can require a new hatchling.";
                var tags=type.Split(' ');
                string strengths=string.Join("  /  ",elements8.Where(a=>ElementRate(a,tags)>1).Select(a=>$"{a} ×{Fmt(ElementRate(a,tags))}"));
                var head=Col(T(enemy.Name+(enemy.Level>0?$"     Lv {enemy.Level}":""),21,Ink,true,true),
                    Note(type.Replace(" "," + ")+(health>0?$"    ·    {health:N0} HP    ·    {reduction}% reduction":$"    ·    {reduction}% assumed reduction")+(enemy.Tower?"    ·    Party of five, one active":"")),
                    T(strengths.Length==0?"No positive matchup":strengths,16,Mint,true,true));
                if(enemy.Shift!="")head.Add(Note($"Opening {enemy.Types}   →   {enemy.Shift}. Switch phases to plan a replacement crew. Enter the remaining HP separately for a shift.",Gold));
                if(health>0){
                    head.Add(Note($"Required pace   ·   {health/seconds:N1} HP/s across {seconds:N0} s",Blue));
                    if(measured>0)head.Add(Note($"Observed {measured:N1} HP/s   ·   {health/measured:N1} s to finish   ·   {Math.Abs(seconds-health/measured):N1} s "+(health/measured<=seconds?"to spare":"over time"),health/measured<=seconds?Mint:Gold));
                }
                right.Add(Block(head));
                var summary=Col(T($"{team.Count} / {n} slots    ·    {groups.Length} species",17,Ink,true,true),
                    Gauge((double)team.Count/n),Note(string.Join("    •    ",groups.Take(8).Select(g=>$"{g.Count()} × {g.First().Card.Name}"))+
                        (groups.Length>8?$"   + {groups.Length-8} more":"")));
                if(team.Count>0){
                    summary.Add(Pair(enemy.Tower?"Lead damage index / s":"Team damage index / s",(enemy.Tower?team.First().Offense:team.Sum(x=>x.Offense)).ToString("N1"),Mint,17));
                    var tally=team.Take(enemy.Tower?1:team.Count).Select(x=>Timeline(x.Moves,cast,seconds)).ToArray();
                    summary.Add(Note($"Rotation over {seconds:0.#} s    ·    {tally.Sum(x=>x.Casts):N0} completed casts    ·    {tally.Average(x=>x.Idle):N1} s idle per fighter    ·    {tally.Sum(x=>x.Total)/seconds:N1} index/s"));
                    if(pool!=1){
                        summary.Add(Note($"{scores.Sum(x=>(long)x.Compared):N0} passive sets checked across {scores.Count:N0} Pals. " +
                            (stockOnly?"Sources checked per Pal.":"Projections may require new donors or implants.")));
                        foreach(var warning in ImplantWarnings(team,direct&&pool==2))summary.Add(Note(warning,Gold));
                    }
                    summary.Add(Note(enemy.Tower?"Panthalus cannot deploy in towers.":"Base deployment limit · one Astralym and one Panthalus."));
                    summary.Add(Note(StockNote()));
                    summary.Add(Buttons(Small(teamView?"All rankings":"View lineup",()=>{teamView=!teamView;page=0;Show();}),
                        Small("Plan this team",()=>{
                            var goals=TeamTargets(team,pool,top).Select(t=>t with{DirectOnly=direct&&pool==2,ProjectedTrust=pool!=1?projectedTrust:0,Awaken=pool!=1&&awaken}).ToList();
                            if(atlas.Goods.TryGetValue("PalSummon_"+enemy.Slab,out var slab))goals.Add(ItemTask(slab,1));
                            goals.Add(new("Task","",1,$"Clear {enemy.Name}  ·  {type}"));
                            NewMission(enemy.Name+(changed?" • shift":""),goals);
                        },true),
                        Small("Copy lineup",()=>Clipboard.SetText("Pal\tLocation\tPassives\tMoves\n"+string.Join("\n",team.Select(x=>$"{x.Card.Name}\t{x.Row?.Where??"Projected"}\t{string.Join(", ",x.Build)}\t{string.Join(", ",x.Moves.Select(s=>s.Name))}"))))));
                }else summary.Add(Note("No matching combatants with scored moves. Clear the filter or expand the pool.",Gold));
                right.Add(Block(summary));
                right.Add(ExpandArea("How the scores work",Col(
                    Note("Hit index = 0.008 × attack × move power × element × same-type bonus × passive bonus × connection rate × (1 − listed reduction). This is before target defense. Tower reduction defaults to zero. Raid HP and reduction are PalDB reference values. Adjust reduction for your patch."),
                    Note($"The optimizer chooses up to three attacks together, sharing one cast every {cast:0.##} s. Cooldowns and matching elemental bonuses stack additively within each category. Same type ×{same:0.##}. One advantage ×1.5, resistance ×0.5. Opposing advantages cancel. Burst sums one hit per move. The timer simulates the strongest ready hit."),
                    Note("Durability uses HP × defense / 1,000, adjusted for an equal mix of the target’s attack types and matching resistances. Survival ranks durability × sustained damage raised to 0.2. Life steal requires a drain passive where available. Healing and control immunity break ties. Regeneration, status, weapon skills, projectile counts, hitboxes and temporary partner buffs do not add DPS."),
                    Note("Current preserves the actual passives. Projected builds compare four different compatible passives, including traits learned through breeding or surgery. The source filter checks each slot independently. Use Goals to check shared stock and Find path to verify all four together."))));
                var list=teamView?team:filtered;
                right.Add(Heading(teamView?"Planned lineup":$"Candidate builds   ·   {filtered.Count:N0}"));
                Paging(right,list.Count,page,8,i=>{page=i;Show();});
                int index=page*8;
                foreach(var x in list.Skip(index).Take(8)){
                    var p=x.Row?.Pal;
                    var body=Col(PalHead(x.Card,$"{++index}.   {x.Card.Name}",$"{x.Card.Group}    ·    {x.Stats.HP:N0} HP    ·    {x.Stats.Attack:N0} ATK    ·    {x.Stats.Defense:N0} DEF"),
                        Pair("Damage / s    ·    Durability",$"{x.Offense:N1}    /    {x.Bulk:N0}",Mint),
                        Note($"Trust {x.Trust}   ·   "+(pool==1?"Saved passives":$"{x.Compared:N0} sets checked")+
                            (pool!=1&&x.Build.Length<4?"   ·   Open slots":"")),
                        x.Build.Length==0?Note("No passives"):TraitPanel(x.Card.Id,x.Build,p,direct:direct&&pool==2));
                    if(pool!=1&&p!=null&&!direct&&x.Build.Any(n=>!Skills(p).Contains(n)&&!PassiveCatalog.Named[n].SupportsSurgery))
                        body.Add(Note("Requires another Pal or a new hatchling. This individual cannot learn every slot by surgery.",Gold));
                    var fx=BattleEffects.Sum(x.Build);
                    if(pool!=1&&preset==3&&fx.Drain<=0)body.Add(Note("Life steal unavailable with the selected sources. Showing the best alternative.",Gold));
                    if(pool!=1&&preset==1&&fx.Power==0)body.Add(Note("No matching element boost with these sources. Showing the best alternative.",Gold));
                    body.Add(Note($"ATK {fx.Attack:+0;-0;0}%    DEF {fx.Defense:+0;-0;0}%    HP {fx.Health:+0;-0;0}%    Cooldown cut {fx.Haste}%"+
                        (fx.Drain>0?$"    Drain {fx.Drain}%":"")+(fx.Regen>0?$"    Regen +{fx.Regen}%":""),Blue));
                    if(x.Card.Id=="WorldTreeDragon")body.Add(Note("Base form. Mounted Anagenesis is excluded. Keep Homeostasis on the quest Pal.",Blue));
                    if(x.Card.Id=="KingWhale")body.Add(Note("One deployment per base. Resonant Guardian’s damage multiplier is included.",Blue));
                    if(x.Build.Contains("Mercy Hit"))body.Add(Note("Mercy Hit prevents a finishing blow.",Gold));
                    if(p!=null)body.Add(Note($"{x.Row.Name}   ·   Lv {p.Level}    ·    {x.Row.Where}"));
                    if(x.Moves.Length<3&&!fruit)body.Add(Note("Only "+x.Moves.Length+" scored moves available. Enable teachable fruits to fill open slots.",Gold));
                    foreach(var m in x.Moves)body.Add(Note($"{m.Name}{(m.Fruit?"  + fruit":"")}   ·   {m.Type}   ·   {m.Damage:N1} / cast   ·   {m.Time:0.#} s",Ink));
                    var build=CombatTarget(x,pool,top) with{DirectOnly=direct&&pool==2,ProjectedTrust=pool!=1?projectedTrust:0,Awaken=pool!=1&&awaken};
                    body.Add(Buttons(TargetButton(build),Small("Palpedia",()=>Open(x.Card)),WikiButton(x.Card),p==null?null:Small("Find Pal",()=>FindOwned(p)),
                        Small("Upgrades",()=>GoUpgrade(p,x.Build,x.Card.Id,trust:pool==1?10:projectedTrust)),Small("Add to goal",()=>AppendTask(build))));
                    right.Add(Block(body));
                }
                Paging(right,list.Count,page,8,i=>{page=i;Show();});
            }catch(OperationCanceledException) when(token.IsCancellationRequested){}
            catch(ArgumentException e) when(e is not ArgumentNullException){right.Children.Clear();right.Add(Note(e.Message,Gold));}
            catch(Exception e) when(!Entry.testing){
                if(!token.IsCancellationRequested){right.Children.Clear();right.Add(Note("Combat comparison stopped. "+e.Message,Gold));Entry.Log(e.ToString());}
            }finally{if(pendingBattle==request)pendingBattle=null;}
        }
        paint[BattleTab]=()=>{lastKey="";Show();};return WorkPanel(left,scroll,298);
    }

}

