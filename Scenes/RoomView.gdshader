shader_type canvas_item;
render_mode unshaded;

uniform sampler2D detail : filter_linear, repeat_disable;
uniform sampler2D picture : filter_linear, repeat_disable;
uniform sampler2D motion : filter_linear, repeat_disable;
uniform sampler2D steel : filter_linear, repeat_disable;
uniform sampler2D controls : filter_linear, repeat_disable;
uniform sampler2D reactor : filter_linear, repeat_disable;
uniform sampler2D beyond : filter_linear, repeat_disable;
uniform sampler2D empty_cabin : filter_linear, repeat_disable;
uniform sampler2D apparition : filter_linear, repeat_disable;
uniform sampler2D wood : filter_linear, repeat_disable;
uniform int button;
uniform float elapsed;
uniform float offset_x;
uniform int room_id;
uniform vec3 eye;
uniform vec3 hinge;
uniform mat3 cam;
uniform vec2 lens;
uniform vec2 look;
uniform float fraction;
uniform float swing;
uniform float residual;

vec3 source(vec2 st) {
    vec2 shift=(texture(motion,st).rg*255.-128.)/(8.*vec2(288.,160.));
    return texture(picture,clamp(st-fraction*shift,vec2(.001),vec2(.999))).rgb;
}

// 事故舱按世界方位取样。以泵体红灯、电控柜边框为接缝，两段侧壁均来自同次转身推理。
uniform sampler2D pipes : filter_linear, repeat_disable;
uniform sampler2D cabinet : filter_linear, repeat_disable;

vec3 alarm(vec3 ray) {
    float az=atan(ray.x,-ray.z);
    float a=abs(az);
    float h=atan(ray.y,length(ray.xz));
    vec3 col=source(vec2(.5+.45*az,.5-.60*h));
    if (a>.91 && a<1.42) {
        float u=.64-.56*(a-.93);
        vec2 st=vec2(az<0.?u:1.-u,.598-.49*h);
        col=mix(col,texture(pipes,st).rgb,smoothstep(.91,.95,a));
    }
    if (a>1.37 && a<2.15) {
        float u=.69-.80*(a-1.39);
        vec2 st=vec2(az<0.?u:1.-u,.55-.59*h);
        col=mix(col,texture(cabinet,st).rgb,smoothstep(1.37,1.41,a));
    }
    if (a>2.09) {
        // 返程面朝 +Z，屏幕向右对应世界 -X。走近门时保持两侧管线的角分辨率。
        float walk=1.-smoothstep(1.,5.47,-eye.z);
        vec2 uv=vec2(.5-.045*eye.x,.5-.038*walk)
              +vec2(.44*atan(-ray.x,ray.z),-.58*h)*(1.-.43*walk);
        col=mix(col,texture(reactor,uv).rgb,smoothstep(2.09,2.14,a));
    }
    return col;
}

float hatch_distance(vec2 p) {
    if (room_id==15) return max(abs(p.x)-.65,abs(p.y)-1.10);
    vec2 d=abs(p)-vec2(.215,.665);
    return length(max(d,vec2(0.)))+min(max(d.x,d.y),0.)-.435;
}

vec3 plate(vec2 p) {
    if (room_id==16) return texture(detail,vec2(.50,.416)+vec2(.077,-.124)*p).rgb;
    if (room_id==15) {
        vec2 wood_uv=vec2(.573,.449)+vec2(.089,-.199)*p;
        wood_uv.y=min(wood_uv.y,1.162-wood_uv.y);
        return texture(wood,wood_uv).rgb;
    }
    vec2 at=vec2(.502,.507)+p*vec2(.068,-.113);
    if (room_id==0) return texture(controls,vec2(.575,.522)+p*vec2(.085,-.162)).rgb;
    vec3 color=texture(steel,at).rgb;
    if (room_id==2) color*=vec3(1.23,.76,.56);
    return color;
}

