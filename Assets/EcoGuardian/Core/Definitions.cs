using System;
using System.Collections.Generic;
namespace EcoGuardian.Core
{
    [Serializable] public struct V
    {
        public float x, y;
        public V(float x, float y) { this.x = x; this.y = y; }
        public static float Distance(V a, V b) { float x=a.x-b.x,y=a.y-b.y; return (float)Math.Sqrt(x*x+y*y); }
        public static V Lerp(V a,V b,float t) { return new V(a.x+(b.x-a.x)*t,a.y+(b.y-a.y)*t); }
    }
    public enum Phase { Prepare, Combat, Paused, Victory, Defeat }
    public enum Difficulty { Normal = 0, Hard = 1 }
    public enum TowerKind { Thorn, Frost, Bloom, Bomb, Poison }
    public enum TowerBranch { None = 0, PathA = 1, PathB = 2 }
    public enum AdaptationKind { None = 0, ArmorBreaker = 1, QuickReflex = 2, Resilient = 3, BossSlayer = 4, Symbiosis = 5 }
    public enum EnemyKind { Scout, Lumber, Speed, Bulldozer, Jammer, Heavy, Toxic, Fire, Titan }
    public enum Priority { First, Nearest, Strongest }
    public enum Skill { Rain, Roots, Ancient }
    [Serializable] public class Group { public EnemyKind kind; public int count; public Group(EnemyKind k,int n) {kind=k;count=n;} }
    [Serializable] public class Wave { public List<Group> groups=new List<Group>(); public Wave(params Group[] g) {groups.AddRange(g);} }
    [Serializable] public class Route { public List<V> points=new List<V>(); public Route(params V[] p){points.AddRange(p);} }
    [Serializable] public class Pad { public V position; public bool trap, polluted; public Pad(V p,bool t=false,bool polluted=false){position=p;trap=t;this.polluted=polluted;} }
    [Serializable] public class Level
    {
        public int index; public string title, subtitle, ending;
        public List<Route> routes=new List<Route>(); public List<Pad> pads=new List<Pad>(); public List<Wave> waves=new List<Wave>();
    }
    public class EnemySpec
    {
        public float hp,speed,armor; public int damage,reward;
        public EnemySpec(float h,float s,int d,int r,float a=0){hp=h;speed=s;damage=d;reward=r;armor=a;}
    }
    public static class Rules
    {
        public static readonly int[] Build={50,80,100,120,110};
        public static readonly int[,] Upgrade={{60,90},{80,120},{100,150},{100,150},{100,140}};
        public static readonly string[,] BranchName={
            {"Gai Xuyên Giáp","Gai Bắn Chùm"},
            {"Hàn Băng Trói Chân","Sương Giá Lan Tỏa"},
            {"Hoa Thái Dương","Hoa Cộng Hưởng"},
            {"Địa Chấn Nổ Lớn","Hạt Lửa Liên Hoàn"},
            {"Độc Ăn Mòn","Bào Tử Lây Lan"}
        };
        public static readonly string[,] BranchDesc={
            {"18 ST xuyên giáp, 20% chí mạng x2","14 ST, bắn 3 mục tiêu cùng lúc"},
            {"Chậm 45%, trói 1.2s mỗi 4 phát","Sương giá AoE làm chậm 40% + 50% ST lan"},
            {"+35 Sinh Khí mỗi 10 giây","+24 SK/10s & +15% tốc bắn quanh 2.5 ô"},
            {"155 ST, tầm 2.2 ô, hồi 6s","110 ST, hồi nhanh 4.2s & làm chậm 20%"},
            {"Độc mạnh 16/s trong 6 giây","Độc 12/s trong 5s, lan rộng 1.4 ô"}
        };
        public static readonly float[] AdaptationXp={12f,30f,60f};
        public static readonly string[] AdaptationName={"Chưa thích nghi","Phá Giáp","Phản Xạ","Kháng Nhiễu","Diệt Boss","Cộng Sinh"};
        public static readonly string[] AdaptationSummary={
            "Tự học theo loại địch gặp nhiều nhất",
            "Xuyên giáp & +ST vào địch bọc giáp",
            "+Tốc độ bắn & +tầm bắn",
            "Kháng nhiễu Jammer & giảm khóa Shockwave",
            "+ST trực tiếp lên Boss & Titan",
            "+Sinh Khí mỗi chu kỳ thu hoạch"
        };
        public static string AdaptationRoman(int tier){return tier==1?"I":tier==2?"II":tier>=3?"III":"";}
        public static string AdaptationBonusText(AdaptationKind kind,int tier)
        {
            if(tier<=0)return "Đang học theo địch...";
            int t=Math.Min(3,tier);
            switch(kind)
            {
                case AdaptationKind.ArmorBreaker:return "Xuyên "+new[]{0,35,65,100}[t]+"% giáp, +"+new[]{0,8,16,25}[t]+"% ST giáp";
                case AdaptationKind.QuickReflex:return "+"+(t*10)+"% tốc bắn, +"+(t*0.2f).ToString("0.0")+" tầm";
                case AdaptationKind.Resilient:return "Giảm "+new[]{0,35,65,100}[t]+"% nhiễu, -"+new[]{0,20,35,50}[t]+"% khóa";
                case AdaptationKind.BossSlayer:return "+"+new[]{0,12,24,38}[t]+"% ST Boss";
                case AdaptationKind.Symbiosis:return "+"+new[]{0,3,6,10}[t]+" SK/chu kỳ";
                default:return "Đang học theo địch...";
            }
        }
        public static readonly int[] WaveReward={30,40,50,60,100};
        public static readonly int[] SkillCost={30,40,80};
        public static readonly float[] SkillCooldown={30,40,90};
        public static readonly EnemySpec[] Enemies={
            new EnemySpec(30,1.2f,5,5),new EnemySpec(80,.8f,10,10),new EnemySpec(45,1.8f,5,8),
            new EnemySpec(300,.45f,20,30,.3f),new EnemySpec(100,1,10,15),new EnemySpec(500,.4f,25,50),
            new EnemySpec(700,.4f,30,70),new EnemySpec(900,.4f,30,80),new EnemySpec(5000,.25f,100,200)};
        public static bool TowerUnlocked(TowerKind k,int level){return k==TowerKind.Thorn||k==TowerKind.Bomb||((k==TowerKind.Frost)&&level>=2)||((k==TowerKind.Bloom)&&level>=3)||((k==TowerKind.Poison)&&level>=3);}
        public static bool SkillUnlocked(Skill s,int level){return level>=3+(int)s;}
        public static int Stars(float hp,float max){return hp<=0?0:hp*10f>=max*8f?3:hp*10f>=max*5f?2:1;}
    }
    [Serializable] public class SaveData
    {
        public int unlocked=1; public int[] stars=new int[5]; public bool[] upgrades=new bool[3]; public bool[] hardCleared=new bool[5]; public int bestEndlessWave; public bool music=true,sfx=true,shake=true;
        public int Earned {get {int n=0;foreach(int s in stars)n+=s;return n;}}
        public int Available {get {int n=Earned;foreach(bool b in upgrades)if(b)n-=3;return n;}}
        public bool Buy(int branch){if(branch<0||branch>=3||upgrades[branch]||Available<3)return false;upgrades[branch]=true;return true;}
        public void Complete(int level,int result){stars[level-1]=Math.Max(stars[level-1],result);unlocked=Math.Max(unlocked,Math.Min(5,level+1));}
        public void CompleteHard(int level){if(level>=1&&level<=5){Sanitize();hardCleared[level-1]=true;}}
        public void RecordEndless(int wave){if(wave>bestEndlessWave)bestEndlessWave=wave;}
        public void Sanitize(){if(stars==null||stars.Length!=5)stars=new int[5];if(upgrades==null||upgrades.Length!=3)upgrades=new bool[3];if(hardCleared==null||hardCleared.Length!=5)hardCleared=new bool[5];bestEndlessWave=Math.Max(0,bestEndlessWave);unlocked=Math.Max(1,Math.Min(5,unlocked));for(int i=0;i<5;i++)stars[i]=Math.Max(0,Math.Min(3,stars[i]));if(Available<0)upgrades=new bool[3];}
    }
}
