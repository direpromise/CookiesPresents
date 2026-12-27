# Bake the two special wraps from scratch. Run once after changing the designs.
# Windows PowerShell 7. These textures are embedded in CookiesPresents.dll.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using static System.Math;

public static class WrapArt {
    static int Cell(double v) => (int)Floor(v);
    static double Frac(double a) => a-Floor(a);
    static double Clamp(double a) => Max(0,Min(1,a));
    static double Rand(int x, int y, int salt=0) {
        unchecked {
            uint k=(uint)(x*357239+y*133733+salt*9737339);
            k^=k>>16; k*=0x7feb352d; k^=k>>15; k*=0x846ca68b; k^=k>>16;
            return k/4294967296.0;
        }
    }
    static int RGB(double r,double g,double b) =>
        ((int)Min(255,Max(0,r))<<16) | ((int)Min(255,Max(0,g))<<8) | (int)Min(255,Max(0,b));
    static int Mix(int a,int b,double f) {
        f=Clamp(f);
        double g=1-f;
        return RGB((a>>16)*g+(b>>16)*f, ((a>>8)&255)*g+((b>>8)&255)*f, (a&255)*g+(b&255)*f);
    }
    static int Scale(int a,double t) => RGB((a>>16)*t,((a>>8)&255)*t,(a&255)*t);
    static int Ramp(int[] p,double t) {
        double n=Clamp(t)*(p.Length-1);
        int i=Min((int)n,p.Length-2);
        return Mix(p[i],p[i+1],n-i);
    }
    static readonly int[] satin = {0x34476b,0x779abc,0xbadaf2,0xf8feff,0xcce8f9,0x83abd0,0x546b97,0x96bad4,0xebfaff};
    static readonly int[] gems = {0x36404a,0x293851,0x657da2,0xc7ddf5,0xffffff,0xf5f6ff,0xebf8ff,0xffffff};

    // A cut brilliant with an eight-fold table, individual flashes on the
    // crown and a dark polished seat. No external texture or game artwork.
    static int Brilliant(double x, double y, int i, int j, int side) {
        double r = x*x+y*y;
        if (r>1.04) return 0x263046;
        if (r>.922) return x+y<0 ? 0xe3f4ff : 0x334769;
        double seed=Rand(i,j,side+5);
        double turn=Atan2(y,x)*4/PI + seed*1.39 + 6;
        int cut=Cell(turn);
        double ray=Frac(turn);
        double l=Rand(i*5+cut,j,side+2);
        double bevel=Abs(ray-.5);
        if (r<.137+bevel*.14) {
            if (r<.06) return seed<.26?0xb7c2d2:0xffffff;
            return l<.28 ? 0x9ca8ba:0xf6fdff;
        }
        int shade;
        if (r<.305+bevel*.32)shade=l<.39?1:l<.69?6:4;
        else if(r>.83-.56*bevel)shade=l<.30?7:l<.52?1:3;
        else shade=ray>.46?(l<.55?4:2):(l<.55?2:7);
        int color=gems[shade];
        if (ray<.095 || seed>.77 && r<.55) color=0xffffff;
        if (seed<.23&&shade>=3)color=Mix(color,0xbbdcff,.28);
        if (seed>.82&&shade>=3)color=Mix(color,0xe8e2ff,.45);
        if (x<-.23 && y<-.15 && l>.52)color=0xffffff;
        return color;
    }

    static int Pave(double u,double v,int part,int panel) {
        double p = Min(u,1-u);
        double q = Min(v,1-v);

        double dy=part==0?.045:part==1?.132:.032;
        double y0=part==0?.072:part==1?.171:.072;
        double x=(p-.059)/.034;
        double y=(part==2?q-y0:v-y0)/dy;
        int j=Cell(y+.5);
        double xshift=(j&1)==0?0:.5;
        int i=Cell(x+1.5-xshift);
        double xd=(x+1-i-xshift)*2;
        double yd=(y-j)*1.8;
        double best=xd*xd+yd*yd;
        if(Abs(yd)>.56){
            int near=j+(yd<0?-1:1);
            double dx=xd+(xd<0?1:-1);
            double hy=(y-near)*1.8;
            if (dx*dx+hy*hy < best) {
                i = Cell(x+1.5-((near&1)==0?0:.5));
                xd=dx;yd=hy;j=near;
            }
        }
        int cut=Brilliant(xd,yd,i+(u>.5?31:0),j,panel+part*4);
        // Tiny neighboring stones catch different amounts of light.
        double tilt=Rand(i,j,panel+116);
        return Scale(cut,.80+.36*tilt);
    }

