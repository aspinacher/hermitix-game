# -*- coding: utf-8 -*-
from PIL import Image, ImageDraw, ImageFont
import os, numpy as np, sys

D='D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时'
FONTS={'mingliub':'C:/Windows/Fonts/mingliub.ttc','simsun':'C:/Windows/Fonts/simsun.ttc','msjh':'C:/Windows/Fonts/msjh.ttc','msgothic':'C:/Windows/Fonts/msgothic.ttc'}
VOCAB=set('''趙錢孫李周吳鄭王馮陳褚衛蔣沈韓楊朱秦尤許何呂施張孔曹嚴華金魏陶姜戚謝鄒竇章蘇潘葛范彭魯韋馬苗鳳花方俞任袁柳唐羅薛雷賀倪湯傅皮齊伍余元卜顧孟平和穆蕭尹汪祁毛臧戴宋龐熊紀舒屈項祝董梁杜阮藍閔席季麻強賈路婁危江童顏郭劉鍾徐邱駱高夏蔡田樊胡凌霍虞萬支柯昝管盧莫房裘繆干解應宗丁宣鄧郁單杭洪包諸左石崔吉鈕龔嵇邢滑裴陸榮翁荀羊惠甄麴家封芮羿儲靳汲邴糜松井段富巫烏焦巴弓牧隗山谷車侯宓蓬全郗班仰秋仲伊宮寧仇欒暴甘歷雙蒯歸海晉楚閻法汝鄢涂欽段百里東郭南門呼延
劉備關羽張飛趙雲馬超黃忠魏延姜維鄧艾鍾會袁紹袁術曹操孫權孫堅孫策劉表劉璋張魯張角董卓呂布貂蟬王允蔡邕李傕郭汜樊稠張濟牛輔段煨伍孚周瑜魯肅呂蒙陸遜甘寧太史慈周泰蔣欽陳武董襲凌統徐盛潘璋丁奉全琮步騭諸葛瑾張昭張紘虞翻呂範闞澤薛綜嚴畯程秉駱統士燮于吉左慈華佗郭嘉荀彧荀攸賈詡程昱劉曄蔣濟董昭司馬懿司馬朗夏侯惇夏侯淵曹仁曹洪曹純曹休曹真曹爽張遼徐晃張郃于禁樂進李典呂虔許褚典韋文聘臧霸孫禮郭淮陳泰鄧忠師纂王雙令狐愚毌丘儉文欽諸葛誕夏侯霸夏侯玄王經陳騫賈充羊祜陸抗王濬杜預吾彥張悌沈瑩諸葛恪孫峻孫綝滕胤呂據濮陽興張布孫休孫皓岑昏何定陸凱樓玄王蕃賀邵韋昭華覈郭弈魏騰孟宗丁固是儀胡綜吳範劉惇趙達鄭札虞忠陸景陸機陸雲吾粲淳于瓊麴義高覽顏良文醜田豐逢紀審配郭圖許攸荀諶辛評辛毗崔琰毛玠陳琳王修管寧邴原袁渙張範張承涼茂國淵邢顒韓珩劉詢棗祗韓浩史渙劉馥司馬芝鄭渾倉慈梁習張既溫恢賈逵楊阜蘇則杜襲趙儼裴潛徐宣衛臻盧毓司馬孚司馬昭司馬師侯音衛覬裴秀楊濟荀勗荀顗荀粲棗祗
洛陽長安許昌鄴城成都建業吳郡會稽交州益州荊州冀州幽州并州青州徐州揚州兗州豫州司隸漢中宛城江陵夏口襄陽新野汝南陳留東郡北海琅琊平原范陽遼東遼西右北平漁陽上谷代郡雁門太原西河弘農京兆馮翊扶風安定天水隴西南安廣魏武都陰平梓潼巴西巴東涪陵江陽犍為越雋牂牁建寧永昌雲南興古鬱林合浦交趾九真日南珠崖儋耳南海蒼梧桂林武陵長沙零陵桂陽廬江九江丹陽豫章廬陵鄱陽臨川建安東陽永嘉新安毗陵吳興東海廣陵下邳彭城東莞東萊濟南齊國樂安城陽潁川梁國沛國譙郡汝陰江都建鄴
青釭劍倚天劍方天畫戟丈八蛇矛青龍偃月刀雙股劍七星寶刀古錠刀三尖兩刃刀龍泉劍太阿劍工布劍湛盧劍純鈞劍勝邪劍魚腸劍巨闕劍鳴鴻刀大夏龍雀環首刀鋼鞭金錢豹子亮銀槍梅花槍五鈎神飛槍涯角槍綠沉槍丈八點鋼矛烏金蛇矛火龍槍白蠟杆槍青虹劍鳳嘴刀青龍刀冷艷鋸虎頭湛金槍擂鼓甕金錘獨角銅人青銅開山斧雙鐵戟手戟流星錘銀彈弓寶雕弓雀畫弓鵲畫弓角端弓赤兔的盧絕影爪黃飛電快航紫騂卻敵步景奔霆遊蘭驚帆飄霧逾輪山子赤蛇紫螭騅駿馬寶馬良馬駑馬驢馬匹
兵力士氣糧草金銀米城池關卡寨營軍兵將士民王皇帝后妃太子公主相國太師太傅太保司徒司空御史大夫將軍校尉都尉太守刺史州牧都督先鋒參軍長史從事主簿功曹督郵道僧醫儒生良策計謀策略書信地圖兵符印綬金印銀印銅印虎符節鉞麾旗鼓角弓箭弩砲石戈矛劍戟刀槍鉞叉鞭錘抓鎚鏟棍棒鏢錐弩箭盾鎧甲盔冑馬鞍轡頭韁繩蹬蹄鐵蒺藜鹿角刺馬釘陷馬坑鹿柴拒馬猛火油桐油硫磺硝石病傷殘健壯老幼男女夫婦妻子兒女父母兄弟姐妹朋友仇敵君臣官兵賊寇盜匪奸詐狡猾誠信忠勇仁義禮智信廉恥謙傲驕懼勇敢懦弱貪廉潔正直彎曲方圓規則矩度權變常
討伐征戰攻守勝敗進退追逃擊刺砍劈挑紮撥掃抹擦拉推拖拽拋接抱擒捉拿放帶領率從違避就迎拒投降歸順叛背叛亂定安寧靜動搖擺震動奔飛走馳驟停休息睡覺醒夢歌舞戲笑啼哭罵讚揚貶褒獎懲罰賞賜封拜任命召回退休隱居出處去來回往返到著達經過越跨跳攀攀登涉渡游泳浮沉漂泊流落寄寓居住宿館驛店鋪棧
關卡要隘城池橋樑道路街巷門戶窗戶牆壁房舍屋宇樓臺亭榭廟宇祠觀寺塔庫倉廩牢獄囚徒俘虜降卒傷兵病卒新兵精兵銳士勁卒老弱殘疲飢疲困苦艱辛難易便暇匆忙緩急遲早朝夕晝夜時刻候伺窺探偵諜間諜細作思議計諸誰敕諭諫商討謀定決用取捨聽聞問詢問告報傳送達知曉明白理會心思念思思想記憶忘忘記憂慮疑信賴依靠看觀覽閲讀書寫字句言語談話議論評斷評議說講解釋說明告知宣布宣告應對回答謝罪請求和請求拜見拜訪問候等待伺候迎送招待款待宴飲酒醉飯飽飢渴寒溫暖涼冷乾濕淨汙垢清濁香臭酸甜苦辣鹹澀眠醒坐臥行走立跪拜望見聞聲顏色味道疼痛癢勞累戶扇窗簾幕帳被毯席枕牀桌椅箱櫃筐盒瓶罐碗盤杯瓢桶甕窯爐竈鍋鼎刀尺鋸刨鑽鉤釘鉚鉗槓桿轆轤橋索繩網羅罟罧罛罘罝罨罪署罰罷黜陟降升遷左傳右轉南北定位位置坐標尺寸大长度高低厚薄粗細堅硬柔軟牢固鬆散緊密稀稠疏密多少整零齊亂雜聚散合分拆併連串段截斷繼續停滯緩急
一壹二貳三叄四肆五伍六陸七柒八捌九玖十拾百千萬億零甲乙丙丁戊己庚辛壬癸子丑寅卯辰巳午未申酉戌亥金木水火土日月星天地人仙神佛道法功力血性命生死勝敗輸贏高低多少大少上下左右前後東西南北中間內外深淺遠近長短寬窄輕重快慢強弱新舊真假善惡美醜公私黑白紅黃藍綠紫青赤素色光彩暗明陰陽晴雨風雲雷電霜雪冰霧露水火山川河流湖海洋池草地林木石玉石土泥沙塵灰煙火花藥酒飯茶湯肉餅鹽醋糖蜜油酒醉飽飢餓寒熱溫涼暖冷乾濕淨汙垢清濁
''')

