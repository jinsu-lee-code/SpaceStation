# 항성 프리즘 내부 시안 — 평면도 + 단면도 (외형 × 8, 1칸 = 8 m). 외형 빌더 꽃잎 식을 그대로 씀.
import math, sys
from PIL import Image, ImageDraw, ImageFont

S = 8.0
OUT = sys.argv[1] if len(sys.argv) > 1 else "."
F_BOLD = ImageFont.truetype("C:/Windows/Fonts/malgunbd.ttf", 22)
F_REG = ImageFont.truetype("C:/Windows/Fonts/malgun.ttf", 18)
F_SM = ImageFont.truetype("C:/Windows/Fonts/malgun.ttf", 15)

def petal(a, r0, L, W, t0, t1, curl, y0):
    d = (math.cos(a), math.sin(a)); side = (-math.sin(a), math.cos(a)); t0 = math.radians(t0); t1 = math.radians(t1)
    def width(u): return max(0.003, W*(max(0.0, math.sin(math.pi*min(u*1.05, 1.0)))**0.75)*(1 - 0.15*u))
    def P(u, v):
        w = width(u); t = t0 + (t1 - t0)*u; Lu = L*u
        r = r0 + Lu*math.cos(t) - curl*0.6*v*v; y = y0 + Lu*math.sin(t) + curl*v*v
        return (2 + d[0]*r + side[0]*v*w, y, 2 + d[1]*r + side[1]*v*w)
    return P

def outline(P, n=40):
    return [P(i/n, -1.0) for i in range(n + 1)] + [P(1 - i/n, 1.0) for i in range(n + 1)]

# ── 평면도 (위에서, 앞 = 아래) ──
W, H = 1100, 1100; M = 70; SC = (W - 2*M)/(5.0*S)        # 40 m → 화면
def px(x, z): return (M + (x + 0.5)*S*SC, H - M - (z + 0.5)*S*SC)
im = Image.new("RGB", (W + 420, H), (12, 14, 28)); dr = ImageDraw.Draw(im)
# 칸 격자 · 받침
for i in range(6):
    dr.line([px(i - 0.5 - 0.0, -0.5), px(i - 0.5, 4.5)], fill=(34, 38, 60)); dr.line([px(-0.5, i - 0.5), px(4.5, i - 0.5)], fill=(34, 38, 60))
dr.rounded_rectangle([px(-0.42, 4.42), px(4.42, -0.42)], radius=int(0.6*S*SC), fill=(22, 40, 52), outline=(150, 160, 190), width=3)
def circ(r, fill=None, outline=None, width=1):
    a = px(2 - r, 2 + r); b = px(2 + r, 2 - r); dr.ellipse([a, b], fill=fill, outline=outline, width=width)
circ(2.2, fill=(28, 36, 110)); circ(2.247, outline=(200, 205, 230), width=3)
# 꽃잎 (위에서 본 윤곽): 넓은 넷 (정원) · 대각 넷 · 가운데 여덟 · 안 여섯
BIG = [("right", 0.0, (52, 92, 70), "AI 중추 미로"), ("back", math.pi/2, (40, 86, 72), "바이오스피어 숲"), ("left", math.pi, (48, 80, 96), "궤도 도시"), ("front", -math.pi/2, (60, 80, 66), "항성 발전망 별꽃 밭")]
for q in range(4):
    P = petal(math.radians(45 + 90*q), 0.6, 2.3, 0.9, 20, 55, 0.22, 0.1); dr.polygon([px(p[0], p[2]) for p in outline(P)], fill=(52, 44, 110), outline=(190, 196, 225))
for name, a, col, label in BIG:
    P = petal(a, 0.55, 1.86, 0.98, 2, 22, 0.1, 0.12); dr.polygon([px(p[0], p[2]) for p in outline(P)], fill=col, outline=(210, 214, 235))
for q in range(8):
    P = petal(math.radians(22.5 + 45*q), 0.4, 2.05, 0.55, 38, 70, 0.12, 0.1); dr.polygon([px(p[0], p[2]) for p in outline(P)], fill=(110, 104, 190), outline=(200, 205, 235))
