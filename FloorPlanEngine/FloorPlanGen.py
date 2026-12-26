"""
FloorPlanGen.py  -  Archivista
Outputs data.json with wall/window/door lines in image pixel coordinates.
Unity Editor reads this JSON and lets the user correct lines before building 3D.
"""
import cv2, numpy as np, sys, os, math, json

if getattr(sys,'frozen',False):
    APP = os.path.dirname(sys.executable)
else:
    APP = os.path.dirname(os.path.abspath(__file__))

OUTPUT_FILE = os.path.join(APP, 'data.json')

MIN_WALL_PX  = 60
MIN_WIN_PX   = 20
LINE_SNAP    = 18
ARC_MIN_R    = 15
ARC_MAX_R    = 120

def extract_walls(img):
    _, bw = cv2.threshold(img, 128, 255, cv2.THRESH_BINARY_INV)
    bw = cv2.morphologyEx(bw, cv2.MORPH_OPEN,
         cv2.getStructuringElement(cv2.MORPH_RECT,(3,3)), iterations=1)
    h_segs, v_segs = [], []
    for orient in ('H','V'):
        k = cv2.getStructuringElement(cv2.MORPH_RECT,
            (MIN_WALL_PX,1) if orient=='H' else (1,MIN_WALL_PX))
        mask = cv2.morphologyEx(bw, cv2.MORPH_OPEN, k)
        for c in cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)[0]:
            x,y,w,h = cv2.boundingRect(c)
            if orient=='H' and w >= MIN_WALL_PX:
                h_segs.append({'x1':x,'y1':y+h//2,'x2':x+w,'y2':y+h//2,'type':'wall'})
            elif orient=='V' and h >= MIN_WALL_PX:
                v_segs.append({'x1':x+w//2,'y1':y,'x2':x+w//2,'y2':y+h,'type':'wall'})
    return h_segs + v_segs

def find_windows(img):
    _, bw = cv2.threshold(img, 128, 255, cv2.THRESH_BINARY_INV)
    bw = cv2.morphologyEx(bw, cv2.MORPH_OPEN,
         cv2.getStructuringElement(cv2.MORPH_RECT,(3,3)), iterations=1)
    wins = []
    for orient in ('H','V'):
        k = cv2.getStructuringElement(cv2.MORPH_RECT,
            (MIN_WALL_PX,1) if orient=='H' else (1,MIN_WALL_PX))
        mask = cv2.morphologyEx(bw, cv2.MORPH_OPEN, k)
        segs_by_line = {}
        for c in cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)[0]:
            x,y,w,h = cv2.boundingRect(c)
            if orient=='H' and w >= MIN_WALL_PX:
                key = round((y+h/2)/LINE_SNAP)*LINE_SNAP
                segs_by_line.setdefault(key,[]).append((x, x+w, y+h//2))
            elif orient=='V' and h >= MIN_WALL_PX:
                key = round((x+w/2)/LINE_SNAP)*LINE_SNAP
                segs_by_line.setdefault(key,[]).append((y, y+h, x+w//2))
        for key, segs in segs_by_line.items():
            segs.sort()
            for i in range(len(segs)-1):
                gap = segs[i+1][0] - segs[i][1]
                if gap >= MIN_WIN_PX:
                    mid = (segs[i][1] + segs[i+1][0]) // 2
                    coord = segs[i][2]
                    if orient=='H':
                        wins.append({'x1':segs[i][1],'y1':coord,
                                     'x2':segs[i+1][0],'y2':coord,'type':'window'})
                    else:
                        wins.append({'x1':coord,'y1':segs[i][1],
                                     'x2':coord,'y2':segs[i+1][0],'type':'window'})
    return wins

def find_doors(img):
    """
    Detect door arc centres using HoughCircles.
    Returns list of (cx, cy, radius) for each arc found.
    Used only to CLASSIFY gaps — not to create new lines.
    """
    _, bw = cv2.threshold(img, 128, 255, cv2.THRESH_BINARY_INV)
    blurred = cv2.GaussianBlur(bw, (5, 5), 0)
    circles = cv2.HoughCircles(
        blurred, cv2.HOUGH_GRADIENT,
        dp=1, minDist=40,
        param1=50, param2=18,
        minRadius=15, maxRadius=150
    )
    arcs = []
    if circles is not None:
        for c in np.uint16(np.around(circles[0])):
            arcs.append((int(c[0]), int(c[1]), int(c[2])))
    return arcs

def create_json_from_image(image_path):
    if not os.path.exists(image_path):
        print(f"Not found: {image_path}"); return
    img = cv2.imread(image_path, cv2.IMREAD_GRAYSCALE)
    if img is None:
        print("Cannot read image"); return

    h, w = img.shape
    walls   = extract_walls(img)
    gaps    = find_windows(img)   # all gaps (windows + doors)
    arcs    = find_doors(img)     # arc centres for door classification

    # Classify each gap: if an arc centre is within (arc_radius * 1.4) of the
    # gap centre, it is a door opening; otherwise it is a window
    classified = []
    win_count  = 0
    door_count = 0
    for gap in gaps:
        gx, gy   = gap['x1'] + (gap['x2'] - gap['x1']) / 2, gap['y1'] + (gap['y2'] - gap['y1']) / 2
        is_door  = False
        for (ax, ay, ar) in arcs:
            dist = ((gx - ax) ** 2 + (gy - ay) ** 2) ** 0.5
            if dist < ar * 1.4:
                is_door = True
                break
        entry = dict(gap)
        entry['type'] = 'door' if is_door else 'window'
        classified.append(entry)
        if is_door: door_count += 1
        else:       win_count  += 1

    data = {
        'image_width':  w,
        'image_height': h,
        'image_path':   image_path,
        'lines': walls + classified
    }

    with open(OUTPUT_FILE,'w') as f:
        json.dump(data, f, indent=2)

    print(f"OK walls={len(walls)} windows={win_count} doors={door_count}")

if __name__ == '__main__':
    if len(sys.argv) > 1:
        create_json_from_image(sys.argv[1].strip('"'))