// 世界空间盒体的五个可见面。射线先碰到舱壁、地面、天花板或端墙。
// 点与相机的相对速度由同一次求交决定。门板不再叠在一张另行缩放的背景上。
vec3 first_hit(vec3 ray, float half_width,vec3 origin) {
    float t=max(0.,origin.z)/max(.0001,-ray.z);
    if (abs(ray.x)>.0001) {
        float side=(sign(ray.x)*half_width-origin.x)/ray.x;
        if (side>0.) t=min(t,side);
    }
    if (abs(ray.y)>.0001) t=min(t,((ray.y>0.?3.22:0.)-origin.y)/ray.y);
    return origin+ray*max(t,0.);
}

// 原始机位只覆盖正向视场。边界外沿同一面延伸一小段材质，不将整条边钳成一列。
vec2 bounded_uv(vec2 uv) {
    return 1.-abs(mod(uv,2.)-1.);
}

// 停棺区的水兵位于过道右侧，单独按所在平面取样，鞋底不随地板延伸。
// 门内外共用同一个世界坐标，跨过门槛时只变换相机原点。
vec3 vault(vec3 ray,vec3 origin,sampler2D image_tex) {
    vec3 hit=first_hit(ray,2.85,origin);
    float ratio=clamp(hit.z/14.,0.,.88);
    vec2 st=bounded_uv(vec2(.5,.416)+vec2(.077,-.124)*(hit.xy-vec2(0.,1.1+.55*ratio))/(1.-ratio));
    vec3 wall=texture(image_tex,st).rgb;
    if (st.x>.58 && st.x<.82) {
        float edge=smoothstep(.58,.605,st.x)*(1.-smoothstep(.79,.82,st.x));
        vec3 rear=texture(image_tex,vec2(.59-.31*(st.x-.58),st.y)).rgb;
        vec3 side=texture(image_tex,vec2(.82+.55*(.82-st.x),st.y)).rgb;
        wall=mix(wall,mix(rear,side,smoothstep(.59,.77,st.x)),edge);
    }
    if (ray.z<-.001 && origin.z>7.05) {
        vec2 p=origin.xy+ray.xy*((7.05-origin.z)/ray.z);
        vec2 uv=vec2(.70,.915)+(p-vec2(1.36,0.))*vec2(.196,-.348);
        float torso=smoothstep(.26,.49,uv.y)*(1.-smoothstep(.53,.63,uv.y));
        float left=.65-.05*torso-.018*smoothstep(.81,.89,uv.y);
        float right=.765-.015*smoothstep(.71,.9,uv.y);
        float m=smoothstep(left-.014,left+.006,uv.x)*(1.-smoothstep(right,right+.023,uv.x));
        m*=smoothstep(.142,.19,uv.y)*(1.-smoothstep(.917,.94,uv.y));
        wall=mix(wall,texture(image_tex,uv).rgb,m);
    }
    return wall;
}