def glyph_from_atlas(f, gid):
    base=int(f[3:6]); r=(gid-base)//6; c=(gid-base)%6
    im=Image.open(os.path.join(D,f)).convert('L')
    w,h=im.size; px=im.load(); cw=w/6.0; rh=h/2.0
    x0,x1=int(c*cw),int((c+1)*cw); y0,y1=int(r*rh),int((r+1)*rh)
    minx,miny,maxx,maxy=9999,9999,-1,-1
    for yy in range(y0,y1):
        for xx in range(x0,x1):
            if px[xx,yy]<100:
                if yy<y0+24 and xx<x0+58: continue
                minx=min(minx,xx);maxx=max(maxx,xx);miny=min(miny,yy);maxy=max(maxy,yy)
    cell=im.crop((minx,miny,maxx+1,maxy+1)).resize((16,16),Image.NEAREST)
    return (np.array(cell)<128).astype(np.uint8)

def render_bin(ch, fpath, size=16):
    try: f=ImageFont.truetype(fpath,size)
    except Exception: return None
    img=Image.new('L',(size*3,size*3),255)
    ImageDraw.Draw(img).text((size,size),ch,font=f,fill=0)
    a=np.array(img); ys,xs=np.where(a<128)
    if len(ys)==0: return None
    crop=Image.fromarray(a[ys.min():ys.max()+1, xs.min():xs.max()+1]).resize((16,16),Image.NEAREST)
    return (np.array(crop)<128).astype(np.uint8)

