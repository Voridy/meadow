// Offline assertion adapter for the included Meadow, solver and model suites.
// Tests run serially. The regular SDK build uses the upstream test projects.
using System.Reflection;
using System.Collections;
#if !MEADOW_UI_TESTS
using Meadow;
#endif
using PalCalc.Solver.Processing;
using PalCalc.Solver;

class TestClassAttribute:Attribute {}
class TestMethodAttribute:Attribute {}

public class TestContext { public void WriteLine(string s,params object[] args)=>Console.WriteLine(s,args); }
class AssemblyInitializeAttribute:Attribute {}
class DataTestMethodAttribute:TestMethodAttribute {}
class TimeoutAttribute(int ms):Attribute {public int Milliseconds=>ms;}
[AttributeUsage(AttributeTargets.Method, AllowMultiple=true)] class DataRowAttribute(params object[] values):Attribute{ public object[] Values=>values; }
class STATestMethodAttribute:TestMethodAttribute {}
class DoNotParallelizeAttribute:Attribute {}
static class StringAssert {
 public static void StartsWith(string value,string prefix,string msg=null)=>Assert.IsTrue(value.StartsWith(prefix),msg);
 public static void Contains(string value,string part,string msg=null)=>Assert.IsTrue(value.Contains(part),msg);}
static class Assert {
 public static void AreNotSame(object a,object b,string msg=null)=>IsFalse(ReferenceEquals(a,b),msg);
 public static void HasCount(int count,IEnumerable items,string msg=null)=>AreEqual(count,items.Cast<object>().Count(),msg);
 public static void IsGreaterThanOrEqualTo(double min,double value,string msg=null)=>IsTrue(value>=min,msg);
 public static void IsGreaterThan(double min,double value,string msg=null)=>IsTrue(value>min,msg);
 public static void DoesNotContain(string part,string value,string msg=null)=>IsFalse(value.Contains(part),msg);
 public static T Throws<T>(Action a)where T:Exception=>ThrowsException<T>(a);
 public static void IsEmpty(IEnumerable value,string msg=null)=>IsFalse(value.Cast<object>().Any(),msg);
 public static void IsInstanceOfType<T>(object value,string msg=null)=>IsTrue(value is T,msg);
 public static void IsNotInstanceOfType<T>(object value,string msg=null)=>IsFalse(value is T,msg);
 public static void AreEqual(double expected,double actual,double delta,string message=null)=>IsTrue(expected.Equals(actual)||Math.Abs(expected-actual)<=delta,message??$"Expected {expected} got {actual} delta {delta}");

 public static void Fail(string msg=null)=>throw new InvalidOperationException(msg??"Assertion failed");
 public static void IsTrue(bool value,string msg=null){if(!value)Fail(msg);}
 public static void IsFalse(bool value,string msg=null)=>IsTrue(!value,msg);
 public static void IsNull(object v,string msg=null)=>IsTrue(v==null,msg);
 public static void IsNotNull(object v,string msg=null)=>IsTrue(v!=null,msg);
 public static void AreEqual<T>(T a,T b,string msg=null)=>IsTrue(EqualityComparer<T>.Default.Equals(a,b),msg??$"Expected {a}, got {b}");
 public static void AreNotEqual<T>(T a,T b,string msg=null)=>IsTrue(!EqualityComparer<T>.Default.Equals(a,b),msg);
 public static void AreSame(object a,object b,string msg=null)=>IsTrue(ReferenceEquals(a,b),msg);
 public static T ThrowsException<T>(Action action) where T:Exception{try{action();}catch(T e){return e;}throw new Exception($"Expected {typeof(T).Name}");}
 public static async Task<T> ThrowsExceptionAsync<T>(Func<Task> action) where T:Exception{try{await action();}catch(T e){return e;}throw new Exception($"Expected {typeof(T).Name}");}
}
static class CollectionAssert {
 public static void AreEqual(IEnumerable a,IEnumerable b,string msg=null)=>Assert.IsTrue(a.Cast<object>().SequenceEqual(b.Cast<object>()),msg);
 public static void Contains(IEnumerable a,object b,string msg=null)=>Assert.IsTrue(a.Cast<object>().Contains(b),msg);
 public static void DoesNotContain(IEnumerable a,object b,string msg=null)=>Assert.IsFalse(a.Cast<object>().Contains(b),msg);

