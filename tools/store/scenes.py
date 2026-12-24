# Mağaza kadrlarının səhnələri: bir yerdə yazılır, həm Blender önizləməsi, həm Unity oxuyur (Assets/Editor/Game/store_scenes.json)
import json,random
Z=lambda k,clip,t,x,z,yaw=180,**kw: dict(k=f"z{k}",clip="Zombie@"+clip,t=t,x=x,z=z,yaw=yaw,**kw)
M=lambda k,clip,t,x,z,yaw=180,**kw: dict(k=k,clip="Mutant@"+clip,t=t,x=x,z=z,yaw=yaw,**kw)
H=lambda k,clip,t,x,z,yaw,gun,**kw: dict(k=k,clip=clip,t=t,x=x,z=z,yaw=yaw,gun=gun,**kw)
L=lambda x,y,z,c,i,r=9,**kw: dict(x=x,y=y,z=z,r=c[0],g=c[1],b=c[2],i=i,range=r,**kw)
C=lambda n,p,l,fov,**kw: dict(n=n,x=p[0],y=p[1],z=p[2],lx=l[0],ly=l[1],lz=l[2],fov=fov,**kw)
FIRE=(1,.45,.12); COLD=(.55,.72,1); WARM=(1,.78,.5); BLUE=(.3,.65,1); RED=(1,.15,.08)
def back(seed,n,x0,x1,z0,z1,yaw=180,jit=14):
    r=random.Random(seed); o=[]
    P=[("Run",.2),("Run",.5),("Running",.35),("Run",.8),("Walking",.5),("Running",.05),("Attack_B",.2),("NeckBite",.5)]
    for i in range(n):
        c,t=P[(i*3+seed)%len(P)]; o.append(Z((i*5+seed)%6,c,t,round(x0+(x1-x0)*((i+.5)/n)+r.uniform(-.35,.35),2),round(r.uniform(z0,z1),2),yaw+r.uniform(-jit,jit)))
    return o
S=[]
def scene(name,map,route,actors,lights,cams,**kw): S.append(dict(name=name,map=map,route=route,actors=actors,lights=lights,cams=cams,fx=kw.pop("fx",[]),**kw))
I,B="icherisheher","may28"
# 1. sürü birbaşa kameraya qaçır, arxada Qız qalası
scene("horde",I,.80,[Z(2,"NeckBite",.35,.42,1.75,186),Z(5,"Run",.2,-.95,2.5,172),Z(4,"Run",.35,1.75,2.9,196),Z(1,"Attack_B",.2,-2.2,3.7,165),Z(3,"Running",.2,.55,3.9,182),Z(0,"RunningCrawl",.05,-.35,2.2,178)]
  +back(3,7,-4.2,4.4,5.2,8.5),
  [L(-3,2.6,6.5,FIRE,9,12),L(3.4,2.4,6,FIRE,8,12),L(-1.6,2.2,-.6,COLD,3.2,8),L(1.2,.5,.1,WARM,1.8,5)],
  [C("a",(0,.62,.35),(.05,1.32,3),60),C("b",(-.75,.4,.5),(.25,1.5,3),58),C("c",(.9,1.0,.45),(-.1,1.3,3),56)])
# 2. üz-üzə
scene("face",I,.21,[Z(2,"NeckBite",.35,.0,1.35,184),Z(5,"Run",.35,-1.3,3.4,170),Z(3,"Running",.05,1.2,3.8,190),Z(1,"Run",.5,.1,5.6,180),Z(4,"Run",.2,-1.0,6.8,176),Z(0,"Run",.8,1.0,7.5,186)],
  [L(-1.4,2.0,.2,COLD,3.4,5),L(1.5,1.9,2.6,FIRE,7,7),L(-1.7,2.4,3.2,FIRE,5,8),L(.3,.6,.2,RED,1.2,3)],
  [C("a",(0,1.5,-.1),(0,1.52,1.4),50),C("b",(-.55,1.25,.1),(.1,1.6,1.5),52)])