// 同一条像素射线分别与舱壁和旋转门板相交。板上的手轮跟随铰链，穿过门洞的射线才看到下一个房间。
vec3 passage(vec3 ray, vec2 uv, vec3 background) {
    float side=room_id==2 ? -1. : 1.;
    float z=side*eye.z;
    float ahead=-side*ray.z;
    float t=max(.0,z)/max(.0001,ahead);
    vec2 p=eye.xy+ray.xy*t-vec2(0.,1.1);
    float rim=hatch_distance(p);
    float feather=.002+.0015*t;
    vec3 col=background;
    if (ahead>0.) {
        vec2 field=uv+vec2(side*eye.x,-(eye.y-1.65))*.07;
        if (room_id>=5) {
            field=.5+vec2(ray.x,-ray.y)/(2.*lens*max(.01,ahead))+vec2(.04*eye.x,0.);
            if (room_id==9) field=vec2(.55,.5)+.89*(field-.5);
            if (room_id==13) field=vec2(.48,.425)+.83*(field-.5);
        }
        float next_depth=room_id==9 ? 8.95 : room_id==13 ? 7.95 : room_id==15 ? 11.95 : 4.45;
        float aperture=room_id>=5 ? next_depth/(next_depth+max(z,0.)) : 1./(1.+.29*max(z,0.));
        vec3 inside=texture(beyond,.5+(field-.5)*aperture).rgb;
        if (room_id==15 && rim<.105) inside=vault(ray,eye+vec3(0.,0.,12.),beyond);
        if (rim<.105) {
            vec3 edge=plate(vec2(.699,clamp(p.y,-1.,1.)));
            float bevel=.28+1.05*exp(-abs(rim-.058)*62.);
            col=mix(col,edge*bevel,1.-smoothstep(.085,.105,rim));
            col=mix(inside,col,smoothstep(-.022-feather,-.022+feather,rim));
        }
    }
    vec2 along=vec2(cos(swing),-sin(swing));
    vec2 normal=vec2(-along.y,along.x);
    vec2 origin=eye.xz-hinge.xz;
    float denom=dot(ray.xz,normal);
    float offset=dot(origin,normal);
    if (abs(denom)>.0001) {
        float hit=(sign(offset)*.06-offset)/denom;
        vec2 q=vec2(dot(origin+hit*ray.xz,along)-.65,eye.y+ray.y*hit-1.1);
        float sdf=hatch_distance(q);
        // 向里开启时门板在端墙背后，仅从门洞内可见。
        bool through=room_id>=5 && ahead>0. && rim<-.022;
        if (hit>0. && (hit<t+.1 || through) && sdf<feather) {
            vec3 paint=plate(vec2(sign(offset)*q.x,q.y))*(.60+.40*cos(swing));
            paint*=.78+.22*(1.-smoothstep(-.045,-.01,sdf));
            col=mix(col,paint,1.-smoothstep(-feather,feather,sdf));
        }
    }
    // 锁边的截面。门板侧向掠过相机时仍有厚度。
    float dx=dot(ray.xz,along);
    if (abs(dx)>.0001) {
        float h=(1.30-dot(origin,along))/dx;
        float y=eye.y+h*ray.y-1.1;
        float bevel=1.;
        // 两端圆弧由局部射线和圆柱相交得到，不能把锁边截断成直角。
        if (room_id!=15 && abs(y)>.665) {
            float sy=sign(y);
            vec2 start=vec2(dot(origin,along)-.865,eye.y-1.1-sy*.665);
            vec2 dir=vec2(dx,ray.y);
            float aa=dot(dir,dir);
            float bb=dot(start,dir);
            float disc=bb*bb-aa*(dot(start,start)-.435*.435);
            h=disc>0.?(-bb-sqrt(max(disc,0.)))/aa:-1.;
            vec2 arc=start+h*dir;
            if (arc.x<0. || arc.y*sy<0.) h=-1.;
            y=eye.y+h*ray.y-1.1;
            bevel=mix(.25,1.,clamp(arc.x/.435,0.,1.));
        }
        float depth=(offset+h*denom)/.06;
        if (h>0. && (h<t || (room_id>=5 && rim<-.022 && ahead>0.)) && abs(depth)<1. && dx<0.) {
            vec3 edge=texture(steel,vec2(.452+.007*depth,.507-.113*y)).rgb;
            float seal=smoothstep(.12,.23,abs(depth));
            float shine=exp(-abs(abs(depth)-.83)*17.);
            float light=bevel*(.19+.50*seal+.85*shine);
            col=edge*light*(room_id==2 ? vec3(1.4,.74,.46) : vec3(1.));
        }
    }
    return col;
}

// 正前方保留原图比例。随水平视角收窄取景范围，整幅图线性移动，避免边缘拉成色带。
vec2 frame_uv(vec2 screen,vec2 center,float scale) {
    vec2 turn=clamp(look*vec2(1.5,1.4),vec2(-1.),vec2(1.));
    vec2 shift=turn*vec2(.29,.23)+vec2(.04*offset_x,0.);
    center=clamp(center+shift,vec2(.26),vec2(.74));
    float span=min(scale,1.-2.*max(abs(center.x-.5),abs(center.y-.5)));
    return center+span*(screen-.5);
}

