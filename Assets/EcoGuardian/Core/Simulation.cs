using System;
using System.Collections.Generic;
namespace EcoGuardian.Core
{
    public sealed class Enemy
    {
        public int id,route,segment=1,phase=1,summons; public EnemyKind kind; public V position;
        public float hp,maxHp,progress,slow,slowTime,poison,poisonTime,rootTime,phaseStop,summonClock,shockClock,shockWarning;
        public Tower poisonSource;
        public bool removed; public bool Boss {get{return kind>=EnemyKind.Heavy;}}
        public void Slow(float strength,float duration){if(Boss){strength*=.5f;}slow=Math.Max(slow,strength);slowTime=Math.Max(slowTime,duration);}
        public void Poison(float damage,float duration,Tower source=null){if(damage>=poison||poisonSource==null)poisonSource=source;poison=Math.Max(poison,damage);poisonTime=duration;}
        public void Root(float duration){rootTime=Math.Max(rootTime,Boss?duration*.5f:duration);}
    }
    public sealed class Tower
    {
        public int pad,level=1,spent,shots,kills,energyProduced; public float totalDamage; public TowerKind kind; public TowerBranch branch; public Priority priority; public float clock,locked; public bool jammed;
        public float[] adaptXp=new float[5]; public AdaptationKind adaptation; public int adaptationTier;
        public float AdaptationProgress()
        {
            if(adaptation!=AdaptationKind.None)return adaptXp[(int)adaptation-1];
            float best=0;int maxIdx=kind==TowerKind.Bloom?5:4;int start=kind==TowerKind.Bloom?4:0;
            for(int i=start;i<maxIdx;i++)if(adaptXp[i]>best)best=adaptXp[i];
            return best;
        }
        public float NextAdaptationThreshold()
        {
            if(adaptationTier>=3)return Rules.AdaptationXp[2];
            return Rules.AdaptationXp[Math.Max(0,adaptationTier)];
        }
    }
    public sealed class FireCell {public V position;public float warning=3,life=20,spread=8;public int generation;}
    public sealed class Fx {public V from,to;public int kind;public float life=.3f;}
    public sealed class Simulation
    {
        public readonly Level Level;public readonly SaveData Save;public readonly Difficulty Difficulty;public readonly List<Enemy> Enemies=new List<Enemy>();public readonly List<Tower> Towers=new List<Tower>();
        public readonly List<FireCell> Fires=new List<FireCell>();public readonly List<Fx> Effects=new List<Fx>();public readonly float[] Cooldowns=new float[3];
        public Phase State {get;private set;}=Phase.Prepare;Phase beforePause;
        public bool Endless {get;private set;}public int SessionBestEndless {get;private set;}
        public int Wave {get;private set;} public int Energy {get;private set;} public float Hp {get;private set;} public float MaxHp {get;private set;}
        public float PrepareLeft {get;private set;}=15;public float Elapsed {get;private set;}public float UltimateLeft {get;private set;}
        public int Kills {get;private set;}public int Planted {get;private set;}public int RewardTotal {get;private set;}public string Message {get;private set;}="Chọn Cây Gai để bắt đầu.";
        public int Tutorial {get;private set;}public float TreeFlash {get;private set;}
        public int Remaining {get {int n=0;foreach(var e in Enemies)if(!e.removed)n++;foreach(var q in queues)n+=q.Count;return n;}}
        public bool Repaired {get;private set;}
        readonly List<Queue<EnemyKind>> queues=new List<Queue<EnemyKind>>();float[] spawnTimers;float income,fireClock=20;int nextId;readonly Random rng;bool completed;
        public Simulation(Level level,SaveData save,int seed=42,Difficulty difficulty=Difficulty.Normal,bool endless=false){Level=level;Save=save;Difficulty=difficulty;Endless=endless;save.Sanitize();rng=new Random(seed);MaxHp=save.upgrades[1]?120:100;Hp=MaxHp;Energy=(save.upgrades[2]?180:150)-(difficulty==Difficulty.Hard?20:0);Tutorial=endless||level.index!=1?4:0;SessionBestEndless=save.bestEndlessWave;}
        public void Notify(string message){Message=message;}
        public void TogglePause(){if(State==Phase.Paused){State=beforePause;return;}if(State==Phase.Prepare||State==Phase.Combat){beforePause=State;State=Phase.Paused;}}
        public bool Plant(TowerKind kind,int pad)
        {
            if(State!=Phase.Prepare&&State!=Phase.Combat)return false;
            if(pad<0||pad>=Level.pads.Count||!Rules.TowerUnlocked(kind,Level.index))return Fail("Tháp chưa mở khóa.");
            if(Tutorial==1||Tutorial==2)return Fail("Hướng dẫn: bắt đầu wave rồi nâng cấp Cây Gai.");
            var p=Level.pads[pad];if(p.polluted||p.trap!=(kind==TowerKind.Bomb)||Campaign.OnPath(Level,p.position))return Fail("Ô này không phù hợp với loại tháp.");
            foreach(var t in Towers)if(t.pad==pad)return Fail("Ô đã có tháp.");
            if(IsBurning(p.position))return Fail("Hãy dập lửa trước khi trồng.");
            if(Tutorial==0&&kind!=TowerKind.Thorn)return Fail("Hướng dẫn: hãy trồng Cây Gai trước.");
            int price=Rules.Build[(int)kind];if(Energy<price)return Fail("Không đủ Sinh Khí.");Energy-=price;
            Towers.Add(new Tower{kind=kind,pad=pad,spent=price});Planted++;if(Tutorial==0)Tutorial=1;Message="Đã đánh thức người bảo vệ.";return true;
        }
        bool Fail(string s){Message=s;return false;}
        public bool Upgrade(Tower t,TowerBranch branch=TowerBranch.PathA){if(Tutorial==1)return Fail("Hướng dẫn: nhấn Bắt đầu wave trước khi nâng cấp.");if(!CanEdit(t)||t.level>=3)return false;int cost=Rules.Upgrade[(int)t.kind,t.level-1];if(Energy<cost)return Fail("Không đủ Sinh Khí.");Energy-=cost;t.spent+=cost;t.level++;if(t.level==3){t.branch=branch==TowerBranch.PathB?TowerBranch.PathB:TowerBranch.PathA;Message="Tiến hóa: "+Rules.BranchName[(int)t.kind,(int)t.branch-1]+".";}else Message="Tháp đã được nâng cấp.";if(Tutorial==2)Tutorial=4;return true;}
        bool CanEdit(Tower t){return (State==Phase.Prepare||State==Phase.Combat)&&t!=null&&Towers.Contains(t);}
        public bool Sell(Tower t){if(!CanEdit(t)||Tutorial<4)return false;Energy+=(int)Math.Floor(t.spent*.6);Towers.Remove(t);return true;}
        public bool Repair(){if(State!=Phase.Prepare||Repaired||Hp>=MaxHp||Energy<60)return Fail("Sửa cây: 60 Sinh Khí, một lần giữa wave.");Energy-=60;Hp=Math.Min(MaxHp,Hp+15);Repaired=true;return true;}
        public Wave GetWaveDefinition(int waveNumber)
        {
            if(waveNumber>=1&&waveNumber<=Level.waves.Count)return Level.waves[waveNumber-1];
            if(waveNumber<1)return new Wave();
            int tier=waveNumber-5;
            if(waveNumber%5==0)
            {
                EnemyKind boss=waveNumber%10==0?EnemyKind.Titan:(tier/5)%3==1?EnemyKind.Heavy:(tier/5)%3==2?EnemyKind.Toxic:EnemyKind.Fire;
                int bossCount=1+(tier/15);
                return new Wave(new Group(boss,bossCount),new Group(EnemyKind.Lumber,8+tier),new Group(EnemyKind.Speed,6+tier),new Group(EnemyKind.Jammer,Math.Min(6,1+tier/3)));
            }
            return new Wave(new Group(EnemyKind.Scout,10+tier*2),new Group(EnemyKind.Lumber,8+tier),new Group(EnemyKind.Speed,6+tier),new Group(EnemyKind.Bulldozer,2+tier/2),new Group(EnemyKind.Jammer,Math.Min(6,1+tier/3)));
        }
        public bool IsBossWave(int waveNumber)
        {
            if(waveNumber<1)return false;
            if(!Endless&&waveNumber==Level.waves.Count)return true;
            if(Endless&&waveNumber%5==0)return true;
            var w=GetWaveDefinition(waveNumber);
            foreach(var g in w.groups)if(g.kind>=EnemyKind.Heavy||(g.kind==EnemyKind.Bulldozer&&g.count>=3))return true;
            return false;
        }
        public bool ContinueEndless()
        {
            if(State!=Phase.Victory||Level.index!=5||Endless)return false;
            Endless=true;State=Phase.Prepare;PrepareLeft=15;Repaired=false;
            Save.RecordEndless(Wave);SessionBestEndless=Math.Max(SessionBestEndless,Wave);
            Message="Chế độ Vô tận đã bắt đầu! Sẵn sàng cho Đợt "+(Wave+1)+".";
            return true;
        }
        public bool StartWave(bool early=true)
        {
            if(State!=Phase.Prepare||(!Endless&&Wave>=5)||Tutorial==0||Tutorial==2)return false;
            if(early&&Wave>0)Energy+=10;
            if(Tutorial==1)Tutorial=2;
            // Tutorial pauses combat for the first upgrade; spending is still allowed.
            Wave++;queues.Clear();for(int i=0;i<Level.routes.Count;i++)queues.Add(new Queue<EnemyKind>());
            int cursor=0;foreach(var g in GetWaveDefinition(Wave).groups)for(int i=0;i<g.count;i++){int lane=g.kind>=EnemyKind.Heavy?0:cursor++%queues.Count;queues[lane].Enqueue(g.kind);}
            spawnTimers=new float[queues.Count];State=Phase.Combat;Message=Endless?"Vô tận • Đợt "+Wave:"Đợt tấn công "+Wave+" / 5";return true;
        }
        public bool Cast(Skill skill,V at)
        {
            int k=(int)skill;if(State!=Phase.Combat||Tutorial==2||!Rules.SkillUnlocked(skill,Level.index)||Cooldowns[k]>0||Energy<Rules.SkillCost[k])return Fail("Kỹ năng chưa sẵn sàng hoặc thiếu Sinh Khí.");
            if(skill!=Skill.Ancient&&(at.x<0||at.x>19||at.y<0||at.y>10))return false;
            Energy-=Rules.SkillCost[k];Cooldowns[k]=Rules.SkillCooldown[k];
            if(skill==Skill.Ancient)UltimateLeft=10;
            else{float radius=skill==Skill.Rain?3:2;foreach(var e in Enemies)if(!e.removed&&V.Distance(e.position,at)<=radius){if(skill==Skill.Rain)e.Slow(.3f,4);else e.Root(3);}if(skill==Skill.Rain)Fires.RemoveAll(f=>V.Distance(f.position,at)<=3);Effects.Add(new Fx{from=at,to=at,kind=10+k,life=.7f});}
            return true;
        }
        public void Tick(float dt)
        {
            if(dt<=0||State==Phase.Paused||State==Phase.Victory||State==Phase.Defeat||Tutorial==0||Tutorial==1||Tutorial==2)return;
            Elapsed+=dt;TreeFlash=Math.Max(0,TreeFlash-dt);
            for(int i=Effects.Count-1;i>=0;i--){Effects[i].life-=dt;if(Effects[i].life<=0)Effects.RemoveAt(i);}
            if(State==Phase.Prepare){PrepareLeft-=dt;if(PrepareLeft<=0)StartWave(false);return;}
            income+=dt*2;int gained=(int)income;Energy+=gained;income-=gained;
            for(int i=0;i<3;i++)Cooldowns[i]=Math.Max(0,Cooldowns[i]-dt);UltimateLeft=Math.Max(0,UltimateLeft-dt);
            for(int lane=0;lane<queues.Count;lane++){spawnTimers[lane]-=dt;if(queues[lane].Count>0&&spawnTimers[lane]<=0){var kind=queues[lane].Dequeue();Spawn(kind,lane);spawnTimers[lane]+=kind>=EnemyKind.Bulldozer?2:1.2f;}}
            UpdateFire(dt);
            // Snapshot allows Titan to summon during iteration without invalidating the list.
            var snapshot=Enemies.ToArray();foreach(var e in snapshot){if(e.removed)continue;UpdateEnemy(e,dt);if(State==Phase.Defeat)break;}
            if(State==Phase.Defeat)return;
            foreach(var t in Towers)UpdateTower(t,dt);
            Enemies.RemoveAll(e=>e.removed);
            if(Remaining==0){int reward=Wave<=Rules.WaveReward.Length?Rules.WaveReward[Wave-1]:100+(Wave-5)*15;Energy+=reward;RewardTotal+=reward;if(!Endless&&Wave==5){State=Phase.Victory;if(!completed){Save.Complete(Level.index,Rules.Stars(Hp,MaxHp));if(Difficulty==Difficulty.Hard)Save.CompleteHard(Level.index);completed=true;}Message=Level.ending;}else if(Endless){Save.RecordEndless(Wave);SessionBestEndless=Math.Max(SessionBestEndless,Wave);State=Phase.Prepare;PrepareLeft=15;Repaired=false;Message="Đã vượt Đợt "+Wave+" (Vô tận)! Chuẩn bị đợt tiếp theo.";}else{State=Phase.Prepare;PrepareLeft=15;Repaired=false;Message="Đã giữ vững đợt "+Wave+". Chuẩn bị phòng thủ!";}}
        }
        public Enemy Spawn(EnemyKind kind,int lane)
        {
            var spec=Rules.Enemies[(int)kind];
            float hpMult=Difficulty==Difficulty.Hard?1.25f:1f;
            if(Endless&&Wave>5)hpMult*=1f+(Wave-5)*.14f;
            float maxHp=spec.hp*hpMult;
            var e=new Enemy{id=++nextId,kind=kind,route=lane%Level.routes.Count,hp=maxHp,maxHp=maxHp};
            e.position=Level.routes[e.route].points[0];Enemies.Add(e);return e;
        }
        void GrantAdaptationXp(Tower t,AdaptationKind kind,float amount)
        {
            if(t==null||kind==AdaptationKind.None||amount<=0)return;
            int idx=(int)kind-1;
            if(t.adaptXp==null||t.adaptXp.Length!=5)t.adaptXp=new float[5];
            t.adaptXp[idx]+=amount;
            AdaptationKind bestKind=t.adaptation;
            float bestXp=0;
            if(t.kind==TowerKind.Bloom)
            {
                bestKind=AdaptationKind.Symbiosis;
                bestXp=t.adaptXp[4];
            }
            else
            {
                for(int i=0;i<4;i++)
                {
                    if(t.adaptXp[i]>bestXp){bestXp=t.adaptXp[i];bestKind=(AdaptationKind)(i+1);}
                }
            }
            int newTier=bestXp>=Rules.AdaptationXp[2]?3:bestXp>=Rules.AdaptationXp[1]?2:bestXp>=Rules.AdaptationXp[0]?1:0;
            if(newTier>0&&(bestKind!=t.adaptation||newTier!=t.adaptationTier))
            {
                t.adaptation=bestKind;
                t.adaptationTier=newTier;
                var pos=Level.pads[t.pad].position;
                Effects.Add(new Fx{from=pos,to=pos,kind=32,life=.6f});
            }
        }
        void RecordCombatAdaptation(Tower source,Enemy e,float scale=1f)
        {
            if(source==null||e==null||source.kind==TowerKind.Bloom||scale<=0)return;
            switch(e.kind)
            {
                case EnemyKind.Scout:
                case EnemyKind.Lumber:GrantAdaptationXp(source,AdaptationKind.QuickReflex,2f*scale);break;
                case EnemyKind.Speed:GrantAdaptationXp(source,AdaptationKind.QuickReflex,3f*scale);break;
                case EnemyKind.Bulldozer:GrantAdaptationXp(source,AdaptationKind.ArmorBreaker,5f*scale);break;
                case EnemyKind.Jammer:GrantAdaptationXp(source,AdaptationKind.Resilient,5f*scale);break;
                case EnemyKind.Heavy:GrantAdaptationXp(source,AdaptationKind.ArmorBreaker,5f*scale);GrantAdaptationXp(source,AdaptationKind.BossSlayer,6f*scale);break;
                case EnemyKind.Toxic:
                case EnemyKind.Fire:GrantAdaptationXp(source,AdaptationKind.Resilient,5f*scale);GrantAdaptationXp(source,AdaptationKind.BossSlayer,6f*scale);break;
                case EnemyKind.Titan:GrantAdaptationXp(source,AdaptationKind.BossSlayer,8f*scale);break;
            }
        }
        public void Damage(Enemy e,float amount,bool poison=false,Tower source=null)
        {
            if(e.removed||State!=Phase.Combat||amount<=0)return;
            float baseArmor=Rules.Enemies[(int)e.kind].armor;
            float armor=poison?0f:baseArmor;
            float bonusMult=1f;
            if(source!=null&&source.adaptationTier>0)
            {
                int tier=Math.Min(3,source.adaptationTier);
                if(source.adaptation==AdaptationKind.ArmorBreaker&&baseArmor>0f)
                {
                    armor*=1f-new[]{0f,.35f,.65f,1f}[tier];
                    bonusMult*=1f+new[]{0f,.08f,.16f,.25f}[tier];
                }
                else if(source.adaptation==AdaptationKind.BossSlayer&&e.Boss)
                {
                    bonusMult*=1f+new[]{0f,.12f,.24f,.38f}[tier];
                }
            }
            float actual=amount*bonusMult*(1f-armor);
            float dealt=Math.Min(e.hp,actual);
            e.hp-=actual;
            if(source!=null)
            {
                source.totalDamage+=dealt;
                RecordCombatAdaptation(source,e,poison?.12f:1f);
            }
            if(e.hp<=0){e.hp=0;e.removed=true;Kills++;if(source!=null)source.kills++;Energy+=Rules.Enemies[(int)e.kind].reward;Effects.Add(new Fx{from=e.position,to=e.position,kind=20,life=.4f});}
        }
        void UpdateEnemy(Enemy e,float dt)
        {
            if(e.poisonTime>0){float active=Math.Min(dt,e.poisonTime);Damage(e,e.poison*active,true,e.poisonSource);e.poisonTime=Math.Max(0,e.poisonTime-dt);if(e.poisonTime==0){e.poison=0;e.poisonSource=null;}if(e.removed)return;}
            if(e.kind==EnemyKind.Titan)UpdateTitan(e,dt);
            float slow=e.slowTime>0?e.slow:0;e.slowTime=Math.Max(0,e.slowTime-dt);if(e.slowTime==0)e.slow=0;
            float stop=Math.Max(e.rootTime,e.phaseStop);e.rootTime=Math.Max(0,e.rootTime-dt);e.phaseStop=Math.Max(0,e.phaseStop-dt);
            float speed=e.kind==EnemyKind.Titan&&e.phase==3?.5f:Rules.Enemies[(int)e.kind].speed;
            float travel=Math.Max(0,dt-stop)*speed*(1-slow);var path=Level.routes[e.route].points;
            while(travel>0&&!e.removed){float distance=V.Distance(e.position,path[e.segment]);if(distance>travel){e.position=V.Lerp(e.position,path[e.segment],travel/distance);e.progress+=travel;travel=0;}else{e.position=path[e.segment];e.progress+=distance;travel-=distance;e.segment++;if(e.segment>=path.Count){e.removed=true;Hp=Math.Max(0,Hp-Rules.Enemies[(int)e.kind].damage);TreeFlash=.4f;if(Hp<=0){State=Phase.Defeat;Message="Cây Mẹ đã ngã xuống. Hãy thử một chiến thuật khác.";}}}}
        }
        void UpdateTitan(Enemy e,float dt)
        {
            int phase=e.hp*10f<=e.maxHp*3f?3:e.hp*10f<=e.maxHp*7f?2:1;
            if(phase>e.phase){e.phase=phase;e.summonClock=0;e.shockClock=0;e.shockWarning=0;if(phase==2)e.phaseStop=3;Message=phase==3?"TITAN OVERDRIVE":"TITAN • Giai đoạn 2";}
            if(e.phase==3)return;
            e.summonClock+=dt;
            if(e.summonClock>=(e.phase==1?12:15)){e.summonClock=0;e.summons++;int lane=Level.routes.Count>1?1:0;if(e.phase==1){for(int i=0;i<3;i++)Spawn(EnemyKind.Scout,lane);}else{for(int i=0;i<2;i++){Spawn(EnemyKind.Lumber,lane);Spawn(EnemyKind.Speed,(lane+1)%Level.routes.Count);}if(e.summons%2==0)Spawn(EnemyKind.Jammer,lane);}}
            if(e.phase==2){e.shockClock+=dt;if(e.shockClock>=16&&e.shockWarning<=0)e.shockWarning=2;if(e.shockWarning>0){e.shockWarning-=dt;if(e.shockWarning<=0){foreach(var t in Towers)if(V.Distance(Level.pads[t.pad].position,e.position)<=3){float lockResist=(t.adaptation==AdaptationKind.Resilient&&t.adaptationTier>0)?new[]{0f,.20f,.35f,.50f}[Math.Min(3,t.adaptationTier)]:0f;t.locked=Math.Max(t.locked,3f*(1f-lockResist));}e.shockClock=0;Effects.Add(new Fx{from=e.position,to=e.position,kind=12,life=.6f});}}}
        }
        public bool IsBurning(V p){foreach(var f in Fires)if(f.warning<=0&&V.Distance(f.position,p)<.7f)return true;return false;}
        void UpdateFire(float dt)
        {
            if(Level.index!=3||Wave<2)return;
            fireClock-=dt;if(fireClock<=0){fireClock+=20;int pad=(Wave*3+(int)(Elapsed/20))%Level.pads.Count;Fires.Add(new FireCell{position=Level.pads[pad].position});Message="Lửa rừng • Sắp bùng cháy!";}
            var added=new List<FireCell>();for(int i=Fires.Count-1;i>=0;i--){var f=Fires[i];if(f.warning>0){f.warning-=dt;continue;}f.life-=dt;f.spread-=dt;if(f.spread<=0&&f.generation<2){f.spread=float.PositiveInfinity;V next=new V(f.position.x+1,f.position.y);if(next.x<19&&!Fires.Exists(x=>V.Distance(x.position,next)<.1f))added.Add(new FireCell{position=next,warning=0,generation=f.generation+1});}if(f.life<=0)Fires.RemoveAt(i);}Fires.AddRange(added);
        }
        public int BloomHarvestAmount(Tower t)
        {
            int baseAmt=t.level==1?15:t.level==2?20:(t.branch==TowerBranch.PathB?24:35);
            if(t.adaptation==AdaptationKind.Symbiosis&&t.adaptationTier>0)baseAmt+=new[]{0,3,6,10}[Math.Min(3,t.adaptationTier)];
            return baseAmt;
        }
        public float DamageValue(Tower t)
        {
            float d;
            if(t.kind==TowerKind.Thorn)d=t.level==3?(t.branch==TowerBranch.PathB?14:18):new[]{8,12,18}[t.level-1];
            else if(t.kind==TowerKind.Frost)d=4;
            else if(t.kind==TowerKind.Poison)d=6;
            else d=t.level==3?(t.branch==TowerBranch.PathB?110:155):new[]{60,90,130}[t.level-1];
            if(Save.upgrades[0])d*=1.1f;if(UltimateLeft>0)d*=1.5f;return d;
        }
        public float Range(Tower t)
        {
            float r=t.kind==TowerKind.Bomb?(t.level==3?(t.branch==TowerBranch.PathB?2f:2.2f):1.5f):3;
            if(t.adaptation==AdaptationKind.QuickReflex&&t.adaptationTier>0)r+=.2f*Math.Min(3,t.adaptationTier);
            return r;
        }
        public float Interval(Tower t){return t.kind==TowerKind.Thorn?new[]{.8f,.7f,.6f}[t.level-1]:t.kind==TowerKind.Frost?1.5f:t.kind==TowerKind.Poison?1.2f:t.kind==TowerKind.Bloom?10:(t.level==3&&t.branch==TowerBranch.PathB?4.2f:new[]{8,7,6}[t.level-1]);}
        public float DistanceRemaining(Enemy e){var p=Level.routes[e.route].points;float sum=V.Distance(e.position,p[e.segment]);for(int i=e.segment+1;i<p.Count;i++)sum+=V.Distance(p[i-1],p[i]);return sum;}
        bool HasBloomAura(Tower t)
        {
            if(t.kind==TowerKind.Bloom||t.kind==TowerKind.Bomb)return false;
            var at=Level.pads[t.pad].position;
            foreach(var other in Towers)if(other.kind==TowerKind.Bloom&&other.level==3&&other.branch==TowerBranch.PathB&&other.locked<=0&&!IsBurning(Level.pads[other.pad].position)&&V.Distance(Level.pads[other.pad].position,at)<=2.5f)return true;
            return false;
        }
        float PriorityScore(Tower t,Enemy e,V at){return t.priority==Priority.First?DistanceRemaining(e):t.priority==Priority.Nearest?V.Distance(e.position,at):-e.hp;}
        void UpdateTower(Tower t,float dt)
        {
            t.locked=Math.Max(0,t.locked-dt);var at=Level.pads[t.pad].position;t.jammed=false;
            foreach(var e in Enemies)if(!e.removed&&e.kind==EnemyKind.Jammer&&V.Distance(e.position,at)<=2.5f){t.jammed=true;break;}
            if(t.jammed&&t.kind!=TowerKind.Bloom)GrantAdaptationXp(t,AdaptationKind.Resilient,1.5f*dt);
            if(t.locked>0||IsBurning(at))return;
            float rate=1f;
            if(t.jammed&&t.kind!=TowerKind.Bloom)
            {
                float jamResist=(t.adaptation==AdaptationKind.Resilient&&t.adaptationTier>0)?new[]{0f,.35f,.65f,1f}[Math.Min(3,t.adaptationTier)]:0f;
                rate=1f-.3f*(1f-jamResist);
            }
            if(t.adaptation==AdaptationKind.QuickReflex&&t.adaptationTier>0&&t.kind!=TowerKind.Bloom)rate*=1f+.10f*Math.Min(3,t.adaptationTier);
            if(UltimateLeft>0&&t.kind!=TowerKind.Bloom&&t.kind!=TowerKind.Bomb)rate*=1.3f;if(HasBloomAura(t))rate*=1.15f;t.clock+=dt*rate;
            if(t.clock<Interval(t))return;
            if(t.kind==TowerKind.Bloom)
            {
                int gain=BloomHarvestAmount(t);Energy+=gain;t.energyProduced+=gain;t.clock=0;
                float symXp=6f;foreach(var e in Enemies)if(!e.removed&&V.Distance(e.position,at)<=3.5f){symXp+=4f;break;}
                GrantAdaptationXp(t,AdaptationKind.Symbiosis,symXp);
                Effects.Add(new Fx{from=at,to=at,kind=13,life=.7f});return;
            }
            Enemy target=null;float best=float.PositiveInfinity;
            foreach(var e in Enemies){if(e.removed||V.Distance(e.position,at)>Range(t))continue;float score=PriorityScore(t,e,at);if(score<best){best=score;target=e;}}
            if(target==null){t.clock=Interval(t);return;}t.clock=0;t.shots++;
            if(t.kind==TowerKind.Bomb)
            {
                bool slowBomb=t.level==3&&t.branch==TowerBranch.PathB;
                foreach(var e in Enemies)if(!e.removed&&V.Distance(e.position,at)<=Range(t)){Damage(e,DamageValue(t),false,t);if(slowBomb&&!e.removed)e.Slow(.2f,1.5f);}
                Effects.Add(new Fx{from=at,to=at,kind=14,life=.6f});return;
            }
            if(t.kind==TowerKind.Thorn&&t.level==3&&t.branch==TowerBranch.PathB)
            {
                var picks=new List<Enemy>();
                foreach(var e in Enemies)if(!e.removed&&V.Distance(e.position,at)<=Range(t))picks.Add(e);
                picks.Sort((a,b)=>PriorityScore(t,a,at).CompareTo(PriorityScore(t,b,at)));
                int count=Math.Min(3,picks.Count);
                for(int i=0;i<count;i++){Damage(picks[i],DamageValue(t),false,t);Effects.Add(new Fx{from=at,to=picks[i].position,kind=0,life=.25f});}
                return;
            }
            bool pierce=t.kind==TowerKind.Thorn&&t.level==3&&t.branch!=TowerBranch.PathB;
            Damage(target,DamageValue(t),pierce,t);Effects.Add(new Fx{from=at,to=target.position,kind=(int)t.kind,life=.25f});
            if(t.kind==TowerKind.Thorn&&t.level==3&&t.branch!=TowerBranch.PathB&&rng.NextDouble()<.2)Damage(target,DamageValue(t),pierce,t);
            if(t.kind==TowerKind.Frost)
            {
                if(t.level==3&&t.branch==TowerBranch.PathB)
                {
                    foreach(var e in Enemies)if(!e.removed&&V.Distance(e.position,target.position)<=1.4f){if(e!=target)Damage(e,DamageValue(t)*.5f,false,t);if(!e.removed)e.Slow(.4f,2.2f);}
                }
                else if(t.level==3)
                {
                    target.Slow(.45f,2.5f);if(t.shots%4==0)target.Root(1.2f);
                }
                else
                {
                    target.Slow(t.level==1?.3f:.4f,2);
                }
            }
            if(t.kind==TowerKind.Poison)
            {
                if(t.level==3&&t.branch==TowerBranch.PathB)
                {
                    foreach(var e in Enemies)if(!e.removed&&V.Distance(e.position,target.position)<=1.4f)e.Poison(12,5,t);
                }
                else
                {
                    float dps=t.level==3?16:new[]{5,8,12}[t.level-1];
                    float dur=t.level==3?6:5;
                    target.Poison(dps,dur,t);
                }
            }
        }
    }
}