scene("face2",I,.21,[Z(5,"NeckBite",.5,.05,1.3,186),Z(2,"Run",.35,-1.2,3.2,170),Z(4,"Running",.05,1.25,3.5,190),Z(3,"Run",.5,.1,5.4,180),Z(1,"Run",.2,-1.0,6.4,176)],
  [L(-1.4,2.0,.2,COLD,3.4,5),L(1.5,1.9,2.6,FIRE,7,7),L(-1.7,2.4,3.2,FIRE,5,8)],
  [C("a",(0,1.45,-.1),(0,1.48,1.4),50)])
# 3. dörd dost arxa-arxaya, vağzalın önündə
team=[H("kamran","Rifle@IdleAiming",.4,-.72,3.0,214,"bayil",fire=1),H("leyla","Rifle@IdleCrouching",.4,.2,2.75,176,"baki74",fire=1),H("elchin","Rifle@IdleAiming",.1,.95,3.2,138,"abseron12",fire=1),H("tural","Rifle@IdleAiming",.7,.2,4.1,20,"xezer")]
scene("team",B,.45,team+[Z(2,"NeckBite",.35,-2.35,1.5,38),Z(5,"Attack_B",.2,2.75,1.7,-42),Z(4,"Run",.2,-3.0,3.4,85),Z(3,"Death",.2,-1.75,2.35,60),Z(1,"NeckBite",.5,3.1,3.7,-95),Z(0,"RunningCrawl",.05,1.55,1.9,-25),Z(0,"Run",.5,-2.4,5.6,140),Z(1,"Run",.35,2.2,6.0,205)]+back(5,6,-3.8,4.2,7.2,10.5),
  [L(-2.6,3.0,.6,COLD,3.6,9),L(2.8,2.6,.4,WARM,2.6,9),L(-3,2.6,7,FIRE,10,12),L(3.4,2.6,7,FIRE,10,12)],
  [C("a",(.15,.8,-.1),(.15,1.22,3.3),50),C("b",(-1.05,.55,.35),(.25,1.3,3.3),52),C("c",(1.2,1.6,-.2),(.05,1.05,3.3),50),C("d",(.1,.95,.35),(.12,1.18,3.3),50)])
# 4. qala keşikçisi tullanır
scene("boss",I,.86,[M("fortress_guard","Swiping",.5,.45,3.5,188,s=1.18),H("kamran","Rifle@IdleAiming",.4,-1.35,2.05,30,"abseron12",upg=1,fire=1),Z(2,"Run",.35,-2.6,5.2,165),Z(5,"Running",.2,2.7,4.7,205),Z(4,"Run",.2,-1.0,6.8,175),Z(1,"Run",.5,2.0,7.4,190),Z(3,"Attack_B",.2,3.6,6.6,205)],
  [L(-2.2,3.2,2.4,COLD,5,8),L(2.8,1.0,1.8,FIRE,8,8),L(-.4,3.6,6.4,FIRE,10,10),L(.3,.5,1.4,WARM,2.4,5)],
  [C("a",(-.25,.45,.35),(.25,1.6,3.4),62),C("b",(1.35,.35,1.0),(.1,1.6,3.4),64),C("c",(-2.0,1.5,.2),(.3,1.4,3.4),54),C("d",(.1,.5,.2),(-.1,1.55,3.4),62)])
scene("bossjump",I,.86,[M("fortress_guard","JumpAttack",.22,.35,3.9,184,s=1.15),H("kamran","Rifle@IdleAiming",.4,-1.0,1.6,24,"bayil",fire=1),H("tural","Rifle@IdleAiming",.1,1.75,1.7,-22,"xezer",fire=1),Z(2,"Run",.35,-2.6,5.6,165),Z(4,"Running",.2,2.7,5.7,205),Z(5,"Run",.2,-.6,7.4,175)],
  [L(-2.2,3.4,2.2,COLD,5,9),L(2.6,1.0,2.6,FIRE,9,9),L(.4,1.0,5.4,FIRE,10,9)],
  [C("a",(.4,.4,-.2),(.35,1.75,3.8),64),C("b",(2.0,.5,.6),(.2,1.7,3.8),64)])
