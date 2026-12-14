# Progression simulator for farming, the Garden level and crop collections.
# A Python port of the rules in TaskBarGame.Core (fishing-update branch, December 2026),
# used for docs/balance/skill-progression-review.md. Run: python3 tools/balance/farming_sim.py
# DEF holds the current rules; run(BEFORE) gives the rules before the pacing changes.
import math, copy, sys, json

# ---- data copied from TaskBarGame.Core (fishing-update branch) ----
CROPS = [  # id, regrow, drops, sell, xp, unlock GL
 ("wheat",2.0,1,2,1,1),("carrot",2.5,3,1,1,2),("potato",2.5,4,1,1,3),("sugarcane",3.0,2,3,2,4),
 ("pumpkin",3.0,1,9,3,5),("melon",3.5,5,2,3,6),("cocoa",3.5,3,5,4,8),("cactus",4.0,2,9,4,10),
 ("mushroom",4.5,1,24,5,12),("moonbloom",5.0,1,40,8,15),("wildrose",5.0,2,24,9,16),("netherwart",5.5,3,19,10,17)]
C = {c[0]: dict(regrow=c[1],drops=c[2],sell=c[3],xp=c[4],gl=c[5]) for c in CROPS}
ORDER=[c[0] for c in CROPS]

DEF = dict(
 fxp_next=lambda l: 100+50*l*l, fl_max=50, fortune_per_fl=4, coin_per_fl=50,
 gl_table=[0,0,400,1800,5000,11000,20000,34000,54000,82000,120000,170000,234000,314000,414000,540000,700000,900000],
 gxp_per_break=1, gxp_per_tier=50,
 coll_base=[200,1000,3000,8000,20000,50000,100000,200000,350000,500000], fortune_per_tier=2,
 crop_xp_mult=1.0, base_speed=2.5,
 visitor_fxp_div=4, visitor_value=300,
 speed_from_fl=30, speed_per_fl=1,
 gxp_break_fn=lambda c: 1 + C[c]['xp'] // 4,
 verdant_speed=5,
)
# The rules before the December 2026 pacing changes, for comparisons: run(BEFORE).
BEFORE=dict(
 coll_base=[200,1000,4000,12000,30000,80000,200000,500000,1000000,2000000],
 gxp_break_fn=lambda c: 1, verdant_speed=0, speed_per_fl=0,
)
PACK=160; DENSE=160*160
def round_nice(v):
    if v<100: return round(v)
    m=10**(math.floor(math.log10(v))-1); return int(round(v/m)*m)

EXPANSIONS=[(12,500,2),(14,2500,4),(16,10000,6),(18,40000,8),(20,120000,11),(24,400000,14)]
TOOL_F=[0,10,30,60]; ARM_F=[0,4,10,20]
SET={1:dict(speed=5),2:dict(fortune=15,speed=5),3:dict(fortune=25,xp=10)}  # Verdant speed: DEF['verdant_speed']
TAL=[0,5,10,20]; TAL_STAT={"Clover":"fortune","Swiftstep":"speed","Merchant":"sell","Scholar":"xp"}
RARE=[("clover",5000,dict(fortune=5)),("seed",20000,dict(speed=3)),("coin",40000,dict(sell=5)),
      ("horseshoe",60000,dict(xp=5)),("star",150000,dict(fortune=10)),("acorn",400000,dict(speed=5,xp=5))]
VISITORS=[("Common",1,2),("Common",1,2),("Common",1,2),("Common",1,2),("Uncommon",1.5,3),("Uncommon",1.5,4),
          ("Uncommon",1.5,5),("Rare",2.2,6),("Rare",2.2,7),("Legendary",3.5,9)]
RW={"Common":60,"Uncommon":25,"Rare":12,"Legendary":3}; RI={"Common":0,"Uncommon":1,"Rare":2,"Legendary":3}