def show(b,label=''):
    print(label)
    for r in b: print(''.join('#' if v else '.' for v in r))

def ranks_for(gid, f):
    V=sorted(VOCAB)
    cands={}
    pools=[]
    for fname,fp in FONTS.items():
        mats=[];chars=[]
        for ch in V:
            bb=render_bin(ch,fp)
            if bb is None: continue
            mats.append(bb.ravel()); chars.append(ch)
        pools.append((np.array(mats,dtype=np.float32),chars))
    g=glyph_from_atlas(f,gid).ravel().astype(np.float32)
    for M,chars in pools:
        gi=g.reshape(1,256)
        agree=(M==g).mean(axis=1)
        inter=(M*gi).sum(axis=1); union=((M+gi)>0).sum(axis=1)
        iou=inter/np.maximum(union,1)
        sc=0.5*iou+0.5*agree
        for i in np.argsort(-sc)[:6]:
            ch=chars[i]
            cands.setdefault(ch,[0,0.0])
            cands[ch][0]+=1; cands[ch][1]=max(cands[ch][1],float(sc[i]))
    top=sorted(cands.items(),key=lambda x:(-x[1][0],-x[1][1]))[:8]
    return top

target_gids=[int(x) for x in sys.argv[1:]]
for gid in target_gids:
    f='AT_%03d_%03d.png'%((gid//12)*12,(gid//12)*12+11)
    g=glyph_from_atlas(f,gid)
    top=ranks_for(gid,f)
    print(f'\n######## glyph {gid} top: '+' '.join(f'{ch}[hit{v[0]},sc{v[1]:.2f}]' for ch,v in top))
    show(g,f'--- glyph {gid} ---')
    for ch,v in top[:4]:
        show(render_bin(ch,'C:/Windows/Fonts/msjh.ttc'),f'--- cand {ch} (hit{v[0]}) ---')