# 5. partlayışdan qaçış
scene("boom",B,.19,[H("tural","Rifle@SprintForward",.7,-.95,2.1,184,"xezer"),H("elchin","Rifle@SprintForward",.2,1.05,2.7,178,"abseron12"),Z(4,"Death",.2,1.15,4.9,150,y=1.35,pitch=-30,roll=18),Z(1,"Dying",.2,-1.0,5.0,210,y=1.75,pitch=25,roll=-30),Z(5,"Stumbling",.65,.2,5.6,120,y=2.5,roll=35),Z(3,"Death",.35,-2.0,6.2,190,y=1.0,pitch=-40),Z(2,"Run",.2,-2.1,4.3,168),Z(0,"Running",.35,2.2,4.4,194)],
  [L(.1,1.8,4.6,FIRE,16,14),L(-1.6,2.4,.2,COLD,3.4,7),L(1.8,1.6,.2,WARM,2.0,6)],
  [C("a",(.05,.55,.1),(.05,1.4,3),58),C("b",(.35,.75,-.5),(.05,1.35,3),54),C("c",(-.2,1.5,-.4),(.1,1.35,4),54)],fx=[dict(k="explosion",x=.1,y=.2,z=6.0,s=6.0,dt=.2)])
# 6. sehrli sandıq (lövbər sandıqdır: z sandığın önünə)
scene("box",I,-1,[H("leyla","Rifle@Idle",.4,-1.05,1.35,150,"ko9"),H("tural","Rifle@IdleAiming",.4,2.3,1.9,20,"xezer",fire=1),Z(2,"Run",.35,1.5,5.0,190),Z(5,"Run",.2,.2,5.9,180),Z(4,"Running",.2,2.8,5.9,205)],
  [L(0,1.5,.9,BLUE,7,5),L(2.4,2.4,1.2,WARM,2.6,6)],
  [C("a",(.55,1.55,3.3),(-.05,1.05,.3),52),C("b",(-1.5,1.5,2.9),(.05,1.05,.3),52),C("c",(-.1,1.0,2.4),(0,1.15,.3),56)])
# 7-12. oyunçunun öz gözündən: əsl silah, əsl atəş
scene("fp_chain",B,.19,[Z(2,"ReactionHit",.5,-.25,3.1,184),Z(4,"Dying",.2,-1.15,3.9,170),Z(5,"ReactionHit",.65,1.35,4.4,196),Z(3,"Death",.2,-.35,5.4,182),Z(1,"ReactionHit",.5,-2.0,5.9,165),Z(0,"Dying",.2,.95,6.6,190),Z(4,"Run",.35,-.9,8.4),Z(2,"Run",.2,1.9,8.9)],
  [L(0,1.6,3.9,BLUE,7,8),L(-1.4,2.2,.6,COLD,2.6,6)],[C("fp",(0,0,0),(0,0,0),0)],fp=1,weapon="Pantoqraf",fx=[dict(k="chain",x=0,y=1.25,z=0,s=6,dt=.05)])
scene("fp_dual",I,.10,[Z(2,"NeckBite",.35,-.35,1.95,176),Z(5,"Run",.2,.75,2.6,194),Z(4,"Death",.2,-1.35,3.4,166),Z(3,"Running",.05,1.5,3.9,200),Z(1,"Run",.35,.05,4.4,180),Z(0,"Run",.5,-1.0,5.6,172)]+back(2,4,-1.6,1.8,6.5,9),
  [L(-1.2,2.2,.9,COLD,2.4,5),L(1.4,2.4,4.2,FIRE,6,8)],[C("fp",(0,0,0),(0,0,0),0)],fp=1,weapon="Ko9",upg=1,fx=[dict(k="blood",x=-1.35,y=1.45,z=3.1,s=2,dt=.1)])