    static int Foil(double x,double y) {
        // White piping, a bevel and a long cool reflection on woven silver.
        double a=Abs(x);
        if(a>.94)return 0x374563;
        if(a>.85)return 0xf3fdff;
        if(a>.79)return 0x64749d;
        if(a>.72)return 0xc8eafa;
        double fold=.50+.21*Cos(x*3.85+y*3.6)+.13*Sin(y*6.7-1.4*x)+.092*x;
        int c=Ramp(satin,fold);
        double light=Max(0,1-Abs(Frac(.96*y+.26*x+.24)-.5)*19);
        return Mix(Mix(c,0xb4d7f9,.14),0xffffff,light*light*.87);
    }

    static int Camo(double u,double v,int part,int panel) {
        double s=(u-.5)/.113;
        double du=Min(u,1-u),dv=Min(v,1-v);
        bool cross=part==2 && Abs(v-.5)<Abs(u-.5);
        if(cross)s=(v-.5)/.113;
        if (Abs(s)<1.01) return Foil(s,cross?u:v);
        double border=Min(du,dv*(part==0?.72:part==1?.224:1.0));
        if(border<.013)return 0xc0deed;
        if(border<.024)return 0x536384;
        if(border<.029)return 0xf9ffff;
        if(border<.039||Abs(s)<1.083)return 0x263043;
        return Pave(u,v,part,panel);
    }

    static readonly int[] question={ 0x7e,0xff,0xc3,0x03,0x07,0x1e,0x38,0x38,0x00,0x38,0x38 };
    static bool Mark(int x,int y) => x>=0 && x<8 && y>=0 && y<question.Length && (question[y]&(128>>x))!=0;
    static int Signal(double x,double y,int part,int panel) {
        double h=part==0?.74:part==1?.22:1;
        int row=Cell(y*64*h), pixel=Cell(x*80);
        double j=Rand(row,panel,16);
        double slip=j>.83 ? .032*(Rand(row,12)-.5)*2 : 0;
        double s=x-.5+slip;
        if(part==2 && Abs(y-.5)<Abs(s))s=y-.5;
        int col=0x100e2d;
        double dist=Abs(s);
        int cell=Cell((x+.07*row)*11);
        double v=Rand(cell,row,panel+72);
        col=Mix(0x100b22,0x393063,.13+.44*v);
        if((pixel+42)%9==0 && row%4==0)col=0x5e4d91;
        // Offset channel echoes and small packets in the dark part of the wrap.
        double density=Rand(row,panel,3);
        if(density>.57 && v>.54){
            int color=v>.87?0x08efff:v>.73?0xff1677:0x7657ff;
            col=Mix(col,color,density>.90?.92:.53);
            if(Frac(x*90)<.2 && density<.86)col=0x230f49;
        }
        if(v>.88 && Frac(y*64*h)<.23)col=0x8874ff;
        if(dist<.163 && dist>.123)col=s<0?0x083b69:0x5c103e;
        if(dist<.132)col=s<0?0x03fdff:0xff157c;
        if(dist<.097)col=0x121337;
        if(dist<.081)col=Mix(0x682df8,0xb474ff,.47+.42*Cos(64*s));
        if(dist<.052)col=Mix(0xf9ffff,0x61faff,.61+.29*Sin(y*37));
        if(dist<.009)col=0xcfddff;
        if(part==1 && (y>.86 || y<.078))
            col=y>.96?0x110926:dist<.09?0xe7faff:v>.85?0x14102c:x>.53?0xfe2180:0x1cdafc;
        if(part==0){
            // A pixel question mark with displaced red and cyan channels.
            double u=(x-.5)*34, w=(y-.485)*25.2;
            if(Abs(w)<7.35 && Abs(u)<6.18){
                col=0x080a21;
                if(Abs(w)>6.75||Abs(u)>5.65)
                    col=Abs(w)>4.75 && Abs(u)>3.80?(x>.5?0xff1c9f:0x13faff):0x1b1847;
                int yy=Cell(w+5.5);
                int xx=Cell(u+4+((yy==4 || yy==8) ? .52 : 0));
                if(Mark(xx+1,yy))col=0x03efff;
                if(Mark(xx-1,yy))col=0xff1571;
                if(Mark(xx,yy))col=yy==4?0x15f2ff:yy>7?0xfdcefd:0xeaffff;
            }
            if(y>.95)col=y<.978 ? v>.28?0x6335ff:0x07d6ff:0x120836;
        }
        return Scale(col,Frac(y*32*h)<.17?.81:1);
    }

