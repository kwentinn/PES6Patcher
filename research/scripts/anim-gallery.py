# Gallery page of the animation GIFs made by bvh-gif.py: one card per animation with the columns of index.csv.
# python research/scripts/anim-gallery.py <anims dir>   (reads <anims dir>/index.csv, writes <anims dir>/gif/index.html)
import csv, html, os, sys

anims = sys.argv[1]
rows = list(csv.DictReader(open(os.path.join(anims, "index.csv"), newline="")))
# situations.csv (anim-situations.py), when present: how often each animation was seen in a match, and in which situation
sit_path = os.path.join(anims, "situations.csv")
sit = {int(r["id"]): r for r in csv.DictReader(open(sit_path, newline="", encoding="utf-8"))} if os.path.exists(sit_path) else {}
first = {}  # descriptor -> first id that uses it
cards = []
for r in rows:
    i = int(r["id"]); name = "anim_%04d" % i
    same = first.setdefault(r["descriptor"], i)
    info = "%s images (%.2f s)%s%s%s" % (r["frames"], float(r["duration"]), " · boucle" if r["loop"] == "1" else "",
                                        " · visage/mains" if r["event_tracks"] != "0" else "",
                                        " · même que %d" % same if same != i else "")
    gif = name + ".gif"
    body = '<img loading="lazy" src="%s" alt="%s">' % (gif, name) if os.path.exists(os.path.join(anims, "gif", gif)) \
        else '<div class="none">pas de GIF (%s)</div>' % html.escape(r["bvh"])
    s = sit.get(i)
    seen = ('<br><span class="sit">vue %s fois (%s joueurs) : %s · avec ballon %s %% · vitesse %s</span>'
            % (s["starts"], s["players"], html.escape(s["label"]), s["with_ball_pct"], s["median_speed"])) if s else \
           ('<br><span class="sit none2">pas vue en match</span>' if sit else "")
    cards.append('<figure id="a%d" data-loop="%s" data-seen="%d">%s<figcaption><b>%d</b> %s%s</figcaption></figure>'
                 % (i, r["loop"], 1 if s else 0, body, i, html.escape(info), seen))

page = """<!doctype html><html lang="fr"><meta charset="utf-8"><title>Animations PES6</title>
<style>
body{font:14px system-ui,sans-serif;margin:16px;background:#f4f4f4}
header{position:sticky;top:0;background:#f4f4f4;padding:8px 0;z-index:1}
main{display:grid;grid-template-columns:repeat(auto-fill,minmax(360px,1fr));gap:12px}
figure{margin:0;background:#fff;border-radius:6px;padding:6px}
img{width:100%%;display:block}
.none{height:120px;display:grid;place-items:center;color:#888}
figcaption{padding-top:4px;color:#444}
.sit{color:#060}.none2{color:#999}
</style>
<header>%d animations · droite rouge, gauche bleu · vue de gauche : de face, vue de droite : tournée de 90° ·
<input id="q" placeholder="aller à l'id" size="10"> <label><input type="checkbox" id="loop"> boucles seulement</label>
<label><input type="checkbox" id="seen"> vues en match seulement</label></header>
<main>%s</main>
<script>
q.onchange=()=>{const e=document.getElementById('a'+q.value.trim());if(e)e.scrollIntoView()};
const filt=()=>document.querySelectorAll('figure').forEach(f=>f.hidden=(loop.checked&&f.dataset.loop!='1')||(seen.checked&&f.dataset.seen!='1'));
loop.onchange=filt; seen.onchange=filt;
</script></html>""" % (len(rows), "\n".join(cards))
out = os.path.join(anims, "gif", "index.html")
open(out, "w", encoding="utf-8").write(page)
print("wrote", out, len(cards), "cards")
