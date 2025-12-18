from PIL import Image, ImageDraw
import os

def create_icon(color, output_path, sizes=[16, 32, 48, 256]):
    """Create a multi-resolution .ico file with a colored circle"""
    images = []
    
    for size in sizes:
        # Create image with transparency
        img = Image.new('RGBA', (size, size), (0, 0, 0, 0))
        draw = ImageDraw.Draw(img)
        
        # Draw circle with anti-aliasing
        padding = max(2, size // 8)
        draw.ellipse(
            [padding, padding, size - padding, size - padding],
            fill=color,
            outline=None
        )
        
        images.append(img)
    
    # Save as .ico
    images[0].save(output_path, format='ICO', sizes=[(img.width, img.height) for img in images])
    print(f"Created {output_path}")

# Create output directory
os.makedirs('src/TeamsDeckBridge/Resources', exist_ok=True)

# Create three icons
create_icon((0, 120, 212, 255), 'src/TeamsDeckBridge/Resources/tray-normal.ico')     # Blue - Teams running
create_icon((255, 185, 0, 255), 'src/TeamsDeckBridge/Resources/tray-warning.ico')     # Orange - Teams not running
create_icon((232, 17, 35, 255), 'src/TeamsDeckBridge/Resources/tray-error.ico')       # Red - Error state

print("\nIcons created successfully!")
print("Install Pillow if needed: pip install Pillow")
