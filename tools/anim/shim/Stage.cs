// Səhnə: modelin hissələri + skelet; kadrları render.py üçün yazır
using System; using System.IO; using System.Linq; using System.Text; using System.Collections.Generic; using System.Text.Json; using UnityEngine; using BakuQuarantine.Core; using BakuQuarantine.Player;
public static class Stage
{
    public static string Dir="npz/"; static Dictionary<string,JsonElement> cache=new Dictionary<string,JsonElement>();
    public static JsonElement Meta(string k){ if(!cache.TryGetValue(k,out var e)) cache[k]=e=JsonDocument.Parse(File.ReadAllText(Dir+k+".json")).RootElement; return e; }
    static Vector3 V(JsonElement e)=>new Vector3(e[0].GetSingle(),e[1].GetSingle(),e[2].GetSingle());
    public static List<(string model,int obj,Transform t)> Props=new List<(string,int,Transform)>(); public static List<Transform> Bones=new List<Transform>(); public static string ArmsKey="kamran";
    /// model hissələri: hər obyekt öz pivotunda ayrıca Transform
    public static GameObject Model(string key,Transform parent){ var root=new GameObject(key); root.transform.SetParent(parent,false); if(Meta("_z").TryGetProperty(key,out var zz)) root.transform.localPosition=new Vector3(0,0,zz.GetSingle()); int i=0;
        foreach(var o in Meta(key).GetProperty("objs").EnumerateArray()){ string n=o.GetProperty("n").GetString(); if(n.EndsWith("_LOD1")||n.StartsWith("cal_")){i++;continue;}
            var g=new GameObject(n,typeof(MeshFilter),typeof(MeshRenderer)); g.transform.SetParent(root.transform,false); g.transform.localPosition=V(o.GetProperty("org")); var mn=V(o.GetProperty("min"))-g.transform.localPosition; var mx=V(o.GetProperty("max"))-g.transform.localPosition;
            g.GetComponent<MeshFilter>().sharedMesh=new Mesh{bounds=new Bounds((mn+mx)*.5f,mx-mn)}; Props.Add((key,i,g.transform)); i++; } return root; }
    public static GameObject Arms(){ var root=new GameObject("ArmsPf"); var an=root.AddComponent<Animator>(); var bs=Meta(ArmsKey).GetProperty("bones").EnumerateArray().ToArray(); Bones.Clear();
        foreach(var b in bs){ var g=new GameObject(b.GetProperty("n").GetString()); int p=b.GetProperty("p").GetInt32(); g.transform.SetParent(p<0?root.transform:Bones[p],false); g.transform.position=V(b.GetProperty("pos")); Bones.Add(g.transform); }
        Transform B(string n)=>Bones.FirstOrDefault(t=>t.name==n); an.map[10]=B("Head"); int k=0; foreach(var s in new[]{"Left","Right"}){ an.map[13+k]=B(s+"Arm"); an.map[15+k]=B(s+"ForeArm"); an.map[17+k]=B(s+"Hand"); int t0=k==0?24:39, j=0; foreach(var f in new[]{"Thumb","Index","Middle","Ring","Pinky"}) for(int q=1;q<=3;q++) an.map[t0+j++]=B(s+"Hand"+f+q); k++; } return root; }
    public static Vector3 Cam; public static StringBuilder Out=new StringBuilder(); static string F(Transform t){ var p=t.position; var q=t.rotation; return FormattableString.Invariant($"[{p.x:0.#####},{p.y:0.#####},{p.z:0.#####},{q.x:0.#####},{q.y:0.#####},{q.z:0.#####},{q.w:0.#####},{(t.gameObject.activeInHierarchy?t.S:0f):0.####}]"); }
    public static void Frame(string label,float fov){ if(Out.Length>0)Out.Append(",\n"); Out.Append("{\"l\":\""+label+"\",\"fov\":"+FormattableString.Invariant($"{fov:0.00}")+FormattableString.Invariant($",\"cam\":[{Cam.x:0.###},{Cam.y:0.###},{Cam.z:0.####}]")+",\"p\":["+string.Join(",",Props.Select(p=>"[\""+p.model+"\","+p.obj+","+F(p.t)+"]"))+"],\"b\":["+string.Join(",",Bones.Select(F))+"]}"); }
    public static void Save(string f){ File.WriteAllText(f,"["+Out+"]"); }
    public static void Tick(float dt){ Time.deltaTime=dt; Time.time+=dt; Time.frameCount++; }
}
namespace BakuQuarantine.Core { public static class Loc { public static string Name(string a,string b)=>a; public static string Get(string k)=>k; public static string Format(string k,params object[] a)=>k; } }
