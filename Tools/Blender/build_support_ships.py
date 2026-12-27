"""
Last Lifeline: yakit gemisi, tamir gemisi ve iki korsan gemisi.

Calistirma (Blender 5.x veya `pip install bpy`):
    blender --background --python Tools/Blender/build_support_ships.py -- <proje klasoru>
Yazdigi yerler: Assets/_Project/Resources/Wagons/Rescue_{Tanker,Repair}.fbx, Resources/Threats/LL_Enemy_{Raider,Hunter}.fbx.

Yardim gemileri: burun = -Y, yukari = +Z; kokpit ortasi y 0, is bolumunun ortasi y 2.5, boyu -1.2 .. 3.8.
`Mount` bos nesnesi borunun ve robot kollarin oturdugu noktadir (FuelTankerView okur); yeri degisirse baglanti kayar.
Korsanlar: oyun modeli en uzun kenarina gore boyutlandirir ve burnu, modelin baslangicindan uzak ucundan bulur
(SectorPoolManager.AttachModel); bu yuzden burun baslangica gore ileri uzanir. Mesh ve malzeme adlari degismemelidir.
"""
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_shell_modules import D, G, I, L, M, N, T, W, R, empty, octo, reset  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

TANKER_MOUNT = (0, 2.5, .47)
REPAIR_MOUNT = (0, 2.5, .51)
EH, EP, EG = "EN_Hull", "EN_Plate", "EN_Glow"
ENEMY_MATERIALS = {  # renk, parilti, puruzluluk, metal
    EH: ((.045, .035, .045), 0, .40, .7), EP: ((.16, .04, .03), 0, .45, .6), EG: ((1, .02, .01), None, .30, 0),
}


def cab(m):
    """Kunt burunlu, yuksek kopru: oyuncunun sivri kokpitinden ayrilir."""
    def ring(y, w, z0, z1, c):
        return [(x, y, z) for x, z in octo(w, z0, z1, c)]

    m.loft([ring(-1.20, .26, -.16, .06, .05), ring(-1.02, .44, -.24, .20, .09), ring(-.40, .50, -.28, .50, .13),
            ring(.20, .50, -.28, .50, .13), ring(.42, .46, -.28, .38, .12)], W)
    m.loft([[(-.34, -1.0, .21), (.34, -1.0, .21), (.32, -.98, .26), (-.32, -.98, .26)],
            [(-.38, -.46, .455), (.38, -.46, .455), (.34, -.47, .525), (-.34, -.47, .525)]], L)
    for s in (-1, 1):
        m.box((s * .498, -.16, .22), (.02, .36, .12), L)
        m.box((s * .30, -1.13, -.02), (.18, .05, .04), T, 0, R(s * 20, "Z"))


def side_pods(m, y):
    for s in (-1, 1):
        c = (s * .53, y, -.235)
        m.tube([(-.62, .05), (-.52, .0978), (.42, .0978), (.52, .08), (.62, .08)], N, "y", c, 10)
        m.tube([(.608, .06), (.626, .06)], T, "y", c, 10)
        m.box((s * .45, y, -.19), (.16, .6, .10), G)


def rails(m, x, z, h):
    for s in (-1, 1):
        m.box((s * x, 2.0, z), (.09, 3.2, h), W, .015)
        m.box((s * (x + .048), 2.0, z), (.012, 3.2, .026), T)
        m.bell(3.47, 3.80, .10, .17, (s * .22, 0, -.13), 12, G, D, T)


def tanker():
    m = M()
    cab(m)
    side_pods(m, 0)
    side_pods(m, 2.5)
    m.prism(octo(.40, -.30, -.06, .08), .35, 3.56, N)
    rails(m, .44, -.07, .09)
    m.box((0, .78, .10), (.66, .60, .36), W, .04)  # vana evi
    m.box((0, .78, .285), (.36, .36, .02), N)
    for y, r in ((1.72, .53), (3.24, .49)):  # iki dev kure tank
        c = (0, 0, .24)
        m.tube([(y + r * math.sin(a), max(.04, r * math.cos(a))) for a in [math.radians(v) for v in range(-84, 85, 14)]],
               W, "y", c, 18)
        m.tube([(y - .05, r + .014), (y + .05, r + .014)], T, "y", c, 18)
        for e in (-1, 1):
            m.tube([(y + e * .30 - .03, r * .835), (y + e * .30 + .03, r * .835)], N, "y", c, 18)
    m.box((0, 2.5, .13), (.50, .40, .46), N, .04)  # pompa kulesi; boru diregi tam ustune oturur
    m.tube([(.36, .21), (.47, .19)], G, "z", (0, 2.5, 0), 12)
    for s in (-1, 1):
        m.box((s * .256, 2.5, .22), (.014, .20, .10), T)
        m.tube([(.75, .035), (3.4, .035)], G, "y", (s * .36, 0, .02), 8)
    return m.obj("Tanker_Body")