def recipes():
    R=[]
    for c in ORDER:
        g=C[c]['gl']
        R.append(("Tool",c,1,{c:48},100,g)); R.append(("Tool",c,2,{c:8*PACK},5000,max(g,4))); R.append(("Tool",c,3,{c:DENSE},100000,max(g,10)))
    A=[("Helmet",1,{"wheat":2*PACK},500,2),("Chestplate",1,{"wheat":4*PACK},500,2),("Leggings",1,{"wheat":3*PACK},500,2),("Boots",1,{"wheat":2*PACK},500,2),
       ("Helmet",2,{"pumpkin":6*PACK},15000,6),("Chestplate",2,{"melon":12*PACK},15000,6),("Leggings",2,{"sugarcane":10*PACK},15000,6),("Boots",2,{"potato":6*PACK},15000,6),
       ("Helmet",3,{"cocoa":2*DENSE},150000,12),("Chestplate",3,{"cactus":2*DENSE},150000,12),("Leggings",3,{"mushroom":DENSE},150000,12),("Boots",3,{"moonbloom":DENSE},150000,15)]
    for s,t,n,co,g in A: R.append(("Armour",s,t,n,co,g))
    T=[("Clover",1,{"carrot":4*PACK},2000,3),("Clover",2,{"carrot":24*PACK},25000,7),("Clover",3,{"carrot":2*DENSE},200000,12),
       ("Swiftstep",1,{"sugarcane":4*PACK},2000,4),("Swiftstep",2,{"sugarcane":24*PACK},25000,8),("Swiftstep",3,{"sugarcane":2*DENSE},200000,13),
       ("Merchant",1,{"potato":4*PACK},2000,3),("Merchant",2,{"melon":24*PACK},25000,8),("Merchant",3,{"melon":2*DENSE},200000,13),
       ("Scholar",1,{"wheat":4*PACK},2000,2),("Scholar",2,{"pumpkin":24*PACK},25000,7),("Scholar",3,{"cocoa":2*DENSE},200000,12)]
    for f,t,n,co,g in T: R.append(("Talisman",f,t,n,co,g))
    return R

