#!/bin/bash
# cs.sh: oyunun öz kodunu (ViewMotion, WeaponRig, FpArms, Weapons, GameConfig) kiçik "Unity" ilə yığır -> v.dll
cd "$(dirname "$0")"; REF=$(ls -d /usr/lib/dotnet/packs/Microsoft.NETCore.App.Ref/8*/ref/net8.0 | tail -1); CSC=$(ls /usr/lib/dotnet/sdk/8*/Roslyn/bincore/csc.dll | tail -1); R=""; for d in $REF/*.dll; do R="$R -r:$d"; done
G=../../Assets/Scripts
dotnet $CSC -nologo -langversion:9 -out:v.dll -nowarn:CS0169,CS0649,CS0067,CS0414,CS0660,CS0661,CS0108,CS8632,CS1717 $R shim/*.cs $G/Player/FpArms.cs $G/Player/WeaponRig.cs $G/Player/ViewMotion*.cs $G/Content/Weapons.cs $G/Core/GameConfig.cs
echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' > v.runtimeconfig.json
for c in rast rast2; do gcc -O3 -march=native -shared -fPIC -o $c.so $c.c -lm; done
