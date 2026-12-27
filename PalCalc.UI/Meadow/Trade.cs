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

    sealed record Sale(long Bundles,long Cost,long Short,long Surplus);
    static Sale Quote(Listing row,int desired,long wallet,double discount){
        long lots=((long)desired+row.Qty-1)/row.Qty;
        long amount=lots*(long)Math.Ceiling(row.Price*(1-discount/100));
        return new(lots,amount,Math.Max(0,amount-wallet),lots*row.Qty-desired);
    }
    string shopFocus="";
    void PriceCheck(string name){shopFocus=name;paint.Remove(EconomyTab);SelectPage(EconomyTab);}
    FrameworkElement EconomyPage(){
        var left=TitleBar("Economy","Shop offers, currencies and net returns.");
        var right=Col();var scroll=Scroll(right);
        string[] currencies=Modes("All currencies",Book8.Trades.Select(x=>x.Currency).Distinct());
        string[] sellers=Modes("All merchants",Book8.Trades.Select(x=>x.Shop).Distinct().Order());
        int money=0,seller=0,page=0,mode=0;
        string query=Fold(shopFocus),initial=shopFocus;shopFocus="";
        bool affordable=false;
        var qty=Edit("1",8,"Units to purchase before inventory");
        var discount=Edit("0",5,"Gold discount in percent");
        var wallet=Edit("",12,"Optional wallet balance for the selected currency");
        var daily=Edit("",9,"Measured currency per hour");
        var sale=Edit("",9,"Enter the price received for one unit");
        var cost=Edit("",9,"Unit cost of ingredients or consumables");
        var pace=Edit("100",9,"Units produced or collected per hour");
        var overhead=Edit("0",10,"Additional gold cost per hour");
        var goldShare=Edit("10",5,"Estimated sale price as % of base value");
        FieldCard product=null;ComboBox pick=null,viewPicker=null;StackPanel shops=null,farm=null;
        var search=Field("Item, Pal, merchant, currency",q=>{query=Fold(q);Refresh();},out var box);
        product=Product(initial)??Product("Wheat")??atlas.Items.First();
        void Restore(){
            sale.Text=SavedOpt("quote|"+product.Id,"");cost.Clear();
            var line=desk.Lines.FirstOrDefault(r=>r.Item==product.Id);
            pace.Text=line?.Made>0?Fmt(line.Made):"100";
        }
        Restore();
        pick=DropList(atlas.Items.Select(i=>i.Name).Order().ToArray(),product.Name,v=>{product=Product(v);Restore();Refresh();});
        shops=Col(box.Sp(0,4,0,10),Form("Currency",Pick(currencies,0,i=>{money=i;wallet.Clear();daily.Clear();Refresh();})),
            Form("Seller",Pick(sellers,0,i=>{seller=i;Refresh();})),
            Cells(Form("Buy qty",qty),Form("Gold −%",discount)),
            Form("Balance override",wallet),Form("Earned per hour",daily),
            Note("Select one currency to override its scanned balance or use a measured earning rate."),
            Tick("Affordable only",false,b=>{affordable=b;Refresh();}));
        farm=Col(Form("Product",pick),Cells(Form("Sell each",sale),Form("Value %",goldShare)),
            Cells(Form("Units / h",pace),Form("Input / unit",cost)),Form("Fixed costs / h",overhead),
            Note("Blank inputs use the selected recipe and cost of raw materials. Saved vendor payouts override the value estimate. Hourly volume starts at the planned production rate."));
        viewPicker=Pick(new[]{"Merchant comparison","Farm profitability","Bounty payouts","Merchant locations"},0,i=>{mode=i;Refresh();});
        left.Add(Form("View",viewPicker));
        left.Add(shops);left.Add(farm);
        left.Add(Small("Recalculate",Refresh,true));
        left.Add(Heading("Farming routes"));
        left.Add(Buttons(Small("Mimog",()=>UseSource("Mimog")),Small("Bounties",()=>UseSource("Bounty Targets")),Small("Production",()=>SelectPage(ProductionTab))));
        if(initial!="")search.Text=initial;
        void Refresh(){page=0;Show();}
        void Show(){
            right.Children.Clear();scroll.ScrollToTop();
            shops.Visibility=mode==0?Visibility.Visible:Visibility.Collapsed;
            farm.Visibility=mode==1?Visibility.Visible:Visibility.Collapsed;
            long BalanceOf(string name)=>Product(name) is {} x?available.GetValueOrDefault(x.Id):0;
            try{
                if(mode==0){
                    var q=Integer(qty.Text,1,99999999,"Quantity");var off=Num(discount.Text,0,100,"Discount");
                    var rate=money!=0&&daily.Text!=""?Num(daily.Text,.01,999999999,"Hourly earnings"):0;
                    var balances=currencies.Skip(1).ToDictionary(x=>x,x=>BalanceOf(x));
                    if(money>0&&wallet.Text!="")balances[currencies[money]]=(long)Num(wallet.Text,0,999999999999,"Wallet balance");
                    var funds=Col(T("Currency balances",17,Ink,true));
                    foreach(var kv in balances)funds.Add(Pair(kv.Key+(wallet.Text!=""&&money>0&&currencies[money]==kv.Key?" *":""),kv.Value.ToString("N0"),Mint));
                    funds.Add(Note("Scanned storage only. A star marks a manual balance. Pal prices are reference quotes and vary by level. Caravan stock rotates."));
                    right.Add(Block(funds));
                    var quotes=Book8.Trades.Where(x=>(money==0||x.Currency==currencies[money])&&(seller==0||x.Shop==sellers[seller])
                        &&(query==""||Fold(x.Name+x.Shop+x.Currency).Contains(query)))
                        .Select(x=>(x,bill:Quote(x,q,balances[x.Currency],x.Currency=="Gold Coin"?off:0))).Where(z=>!affordable||z.bill.Short==0)
                        .OrderByDescending(z=>Fold(z.x.Name)==query).ThenBy(z=>z.x.Name).ThenBy(z=>z.x.Currency).ThenBy(z=>z.bill.Cost).ToList();
                    right.Add(Heading($"{quotes.Count} offers    ·    {q:N0} {(q==1?"unit":"units")} each"));
                    Paging(right,quotes.Count,page,8,i=>{page=i;Show();});
                    foreach(var (row,bill) in quotes.Skip(page*8).Take(8)){
                        var item=row.Pal?atlas.Pals.FirstOrDefault(c=>c.Name==row.Name):Product(row.Name);
                        var coin=Product(row.Currency);
                        var card=Col(T(row.Name,17,Ink,true,true),
                            Note($"{row.Shop}    ·    {row.Qty:N0} for {row.Price:N0} {row.Currency}"),
                            Pair($"{bill.Bundles:N0} {(bill.Bundles==1?"purchase":"purchases")}",$"{bill.Cost:N0} {row.Currency}",Mint));
                        card.Add(Note((bill.Short==0?"Covered":$"Need {bill.Short:N0} more"+(rate>0?"   ·   "+BriefHours(bill.Short/rate):""))+
                            (bill.Surplus>0?$"   ·   {bill.Surplus:N0} extra units":""),bill.Short==0?Mint:Gold));
                        if(item!=null)card.Add(Buttons(Small("Details",()=>Open(item)),WikiButton(item),
                            row.Pal?null:Small("Compare farm",()=>{viewPicker.SelectedIndex=1;product=item;pick.SelectedItem=item.Name;Restore();Refresh();}),
                            !row.Pal&&atlas.Methods.ContainsKey(item.Id)?Small("Craft",()=>SetOrder(item.Id)):null));
                        if(coin!=null&&bill.Cost>0&&bill.Cost<=999999999)card.Add(Small("Plan purchase",()=>NewMission("Buy "+row.Name,
                            [ItemTask(coin,(int)bill.Cost),new("Task","",1,$"Buy {bill.Bundles:N0} × {row.Name} at {row.Shop}")])));
                        right.Add(Block(card));
                    }
                }else if(mode==1){
                    var scale=Num(goldShare.Text,0,500,"Value %")/100;var units=Num(pace.Text,.01,999999999,"Hourly production");
                    double SaleValue(FieldCard x)=>double.TryParse(SavedOpt("quote|"+x.Id,""),NumberStyles.Float,CultureInfo.InvariantCulture,out double y)?y:Math.Floor(Stat(x,"Base value")*scale);
                    var batch=OrderSheet.Plan(atlas,product.Id,(long)Math.Ceiling(units),new(),prefsBook.Recipes,false);
                    var automatic=0d;int unknown=0;double? buyInputs=0;
                    if(batch.Steps.First().Method!=null)foreach(var part in batch.Missing){
                        var good=atlas.Goods[part.Key];
                        if(!good.Facts.ContainsKey("Base value")&&SavedOpt("quote|"+part.Key,"")=="")unknown++;
                        automatic+=part.Value*SaleValue(good)/batch.Steps[0].Made;
                        var offer=Book8.Trades.Where(o=>!o.Pal&&o.Currency=="Gold Coin"&&o.Name==good.Name)
                            .Select(o=>(double?)Math.Ceiling(part.Value/(double)o.Qty)*o.Price).Min();
                        buyInputs+=offer/batch.Steps[0].Made;
                    }
                    double per=cost.Text==""?automatic:Num(cost.Text,0,999999999,"Unit cost"),fixedCost=Num(overhead.Text,0,999999999,"Overhead");
                    var value=sale.Text==""?Math.Floor(Stat(product,"Base value")*scale):Num(sale.Text,0,999999999,"Sale price");
                    var net=(value-per)*units-fixedCost;
                    var sellers8=Book8.Trades.Where(x=>!x.Pal&&x.Name==product.Name&&x.Currency=="Gold Coin").OrderBy(x=>(double)x.Price/x.Qty).ToArray();
                    right.Add(Buttons(Small("Remember payout",()=>{SaveOpt("quote|"+product.Id,value.ToString("R",CultureInfo.InvariantCulture));Restore();Refresh();}),
                        Small("Forget payout",()=>{SaveOpt("quote|"+product.Id,"");Restore();Refresh();})));
                    right.Add(Note((sale.Text==""?"Estimated price":SavedOpt("quote|"+product.Id,"")==sale.Text?"Saved price":"Entered price")+"   /   "+(cost.Text!=""?"Manual cost":batch.Steps.First().Method==null?"Raw item, zero input cost assumed":$"Raw inputs valued at {automatic:N2} gold per output")+
                        (batch.Steps.First().Method!=null&&buyInputs!=null?$"   ·   {buyInputs:N2} each if buying input bundles":"")));
                    if(unknown>0&&cost.Text=="")right.Add(Note($"{unknown} unpriced inputs count as zero. The margin is an upper estimate. Set a manual unit cost.",Gold));
                    right.Add(Banner($"{net:N1} gold / h   ·   {product.Name}",$"Sell for {value:N2} each   ·   {units:N1} units/h   ·   Break-even price {per+fixedCost/units:N2}.",net<0?Gold:Mint));
                    if(sellers8.FirstOrDefault() is {} buy){
                        var unit=(double)buy.Price/buy.Qty;
                        right.Add(Block(Col(T("Farm or buy",18,Ink,true),Note($"Cheapest listed gold offer   ·   {buy.Shop}   ·   {unit:N2} each"),
                            Pair("Avoided spend / h",((unit-per)*units-fixedCost).ToString("N1"),Mint))));
                    }
                    right.Add(Buttons(Small("Compare offers",()=>PriceCheck(product.Name)),Small("Item details",()=>Open(product)),WikiButton(product),
                        Small("Add 1 hour to goal",()=>AppendTask(ItemTask(product,(int)Math.Ceiling(units))),true)));
                    right.Add(Heading("Production flows   ·   surplus value / h"));
                    if(desk.Lines.Count==0)right.Add(Note("Add make and use rates in Production to compare your farms."));
                    foreach(var line in desk.Lines.GroupBy(x=>x.Item).Select(g=>(key:g.Key,net:g.Sum(x=>x.Made-x.Spent))).Where(x=>atlas.Goods.ContainsKey(x.key))
                        .Select(x=>(it:atlas.Goods[x.key],x.net,v:x.net*SaleValue(atlas.Goods[x.key]))).OrderByDescending(x=>x.v).Take(40))
                        right.Add(Pair(line.it.Name+$"  × {line.net:N1}",$"{line.v:N1}",line.v>=0?Mint:Gold));
                    right.Add(Note("This comparison values each net flow independently before overhead. Some goods cannot be sold."));
                }else{
                    bool bounty=mode==2;
                    var spots=atlas.Points.Where(p=>bounty?p.Kind=="Bounty Targets":p.Kind=="Merchant"||p.Kind=="Pal Merchant")
                        .OrderByDescending(p=>p.Tokens).ThenBy(p=>p.Level).ThenBy(p=>p.Name).ToArray();
                    var unit=Book8.Trades.First(x=>x.Currency=="Successful Bounty Token"&&x.Name=="Gold Coin");
                    right.Add(Banner(bounty?$"{spots.Sum(x=>x.Tokens):N0} tokens   ·   {spots.Length} targets":$"{spots.Length} merchant markers",
                        bounty?$"One clear of each listed target. Gold alternative at the bounty exchange is {unit.Qty:N0} per {unit.Price} token.":"These are map pins. A pin may host changing stock."));
                    Paging(right,spots.Length,page,10,i=>{page=i;Show();});
                    foreach(var p in spots.Skip(page*10).Take(10))right.Add(PagerBar(p.Name,p.Coords+(bounty?$"    ·    Lv {p.Level}   ·   {p.Tokens} tokens   ·   {p.Tokens*unit.Qty/unit.Price:N0} gold equivalent":""),
                        Buttons(Small("Map",()=>Locate(p)),Small("Add stop",()=>AppendTask(VisitTask(p))))));
                }
            }catch(ArgumentException ex){right.Add(Note(ex.Message,Gold));}
        }
        paint[EconomyTab]=Show;return WorkPanel(left,scroll,291);
    }

}