 public static void AreEquivalent(IEnumerable a,IEnumerable b,string message=null){
    var items=b.Cast<object>().ToList();
    foreach(var x in a)Assert.IsTrue(items.Remove(x),"Unmatched result");
    Assert.AreEqual(items.Count,0);
 }
}
#if !MEADOW_UI_TESTS
[TestClass] class MeadowChecks {
 [TestMethod]public void RankTable(){
    int[][] totals={new[]{0,1,3,6,10},new[]{0,1,3,6},new[]{0,1,3,6},new[]{0,1,3,5,8,11,14,18,22,26,30}};
    int[] offsets=[0,4,7,10];
    for(int stat=0;stat<4;stat++)for(int lo=0;lo<=20;lo++)for(int hi=0;hi<=20;hi++){
        var plan=new SoulPlan();
        int[] now=new int[4],end=new int[4];now[stat]=lo;end[stat]=hi;plan.Add(now,end);
        for(int i=0;i<4;i++){
            int val(int n)=>totals[i][Math.Clamp(n-offsets[i],0,totals[i].Length-1)];
            Assert.AreEqual((long)Math.Max(0,val(hi)-val(lo)),plan.Direct[i]);
        }
    }
 }
 [TestMethod]public void EdgeCases(){
    var p=new SoulPlan();
    p.Add([0,0,0,0],[20,20,20,20],9999);p.Solve([0,0,0,0],true);
    Assert.AreEqual(1429857L,p.Additional);
    Assert.ThrowsException<ArgumentOutOfRangeException>(()=>p.Add([-1,0,0,0],[20,20,20,20]));
    Assert.ThrowsException<ArgumentOutOfRangeException>(()=>p.Add([0,0,0,0],[21,20,20,20]));
    Assert.ThrowsException<ArgumentOutOfRangeException>(()=>p.Solve([0,-1,0,0],true));
    p=new();p.Add([0,0,0,0],[20,0,0,0],4);p.Solve([0,0,0,0],false);
    Assert.AreEqual(143L,p.Additional);
    foreach(var raw in new[]{"1.0","1e3","","-1","1,2","999999999999999999999","10,000","00,11",null})Assert.IsFalse(SoulPlan.Number(raw,9999,out _));
    foreach(var raw in new[]{"1234","1,234"," 1,234 "}){Assert.IsTrue(SoulPlan.Number(raw,9999,out int n));Assert.AreEqual(1234,n);}
 }
 [TestMethod]public void OriginalFormulaAndConversionReplay(){
    Random random=new(20261223);
    long Value(long[] a)=>a[0]+a[1]*2+a[2]*4+a[3]*8;
    for(int i=0;i<50000;i++){
        var p=new SoulPlan();int[] owned=[random.Next(280),random.Next(100),random.Next(40),random.Next(117)];
        if(i%2==0){
            int statCount=random.Next(5),count=random.Next(1,9);
            p.Add([0,0,0,0],Enumerable.Range(0,4).Select(x=>x<statCount?20:0).ToArray(),count);
            int n=statCount*count;
            double m=Math.Ceiling(Math.Max(0,10*n-owned[0])/2.0);
            double l=Math.Ceiling(Math.Max(0,6*n+m-owned[1])/2.0);
            double g=Math.Ceiling(Math.Max(0,6*n+l-owned[2])/2.0);
            p.Solve(owned,false);
            Assert.AreEqual((long)Math.Max(0,30*n+g-owned[3]),p.Additional);
            Assert.IsTrue(p.Crush.SequenceEqual(new long[]{0,(long)m,(long)l,(long)g}));
        }else{
            int[] R()=>Enumerable.Range(0,4).Select(_=>random.Next(21)).ToArray();
            for(int n=0;n<7;n++)p.Add(R(),R());
        }
        foreach(bool combine in new[]{true,false}){
            p.Solve(owned,combine);
            var inventory=owned.Select(v=>(long)v).ToArray();
            long gap=Value(p.Direct)-Value(inventory);
            if(combine)Assert.AreEqual((long)Math.Max(0,Math.Ceiling(gap/8.0)),p.Additional);
            else Assert.IsTrue(!p.Combine.Any(n=>n!=0));
            inventory[3]+=p.Additional;
            for(int j=0;j<3;j++){
                inventory[j]-=2*p.Combine[j];
                Assert.IsTrue(inventory[j]>=0);
                inventory[j+1]+=p.Combine[j];
                Assert.IsFalse(p.Combine[j]>0&&p.Crush[j+1]>0);
            }
            for(int j=3;j>0;j--){
                inventory[j]-=p.Crush[j];
                Assert.IsTrue(inventory[j]>=0);
                inventory[j-1]+=2*p.Crush[j];
            }
            for(int j=0;j<4;j++){
                Assert.AreEqual(inventory[j]-p.Direct[j],p.Left[j]);
                Assert.IsTrue(p.Left[j]>=0);
            }
        }
    }
 }
 [TestMethod]public void WorkAndHandbooks(){
    var db=PalCalc.Model.PalDB.LoadEmbedded();
    PalCalc.Model.PalInstance Owned(string name,int stars)=>new(){Pal=db.PalsById.Values.First(p=>p.Name==name),Rank=stars+1};
    var chillet=Owned("Chillet",4);
    chillet.WorkBonuses=new(){{PalCalc.Model.WorkType.Cooling,5}};
    Assert.AreEqual(10,WorkLevels.Read(chillet,true)[9]);Assert.AreEqual(7,WorkLevels.Read(chillet,false)[9]);
    var pal=Owned("Wistella",4);
    pal.WorkBonuses=new(){{PalCalc.Model.WorkType.MedicineProduction,2}};
    var work=WorkLevels.Read(pal,true);
    Assert.AreEqual(8,work[4]);Assert.AreEqual(10,work[8]);Assert.AreEqual(3,work[10]);
    var sheep=Owned("Caprity",2);Assert.AreEqual(3,WorkLevels.Read(sheep,true)[11]);
    foreach(var species in db.PalsById.Values)for(int rank=1;rank<=5;rank++){
        var instance=new PalCalc.Model.PalInstance{Pal=species,Rank=rank};
        Assert.IsTrue(WorkLevels.Read(instance,true).All(v=>v>=0&&v<=10));
    }
 }
 [TestMethod]public void OptimizedRowsMatchScalar(){
    var rand=new Random(421);
    for(int test=0;test<20;test++){
        int n=503+test;int k=17;uint[] r=new uint[k*k];
        for(int i=0;i<r.Length;i++)r[i]=(uint)(rand.Next(5)<<16|rand.Next(5));
        var limits=new PairLimits(k,8,3,2,4,test%2==0);
        ParentFact Row()=>new(rand.Next(k),rand.Next(5),rand.Next(3),rand.Next(3),rand.Next(1,5));
        var left=Enumerable.Range(0,16).SelectMany(_=>Enumerable.Repeat(Row(),17)).ToArray();
        var right=Enumerable.Range(0,n).Select(_=>Row()).ToArray();
        var rows=RepeatRows.Create(left,right,limits,r,new());
        Parallel.ForEach(left,new ParallelOptions{MaxDegreeOfParallelism=4},a=>{
            var mask=rows.Row(a);
            for(int i=0;i<n;i++)Assert.AreEqual(limits.Accept(a,right[i],r),((mask[i>>6]>>(i&63))&1)!=0);
        });
    }
 }
}

