#!/usr/bin/env python3
"""Importa un sector de OpenStreetMap al formato de planos de MuadDib.

Uso:
    python3 herramientas/importar_osm.py --nombre "Barrio Yungay, Santiago" \
        --bbox=-33.4420,-70.6790,-33.4325,-70.6665 \
        --salida Assets/MuadDib/Datos/Resources/Mapas/barrio-yungay.txt

El plano se descarga una vez y se versiona: la simulación nunca consulta la red, así
que una corrida es reproducible aunque OpenStreetMap cambie. Los datos son
© colaboradores de OpenStreetMap, bajo licencia ODbL; la atribución queda en el archivo
y la vista la muestra.

Formato de salida (texto, coordenadas enteras en decímetros, origen en la esquina
suroeste del rectángulo pedido):
    MAPA v1
    NOMBRE <texto>
    FUENTE <texto>
    TAMANO <ancho> <largo>
    N <x> <y>                  nodo de la red de calles (su identificador es su orden)
    C <nodoA> <nodoB> <ancho>  tramo de calle
    E <R|C|G> <x y>...         edificio: residencial, comercial o sin clasificar
    V <x y>...                 área verde o plaza
"""
import argparse
import datetime
import json
import math
import sys
import urllib.parse
import urllib.request

SERVIDORES = [
    "https://overpass-api.de/api/interpreter",
    "https://overpass.kumi.systems/api/interpreter",
]
DM = 10  # decímetros por metro
TRAMO_MAXIMO = 20 * DM  # los tramos más largos se subdividen, para que cada edificio tenga un nodo cerca

ANCHOS = {  # metros, aproximados por tipo de vía
    "trunk": 16, "primary": 14, "secondary": 12, "tertiary": 10,
    "residential": 8, "unclassified": 8, "living_street": 7, "pedestrian": 7,
    "service": 5, "footway": 3, "path": 3, "steps": 3, "cycleway": 3, "track": 4,
}
NO_CAMINABLES = {"motorway", "motorway_link", "construction", "proposed", "raceway", "bus_guideway", "corridor", "elevator", "platform"}
RESIDENCIALES = {"residential", "house", "apartments", "detached", "semidetached_house", "terrace", "dormitory", "bungalow"}
COMERCIALES = {"commercial", "retail", "office", "industrial", "hotel", "supermarket", "warehouse", "kiosk", "school",
               "university", "hospital", "public", "civic", "government", "church", "cathedral", "college"}
SIN_USO = {"garage", "garages", "shed", "roof", "carport", "ruins", "construction", "hut"}


def descargar(bbox):
    s, w, n, e = bbox
    caja = f"({s},{w},{n},{e})"
    consulta = (
        "[out:json][timeout:120];("
        f"way[highway]{caja};way[building]{caja};"
        f'way[leisure~"^(park|garden|playground)$"]{caja};way[place=square]{caja};'
        ");out body;>;out skel qt;"
    )
    datos = urllib.parse.urlencode({"data": consulta}).encode()
    ultimo = None
    for servidor in SERVIDORES:
        try:
            pedido = urllib.request.Request(servidor, data=datos, headers={"User-Agent": "osm-import-script/1.0"})
            with urllib.request.urlopen(pedido, timeout=180) as respuesta:
                return json.loads(respuesta.read().decode("utf-8"))
        except Exception as error:  # se prueba el siguiente servidor
            ultimo = error
            print(f"  {servidor}: {error}", file=sys.stderr)
    raise SystemExit(f"No se pudo descargar: {ultimo}")


def area(poligono):
    total = 0
    for i in range(len(poligono)):
        x1, y1 = poligono[i]
        x2, y2 = poligono[(i + 1) % len(poligono)]
        total += x1 * y2 - x2 * y1
    return abs(total) / 2


