#include <math.h>
// teksturalı çəkiliş: uv - üçbucaq x 3 x 2, tex - th x tw x 3 (0..1, xətti), gl - parıltı, met - metallik
void rast2(int W,int H,float f,const float*v,const float*nr,const int*t,const float*uv,int nt,const float*tex,int tw,int th,float gl,float met,const float*L,float*z,float*img){
 for(int i=0;i<nt;i++){const float*a=v+3*t[3*i],*b=v+3*t[3*i+1],*c=v+3*t[3*i+2];if(a[2]<0.03f||b[2]<0.03f||c[2]<0.03f)continue;
  float ax=W*.5f+f*a[0]/a[2],ay=H*.5f-f*a[1]/a[2],bx=W*.5f+f*b[0]/b[2],by=H*.5f-f*b[1]/b[2],cx=W*.5f+f*c[0]/c[2],cy=H*.5f-f*c[1]/c[2];
  float ar=(bx-ax)*(cy-ay)-(by-ay)*(cx-ax);if(fabsf(ar)<1e-6f)continue;
  int x0=floorf(fminf(ax,fminf(bx,cx))),x1=ceilf(fmaxf(ax,fmaxf(bx,cx))),y0=floorf(fminf(ay,fminf(by,cy))),y1=ceilf(fmaxf(ay,fmaxf(by,cy)));
  if(x0<0)x0=0;if(y0<0)y0=0;if(x1>W)x1=W;if(y1>H)y1=H;
  const float*na=nr+3*t[3*i],*nb=nr+3*t[3*i+1],*nc=nr+3*t[3*i+2],*q=uv+6*i;
  for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){float px=x+.5f,py=y+.5f;float w0=((bx-px)*(cy-py)-(by-py)*(cx-px))/ar,w1=((cx-px)*(ay-py)-(cy-py)*(ax-px))/ar,w2=1-w0-w1;
   if(w0<0||w1<0||w2<0)continue;float iz=w0/a[2]+w1/b[2]+w2/c[2];int k=y*W+x;if(iz<=z[k])continue;z[k]=iz;
   float zz=1/iz,p0=w0/a[2]*zz,p1=w1/b[2]*zz,p2=w2/c[2]*zz;float n[3];for(int j=0;j<3;j++)n[j]=p0*na[j]+p1*nb[j]+p2*nc[j];float m=sqrtf(n[0]*n[0]+n[1]*n[1]+n[2]*n[2])+1e-9f;
   float vx=(px-W*.5f)/f,vy=-(py-H*.5f)/f,vm=sqrtf(vx*vx+vy*vy+1);for(int j=0;j<3;j++)n[j]/=m;if(n[0]*vx+n[1]*vy+n[2]>0)for(int j=0;j<3;j++)n[j]=-n[j];
   float u=p0*q[0]+p1*q[2]+p2*q[4],w=p0*q[1]+p1*q[3]+p2*q[5];u-=floorf(u);w-=floorf(w);int tx=(int)(u*tw)%tw,ty=(int)((1-w)*th)%th;if(tx<0)tx=0;if(ty<0)ty=0;const float*A=tex+3*(ty*tw+tx);
   float d=n[0]*L[0]+n[1]*L[1]+n[2]*L[2];d=d>0?d:0;float amb=.38f+.22f*n[1];
   float dv=(n[0]*vx+n[1]*vy+n[2])/vm;float rx=vx/vm-2*dv*n[0],ry=vy/vm-2*dv*n[1],rz=1/vm-2*dv*n[2];float rl=rx*L[0]+ry*L[1]+rz*L[2];float s=rl>0?powf(rl,8+60*gl)*gl*1.4f:0;float env=(.30f+.34f*ry)*gl;float fr=powf(1+dv<0?0:1+dv,4)*.35f*gl;
   float tint[3]={1.05f,.97f,.88f},sky[3]={.75f,.88f,1.05f};
   for(int j=0;j<3;j++){float base=A[j];img[3*k+j]=base*(1-met*.6f)*(amb*sky[j]+1.25f*d*tint[j])+(met*(base*1.6f+.05f)+(1-met)*.06f)*(env*sky[j]*2.2f+s*tint[j]*3)+fr*sky[j]*.25f;}}}
}