vec3 corridor(vec3 ray,vec2 screen) {
    if (room_id==16) {
        float light=dot(source(vec2(.48,.15)),vec3(.21,.72,.07));
        return passage(ray,screen,vault(ray,eye,detail)*(.94+.085*light));
    }
    vec2 center=vec2(.50,.49), unit=vec2(.072,-.129);
    float anchor=5.54;
    float half_width=1.65;
    if (room_id==13 || room_id==10) {
        center=vec2(.485,.55); unit=vec2(.106,-.168);
        anchor=room_id==10 ? 6.95 : 4.75;
        half_width=1.42;
    }
    if (room_id==15) {
        center=vec2(.573,.449); unit=vec2(.089,-.199);
        anchor=9.5;
        half_width=2.55;
    }
    vec3 hit=first_hit(ray,half_width,eye);
    float ratio=clamp(hit.z/anchor,0.,.86);
    vec2 st=center+unit*(hit.xy-vec2(0.,1.1+.55*ratio))/(1.-ratio);
    // 病房上边缘只有一排顶板。越过图像边界时重复顶板或地面，避免倒映出门窗。
    if (room_id==15) {
        if (st.y<.085) st.y=.085*bounded_uv(st/.085).y;
        if (st.y>1.) st.y=1.-.185*bounded_uv((st-1.)/.185).y;
    }
    st=bounded_uv(st);
    vec3 wall;
    if (room_id==15) wall=texture(wood,st).rgb;
    else if (room_id==9) wall=texture(reactor,st).rgb;
    else wall=texture(empty_cabin,st).rgb;
    return passage(ray,screen,wall);
}

// 模型的前进基线较短。相邻帧取样后，按玩家比模型多走的距离补上近处地面和管线的视差。
vec2 walk_view(vec3 ray,vec2 center,float scale) {
    // 水兵所在的中央区域按同一纵深投影，避免手臂和腿被铺位、地面的折线切开。
    float front=max(.1,-ray.z);
    float far_z=max(1.,eye.z);
    float near_z=max(.2,eye.z-first_hit(ray,1.65,eye).z);
    float side=smoothstep(.55,1.55,abs(ray.x)/front);
    float depth=mix(far_z,near_z,.48*side);
    vec2 delta=ray.xy/front*(depth/max(.1,depth+residual));
    return bounded_uv(center+scale*vec2(delta.x,-delta.y)/(2.*lens)+vec2(.04*offset_x,0.));
}

vec3 memory_view(vec3 ray,vec2 screen) {
    if (room_id>=5 && room_id<=7) {
        // 原始群像直接提供轮廓和五官，把模型的蒸汽与灯光保留在人物外围。
        float t=smoothstep(0.,1.8,elapsed);
        vec2 center=room_id==7 ? vec2(.373,.535) : vec2(.462,.555);
        vec2 st=frame_uv(screen,center,(room_id==7 ? .63 : .72)-.085*t);
        vec3 ref=texture(detail,st).rgb;
        float clouds=smoothstep(.575,.632,st.x)*(1.-smoothstep(.42,.62,st.y));
        return mix(ref,source(st),.85*clouds);
    }
    vec2 st=frame_uv(screen,vec2(.5),1.);
    if (room_id==18) st=frame_uv(screen,vec2(.54+.036*offset_x,.488),.86);
    if (room_id==14 || room_id==19) st=frame_uv(screen,vec2(.48,.425),.83);
    if (room_id==8) st=walk_view(ray,vec2(.5),1.);
    if (room_id==12) st=walk_view(ray,vec2(.55,.5),.89);
    vec3 col=source(st);
    if (room_id==19) {
        float mask=1.-smoothstep(.078,.129,abs(st.x-.321));
        col=mix(col,texture(apparition,st).rgb,mask);
    }
    if (room_id==18 && button!=0) {
        vec2 key=button<0 ? vec2(.569,.62) : vec2(.719,.62);
        float r=length((st-key)*vec2(1.,.72));
        vec3 hue=button<0 ? vec3(.16,.99,.64) : vec3(1.,.26,.11);
        col+=hue*(.55+.18*sin(TIME*5.))*exp(-abs(r-.046)*360.);
    }
    if (room_id==8 || room_id==12 || room_id==13 || room_id==14 || room_id==16) {
        float blue=smoothstep(.04,.43,col.b-col.r);
        col+=vec3(.01,.12,.21)*blue*(.55+.35*sin(st.y*29.+TIME*5.)+.1*sin(TIME*13.));
    }
    if (room_id==9 || room_id==10 || room_id==13) {
        // 低头再抬眼时先看见远门，整座舱室从同一相机向前运动。
        float phase=room_id==9 ? (elapsed-2.68)/.70 :
                    room_id==13 ? (elapsed-1.80)/.64 : (6.05-eye.z)/.9;
        float wipe=phase-st.y+.04*sin(st.x*24.+elapsed*4.);
        if (phase>-.10) col=mix(col,corridor(ray,screen),smoothstep(-.08,.08,wipe));
        col+=vec3(.06,.20,.29)*exp(-abs(wipe)*32.);
    }
    if (room_id==16) col=corridor(ray,screen);
    if (room_id==15) {
        float t=smoothstep(.1,.48,elapsed);
        col=mix(col,corridor(ray,screen),t);
    }
    return col*mix(.68,1.,smoothstep(0.,.22,elapsed));
}

