shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, depth_test_disabled, depth_draw_never, shadows_disabled;

uniform sampler2D scene_depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D backward_flow : repeat_disable, filter_linear;
uniform float subframe;
uniform sampler2D model_frame : source_color, repeat_disable, filter_linear;
uniform sampler2D ward : source_color, repeat_disable, filter_linear;
uniform sampler2D desk : source_color, repeat_disable, filter_linear;
uniform sampler2D hatch : source_color, repeat_disable, filter_linear;
uniform sampler2D cabin : source_color, repeat_disable, filter_linear;
uniform sampler2D wake_view : source_color, repeat_disable, filter_linear;
uniform sampler2D bedding : source_color, repeat_disable, filter_linear;
uniform float rise = 1.;
uniform sampler2D start : source_color, repeat_disable, filter_linear;
uniform mat3 rotation_delta;
uniform vec3 translation;
uniform vec2 half_view;
uniform bool guide_only;
uniform bool ready;
uniform bool changed;
uniform bool collected;
uniform bool photo_taken;
uniform bool opening;
uniform bool inside;
uniform vec3 exit_origin;
uniform bool raw_frame;
uniform mat4 leaf_inverse;
uniform mat4 paper_inverse;
uniform mat4 photo_inverse;
const vec2 size = vec2(832.0,464.0);

