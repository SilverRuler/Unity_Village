using System;

/// 에디터 테스트: Unity.exe -batchmode -quit -projectPath 'G:\gacha\aial-village-unity' -executeMethod VillageSimRunner.Run -out 'G:/gacha/sim/village2' -logFile 'G:\gacha\sim\village2.log'
public static class VillageSimRunner
{
    public static void Run()
    {
        var a = Environment.GetCommandLineArgs();
        string outp = "G:/gacha/sim/village2";
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-out") outp = a[i + 1];
        CraneGame.SimVillage(outp);
    }
}