void fragment() {
    vec3 ray=cam*vec3((UV-.5)*2.*lens*vec2(1.,-1.),-1.);
    vec3 color;
    float alpha=1.;
    if (room_id==-2) {
        color=vec3(0.); alpha=0.;
    } else if (room_id==-1) {
        vec2 wall=eye.xy+ray.xy*max(0.,eye.z)/max(.001,-ray.z)-vec2(0.,1.1);
        color=passage(ray,UV,plate(wall));
        // 只替换门板附近，外侧保留运动的铺位，避免双门和水兵重现。
        float edge=max(abs(wall.x)-.86,abs(wall.y)-1.21);
        alpha=1.-smoothstep(.01,.18,edge)*smoothstep(1.48,1.63,eye.z);
        alpha*=1.-smoothstep(1.73,1.85,eye.z);
    } else if (room_id>=5) {
        color=memory_view(ray,UV);
    } else if (room_id==2) {
        color=alarm(ray);
        float transition=(1.-smoothstep(2.1,4.8,-eye.z))*smoothstep(.01,.55,ray.z);
        vec2 p=eye.xy+ray.xy*max(.0,-eye.z)/max(.001,ray.z)-vec2(0.,1.1);
        vec3 bulk=plate(vec2(-p.x,p.y));
        float patch=1.-smoothstep(.12,.55,hatch_distance(p));
        if (transition>0.) color=mix(color,passage(ray,UV,mix(color,bulk,patch)),transition);
    } else {
        vec2 tilt=clamp(look,vec2(-1.),vec2(1.));
        float scale=1.+1.1*max(abs(tilt.x),abs(tilt.y));
        vec2 uv=(UV-.5)/scale+.5+.48*(1.-1./scale)*clamp(tilt*1.9,vec2(-1.),vec2(1.));
        color=source(uv);
        if (room_id==3) {
            // 电台近景对准收发机的旋钮和听筒，避免只看见海图桌。
            float inspect_radio=smoothstep(.31,.41,-tilt.x);
            vec2 radio=vec2(.192,.560)+(UV-.5)*vec2(.382,.462);
            vec2 console=mix(vec2(.61,.55)+(uv-.5)*.72,radio,smoothstep(.10,.78,-tilt.x));
            color=mix(color,texture(controls,console).rgb,inspect_radio);
        }
        if (room_id==0 && ray.z<0.) {
            // 指挥室出口用同一张参考图校正门框，先对齐门心和大小再换到局部取样。
            float a=1.-smoothstep(2.28,4.05,eye.z);
            vec2 wall=eye.xy+ray.xy*max(eye.z,0.)/max(.01,-ray.z)-vec2(0.,1.1);
            // 两个机位先以门心和边框配准，只在一条窄带内切换采样源。
            vec2 span=vec2(.129,-.239)+clamp(3.25-eye.z,-.9,1.45)*vec2(.010,-.020);
            vec2 st=mix(uv,vec2(.582,.574)+span*wall,a);
            // 机位外延时把取样压回有效区，防止最外一列像素拉成水平条纹。
            vec2 d=st-.5;
            st=.5+sign(d)*(min(abs(d),vec2(.28))+.214*tanh(max(abs(d)-.28,vec2(0.))/.214));
            color=source(st);
            float region=1.-smoothstep(2.05,2.27,eye.z);
            if (region>0.) color=mix(color,passage(ray,UV,plate(wall)),region);
        }
    }
    COLOR=vec4(color,alpha);
}