scene("fp_metro",B,10.34,[Z(2,"NeckBite",.35,.22,2.35,186),Z(5,"Run",.35,.35,3.6,190),Z(3,"Running",.2,-1.9,3.9,164),Z(1,"Run",.5,-2.3,5.0,166),Z(4,"Run",.2,.3,5.2,184),Z(0,"Attack_B",.2,-1.9,6.4,170)]+back(4,4,-2.4,.7,7.5,10),
  [L(-1.0,2.3,.9,WARM,2.6,6),L(-.6,2.4,5.2,FIRE,6,9)],[C("fp",(0,0,0),(0,0,0),0)],fp=1,weapon="Xezer",upg=1,fx=[dict(k="blood",x=.2,y=1.5,z=2.2,s=1,dt=.1)])
scene("metro",B,10.34,[Z(2,"NeckBite",.35,.3,1.9,190),Z(5,"Run",.2,.45,3.0,188),Z(3,"Running",.2,-1.9,3.2,160),Z(1,"Run",.5,-2.2,4.4,164),Z(4,"Run",.35,.35,4.4,184),Z(0,"Run",.35,-1.9,5.8,170)]+back(4,4,-2.4,.7,7.0,10),
  [L(-1.0,2.3,.6,COLD,3.0,6),L(-.6,2.4,4.6,FIRE,7,9)],[C("a",(-.75,.8,.1),(-.35,1.35,3),62),C("b",(-1.6,1.1,.1),(-.6,1.3,3.4),60)])
scene("fp_hud",I,.22,[Z(4,"NeckBite",.35,-.55,2.3,174),Z(2,"Run",.35,-1.6,3.6,164),Z(5,"Run",.2,.5,3.7,188),Z(3,"Running",.05,-.4,5.0,178),Z(1,"Run",.5,.9,5.9,190),Z(0,"Run",.2,-1.2,6.8,174)],
  [L(-1.4,2.2,.7,WARM,2.8,6),L(.8,2.6,5.0,FIRE,6,9)],[C("fp",(0,0,0),(0,0,0),0)],fp=1,hud=1,weapon="Simsek",fx=[dict(k="blood",x=-.5,y=1.5,z=2.1,s=1,dt=.1)])
scene("fp_fire",I,.80,[Z(2,"Dying",.2,-.1,3.2,182,burn=1),Z(5,"Death",.2,-1.6,3.9,166,burn=1),Z(4,"Run",.35,1.3,4.2,196,burn=1),Z(3,"Run",.5,-.6,5.6,178,burn=1),Z(1,"Run",.2,2.3,6.0,204),Z(0,"Running",.35,-2.7,6.3,164)],
  [L(0,1.4,3.6,FIRE,9,9),L(-1.4,2.2,.6,COLD,2.2,5)],[C("fp",(0,0,0),(0,0,0),0)],fp=1,weapon="Atesgah",fx=[dict(k="flame",x=0,y=0,z=0,s=1,dt=.25)])
# 13. banner üçün: iki qəhrəman, arxada qala və sürü
scene("poster",I,.80,[H("kamran","Rifle@WalkForward",.1,.55,2.7,182,"bayil"),H("leyla","Rifle@WalkForward",.7,1.55,3.3,188,"baki74"),H("tural","Rifle@WalkForward",.4,-.5,3.5,176,"xezer"),H("elchin","Rifle@WalkForward",.4,2.6,4.0,192,"abseron12")]+back(1,9,-4.5,5.0,6.5,10),
  [L(-3,2.8,6.5,FIRE,10,13),L(4,2.8,6.5,FIRE,10,13),L(-1.2,2.4,.4,COLD,4,8),L(2.8,1.4,.8,WARM,3,7)],
  [C("a",(.75,.6,-.2),(.85,1.3,3),50),C("b",(-.5,.45,.1),(.9,1.35,3),54),C("c",(-.6,.7,-.2),(-.35,1.3,3),46)])
if __name__=="__main__":
    import sys
    for p in sys.argv[1:]: json.dump(dict(scenes=S),open(p,"w"),ensure_ascii=False,indent=0)
    print(len(S),"səhnə",sum(len(s["cams"]) for s in S),"kamera",max(len(s["actors"]) for s in S),"aktyor")
