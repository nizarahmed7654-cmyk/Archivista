"""
debug_visualize.py
Run:  python debug_visualize.py <path_to_floor_plan_image>
Outputs:  debug_output.png  in the same folder as this script.

Colours:
  RED   = wall
  BLUE  = window
  GREEN = door
  CYAN  = arc exclusion circle (dashed)
  YELLOW= detected arc centre (dot)
"""

import sys, os, math
import cv2, numpy as np

# ── import detection logic from FloorPlanGen ──────────────────────────────────
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from FloorPlanGen import _detect_arcs, extract_walls, find_openings

def draw_debug(image_path: str):
    if not os.path.exists(image_path):
        print(f"Not found: {image_path}"); return

    gray = cv2.imread(image_path, cv2.IMREAD_GRAYSCALE)
    if gray is None:
        print("Cannot read image"); return

    # Work on a colour copy
    vis = cv2.cvtColor(gray, cv2.COLOR_GRAY2BGR)

    arcs     = _detect_arcs(gray)
    walls    = extract_walls(gray, arcs)
    openings = find_openings(gray, arcs)

    print(f"arcs={len(arcs)}  walls={len(walls)}  "
          f"windows={sum(1 for o in openings if o['type']=='window')}  "
          f"doors={sum(1 for o in openings if o['type']=='door')}")

    # Draw arc exclusion zones (cyan, dashed effect via two circles)
    from FloorPlanGen import ARC_EXCL_FACTOR
    for (ax, ay, ar) in arcs:
        excl_r = int(ar * ARC_EXCL_FACTOR)
        cv2.circle(vis, (ax, ay), ar,     (255, 200, 0), 1)   # actual arc
        cv2.circle(vis, (ax, ay), excl_r, (255, 255, 0), 1)   # exclusion zone
        cv2.circle(vis, (ax, ay), 5,      (0,   255, 255), -1) # centre dot
        cv2.putText(vis, f"r={ar}", (ax+6, ay-6),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.4, (0, 200, 200), 1)

    # Draw walls (red)
    for s in walls:
        cv2.line(vis, (s['x1'], s['y1']), (s['x2'], s['y2']), (0, 0, 220), 3)

    # Draw openings
    for o in openings:
        colour = (0, 200, 0) if o['type'] == 'door' else (220, 80, 0)  # green=door, blue=window
        label  = 'D' if o['type'] == 'door' else 'W'
        cv2.line(vis, (o['x1'], o['y1']), (o['x2'], o['y2']), colour, 4)
        mx = (o['x1'] + o['x2']) // 2
        my = (o['y1'] + o['y2']) // 2
        cv2.putText(vis, label, (mx-5, my-5),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.55, colour, 2)

    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'debug_output.png')
    cv2.imwrite(out, vis)
    print(f"Saved: {out}")

if __name__ == '__main__':
    if len(sys.argv) > 1:
        draw_debug(sys.argv[1].strip('"'))
    else:
        print("Usage: python debug_visualize.py <image_path>")
