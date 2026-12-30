// Karantin Azərbaycan - teksturaların Android ölçüsü. BU FAYLI tools/ci/tex_budget.py YAZIR (qayda da orada izah olunub), əl ilə dəyişmə.
// Parametrlər: need=3800 ms=1 ao=0.5 zombie=1024 player=2048 hair=1024
using System.Collections.Generic;

namespace BakuQuarantine.EditorTools
{
    public static class TextureBudget
    {
        static readonly Dictionary<string, int> Size = Build();

        /// <summary>Teksturanın telefondakı ən böyük tərəfi; siyahıda yoxdursa standart ölçü.</summary>
        public static int SizeOf(string file, int standard) => Size.TryGetValue(file, out var s) && s < standard ? s : standard;

        static Dictionary<string, int> Build()
        {
            var d = new Dictionary<string, int>();
            void Add(int size, string names) { foreach (var n in names.Split(' ')) d[n] = size; }
            Add(64,
                "T_A_RevolverPython_0_Emission T_A_ShotgunR870_2_Emission T_A_SmgMP5_0_Emission T_A_WonderLightgun_1_MetallicSmoothness " +
                "T_A_WonderLightgun_1_Normal T_A_WonderPistol2_11_MetallicSmoothness");
            Add(256,
                "Ch15_1002_Emissive T_A_PdwP90_0_AO T_A_PdwP90_2_AO T_A_ShotgunOU_1_Emission T_A_ShotgunSaiga_6_AO " +
                "T_A_ShotgunSaiga_6_Emission T_A_WonderLightgun_1_AlbedoCut T_A_WonderLightgun_1_Emission T_A_WonderPistol2_4_AO");
            Add(512,
                "T_A_KnuckleDusters_0_Albedo T_A_KnuckleDusters_0_MetallicSmoothness T_A_KnuckleDusters_0_Normal T_A_PdwP90_0_AlbedoCut " +
                "T_A_PdwP90_0_MetallicSmoothness T_A_PdwP90_0_Normal T_A_PdwP90_1_AO T_A_PdwP90_2_Albedo T_A_PdwP90_2_MetallicSmoothness " +
                "T_A_PdwP90_2_Normal T_A_PdwP90_4_AO T_A_PdwP90_6_Albedo T_A_PdwP90_6_MetallicSmoothness T_A_PdwP90_6_Normal " +
                "T_A_Pistol1911_0_AO T_A_ShotgunSaiga_2_AO T_A_ShotgunSaiga_3_AO T_A_ShotgunSaiga_3_Albedo T_A_ShotgunSaiga_5_AO " +
                "T_A_ShotgunSaiga_6_Albedo T_A_ShotgunSaiga_6_MetallicSmoothness T_A_ShotgunSaiga_6_Normal " +
                "T_A_SniperM82_2_MetallicSmoothness T_A_SniperM82_4_MetallicSmoothness T_A_WonderPistol1_0_AO T_A_WonderPistol1_1_AO " +
                "T_A_WonderPistol1_3_AO T_A_WonderPistol2_3_AO T_A_WonderPistol2_4_Albedo T_A_WonderPistol2_4_MetallicSmoothness " +
                "T_A_WonderPistol2_4_Normal T_A_WonderPistol2_8_AO");
            Add(1024,
                "Ch07_1002_Diffuse Ch07_1002_Normal Ch10_1001_Diffuse Ch10_1001_Normal Ch10_1002_Diffuse Ch10_1002_Normal " +
                "Ch17_1002_Diffuse Ch17_1002_Normal Ch27_1002_Diffuse Ch27_1002_Normal Ch33_1002_Diffuse Ch33_1002_Normal " +
                "Ch37_1002_Diffuse Ch37_1002_Normal Ch41_1002_Diffuse Ch41_1002_Normal FuzZombie_body_diffuse FuzZombie_diffuse " +
                "FuzZombie_normal T_Blood_Albedo Yakuzombie_ Yakuzombie_diffuse Yakuzombie_normal parasiteZombie_body_diffuse " +
                "parasiteZombie_diffuse parasiteZombie_normal prisoner_diffuse prisoner_normal zombie_body_diffuse zombie_diffuse " +
                "zombie_normal");
            return d;
        }
    }
}