def clasificar(tags):
    tipo = tags.get("building", "yes")
    if tipo in SIN_USO:
        return None
    if tipo in COMERCIALES or any(k in tags for k in ("shop", "amenity", "office", "tourism", "craft")):
        return "C"
    if tipo in RESIDENCIALES:
        return "R"
    return "G"


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--nombre", required=True)
    p.add_argument("--bbox", required=True, help="sur,oeste,norte,este en grados")
    p.add_argument("--salida", required=True)
    p.add_argument("--json", help="usar un JSON de Overpass ya descargado en vez de consultar la red")
    a = p.parse_args()
    sur, oeste, norte, este = [float(v) for v in a.bbox.split(",")]

    if a.json:
        with open(a.json, encoding="utf-8") as f:
            datos = json.load(f)
    else:
        datos = descargar((sur, oeste, norte, este))

    # Proyección local: equirectangular en torno al centro del rectángulo.
    metros_lat = 110540.0
    metros_lon = 111320.0 * math.cos(math.radians((sur + norte) / 2))
    ancho = round((este - oeste) * metros_lon * DM)
    largo = round((norte - sur) * metros_lat * DM)

    def proyectar(lat, lon):
        return round((lon - oeste) * metros_lon * DM), round((lat - sur) * metros_lat * DM)

    def dentro(punto):
        return 0 <= punto[0] <= ancho and 0 <= punto[1] <= largo

    puntos = {e["id"]: proyectar(e["lat"], e["lon"]) for e in datos["elements"] if e["type"] == "node"}
    vias = sorted((e for e in datos["elements"] if e["type"] == "way"), key=lambda e: e["id"])

    # --- Red de calles ---
    nodos, indice, tramos = [], {}, []

    def nodo(clave, punto):
        if clave not in indice:
            indice[clave] = len(nodos)
            nodos.append(punto)
        return indice[clave]

    for via in vias:
        tags = via.get("tags", {})
        tipo = tags.get("highway")
        if not tipo or tipo in NO_CAMINABLES or tags.get("area") == "yes" or tags.get("access") in ("private", "no"):
            continue
        ancho_via = ANCHOS.get(tipo.replace("_link", ""), 6) * DM
        ids = [i for i in via["nodes"] if i in puntos]
        for k in range(len(ids) - 1):
            pa, pb = puntos[ids[k]], puntos[ids[k + 1]]
            if not (dentro(pa) and dentro(pb)) or pa == pb:
                continue
            partes = max(1, math.ceil(math.dist(pa, pb) / TRAMO_MAXIMO))
            anterior = nodo(ids[k], pa)
            for j in range(1, partes + 1):
                if j == partes:
                    actual = nodo(ids[k + 1], pb)
                else:
                    t = j / partes
                    medio = (round(pa[0] + (pb[0] - pa[0]) * t), round(pa[1] + (pb[1] - pa[1]) * t))
                    actual = nodo((via["id"], k, j), medio)
                if actual != anterior:
                    tramos.append((anterior, actual, ancho_via))
                anterior = actual

    # Solo la componente conexa más grande: desde cualquier lugar se llega a cualquier otro.
    vecinos = [[] for _ in nodos]
    for x, y, _ in tramos:
        vecinos[x].append(y)
        vecinos[y].append(x)
    componente, mejor = [-1] * len(nodos), (0, -1)
    for inicio in range(len(nodos)):
        if componente[inicio] >= 0:
            continue
        pila, tamano = [inicio], 0
        componente[inicio] = inicio
        while pila:
            u = pila.pop()
            tamano += 1
            for v in vecinos[u]:
                if componente[v] < 0:
                    componente[v] = inicio
                    pila.append(v)
        mejor = max(mejor, (tamano, -inicio))
    principal = -mejor[1]
    nuevo = {}
    for i in range(len(nodos)):
        if componente[i] == principal:
            nuevo[i] = len(nuevo)
    nodos_finales = [nodos[i] for i in sorted(nuevo, key=nuevo.get)]
    tramos_finales = sorted({(min(nuevo[x], nuevo[y]), max(nuevo[x], nuevo[y]), w) for x, y, w in tramos if x in nuevo and y in nuevo})

    # --- Edificios y áreas verdes ---
    edificios, verdes = [], []
    for via in vias:
        tags = via.get("tags", {})
        ids = via["nodes"]
        if len(ids) < 4 or ids[0] != ids[-1]:
            continue
        poligono = [puntos[i] for i in ids[:-1] if i in puntos]
        poligono = [q for k, q in enumerate(poligono) if q != poligono[k - 1]]
        if len(poligono) < 3 or not all(dentro(q) for q in poligono):
            continue
        if "building" in tags:
            tipo = clasificar(tags)
            if tipo and area(poligono) >= 12 * DM * DM:
                edificios.append((tipo, poligono))
        elif tags.get("leisure") in ("park", "garden", "playground") or tags.get("place") == "square":
            if area(poligono) >= 100 * DM * DM:
                verdes.append(poligono)

    hoy = datetime.date.today().isoformat()
    with open(a.salida, "w", encoding="utf-8") as f:
        f.write("# Plano de MuadDib, generado por herramientas/importar_osm.py. No editar a mano.\n")
        f.write("MAPA v1\n")
        f.write(f"NOMBRE {a.nombre}\n")
        f.write(f"FUENTE © colaboradores de OpenStreetMap (ODbL) · descarga del {hoy} · bbox {a.bbox}\n")
        f.write(f"TAMANO {ancho} {largo}\n")
        for x, y in nodos_finales:
            f.write(f"N {x} {y}\n")
        for x, y, w in tramos_finales:
            f.write(f"C {x} {y} {w}\n")
        for tipo, poligono in edificios:
            f.write(f"E {tipo} " + " ".join(f"{x} {y}" for x, y in poligono) + "\n")
        for poligono in verdes:
            f.write("V " + " ".join(f"{x} {y}" for x, y in poligono) + "\n")

    cuenta = {t: sum(1 for e in edificios if e[0] == t) for t in "RCG"}
    print(f"{a.nombre}: {ancho / DM:.0f} × {largo / DM:.0f} m · {len(nodos_finales)} nodos, {len(tramos_finales)} tramos · "
          f"edificios R={cuenta['R']} C={cuenta['C']} G={cuenta['G']} · {len(verdes)} áreas verdes → {a.salida}")


if __name__ == "__main__":
    main()
