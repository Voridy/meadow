using PalCalc.Model;
using PalCalc.Solver.PalReference;
using PalCalc.Solver.PalReference.Properties;

namespace PalCalc.Solver;

// Store a postorder graph. An owned node is an index into the exact ordered
// roster in the key. Loading never resurrects stale Palbox objects from disk.
internal static class RouteCodec
{
    const int MaxNodes=100_000;
    internal const int MaxRaw=32*1024*1024;
    internal static byte[] Encode(BreedingSolverRequest request,BreedingSolverResult result)
    {
        if(result.IsCanceled || result.Results.Count>MaxNodes)throw new InvalidDataException();
        var roster=request.Settings.OwnedPals;
        var slots=new Dictionary<PalInstance,int>(ReferenceEqualityComparer.Instance);
        for(int i=0;i<roster.Count;i++)slots.TryAdd(roster[i],i);
        var nodes=new Dictionary<IPalReference,int>(ReferenceEqualityComparer.Instance);
        using var memory=new MemoryStream();
        using var w=new BinaryWriter(memory);
        w.Write(0);
        void WriteIv(IV_Value x){w.Write(x.IsRelevant);w.Write(x.Min);w.Write(x.Max);}
        void WriteSkills(IReadOnlyList<ActiveSkill> v)
        {
            w.Write(v.Count);foreach(var a in v)w.Write(a.InternalName);
        }
        int Emit(IPalReference p,int depth)
        {
            if(nodes.TryGetValue(p,out int existing))return existing;
            if(depth>256||nodes.Count>=MaxNodes||memory.Length>=MaxRaw)throw new InvalidDataException();
            int a=0,b=0;
            switch(p)
            {
                case OwnedPalReference owned: a=slots[owned.UnderlyingInstance];break;
                case CompositeOwnedPalReference c:a=Emit(c.Male,depth+1);b=Emit(c.Female,depth+1);break;
                case BredPalReference bred:a=Emit(bred.Parent1,depth+1);b=Emit(bred.Parent2,depth+1);break;
                case SurgeryTablePalReference surgery:a=Emit(surgery.Input,depth+1);break;
            }
            w.Write(p.Pal.InternalName);w.Write((int)p.Gender);
            w.Write(p.EffectivePassives.Count);
            foreach(var passive in p.EffectivePassives)w.Write(passive.InternalName);
            WriteIv(p.IVs.HP);WriteIv(p.IVs.Attack);WriteIv(p.IVs.Defense);
            w.Write(p.AttackProfile.EntryTargetMasks);w.Write(p.AttackProfile.HasNoopAttack);
            w.Write(p.LevelRequirements!=null);
            if(p.LevelRequirements is {} levels){w.Write(levels.InitialLevel);w.Write(levels.FinalLevel);}
            switch(p)
            {
                case OwnedPalReference: w.Write((byte)1);w.Write(a);break;
                case WildPalReference: w.Write((byte)2);break;
                case CompositeOwnedPalReference: w.Write((byte)3);w.Write(a);w.Write(b);break;
                case SurgeryTablePalReference s:
                    w.Write((byte)4);w.Write(a);w.Write(s.Operations.Count);
                    foreach(var op in s.Operations)
                    {
                        switch(op)
                        {
                            case AddPassiveSurgeryOperation add:w.Write(false);w.Write(add.AddedPassive.InternalName);break;
                            case ReplacePassiveSurgeryOperation r:w.Write(true);w.Write(r.RemovedPassive.InternalName);w.Write(r.AddedPassive.InternalName);break;
                            default:throw new InvalidDataException();
                        }
                    }
                    break;
                case BredPalReference bred:
                    w.Write((byte)5);w.Write(a);w.Write(b);
                    w.Write(bred.AvgRequiredBreedings);w.Write((int)bred.Outcome.Method);
                    w.Write(bred.PassivesProbability);w.Write(bred.IVsProbability);w.Write(bred.SelfSpecialCakes);
                    w.Write(bred.MaterializedAttackInheritance!=null);
                    if(bred.MaterializedAttackInheritance is {} m)
                    {
                        w.Write((int)m.Mode);
                        WriteSkills(m.Parent1Loadout);WriteSkills(m.Parent2Loadout);
                        WriteSkills(m.InheritedAttacks);WriteSkills(m.ChildLearnedAttacks);w.Write(m.AttackProbability);
                    }
                    break;
                default:throw new InvalidDataException();
            }
            w.Write(p.BreedingEffort.Ticks);w.Write(p.NumTotalEggs);w.Write(p.ExpectedSpecialCakes);
            w.Write(p.NumTotalBreedingSteps);w.Write(p.TotalCost);w.Write(p.TotalRequiredLevels);
            int id=nodes.Count;nodes.Add(p,id);return id;
        }
        foreach(var root in result.Results)Emit(root,0);
        w.Write(result.Results.Count);
        foreach(var root in result.Results)w.Write(nodes[root]);
        memory.Position=0;w.Write(nodes.Count);
        if(memory.Length>MaxRaw)throw new InvalidDataException();
        return memory.ToArray();
    }