    // Coordinates are in the original 1024-unit PresentTex layout. One side is
    // upside down and the four narrow lid islands are all rotated by 90 degrees.
    static int Sample(double x,double y,bool ice) {
        double u,v;
        int part,panel;
        if(y>=517 && x<915){
            panel=x<232?0:x<460?1:x<688?2:3;
            double center=panel==0?116:panel==1?346:panel==2?574:801;
            u=.5+(x-center)/228;
            v=(y-518)/506;
            if(panel==0){u=1-u;v=1-v;}
            part=0;
        }else if(x<171||x>=491&&x<663){
            part=1;
            bool left=x<=171;
            panel=(left?0:2)+(y>262?1:0);
            u=(y-(y>262?262:10))/252;
            v=left?1-x/171:(x-492)/171;
            if(panel==1||panel==2)u=1-u;
        }else if((x>686 && x<947 && y>254)||(x>231 && (x<470 || (x<491 && y>254)))){
            part=2;
            panel=x>686?0:1;
            u=panel==0?(x-688)/259:(x-232)/238;
            v=panel==0?(y-254)/263:(y-17)/237;
        }else{
            // Continuous foil on the knot and folded loops of the bow.
            double wave=Frac((x*.66+y*.33)/53);
            if(ice)return Ramp(satin,.16+.67*(.5+.5*Sin(wave*PI*2)));
            return wave<.13?0xf4fcff:wave<.38?0x19e4ff:wave<.51?0x4e45dc:wave<.73?0xff1a93:0x9d58ff;
        }
        return ice?Camo(u,v,part,panel):Signal(u,v,part,panel);
    }

    public static byte[] Paint(bool ice,int size) {
        var buf=new byte[size*size*4];
        System.Threading.Tasks.Parallel.For(0,size,new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=4},y=>{
            for(int x=0;x<size;x++){
                int r=0,g=0,b=0;
                for(int k=0;k<4;k++){
                    int a=Sample((x+.25+.5*(k%2))*1024/size,(y+.25+.5*(k/2))*1024/size,ice);
                    r+=a>>16; g+=(a>>8)&255; b+=a&255;
                }
                int i=4*(x+y*size);
                buf[i]=(byte)(b/4);buf[i+1]=(byte)(g/4);buf[i+2]=(byte)(r/4);buf[i+3]=255;
            }
        });
        return buf;
    }
}
'@
foreach($name in 'diamond','glitch') {
    $size=if($name -eq 'diamond'){1024}else{512}
    $pixels=[WrapArt]::Paint(($name -eq 'diamond'),$size)
    $format=[Drawing.Imaging.PixelFormat]::Format32bppArgb
    $bitmap=[Drawing.Bitmap]::new($size,$size,$format)
    try {
        $data=$bitmap.LockBits([Drawing.Rectangle]::new(0,0,$size,$size),[Drawing.Imaging.ImageLockMode]::WriteOnly,$format)
        try { [Runtime.InteropServices.Marshal]::Copy($pixels,0,$data.Scan0,$pixels.Length) }
        finally { $bitmap.UnlockBits($data) }
        $bitmap.Save((Join-Path $PSScriptRoot "$name.png"),[Drawing.Imaging.ImageFormat]::Png)
    } finally { $bitmap.Dispose() }
}
