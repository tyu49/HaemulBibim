"""퇴근 게이지에 쓰는 그림을 UI 폴더에 만든다. numpy만 있으면 된다(Blender의 python으로 실행)."""
import os, struct, zlib
import numpy as np

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'UI')
N, S = 256, 4
Y, X = np.mgrid[0:N * S, 0:N * S] / S + .5 / S
INK, WHITE, RED, GOLD = (.13, .12, .2), (1, 1, 1), (.93, .2, .17), (1, .75, .2)


def capsule(a, b, r):
    a, b = np.array(a, float), np.array(b, float)
    d = b - a
    t = np.clip(((X - a[0]) * d[0] + (Y - a[1]) * d[1]) / max(d @ d, 1e-6), 0, 1)
    return np.hypot(X - a[0] - t * d[0], Y - a[1] - t * d[1]) - r


def box(x0, y0, x1, y1, r):
    qx, qy = abs(X - (x0 + x1) / 2) - (x1 - x0) / 2 + r, abs(Y - (y0 + y1) / 2) - (y1 - y0) / 2 + r
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


def union(*shapes):
    return np.minimum.reduce(shapes)


def path(r, *points):
    return union(*[capsule(a, b, r) for a, b in zip(points, points[1:])])


def save(name, *layers):
    """layers는 (모양, 색)이고 뒤의 것이 위에 놓인다."""
    image = np.zeros((N * S, N * S, 4))
    for shape, color in layers:
        inside = shape <= 0
        image[inside] = (*color, 1)
    image[..., :3] *= image[..., 3:]
    small = image.reshape(N, S, N, S, 4).mean((1, 3))
    small[..., :3] = np.where(small[..., 3:] > 0, small[..., :3] / np.maximum(small[..., 3:], 1e-6), 1)
    raw = b''.join(b'\0' + row.tobytes() for row in (small * 255 + .5).astype(np.uint8))
    chunk = lambda kind, data: struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data))
    with open(os.path.join(OUT, name + '.png'), 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', N, N, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


os.makedirs(OUT, exist_ok=True)

# 문으로 달려 나가는 사람
door = np.maximum(box(140, 22, 236, 234, 14), -box(160, 42, 216, 260, 4))
man = union(capsule((106, 52), (106, 52), 23), path(15, (98, 94), (78, 144)), path(11, (100, 92), (134, 112), (152, 94)),
            path(11, (94, 92), (58, 100), (42, 128)), path(13, (80, 146), (116, 168), (110, 214)), path(13, (76, 146), (62, 186), (24, 194)))
save('Left', (union(door, man) - 11, INK), (door, GOLD), (man, WHITE))

# 눈이 X가 된 얼굴
head = capsule((128, 128), (128, 128), 94)
cross = lambda x: union(capsule((x - 20, 86), (x + 20, 126), 9), capsule((x + 20, 86), (x - 20, 126), 9))
save('Down', (head - 13, INK), (head, WHITE), (union(cross(90), cross(166), capsule((98, 172), (158, 172), 9)), INK))

# 스페이스 키로 빨간 버튼 누르기
key = box(16, 150, 240, 232, 20)
cap, base = union(box(76, 66, 180, 112, 26)), box(58, 98, 198, 126, 12)
save('Press', (union(key, cap, base) - 10, INK), (key, WHITE), (base, GOLD), (cap, RED), (path(7, (92, 184), (92, 200), (164, 200), (164, 184)), INK))

# 내 캐릭터 발밑의 고리
save('Ring', (abs(np.hypot(X - 128, Y - 128) - 104) - 14, WHITE))