    internal static BreedingSolverResult Decode(BreedingSolverRequest request,byte[] bytes)
    {
        using var stream=new MemoryStream(bytes,false);
        using var r=new BinaryReader(stream);
        var s=request.Settings;var db=s.DB;
        int Count(int max)
        {
            int n=r.ReadInt32();
            return n>=0&&n<=max?n:throw new InvalidDataException();
        }
        int count=Count(MaxNodes);
        var nodes=new List<IPalReference>(count);
        IPalReference ReadNode()=>nodes[Count(nodes.Count-1)];
        IV_Value ReadIv()=>new(r.ReadBoolean(),r.ReadInt32(),r.ReadInt32());
        List<ActiveSkill> ReadSkills()=>Enumerable.Range(0,Count(64)).Select(i=>r.ReadString().InternalToActive(db)).ToList();
        PassiveSkill ReadPassive()=>r.ReadString().InternalToStandardPassive(db);
        IPalReference Surgery()
        {
            var input=ReadNode();
            var operations=new List<ISurgeryOperation>();
            int n=Count(16);
            for(int j=0;j<n;j++)operations.Add(r.ReadBoolean() ?
                new ReplacePassiveSurgeryOperation(ReadPassive(),ReadPassive()) : new AddPassiveSurgeryOperation(ReadPassive()));
            return new SurgeryTablePalReference(input,operations);
        }
        for(int i=0;i<count;i++)
        {
            var pal=r.ReadString().InternalToPal(db);
            var gender=(PalGender)r.ReadInt32();
            var passives=Enumerable.Range(0,Count(16)).Select(_=>ReadPassive()).ToList();
            var ivs=new IV_Set(ReadIv(),ReadIv(),ReadIv());
            var profile=new AttackProfile(r.ReadUInt64(),r.ReadBoolean());
            var levels=r.ReadBoolean()?new LevelRequirements(r.ReadInt32(),r.ReadInt32()):null;
            IPalReference Bred()
            {
                var a=ReadNode();var b=ReadNode();
                int avg=r.ReadInt32();
                var outcome=new BreedingOutcome((BreedingMethod)r.ReadInt32(),r.ReadSingle());
                float probability=r.ReadSingle();int cakes=r.ReadInt32();
                var attacks=r.ReadBoolean()?new MaterializedAttackInheritance((AttackInheritanceMode)r.ReadInt32(),
                    ReadSkills(),ReadSkills(),ReadSkills(),ReadSkills(),r.ReadSingle()):null;
                return new BredPalReference(s.GameSettings,pal,gender,a,b,avg,passives,outcome,ivs,probability,profile,attacks,cakes);
            }
            IPalReference p=r.ReadByte() switch
            {
                1=>new OwnedPalReference(s.OwnedPals[Count(s.OwnedPals.Count-1)],passives,ivs,profile,levels),
                2=>new WildPalReference(pal,passives.Where(t=>t is not RandomPassiveSkill),passives.Count(t=>t is RandomPassiveSkill),db.BreedingMechanics,profile,levels),
                3=>new CompositeOwnedPalReference((OwnedPalReference)ReadNode(),(OwnedPalReference)ReadNode()),
                4=>Surgery(),
                5=>Bred(),
                _=>throw new InvalidDataException()
            };
            if(p.Gender!=gender)p=p.WithGuaranteedGender(db,gender,s.UseGenderReversers);
            if(p.Pal!=pal || p.Gender!=gender || p.BreedingEffort.Ticks!=r.ReadInt64() ||
                p.NumTotalEggs!=r.ReadInt32() || p.ExpectedSpecialCakes!=r.ReadInt32() ||
                p.NumTotalBreedingSteps!=r.ReadInt32() || p.TotalCost!=r.ReadInt32() || p.TotalRequiredLevels!=r.ReadInt32() ||
                p.NumTotalBreedingSteps>s.MaxBreedingSteps || !p.EffectivePassives.Select(t=>t.InternalName).SequenceEqual(passives.Select(t=>t.InternalName)))
                throw new InvalidDataException("Incompatible route.");
            nodes.Add(p);
        }
        var roots=Enumerable.Range(0,Count(MaxNodes)).Select(_=>ReadNode()).ToList();
        if(stream.Position!=stream.Length || roots.Any(p=>p.Pal!=request.CapturedTarget.Pal))throw new InvalidDataException();
        return new(roots,false);
    }
}
