"""What a published version has written down has to be readable for every later one: settings, saves and keys are found by
these names. Add new ones, never rename or remove one. If a setting is dropped, keep reading the old value (Core.LoadSettings)."""
import json, re, unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SETTINGS = '''aniso background_audio backup border brightness card cheat_health cheat_magic cheat_orbs cheat_rage confirm contrast
deadzone display effects enemy_health fov fps fps_content fps_corner fps_interval fps_limit fps_size gamma interface language
monitor movies on_start priority resolution resolution2 scaling shader sharpness size smoothing speakers texture_cache updates
vibrance vibration volume vsync window'''.split()
KEYS = '''ls_up ls_left ls_down ls_right cross square triangle circle l1 r1 l2 r2 l3 r3 rs_up rs_left rs_down rs_right up down
left right start select'''.split()


class Compatible(unittest.TestCase):
    source = (ROOT / 'launcher/src/Core.cs').read_text('utf-8-sig')

    def test_settings(self):
        self.assertEqual(set(SETTINGS) - set(re.findall(r'Id = "(\w+)"', self.source)), set())

    def test_keys(self):
        self.assertEqual([k for k in KEYS if not re.search(r'\("%s", "' % k, self.source)], [])

    def test_games_and_saves(self):
        games = json.loads((ROOT / 'launcher/games.json').read_text('utf8'))['games']
        self.assertEqual({g: (x['disc'], x['trophies']) for g, x in games.items()}, {
            'gow1': ('BCES00791', 'NPWR00950_00'), 'gow2': ('BCES00791', 'NPWR00951_00'),
            'coo': ('BCES01277', 'NPWR02070_00'), 'gos': ('BCES01277', 'NPWR02071_00')})
        self.assertEqual({g['id']: g['saves'] for g in json.loads((ROOT / 'recomplauncher.json').read_text('utf8'))['games']},
                         {g: [f'{{install}}/saves/{g}/gamedata/dev_hdd0/home/00000001/savedata'] for g in games})


if __name__ == '__main__':
    unittest.main()
