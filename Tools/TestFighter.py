"""Round-trip checks on isolated copies, including a Unity integration fixture."""
import json
from pathlib import Path
import shutil
import tempfile
from BakeFighter import SOURCE, ROOT, TARGET, bake


def main():
    baseline = bake()
    assert baseline == TARGET.read_bytes(), 'Stale TwinFin.bytes'
    with tempfile.TemporaryDirectory() as temp:
        folder = Path(temp)
        shutil.copy(SOURCE/'Systems.json', folder)
        for table in SOURCE.glob('*.csv'):
            shutil.copy(table, folder)

        def replace(name, old, new):
            path = folder / (name + '.csv')
            text = (SOURCE / path.name).read_text()
            assert old in text
            path.write_text(text.replace(old, new, 1))
            return path

        cases = [
            ('Aircraft', ',18954.1074,', ',-1,', 'kg'),
            ('Aircraft', ',164000,', ',NaN,', 'ix'),
            ('Stations', 'WingR,', 'WingL,', 'id'),
            ('Stations', '16.95625,Wing', '16.95625,Bad', 'profile'),
            ('Stations', '16.95625,Wing', '0,Wing', 'area_m2'),
            ('Controls', 'TailL,', 'FinR,', 'id'),
            ('Atmosphere', '1000,', '0,', 'alt_m'),
            ('Engines', '113521.844,1.1', '113521.844,0', 'tau_s'),
            ('Body', '10,0.24', '10,-0.24', 'cd'),
            ('Polars', 'Wing,-180,0,', 'Wing,-180,0.1,', 'cl'),
        ]
        for name, old, new, field in cases:
            path = replace(name, old, new)
            try:
                bake(folder)
            except ValueError as exc:
                assert path.name + ':' in str(exc) and ': ' + field + ':' in str(exc), exc
                print('Rejected', str(exc).split(path.name)[1], name)
            else:
                raise AssertionError(name)
            shutil.copy(SOURCE / path.name, path)
        replace('Body', 'Hull,0,0.13', 'Hull,0,0.26')
        modified = bake(folder)
        assert modified != TARGET.read_bytes(), 'Change missed'
        assert json.loads(modified)['hull'][0]['cd'] == .26
        output = ROOT / 'Logs/FighterDoubleDrag.bytes'
        output.parent.mkdir(exist_ok=True)
        output.write_bytes(modified)
        print('PASS. Temporary editor fixture:', output)


if __name__ == '__main__':
    main()
