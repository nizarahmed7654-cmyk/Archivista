import cv2
import numpy as np

IMAGE_PATH = 'Example-2-e1667330985926.png'

def analyze():
    print(f"[-] Analyzing {IMAGE_PATH}...")
    img = cv2.imread(IMAGE_PATH, cv2.IMREAD_GRAYSCALE)
    if img is None:
        print("Error reading image.")
        return

    # Basic Threshold
    _, thresh = cv2.threshold(img, 120, 255, cv2.THRESH_BINARY_INV)
    contours, _ = cv2.findContours(thresh, cv2.RETR_TREE, cv2.CHAIN_APPROX_SIMPLE)
    
    # 1. Analyze Contour Areas (to distinguish Text from Walls)
    areas = [cv2.contourArea(c) for c in contours]
    areas.sort(reverse=True)
    
    print("\n[DATA] Top 20 Contour Areas (Walls/Text mix):")
    print(areas[:20])
    
    print("\n[DATA] Small Contour Areas (likely Text):")
    # Sample from the middle/bottom
    if len(areas) > 50:
        print(areas[40:60])
    
    # 2. Analyze Room Closing
    # Try different kernel sizes and see if we detect > 1 room (indicating we successfully closed gaps)
    print("\n[TEST] Testing Gap Closing Kernels...")
    for k_size in [5, 10, 20, 30, 50]:
        kernel = np.ones((k_size, k_size), np.uint8)
        
        # Filter usage: Let's assume a dummy threshold of 500 for now to get clean-ish walls
        clean_mask = np.zeros_like(img)
        for c in contours:
            if cv2.contourArea(c) > 500:
                cv2.drawContours(clean_mask, [c], -1, 255, -1)
                
        # Close
        closed_mask = cv2.morphologyEx(clean_mask, cv2.MORPH_CLOSE, kernel)
        
        # Invert to find rooms
        room_mask = cv2.bitwise_not(closed_mask)
        room_cnts, _ = cv2.findContours(room_mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        
        # Filter tiny noise rooms
        valid_rooms = [c for c in room_cnts if cv2.contourArea(c) > 5000]
        
        print(f"   Kernel {k_size}px -> Found {len(valid_rooms)} valid rooms (>5000px area).")

if __name__ == "__main__":
    analyze()