circ(1.05, fill=(70, 64, 130), outline=(220, 224, 240), width=2)       # 북 = 연꽃 홀 바닥
circ(0.5, fill=(150, 140, 210), outline=(240, 220, 150), width=2)      # 씨방 + 수정 받침 (퍼즐 대)
# 배 길 (연꽃 배 뱃놀이 · 경주): 연못 가운데 반지름 1.75 (14 m) — 정원 꽃잎 아래로 지남 (위에 덮어 그림)
for i in range(90):
    a0 = 2*math.pi*i/90; a1 = 2*math.pi*(i + 0.5)/90
    dr.line([px(2 + 1.75*math.cos(a0), 2 + 1.75*math.sin(a0)), px(2 + 1.75*math.cos(a1), 2 + 1.75*math.sin(a1))], fill=(120, 220, 255), width=4)
# 십자 수정 팔 (위층 23.6 m)
for (dx, dz) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
    dr.line([px(2 + dx*0.12, 2 + dz*0.12), px(2 + dx*1.38, 2 + dz*1.38)], fill=(225, 245, 255), width=5)
circ(0.12, fill=(255, 230, 150))                                        # 첨탑 승강기
# 정원 끝 빛 장치 (체험 ① 빛 모아 해 밝히기)
for name, a, col, label in BIG:
    x, z = 2 + 2.05*math.cos(a), 2 + 2.05*math.sin(a)
    c = px(x, z); dr.ellipse([c[0] - 11, c[1] - 11, c[0] + 11, c[1] + 11], fill=(255, 214, 110), outline=(255, 255, 255), width=2)
    lx, lz = 2 + 1.45*math.cos(a) - 0.3*math.sin(a), 2 + 1.45*math.sin(a) + 0.3*math.cos(a); c2 = px(lx, lz)
    tw = dr.textlength(label, font=F_SM); dr.rectangle([c2[0] - tw/2 - 4, c2[1] - 11, c2[0] + tw/2 + 4, c2[1] + 12], fill=(12, 14, 28)); dr.text((c2[0] - tw/2, c2[1] - 10), label, font=F_SM, fill=(235, 240, 255))
# 다리 넷 (대각, 물가 → 북 계단) · 선착장 (앞 왼쪽)
for q in range(4):
    a = math.radians(45 + 90*q)
    dr.line([px(2 + 1.08*math.cos(a), 2 + 1.08*math.sin(a)), px(2 + 2.3*math.cos(a), 2 + 2.3*math.sin(a))], fill=(240, 240, 250), width=7)
dock = (2 + 2.1*math.cos(math.radians(-135)), 2 + 2.1*math.sin(math.radians(-135)))
c = px(*dock); dr.rectangle([c[0] - 18, c[1] - 10, c[0] + 18, c[1] + 10], fill=(200, 170, 110), outline=(255, 255, 255), width=2)
# 문 (바닥층 둘레 20면) · 해치
for i in range(5):
    for (x, z) in ((i, -0.5), (i, 4.5), (-0.5, i), (4.5, i)):
        c = px(x, z); dr.rectangle([c[0] - 6, c[1] - 6, c[0] + 6, c[1] + 6], fill=(120, 255, 170))
# 번호 표시
def tag(n, x, z):
    c = px(x, z); dr.ellipse([c[0] - 14, c[1] - 14, c[0] + 14, c[1] + 14], fill=(255, 110, 140), outline=(255, 255, 255), width=2)
    tw = dr.textlength(str(n), font=F_BOLD); dr.text((c[0] - tw/2, c[1] - 15), str(n), font=F_BOLD, fill=(255, 255, 255))
