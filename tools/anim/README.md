# Birinci şəxs hərəkətlərinin Unity-siz səhnəsi

Oyunun öz kodunu (`ViewMotion`, `WeaponRig`, `FpArms`) saniyələr içində işlədib şəkil və video verir: Unity yığımı (30-140 dəq) gözləmədən hər
hərəkətə kadr-kadr baxmaq üçün. `shim/Unity.cs` - əsl riyaziyyatlı kiçik UnityEngine, `shim/Main.cs` - WeaponSystem.View-un gördüyü işin təqlidi.

Lisenziyalı modellər və teksturalar bu repoda YOXDUR: şəxsi repodan `priv/Assets/...` altına endirilir (`BQ_PRIV` ilə yol dəyişir), `bg.jpg` - oyunun istənilən kadrı.

1. `python3 dump.py priv/Assets/<model>.fbx npz/<açar>.npz` (bpy lazımdır), sonra `python3 meta.py`. Açarlar: silahlar (`Weapons.cs`), `knife`, `frag`, `knuckles`, personajlar (`kamran`...).
   `npz/_z.json` - View prefabındakı z sürüşməsi (`{"abseron12": 0.09, ...}`); `frag`-ın halqa və sancağının `org`-u öz mərkəzi olmalıdır.
2. `python3 extex.py <personaj.fbx> tex` - personajın teksturaları.
3. `./cs.sh` - kodu yığır.
4. `python3 big.py out.jpg 800 3 "xezer|0:slash|3,6,10"` - silah | vaxt:əmr | kadrlar (60 kadr/san). Əmrlər: slash, chop, stab, punch, frag, toss, place, rel, fire, ads, sprint, walk, look, strafe, reload, switch, cancel.
5. `python3 movie.py out.mp4` - bütün hərəkətlər; `python3 jump.py` - bir kadrda ən böyük yerdəyişmə (sıçrayış axtarışı); `python3 shot.py 1 xezer ko9` - silahların doldurması bir vərəqdə.