def run(P=DEF, hours=400, dt=20.0, verbose=False):
    P={**DEF,**P}
    fxp_tot=[0]
    for l in range(1,P['fl_max']+1): fxp_tot.append(fxp_tot[-1]+P['fxp_next'](l-1))
    glt=P['gl_table']; GLMAX=len(glt)-1
    thr={c:[max(10,round_nice(b*C[c]['drops']/1)) for b in P['coll_base']] for c in ORDER}
    def FL(x):
        l=0
        while l<P['fl_max'] and x>=fxp_tot[l+1]: l+=1
        return l
    def GL(x):
        l=1
        while l<GLMAX and x>=glt[l+1]: l+=1
        return l
    def tier(c,n):
        t=0
        while t<10 and n>=thr[c][t]: t+=1
        return t
    S=dict(t=0.0,fxp=0.0,gxp=0.0,coins=0.0,length=10,inv={c:0.0 for c in ORDER},coll={c:0.0 for c in ORDER},
           tool={c:0 for c in ORDER},tb={c:0.0 for c in ORDER},arm={s:0 for s in ["Helmet","Chestplate","Leggings","Boots"]},
           tal={f:0 for f in TAL_STAT},breaks=0.0,rare=set(),vis_clock=60.0,src={})
    R=recipes(); done=set(); M={}
    def mark(k):
        if k not in M: M[k]=S['t']/3600
    def owned(r):
        k,tg,ti=r[0],r[1],r[2]
        return (S['tool'][tg] if k=="Tool" else S['arm'][tg] if k=="Armour" else S['tal'][tg])>=ti
    def prev_ok(r):
        k,tg,ti=r[0],r[1],r[2]
        cur=(S['tool'][tg] if k=="Tool" else S['arm'][tg] if k=="Armour" else S['tal'][tg]); return cur==ti-1
    def bonus():
        b=dict(fortune=0,speed=0,sell=0,xp=0)
        b['speed']+=max(0,FL(S['fxp'])-P['speed_from_fl']+1)*P['speed_per_fl']
        for s,t in S['arm'].items(): b['fortune']+=ARM_F[t]
        fs=min(S['arm'].values())
        for k,v in SET.get(fs,{}).items(): b[k]+=v
        if fs==3: b['speed']+=P['verdant_speed']
        for f,t in S['tal'].items(): b[TAL_STAT[f]]+=TAL[t]
        for rid,one,bb in RARE:
            if rid in S['rare']:
                for k,v in bb.items(): b[k]+=v
        return b
    def fortune(c,b,fl):
        return fl*P['fortune_per_fl']+tier(c,S['coll'][c])*P['fortune_per_tier']+TOOL_F[S['tool'][c]]+(min(30,int(S['tb'][c]//1000)) if S['tool'][c]>0 else 0)+b['fortune']
    while S['t']<hours*3600:
        fl=FL(S['fxp']); gl=GL(S['gxp']); b=bonus()
        for L in [10,20,30,40,50]:
            if fl>=L: mark(f"Farming {L}")
        for L in range(2,GLMAX+1):
            if gl>=L: mark(f"Garden {L}")
        unlocked=[c for c in ORDER if C[c]['gl']<=gl]
        # expansions
        for ln,co,g in EXPANSIONS:
            if S['length']<ln and gl>=g and S['coins']>=co:
                S['coins']-=co; S['length']=ln
            if S['length']>=ln: mark(f"Field {ln}")
        avail=[r for r in R if not owned(r) and prev_ok(r) and gl>=r[5] and (r[0]!="Tool" or C[r[1]]['gl']<=gl)]
        # craft
        for r in sorted(avail,key=lambda r:r[4]):
            if all(S['inv'][c]>=n for c,n in r[3].items()) and S['coins']>=r[4]:
                for c,n in r[3].items(): S['inv'][c]-=n
                S['coins']-=r[4]
                k,tg,ti=r[0],r[1],r[2]
                if k=="Tool": S['tool'][tg]=ti
                elif k=="Armour": S['arm'][tg]=ti
                else: S['tal'][tg]=ti
        for s in [1,2,3]:
            if min(S['arm'].values())>=s: mark(f"Armour set {s}")
        for tt in [1,2,3]:
            if min(S['tal'].values())>=tt: mark(f"All talismans t{tt}")
        if all(S['tool'][c]>=3 for c in ORDER): mark("All tools t3")
        if any(all(S['inv'][c]>=n for c,n in r[3].items()) and S['coins']<r[4] for r in [r for r in R if not owned(r) and prev_ok(r) and gl>=r[5]]): S['coin_wait']=S.get('coin_wait',0)+dt; S['last_coin_wait']=S['t']/3600
        if all(owned(r) for r in R): mark("All gear")
        avail=[r for r in R if not owned(r) and prev_ok(r) and gl>=r[5] and (r[0]!="Tool" or C[r[1]]['gl']<=gl)]
        reserve={c:0 for c in ORDER}
        for r in avail:
            for c,n in r[3].items(): reserve[c]+=n
        # choose crop
        def dpb(c): return C[c]['drops']*(1+fortune(c,b,fl)/100)
        best=None
        for r in avail:
            short={c:n-S['inv'][c] for c,n in r[3].items() if S['inv'][c]<n}
            if not short: continue
            tm=sum(v/dpb(c) for c,v in short.items())
            if best is None or tm<best[0]: best=(tm,max(short,key=lambda c:short[c]/dpb(c)))
        crop = best[1] if best else max(unlocked,key=lambda c:dpb(c)*C[c]['sell'])
        # breaks
        spd=P['base_speed']*(1+b['speed']/100)
        lap=(S['length']+1)/spd+0.6
        bps=S['length']/max(lap,C[crop]['regrow'])
        n=bps*dt
        drops=n*dpb(crop)
        before_t=tier(crop,S['coll'][crop])
        S['coll'][crop]+=drops; S['inv'][crop]+=drops
        if S['tool'][crop]>0: S['tb'][crop]+=n
        after_t=tier(crop,S['coll'][crop])
        g_add=n*P['gxp_per_break']+sum(P['gxp_per_tier']*t for t in range(before_t+1,after_t+1))
        if after_t==10: mark(f"Max collection {crop}")
        add=lambda k,v:S['src'].__setitem__(k,S['src'].get(k,0)+v)
        gb=n*P['gxp_break_fn'](crop); g_add+=gb-n*P['gxp_per_break']
        add('g_break',gb); add('g_tier',g_add-gb)
        f_add=n*C[crop]['xp']*P['crop_xp_mult']*(1+b['xp']/100)
        S['breaks']+=n
        for rid,one,bb in RARE:
            if S['breaks']>=one*math.log(2): S['rare'].add(rid)
        # sell surplus
        for c in ORDER:
            ex=S['inv'][c]-reserve[c]
            if ex>0: S['coins']+=ex*C[c]['sell']*(1+b['sell']/100); S['inv'][c]-=ex
        # visitors (served at once, one per 15 min)
        add('f_break',f_add)
        if gl>=2:
            S['vis_clock']-=dt
            while S['vis_clock']<=0:
                S['vis_clock']+=900
                cand=[v for v in VISITORS if v[2]<=gl]; tw=sum(RW[v[0]] for v in cand)
                for v in cand:
                    w=RW[v[0]]/tw; val=P['visitor_value']*(1+gl)*v[1]
                    S['coins']+=w*0.5*val; f_add+=w*val/P['visitor_fxp_div']; add('f_vis',w*val/P['visitor_fxp_div']); add('g_vis',w*60*(1+RI[v[0]])*(1+gl/4))
                    g_add+=w*60*(1+RI[v[0]])*(1+gl/4)
        S['fxp']+=f_add; S['gxp']+=g_add
        fl2=FL(S['fxp'])
        for l in range(fl+1,fl2+1): S['coins']+=l*P['coin_per_fl']
        S['t']+=dt
    return M,S
if __name__=="__main__":
    old,_=run(BEFORE); new,_=run()
    for k,v in sorted(new.items(),key=lambda x:x[1]):
        o=old.get(k); print(f"{k:28s} before {o if o is None else round(o,1)!s:>6} h   now {v:6.1f} h")