def repair():
    m = M()
    cab(m)
    side_pods(m, 0)
    side_pods(m, 2.5)
    m.prism(octo(.44, -.30, .02, .08), .35, 3.62, N)
    rails(m, .52, -.02, .13)
    m.box((0, 2.2, .04), (.86, 2.8, .05), D)  # acik calisma guvertesi
    for y in (2.08, 2.92):  # robot kol kaideleri
        m.box((0, y, .22), (.44, .40, .34), G, .03)
        m.tube([(.38, .25), (.51, .23)], N, "z", (0, y, 0), 12)
    m.box((0, .95, .22), (.84, .90, .38), W, .05)  # atolye, ustunde tamir isareti
    m.box((0, .95, .415), (.50, .60, .02), N)
    m.box((0, .95, .431), (.09, .34, .014), T)
    m.box((0, .95, .430), (.34, .09, .014), T)
    for s in (-1, 1):
        for y in (.72, .95, 1.18):
            m.box((s * .424, y, .24), (.014, .15, .13), I)
        for y in (1.60, 3.42):
            m.box((s * .40, y, .33), (.09, .11, .60), N, .01)
        m.box((s * .32, 2.5, .13), (.14, .30, .14), W, .012)
    for y in (1.60, 3.42):  # vinc kopruleri
        m.box((0, y, .65), (.92, .13, .09), W, .015)
        m.box((0, y, .70), (.40, .05, .012), T)
    return m.obj("Repair_Body")


def raider():
    """Agir akinci: disli iki kiskac, ust uste zirh plakalari."""
    m = M()

    def ring(y, w, z0, zm, z1, t):
        return [(-w * .6, y, z0), (w * .6, y, z0), (w, y, zm), (t, y, z1), (-t, y, z1), (-w, y, zm)]

    m.loft([ring(-1.05, .18, -.10, -.02, .05, .10), ring(-.55, .52, -.26, -.03, .24, .26),
            ring(.35, .62, -.30, -.02, .36, .34), ring(1.05, .46, -.24, .0, .26, .26)], EH)
    for y, w, h in ((-.38, .36, .31), (.05, .44, .375), (.50, .44, .40)):
        m.loft([[(-w, y - .20, h - .10), (w, y - .20, h - .10), (w * .8, y - .18, h), (-w * .8, y - .18, h)],
                [(-w * 1.08, y + .27, h - .08), (w * 1.08, y + .27, h - .08), (w * .8, y + .24, h + .05),
                 (-w * .8, y + .24, h + .05)]], EP)
    m.loft([[(-.13, -.94, .09), (.13, -.94, .09), (.12, -.92, .125), (-.12, -.92, .125)],
            [(-.24, -.58, .245), (.24, -.58, .245), (.20, -.59, .285), (-.20, -.59, .285)]], EG)
    for s in (-1, 1):
        m.loft([[(s * .50, .55, -.10), (s * .70, .75, -.10), (s * .70, .75, .12), (s * .50, .55, .14)],
                [(s * .92, -.05, -.10), (s * 1.16, .12, -.10), (s * 1.14, .12, .10), (s * .92, -.05, .12)],
                [(s * .98, -.75, -.08), (s * 1.14, -.62, -.08), (s * 1.12, -.62, .06), (s * .98, -.75, .08)],
                [(s * .62, -1.42, -.03), (s * .66, -1.36, -.03), (s * .66, -1.36, .02), (s * .62, -1.42, .02)]], EP)
        for y in (-.95, -.62, -.30):
            m.loft([[(s * .90, y - .08, -.03), (s * .90, y + .10, -.03), (s * .90, y + .10, .04), (s * .90, y - .08, .04)],
                    [(s * .70, y - .02, 0), (s * .70, y, 0), (s * .70, y, .01), (s * .70, y - .02, .01)]], EH)
        m.box((s * 1.02, -.35, .115), (.05, .62, .02), EG, 0, R(s * 3, "Z"))
        m.tube([(.75, .12), (1.10, .17), (1.38, .15)], EP, "y", (s * .30, 0, .02), 8)
        m.tube([(1.36, .11), (1.40, .11)], EG, "y", (s * .30, 0, .02), 8)
        m.loft([[(s * .22, .45, .38), (s * .27, .45, .36), (s * .27, 1.05, .30), (s * .22, 1.05, .32)],
                [(s * .40, 1.05, .72), (s * .43, 1.05, .71), (s * .43, 1.32, .70), (s * .40, 1.32, .71)]], EH)
    return m.obj("Enemy_Raider")