#endif

class Checks {
 // Dispatch serially on the entry thread so WPF tests keep their STA even
 // when the previous test completed asynchronously.
 [STAThread] static int Main(){
    var types=Assembly.GetExecutingAssembly().GetTypes().Where(t=>t.IsDefined(typeof(TestClassAttribute))).ToArray();
    foreach(var type in types)
    foreach(var init in type.GetMethods(BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly).Where(m=>m.IsDefined(typeof(AssemblyInitializeAttribute))))
      if(init.Invoke(null,[new TestContext()]) is Task t)t.GetAwaiter().GetResult();
    int pass=0,fail=0;
    foreach(var type in types)
    foreach(var test in type.GetMethods().Where(m=>m.IsDefined(typeof(TestMethodAttribute))))
    foreach(var args in test.GetCustomAttributes<DataRowAttribute>().Select(d=>d.Values).DefaultIfEmpty(Array.Empty<object>())){
       string name=type.Name+"."+test.Name+" "+string.Join(" ",args??[null]);
       try{
          var x=Activator.CreateInstance(type);
          type.GetProperty("TestContext")?.SetValue(x,new TestContext());
          var timer=System.Diagnostics.Stopwatch.StartNew();
          var r=test.Invoke(x,args??[null]);
          if(r is Task t)t.GetAwaiter().GetResult();
          timer.Stop();
          if(test.GetCustomAttribute<TimeoutAttribute>() is {} limit&&timer.ElapsedMilliseconds>limit.Milliseconds)Assert.Fail("Timeout");
          Console.WriteLine("PASS "+name);pass++;
       }catch(Exception ex){Console.WriteLine("FAIL "+name+" "+ex.GetBaseException());fail++;}
    }
    Console.WriteLine($"{pass} passed, {fail} failed");return fail==0?0:1;
 }
}