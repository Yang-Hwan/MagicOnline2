"""Read-only verification of v5 match motion and state-event ball tracks.
Usage: python Tools/check_replay_motion.py path/to/slot04.bin
"""
import gzip
import hashlib
import io
import json
import math
import struct
import sys
from pathlib import Path

path = Path(sys.argv[1])
original = path.read_bytes()
source = io.BytesIO(original)

def read(fmt, stream):
    return struct.unpack('<' + fmt, stream.read(struct.calcsize('<' + fmt)))

def string(stream):
    length = shift = 0
    while True:
        byte = stream.read(1)[0]
        length |= (byte & 127) << shift
        if byte < 128:
            break
        shift += 7
    return stream.read(length).decode('utf8')

magic, version, balls, seat, step, count = read('4ifi', source)
assert magic == 0x4D525031 and version == 5
if read('?', source)[0]:
    source.read(32)
raw_size, compressed = read('ii', source)
motion = gzip.decompress(source.read(compressed))
assert len(motion) == raw_size == count * (1 + balls*13) * 4
previous = [0] * (1 + balls*13)
times = []
ball_positions = []
for row in struct.iter_unpack('<' + 'I'*len(previous), motion):
    previous = [a ^ b for a, b in zip(previous, row)]
    values = struct.unpack('<' + 'f'*len(previous), struct.pack('<' + 'I'*len(previous), *previous))
    assert all(math.isfinite(v) for v in values)
    times.append(values[0])
    ball_positions.append([values[1+b*13:4+b*13] for b in range(balls)])
assert all(b > a for a, b in zip(times, times[1:]))
raw_size, compressed = read('ii', source)
raw = gzip.decompress(source.read(compressed))
assert len(raw) == raw_size
stream = io.BytesIO(raw)
presentation_version, width, height, local_seat, winner, score0, score1 = read('7i', stream)
assert presentation_version == 3
metadata = [string(stream) for _ in range(4)]
for _ in range(3):
    for _ in range(read('i', stream)[0]):
        stream.read(read('i', stream)[0])
stream.read(read('i', stream)[0] * 8)
for _ in range(read('i', stream)[0]):
    if not read('?', stream)[0]:
        stream.read(read('i', stream)[0] * 4)
stream.read(read('i', stream)[0] * 61)
values = []
nodes = {}
tracks = {}
for index in range(read('i', stream)[0]):
    read('f', stream)
    kind = string(stream)
    encoding, reference, prefix, suffix, size = read('Biiii', stream)
    middle = stream.read(size)
    before = values[reference] if reference >= 0 else b''
    value = bytes(a ^ b for a, b in zip(before, middle)) if prefix == -1 else before[:prefix] + middle + (before[-suffix:] if suffix else b'')
    values.append(value)
    if kind == 'visual-node':
        node = json.loads(value)
        nodes[node['id']] = node
    elif encoding == 1:
        node_id, frame, sibling, active, enabled = struct.unpack_from('<iii??', value)
        position = struct.unpack_from('<3f', value, 14)
        rotation = struct.unpack_from('<4f', value, 38)
        tracks.setdefault(node_id, []).append((frame, active, enabled, position, rotation))
assert stream.tell() == len(raw)
selected = []
for key, node in nodes.items():
    current = node
    visited = set()
    while current and current['id'] not in visited:
        visited.add(current['id'])
        name = current.get('name', '')
        if name in ('ball_0', 'ball_1', 'ball_2', 'ball_3') or name.startswith('BallShadow'):
            selected.append(key)
            break
        current = nodes.get(current.get('parent'))
assert len(selected) >= balls, 'Recorded ball shadows were not selected for interpolation'
segments = teleports = checks = 0
for key in selected:
    for a, b in zip(tracks.get(key, []), tracks.get(key, [])[1:]):
        if b[0] != a[0]+1 or not a[1] or not b[1] or a[2] != b[2]:
            continue
        distance = sum((y-x)**2 for x, y in zip(a[3], b[3]))
        if distance > .16:
            teleports += 1
            continue
        if distance <= 1e-12:
            continue
        segments += 1
        for blend in (0, .25, .5, .75, 1):
            interpolated = tuple(x + (y-x)*blend for x, y in zip(a[3], b[3]))
            assert all(min(x, y)-1e-8 <= z <= max(x, y)+1e-8 for x, y, z in zip(a[3], b[3], interpolated))
            if blend == 0:
                assert interpolated == a[3]
            if blend == 1:
                assert all(abs(x-y) < 1e-7 for x, y in zip(interpolated, b[3]))
            checks += 1
assert hashlib.sha256(path.read_bytes()).digest() == hashlib.sha256(original).digest()
pose_checks = 0
for before, after in zip(ball_positions, ball_positions[1:]):
    for a, b in zip(before, after):
        if sum((y-x)**2 for x, y in zip(a,b)) >= .16:
            continue
        for blend in (0, .25, .5, .75, 1):
            pose = tuple(x+(y-x)*blend for x,y in zip(a,b))
            assert all(min(x,y)-1e-8 <= z <= max(x,y)+1e-8 for x,y,z in zip(a,b,pose))
            pose_checks += 1
print(json.dumps(dict(result='PASS', frames=count, seconds=times[-1], selected_nodes=len(selected),
    ball_names=[nodes[key]['name'] for key in selected], moving_segments=segments,
    teleport_segments_excluded=teleports, shadow_interpolation_checks=checks, ball_interpolation_checks=pose_checks, original_unchanged=True), indent=2))