def hunter():
    """Hizli avci: one supuruk kanat, tek bicak govde."""
    m = M()

    def ring(y, w, z0, z1):
        return [(-w * .35, y, z0), (w * .35, y, z0), (w, y, 0), (w * .3, y, z1), (-w * .3, y, z1), (-w, y, 0)]

    m.loft([ring(-1.75, .02, -.02, .02), ring(-.9, .17, -.09, .12), ring(-.1, .27, -.15, .23), ring(.7, .24, -.13, .20),
            ring(1.1, .15, -.09, .13)], EH)
    m.loft([[(-.04, -.98, .12), (.04, -.98, .12), (.03, -.98, .145), (-.03, -.98, .145)],
            [(-.12, -.42, .18), (.12, -.42, .18), (.07, -.42, .245), (-.07, -.42, .245)],
            [(-.05, -.10, .225), (.05, -.10, .225), (.04, -.10, .25), (-.04, -.10, .25)]], EG)
    strip = ((.30, .14), (.94, -.44), (.96, -.38), (.30, .30))
    for s in (-1, 1):
        m.loft([[(s * x, y, z) for x, y in ((.18, .10), (1.02, -.62), (1.06, -.44), (.20, .92))] for z in (-.03, .03)], EP)
        m.loft([[(s * x, y, z) for x, y in strip] for z in (.045, .03)], EG)
        m.tube([(-1.02, .025), (-.30, .045)], EH, "y", (s * 1.05, 0, 0), 6)
        m.tube([(-1.05, .02), (-1.01, .02)], EG, "y", (s * 1.05, 0, 0), 6)
        m.loft([[(s * .10, .45, .18), (s * .14, .45, .16), (s * .14, 1.05, .12), (s * .10, 1.05, .14)],
                [(s * .34, .98, .50), (s * .36, .98, .49), (s * .36, 1.24, .48), (s * .34, 1.24, .49)]], EP)
        m.tube([(.85, .08), (1.15, .105), (1.30, .09)], EP, "y", (s * .12, 0, .0), 8)
        m.tube([(1.28, .07), (1.32, .07)], EG, "y", (s * .12, 0, 0), 8)
    return m.obj("Enemy_Hunter")


def export_rescue(build, name, mount, path):
    reset()
    body = build()
    root = empty(name)
    body.parent = root
    empty("Mount", root, mount)
    turn = Matrix.Rotation(math.radians(-90), 4, "X")  # Unity: yukari +Y, burun +Z
    for o in bpy.data.objects:
        o.location = turn @ o.location
        if o.type == "MESH":
            o.data.transform(turn)
    bpy.context.view_layer.update()
    save(path, use_space_transform=False)


def export_enemy(build, length, glow, path):
    reset()
    for name, (color, emission, rough, metal) in ENEMY_MATERIALS.items():
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        shader = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        shader.inputs["Base Color"].default_value = (*color, 1)
        shader.inputs["Roughness"].default_value = rough
        shader.inputs["Metallic"].default_value = metal
        shader.inputs["Emission Color"].default_value = (*color, 1) if emission is None else (1, 1, 1, 1)
        shader.inputs["Emission Strength"].default_value = glow if emission is None else 0
    o = build()
    ys = [v.co.y for v in o.data.vertices]
    scale = length / (max(ys) - min(ys))
    # Burun +X'e doner; baslangic noktasi govdenin arkasinda kalir (oyun burnu bundan bulur)
    o.data.transform(Matrix.Scale(scale, 4) @ Matrix.Rotation(math.radians(90), 4, "Z")
                     @ Matrix.Translation((0, -(max(ys) + min(ys)) / 2, 0)))
    o.data.transform(Matrix.Translation((length * .06, 0, 0)))
    bpy.context.view_layer.update()
    save(path)


def save(path, **options):
    bpy.ops.export_scene.fbx(filepath=path, object_types={"EMPTY", "MESH"}, axis_forward="-Z", axis_up="Y",
                             apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="OFF", add_leaf_bones=False,
                             bake_anim=False, **options)


def main(project):
    res = os.path.join(project, "Assets", "_Project", "Resources")
    export_rescue(tanker, "Tanker", TANKER_MOUNT, os.path.join(res, "Wagons", "Rescue_Tanker.fbx"))
    export_rescue(repair, "Repair", REPAIR_MOUNT, os.path.join(res, "Wagons", "Rescue_Repair.fbx"))
    export_enemy(raider, 4.55, 4, os.path.join(res, "Threats", "LL_Enemy_Raider.fbx"))
    export_enemy(hunter, 5.66, 3, os.path.join(res, "Threats", "LL_Enemy_Hunter.fbx"))


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd())
