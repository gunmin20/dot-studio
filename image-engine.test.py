import importlib.util
from pathlib import Path
import unittest
from PIL import Image, ImageDraw

spec = importlib.util.spec_from_file_location('image_engine', Path(__file__).with_name('image-engine.py'))
engine = importlib.util.module_from_spec(spec)
spec.loader.exec_module(engine)

class PixelConversionTests(unittest.TestCase):
    def test_color_speckle_cleanup_preserves_high_contrast_details(self):
        image = Image.new('RGBA', (8, 8), (100, 100, 100, 255))
        image.putpixel((2, 2), (120, 110, 100, 255))
        image.putpixel((5, 5), (240, 240, 240, 255))
        result, _, _ = engine.pixelize(image, 8, 8, 16, False, clean_speckles=True)
        self.assertEqual(result.getpixel((2, 2)), (100, 100, 100, 255))
        self.assertEqual(result.getpixel((5, 5)), (240, 240, 240, 255))

    def test_detect_scaled_grid(self):
        image = Image.new('RGB', (8, 8))
        for y in range(8):
            for x in range(8):
                image.putpixel((x, y), (x * 30, y * 30, 100))
        scaled = image.resize((32, 32), Image.Resampling.NEAREST)
        self.assertEqual(engine.detect_grid(scaled), 4)
        self.assertEqual(engine.detect_grid(image), 1)
        self.assertEqual(engine.pixelize(scaled, 8, 8, 64, False, sampling='auto')[2],
                         engine.pixelize(image, 8, 8, 64, False, sampling='nearest')[2])

    def test_uniform_image_has_no_identifiable_grid(self):
        self.assertEqual(engine.detect_grid(Image.new('RGB', (32, 32), 'red')), 1)

    def test_edge_background_removed_but_enclosed_highlight_preserved(self):
        image = Image.new('RGB', (32, 32), 'white')
        draw = ImageDraw.Draw(image)
        draw.rectangle((8, 8, 23, 23), fill='purple')
        draw.rectangle((12, 12, 15, 15), fill='white')
        mask = engine.background_mask(image)
        self.assertTrue(mask[0, 0])
        self.assertFalse(mask[13, 13])

    def test_exact_grid_palette_and_binary_alpha(self):
        image = Image.new('RGB', (64, 64), 'white')
        ImageDraw.Draw(image).ellipse((12, 10, 48, 52), fill=(105, 55, 220))
        native, palette, pixels = engine.pixelize(image, 16, 32, 8, True)
        self.assertEqual(native.size, (16, 32))
        self.assertEqual(len(pixels), 512)
        self.assertLessEqual(len(palette), 8)
        self.assertTrue(all(p is None or p in palette for p in pixels))
        self.assertTrue(set(native.getchannel('A').getdata()).issubset({0, 255}))
        self.assertIn(None, pixels)

    def test_non_square_grid_preserves_shape_and_centers_it(self):
        image = Image.new('RGBA', (32, 32), 'purple')
        native, _, _ = engine.pixelize(image, 16, 32, 8, False)
        self.assertEqual(native.getbbox(), (0, 8, 16, 24))

    def test_alpha_threshold_is_selectable(self):
        image = Image.new('RGBA', (8, 8), (120, 40, 200, 100))
        image.putpixel((4, 4), (120, 40, 200, 255))
        low, _, _ = engine.pixelize(image, 8, 8, 8, False, 64)
        high, _, _ = engine.pixelize(image, 8, 8, 8, False, 128)
        self.assertEqual(low.getpixel((0, 0))[3], 255)
        self.assertEqual(high.getpixel((0, 0))[3], 0)
        self.assertEqual(high.getpixel((4, 4))[3], 255)

    def test_nearest_keeps_source_colors_while_box_averages(self):
        image = Image.new('RGB', (16, 16), 'red')
        for x in range(1, 16, 2):
            ImageDraw.Draw(image).line((x, 0, x, 15), fill='blue')
        nearest, _, _ = engine.pixelize(image, 8, 8, 8, False, sampling='nearest')
        average, _, _ = engine.pixelize(image, 8, 8, 8, False, sampling='box')
        self.assertEqual(nearest.getpixel((0, 0)), (0, 0, 255, 255))
        self.assertEqual(average.getpixel((0, 0)), (128, 0, 128, 255))

    def test_isolated_cleanup_is_optional_and_keeps_diagonal_details(self):
        image = Image.new('RGBA', (8, 8))
        for xy in [(0, 0), (3, 3), (4, 4), (7, 7)]:
            image.putpixel(xy, (120, 40, 200, 255))
        original, _, _ = engine.pixelize(image, 8, 8, transparent=False)
        cleaned, _, _ = engine.pixelize(image, 8, 8, transparent=False, remove_isolated=True)
        self.assertEqual(original.getpixel((0, 0))[3], 255)
        self.assertEqual(cleaned.getpixel((0, 0))[3], 0)
        self.assertEqual(cleaned.getpixel((7, 7))[3], 0)
        self.assertEqual(cleaned.getpixel((3, 3))[3], 255)
        self.assertEqual(cleaned.getpixel((4, 4))[3], 255)

    def test_cleanup_does_not_silently_return_an_empty_image(self):
        image = Image.new('RGBA', (8, 8))
        image.putpixel((3, 3), (120, 40, 200, 255))
        with self.assertRaises(ValueError):
            engine.pixelize(image, 8, 8, transparent=False, remove_isolated=True)

    def test_background_can_be_kept(self):
        image = Image.new('RGB', (32, 32), 'white')
        _, _, pixels = engine.pixelize(image, 8, 8, 8, False)
        self.assertNotIn(None, pixels)

    def test_dark_matte_removed_without_erasing_enclosed_dark_details(self):
        image = Image.new('RGB', (32, 32), 'black')
        draw = ImageDraw.Draw(image)
        draw.rectangle((6, 6, 25, 25), fill='purple')
        draw.rectangle((12, 12, 15, 15), fill='black')
        mask = engine.background_mask(image)
        self.assertTrue(mask[0, 0])
        self.assertFalse(mask[13, 13])

    def test_empty_background_is_not_silently_applied(self):
        with self.assertRaises(ValueError):
            engine.pixelize(Image.new('RGB', (32, 32), 'white'), 16, 16, 8, True)

if __name__ == '__main__':
    unittest.main()