void vertex() {
    POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

// 将同一张生成图上的四个角点双线性映射到剧情物的局部坐标。
vec3 patch(sampler2D img, vec2 uv, vec4 top, vec4 bottom) {
    vec4 row = mix(top,bottom,clamp(uv.y,0.,1.));
    return texture(img,mix(row.xy,row.zw,clamp(uv.x,0.,1.))/size).rgb;
}

vec3 document(vec3 col, vec3 p, mat4 inv, vec2 extent, vec4 a, vec4 b) {
    vec2 uv = (inv * vec4(p,1.)).xz / extent + .5;
    float edge = max(abs(uv.x-.5),abs(uv.y-.5));
    if (edge > .5) return col * (.68+.32*smoothstep(.50,.56,edge));
    return patch(desk,uv,a,b);
}

// 只有桌面区内的物品按拾取状态分别显隐，位置、朝向来自实际节点。
vec3 table(vec3 p) {
    vec2 uv = (p.xz-vec2(1.88,-1.2))/vec2(1.6,.9)+.5;
    if (p.y < .848) {
        float u = abs(p.x-1.88)>.745 ? uv.y : uv.x;
        if (p.y>.795) return texture(desk,vec2(.65,.586)).rgb;
        return patch(desk,vec2(u,1.-p.y/.80),vec4(121,49,345,259),vec4(139,260,344,462))*.68;
    }
    vec3 col = patch(desk,uv,vec4(625,163,707,163),vec4(609,250,822,248)) * (1.16-.42*uv.x);
    if (!collected) col = document(col,p,paper_inverse,vec2(.21,.297),
        vec4(400,44,578,95),vec4(240,124,422,174));
    if (!photo_taken) col = document(col,p,photo_inverse,vec2(.22,.16),
        vec4(435,133,613,175),vec4(372,189,559,239));
    return col;
}

// 只采样模型生成的观测，白盒仅提供深度。超出近景视野的区域借用远景。
vec3 room(vec3 p) {
    // 床面只从换门参考图取无人被褥，侧面用床单下垂区。坐标对应现有 HospitalBed。
    if (p.x >= -2.44 && p.x <= -1.06 && p.z >= .23 && p.z <= 2.67 && p.y > .015) {
        vec2 uv = clamp((p.xz-vec2(-2.43,.25))/vec2(1.36,2.4),vec2(0.),vec2(1.));
        if (p.y > 1. && p.z > 2.5) return texture(bedding,vec2(.47,.589)).rgb;
        if (p.y >= .805) {
            return patch(bedding,uv,vec4(293,310,535,310),vec4(207,463,600,463));
        }
        vec2 side = vec2(mix(.644,.704,1.-p.y/.81),mix(.82,.985,uv.y));
        return texture(bedding,side).rgb * (.26+.68*smoothstep(.1,.8,p.y));
    }
    if (p.y<.02) {
        vec2 uv = abs(fract(p.xz*.5)*2.-1.);
        float shade = smoothstep(0.,.6,min(p.z+4.,3.-abs(p.x)));
        float distance_desk=length(max(abs(p.xz-vec2(1.88,-1.2))-vec2(.75,.42),vec2(0.)));
        return texture(ward,(vec2(569,406)+uv*vec2(41,45))/size).rgb*(.6+.4*shade)*(.45+.55*smoothstep(0.,.55,distance_desk));
    }
    if (p.y>3.17) {
        vec2 uv=abs(fract(p.xz/3.)*2.-1.);
        return texture(start,(vec2(320,2)+uv*vec2(210,40))/size).rgb;
    }
    if (p.x < -2.8) return patch(start,vec2((4.-p.z)/8.,1.-p.y/3.2),
        vec4(2,0,250,26),vec4(2,440,237,306));
    if (p.x>2.8) return patch(start,vec2((p.z+4.)/8.,1.-p.y/3.2),
        vec4(565,26,831,0),vec4(565,227,831,279));
    // 门框和静止门扇取同一投影平面，防止把凸出的轮缘再次采样为一只手轮。
    float x=p.x;
    vec2 uv = vec2(476.+clamp(x,-.65,.65)*110.,clamp(322.-p.y*117.,1.,320.));
    if (x<-.65) uv.x=mix(189.,404.5,(x+3.)/2.35);
    if (x>.65) uv.x=mix(547.5,623.,(x-.65)/2.35);
    vec3 col=texture(ward,uv/size).rgb;
    if (changed) {
        float sy=365.-p.y*143.;
        vec2 h=vec2(466.+x*141.,max(sy,0.));
        vec3 steel=texture(hatch,h/size).rgb;
        float blend=1.-smoothstep(1.08,1.30,abs(x));
        col=mix(col,steel,blend*smoothstep(-40.,1.,sy));
    }
    return col;
}

// 全景使用原始参考图生成的连续观测，光流只在相邻机位之间做单源补偿。
uniform sampler2D ward_color : source_color, repeat_disable, filter_linear;
uniform sampler2D ward_flow : repeat_disable, filter_linear;
uniform float ward_sub;
uniform float ward_index;
uniform int ward_mode;
uniform vec4 ward_pose;

float side_of(vec2 p, vec2 a, vec2 b) {
    vec2 e=b-a;
    return dot(p-a,normalize(vec2(-e.y,e.x)));
}

float quad(vec2 p, vec2 a,vec2 b,vec2 c,vec2 d) {
    float edge=min(min(side_of(p,a,b),side_of(p,b,c)),min(side_of(p,c,d),side_of(p,d,a)));
    return smoothstep(-3.,0.,edge);
}

vec3 observation(vec2 uv) {
    float x=ward_pose.x, z=ward_pose.y;
    float yaw=ward_pose.z, pitch=ward_pose.w;
    vec2 center=vec2(.5);
    float zoom=1.;
    if (ward_mode==1) {
        float turn=clamp(yaw/25.,-1.,1.);
        float down=clamp(pitch/20.,-1.,1.);
        zoom=1.+.12*abs(turn)+.22*abs(down)+.12*smoothstep(40.,58.,ward_index);
        center+=vec2(.067*turn,.132*down);
    } else if (ward_mode==3) {
        float approach=smoothstep(-.1,2.52,-z);
        zoom=1.36+.09*approach+.17*clamp(x,0.,1.6);
        center=vec2(.55+.038*clamp(x,0.,1.7)+.003*yaw,.422-.069*approach+.001*pitch);
    } else {
        zoom=1.03+clamp((pitch-15.)*.014,0.,.38);
        center=vec2(.5+.001*(yaw-15.),.5-.30*(zoom-1.));
    }
    vec2 margin=vec2(.5/zoom);
    vec2 st=(uv-.5)/zoom+clamp(center,margin,1.-margin);
    vec2 shift=(texture(ward_flow,st).rg*255.-128.)/(8.*size*.5);
    vec3 col=texture(ward_color,st-ward_sub*shift).rgb;
    // 拾取时锁定标定过的桌面近景。两件物品各自跟随剧情状态。
    if (ward_mode==2 && collected) {
        vec2 q=st*size;
        col=texture(desk,st).rgb;
        float paper=quad(q,vec2(393,32),vec2(596,86),vec2(487,190),vec2(204,131));
        float photo=quad(q,vec2(435,132),vec2(612,175),vec2(558,239),vec2(371,188));
        float shadow=quad(q,vec2(432,127),vec2(621,171),vec2(561,249),vec2(362,193));
        vec2 wood=vec2(630.+.25*(q.x-200.),171.+.27*(q.y-50.));
        vec3 surface=texture(desk,wood/size).rgb*(1.48-.001*q.x);
        paper=max(paper,quad(q,vec2(471,98),vec2(583,94),vec2(519,164),vec2(451,171)));
        col=mix(col,surface,photo_taken ? max(paper,shadow) : paper*(1.-photo));
    }
    return col;
}

void fragment() {
    if (ward_mode>0 && !guide_only && !raw_frame) {
        ALBEDO = rise < .001 ? texture(wake_view,SCREEN_UV).rgb : observation(SCREEN_UV);
    } else {
    float z=textureLod(scene_depth,SCREEN_UV,0.).r;
    vec3 ndc=vec3(SCREEN_UV*2.-1.,z);
    #if CURRENT_RENDERER == RENDERER_COMPATIBILITY
        ndc.z=z*2.-1.;
    #endif
    vec4 view=INV_PROJECTION_MATRIX*vec4(ndc,1.);
    vec3 v=view.xyz/view.w;
    vec3 p=(INV_VIEW_MATRIX*vec4(v,1.)).xyz;
    vec3 ray=mat3(INV_VIEW_MATRIX)*v;
    vec2 uv=.5+.5*ray.xy/(max(.01,-ray.z)*half_view);
    vec3 col;
    bool fixed_object=false;
    vec3 q=(leaf_inverse*vec4(p,1.)).xyz;
    float rim=length(max(abs(p.xy-vec2(0.,1.1))-vec2(.21,.625),vec2(0.)));
    if (inside || p.z < -4.18) {
        col=texture(cabin,uv).rgb;
    } else if (p.x>1.065 && p.x<2.695 && p.z> -1.67 && p.z<-.69 && p.y>.012 && p.y<.89) {
        col=table(p);
        fixed_object=true;
    } else if (opening && abs(p.z+4.)<.123 && rim>.421) {
        // 舱口与门扇分别着色，门打开后密封圈留在原位。
        col=room(p);
        if (rim<.542) {
            float bevel=smoothstep(.43,.45,rim)*(1.-smoothstep(.49,.54,rim));
            vec3 steel=texture(hatch,vec2(380.+abs(p.x)*3.,143.+p.y*51.)/size).rgb;
            float depth=smoothstep(-.12,.12,p.z+4.);
            col=steel*(.20+.55*depth+.78*bevel);
        }
        fixed_object=true;
    } else if (opening && q.x>=-.01 && q.x<=1.31 && q.y>=0. && q.y<=2.21 && abs(q.z)<.29) {
        vec3 dir=mat3(leaf_inverse)*ray;
        // 接近侧视时显示钢板厚度，避免把整扇门的贴图挤到铰链侧。
        if (abs(q.z)<.059 || abs(dir.z)<.07*length(dir)) {
            col=texture(hatch,vec2(382.,120.+q.y*66.)/size).rgb*.55;
        } else {
            vec3 surface=q+dir*(.06-q.z)/dir.z;
            col=patch(hatch,vec2(surface.x/1.3,1.-surface.y/2.2),
                vec4(387,62,546,62),vec4(386,352,544,352));
        }
        fixed_object=true;
    } else {
        if (p.z < -3.66 && abs(p.x)<1.4 && p.y>.03) {
            p+=ray*((-4.-p.z)/ray.z);
            fixed_object=abs(p.x)<1.20;
        }
        col=room(p);
    }

    // 当前机位反投影。交互物和新露出的区域优先复用标定过的神经关键帧。
    if (!inside && !guide_only && ready) {
        vec3 src=rotation_delta*v+translation;
        vec2 st=.5+.5*src.xy/(max(-src.z,.01)*half_view);
        vec2 edge=min(st,1.-st);
        vec3 gen=texture(model_frame,st).rgb;
        float w=smoothstep(0.,.05,min(edge.x,edge.y))*step(.05,-src.z);
        w*=1.-smoothstep(.09,.26,distance(sqrt(col),sqrt(gen)));
        if (p.z < -3.66) w*=smoothstep(1.2,2.4,abs(p.x));
        w*=1.-smoothstep(.35,2.2,length(translation));
        if (!fixed_object && !opening) col=mix(col,gen,w);
    }
    // 舱内人物只有一个采样源，参考图只在门外或首帧到来前可见。
    if (inside && ready && !guide_only) {
        vec3 dir=rotation_delta*v;
        vec2 live=.5+.5*dir.xy/(max(-dir.z,.01)*half_view);
        // 将超出源镜头的边缘压回有效范围，避免边缘像素被无限拉长。
        vec2 d=live-.5;
        vec2 border=max(abs(d)-.30,vec2(0.));
        vec2 bounded=sign(d)*(.30+.199*tanh(border/.199));
        vec2 angle=abs(rotation_delta[2].xy);
        live=mix(live,.5+bounded,smoothstep(vec2(0.),vec2(.12),angle)*step(.30,abs(d)));
        // 最后一排铺位之后，按相机射线与实体舱壁的交点校正模型低估的前移量。
        // 仅使用原图远端钢壁和门的区域，不采样左侧水兵。
        vec3 eye=CAMERA_POSITION_WORLD-exit_origin;
        float end=1.-smoothstep(1.15,3.85,eye.z);
        vec2 offset=mix(vec2(.13,.26),eye.xy-vec2(0.,1.1),end);
        vec2 wall=offset+ray.xy*eye.z/max(.01,-ray.z);
        vec2 panel=vec2(.502,.507)+wall*vec2(.068,-.113);
        vec2 target=vec2(.478,.552)+wall*vec2(.11,-.18);
        live=mix(live,target,end);
        vec2 flow=(texture(backward_flow,live).rg*255.-128.)/(8.*vec2(288.,160.));
        col=texture(model_frame,live-subframe*flow).rgb;
        float steel=(1.-smoothstep(.87,1.10,abs(wall.x)))*smoothstep(-1.34,-1.10,wall.y);
        steel*=1.-smoothstep(1.47,1.78,wall.y);
        // 在远景轮廓重合处接管整块门板，避免近景叠出两只手轮。
        col=mix(col,texture(cabin,panel).rgb,steel*(1.-smoothstep(3.92,4.21,eye.z)));
    }
    // 睁眼视角直接采样原图，起身眨眼期间完成床头到床边的视点切换。
    if (!inside && rise < .50) {
        if (rise < .25) {
            col=texture(wake_view,uv).rgb * (1.-smoothstep(.05,.25,rise));
        } else {
            col*=smoothstep(.25,.50,rise);
        }
    }
    if (!guide_only && ready && raw_frame) col=texture(model_frame,SCREEN_UV).rgb;
    ALBEDO=col;
    }
    ALPHA=1.;
}