tag(1, 2 + 2.05*math.cos(-math.pi/2) + 0.32, 2 + 2.05*math.sin(-math.pi/2)); tag(2, 2.22, 2.22); tag(3, dock[0] - 0.32, dock[1]); tag(4, 1.62, 1.62); tag(5, 2 + 1.75*math.cos(math.radians(-62)), 2 + 1.75*math.sin(math.radians(-62)))
dr.text((M, 16), "항성 프리즘 내부 — 평면도 (1칸 = 8 m, 40 × 40 m · 앞 = 아래)", font=F_BOLD, fill=(240, 240, 255))
# 범례
lx = W + 10; ly = 70
legend = [("1", "빛 모아 해 밝히기 — 정원 넷 끝 빛 장치 (금빛 원)를 F로 켬 → 위 수정 팔로 빛 → 넷 다 켜면 해가 타오름"),
          ("2", "해 전망대 승강기 — 수정 첨탑 속 빛 승강기 (홀 가운데) → 43 m 꽃받침 전망대"),
          ("3", "연꽃 배 뱃놀이 — 앞 왼쪽 선착장, 하늘색 점선 = 연못 한 바퀴 (정원 꽃잎 아래 물 위 5 m를 지남)"),
          ("4", "프리즘 빛길 퍼즐 — 연꽃 홀 가운데 수정 받침 대 (단계 셋)"),
          ("5", "연꽃 배 경주 — 같은 연못 길, 연잎 피하며 한 바퀴 기록")]
for n, t in legend:
    dr.ellipse([lx, ly, lx + 26, ly + 26], fill=(255, 110, 140)); dr.text((lx + 7, ly - 1), n, font=F_BOLD, fill=(255, 255, 255))
    words = t; line = ""; yy = ly
    for ch in words.split(" "):
        test = (line + " " + ch).strip()
        if dr.textlength(test, font=F_REG) > 360: dr.text((lx + 34, yy), line, font=F_REG, fill=(230, 232, 248)); yy += 24; line = ch
        else: line = test
    dr.text((lx + 34, yy), line, font=F_REG, fill=(230, 232, 248)); ly = yy + 40
ly += 10
for col, t in [((120, 255, 170), "바닥층 문 20 (모든 옆면 연결)"), ((240, 240, 250), "다리 넷 (물가 → 연꽃 홀 계단)"), ((200, 170, 110), "선착장"), ((28, 36, 110), "은하수 연못 (외형과 같은 은하수 물)"), ((70, 64, 130), "연꽃 홀 (북 위 바닥, 지름 17 m)")]:
    dr.rectangle([lx, ly + 4, lx + 22, ly + 22], fill=col); dr.text((lx + 34, ly), t, font=F_REG, fill=(230, 232, 248)); ly += 30
im.save(OUT + "/int_plan.png")

# ── 단면도 (앞에서 본 가운데 자름, 높이 × 8) ──
W2, H2 = 1520, 1100; Mx, My = 70, 60; sx = (W2 - 2*Mx - 380)/(5*S); sy = (H2 - 2*My)/(7.1*S)
def qx(x, y): return (Mx + (x + 0.5)*S*sx, H2 - My - (y + 0.55)*S*sy)
im2 = Image.new("RGB", (W2, H2), (12, 14, 28)); d2 = ImageDraw.Draw(im2)
# 칸 윤곽
cells2 = [(x, y) for y in range(3) for x in range(5)] + [(1, 3), (2, 3), (3, 3), (2, 4), (2, 5), (2, 6)]
for (x, y) in cells2:
    d2.rectangle([qx(x - 0.5, y + 0.5), qx(x + 0.5, y - 0.5)], outline=(34, 38, 60))
YT = -0.26
d2.rectangle([qx(-0.42, YT), qx(4.42, -0.42)], fill=(30, 26, 60))
d2.rectangle([qx(-0.2, YT + 0.012), qx(4.2, YT)], fill=(28, 36, 110))
d2.rectangle([qx(0.95, 0.1), qx(3.05, YT)], fill=(70, 64, 130), outline=(220, 224, 240))
def side_poly(a, args):
    P = petal(a, *args); pts = [P(i/40, 0.0) for i in range(41)]
    return pts
for (a, args, col, wdt) in ((math.pi, (0.55, 1.86, 0.98, 2, 22, 0.1, 0.12), (60, 120, 100), 9), (0.0, (0.55, 1.86, 0.98, 2, 22, 0.1, 0.12), (60, 120, 100), 9),
                           (math.pi, (0.4, 2.05, 0.55, 38, 70, 0.12, 0.1), (130, 120, 210), 6), (0.0, (0.4, 2.05, 0.55, 38, 70, 0.12, 0.1), (130, 120, 210), 6),
                           (math.pi, (0.22, 1.85, 0.42, 55, 80, 0.07, 0.25), (190, 186, 240), 5), (0.0, (0.22, 1.85, 0.42, 55, 80, 0.07, 0.25), (190, 186, 240), 5)):
    pts = side_poly(a, args); d2.line([qx(p[0], p[1]) for p in pts], fill=col, width=wdt)
# 수정 · 팔 · 첨탑 · 꽃받침 · 해
d2.polygon([qx(2, 0.45), qx(2.3, 2.6), qx(2, 3.42), qx(1.7, 2.6)], fill=(200, 230, 250))
d2.polygon([qx(2.12, 2.91), qx(2.66, 2.95), qx(3.38, 3.0), qx(2.66, 3.09)], fill=(200, 230, 250)); d2.polygon([qx(1.88, 2.91), qx(1.34, 2.95), qx(0.62, 3.0), qx(1.34, 3.09)], fill=(200, 230, 250))
d2.rectangle([qx(1.9, 5.5), qx(2.1, 3.15)], fill=(200, 230, 250))
d2.line([qx(1.7, 5.56), qx(2.3, 5.56)], fill=(240, 240, 255), width=6)
c = qx(2, 6.0); r = 0.4*S*sy; d2.ellipse([c[0] - r, c[1] - r, c[0] + r, c[1] + r], fill=(255, 220, 140))
# 사람 (1.75 m) 크기 막대
for (x, y) in ((0.3, YT), (1.6, 0.1), (2.25, 5.56)):
    p0 = qx(x, y); d2.line([p0, (p0[0], p0[1] - 1.75*sy)], fill=(255, 110, 140), width=4)
# 높이 글
def lab(t, x, y, col=(235, 240, 255)):
    d2.text(qx(x, y), t, font=F_SM, fill=col)
lab("바닥 (문 높이) · 물가 · 연못", -0.4, YT + 0.08)
lab("연꽃 홀 바닥 (+2 m, 꽃잎 밑동 사이를 걸음)", 0.55, 0.3)
lab("정원 꽃잎 끝 (+6 m)", 3.6, 0.95)
lab("십자 수정 팔 (+24 m)", 3.0, 3.25)
lab("승강기 (수정 첨탑 속)", 2.18, 4.4)
lab("꽃받침 전망대 (+43 m)", 2.4, 5.6)
lab("작은 해 (+48 m, 지름 6.4 m)", 2.45, 6.1)
d2.text((Mx, 16), "항성 프리즘 내부 — 단면도 (앞에서 가운데를 자름, 분홍 막대 = 사람 1.75 m)", font=F_BOLD, fill=(240, 240, 255))
tx = W2 - 370; ty = 80
for t in ["· 바닥층: 받침 둘레 밤 잔디 + 은하수 연못,", "  문 20개 모두 물가 잔디로 이어짐", "· 다리 넷 (대각) → 북 둘레 계단 → 연꽃 홀",
          "· 연꽃 홀: 안 꽃잎 여섯이 둘러싼 높은 홀,", "  꽃잎 사이로 하늘 · 수정 · 해가 올려다보임",
          "· 정원 넷: 홀 바닥에서 넓은 꽃잎 위로", "  완만한 비탈 (외형 기울기 그대로)", "· 배는 정원 꽃잎 아래 (물 위 5 m)를 지남",
          "· 수정 팔 · 해는 위층 칸 (보는 것),", "  전망대만 승강기로 올라감", "· 3 · 4단계 규칙: 맨몸 바깥 정원 (유리 없음)"]:
    d2.text((tx, ty), t, font=F_REG, fill=(225, 228, 245)); ty += 30
im2.save(OUT + "/int_section.png")
print("ok")
