"""
밸런스 시뮬레이터: 실제 게임 데이터(웨이브 표, 적/아군 능력치, 강화 레벨, 스킬, 맵 경로와 배치 칸)를 읽어
요리로 버는 음식 속도를 가정한 채 20웨이브를 빠르게 돌려 본다. 게임 코드의 규칙을 그대로 따라 한다.

사용법 (프로젝트 루트에서):
    python Tools/Balance/simulate.py --cook 4               # 요리사 1명이 분당 4개(러시 때는 둘 다 요리)
    python Tools/Balance/simulate.py --cook 4 --rush-cooks 1  # 러시 때도 한 명은 방어 맵(스킬 사용)
    python Tools/Balance/simulate.py --sweep                # 요리 속도/러시 전략별 비교
    python Tools/Balance/simulate.py --set growth=0.2 count=1.3   # 에셋을 바꾸기 전에 조정값 시험

가정:
- 평소에는 한 명이 요리(분당 --cook개), 한 명은 방어 맵에서 소환/강화/스킬을 쓴다.
- 러시 웨이브에는 --rush-cooks 명이 요리한다(2명이면 방어 맵이 비어 스킬을 못 쓴다). 러시 납품 보상은 2배.
- 요리사는 다음에 살 것(빈 칸 소환 → 가장 낮은 레벨 강화)에 필요한 요리를 --smart 비율만큼 만든다(나머지는 골고루).
- 빈 칸에는 다음 웨이브를 이기는 속성을 먼저 놓되 한 속성은 3칸까지만 놓는다. 회수(R)는 따라 하지 않는다.
"""
import argparse
import json
import math
import os
import random
import re

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
DATA = os.path.join(ROOT, 'Assets', '_Project', 'Data')

FIRE, WATER, GRASS = 0, 1, 2
NORMAL, RUSHER, TANK, BOSS = 0, 1, 2, 3
WAVE_NORMAL, WAVE_RUSH, WAVE_BOSS = 0, 1, 2
OVERRIDES = {}


def mult(attacker, defender):
    if attacker == defender:
        return 1.0
    strong = {FIRE: GRASS, GRASS: WATER, WATER: FIRE}
    return 2.0 if strong[attacker] == defender else 0.5


def counter_of(defender):
    return {GRASS: FIRE, WATER: GRASS, FIRE: WATER}[defender]


# ---------------------------------------------------------------- 데이터 읽기

def read_fields(path):
    fields = {}
    lines = open(path, encoding='utf-8').read().split('\n')
    i = 0
    while i < len(lines):
        m = re.match(r'^  (\w+):\s*(.*)$', lines[i])
        if m:
            key, value = m.group(1), m.group(2)
            if value == '' and i + 1 < len(lines) and lines[i + 1].startswith('  - '):
                items = []
                while i + 1 < len(lines) and lines[i + 1].startswith('  - '):
                    items.append(lines[i + 1][4:].strip())
                    i += 1
                fields[key] = items
            else:
                fields[key] = value
        i += 1
    return fields


def num(fields, key, default):
    try:
        return float(fields[key])
    except (KeyError, ValueError, TypeError):
        return default


def nums(fields, key, default):
    value = fields.get(key)
    if isinstance(value, str) and value and len(value) % 8 == 0 and re.fullmatch(r'[0-9a-f]+', value):
        # Unity는 int[]를 4바이트(리틀 엔디언) 16진수 문자열로 저장한다.
        return [float(int.from_bytes(bytes.fromhex(value[i:i + 8]), 'little', signed=True)) for i in range(0, len(value), 8)]
    if isinstance(value, list):
        try:
            return [float(v) for v in value]
        except ValueError:
            pass
    return default


def load_allies():
    allies = {}
    for name in os.listdir(DATA):
        if name.startswith('Ally_') and name.endswith('.asset'):
            f = read_fields(os.path.join(DATA, name))
            key = (int(f['element']), int(f['tier']))
            allies[key] = dict(
                style=int(f['style']), damage=num(f, 'damage', 0), interval=num(f, 'attackInterval', 1),
                range=num(f, 'range', 3), speed=num(f, 'projectileSpeed', 10), splash=num(f, 'splashRadius', 0),
                slow=num(f, 'slowAmount', 0), slow_s=num(f, 'slowSeconds', 0), root_s=num(f, 'rootSeconds', 0),
                root_r=num(f, 'rootRadius', 0), element=int(f['element']), tier=int(f['tier']))
    return allies


def load_enemies():
    enemies = {}
    for name in os.listdir(DATA):
        if name.startswith('Enemy_') and name.endswith('.asset'):
            f = read_fields(os.path.join(DATA, name))
            enemies[int(f['kind'])] = dict(
                hp=num(f, 'baseHp', 40), speed=num(f, 'speed', 1), damage=int(num(f, 'restaurantDamage', 1)),
                resist=num(f, 'crowdControlResist', 0), cycle=num(f, 'elementCycleSeconds', 0))
    return enemies


def load_balance():
    f = read_fields(os.path.join(DATA, 'GameBalance.asset'))
    start = re.findall(r'-?\d+', str(f.get('startingFood', '{x: 1, y: 1, z: 1}')))
    return dict(
        hp=int(num(f, 'restaurantMaxHp', 20)), start=[int(v) for v in start],
        costs=[int(v) for v in nums(f, 'levelCosts', [1, 1, 2, 4, 6])],
        level_damage=nums(f, 'levelDamage', [1, 1.4, 1, 1.35, 1.75]),
        level_range=nums(f, 'levelRange', [1, 1.06, 1, 1.05, 1.12]),
        prep=num(f, 'prepSeconds', 20), first_prep=num(f, 'firstPrepSeconds', 25),
        growth=num(f, 'hpGrowthPerWave', 0.34), count=num(f, 'enemyCountScale', 1.35),
        rush_mult=int(num(f, 'rushRewardMultiplier', 2)),
        focus_mult=num(f, 'focusDamageMultiplier', 2), focus_s=num(f, 'focusSeconds', 6), focus_cd=num(f, 'focusCooldown', 15),
        rally_r=num(f, 'rallyRadius', 3.5), rally_bonus=num(f, 'rallyAttackSpeedBonus', 0.5),
        rally_s=num(f, 'rallySeconds', 8), rally_cd=num(f, 'rallyCooldown', 25))


def load_waves():
    text = open(os.path.join(DATA, 'WaveTable.asset'), encoding='utf-8').read()
    waves = []
    for block in re.split(r'\n  - type: ', text)[1:]:
        wave_type = int(block.split('\n', 1)[0])
        groups = []
        for g in re.finditer(r'- kind: (\d+)\s+element: (\d+)\s+count: (\d+)\s+interval: ([\d.]+)\s+startDelay: ([\d.]+)', block):
            groups.append(dict(kind=int(g.group(1)), element=int(g.group(2)), count=int(g.group(3)),
                               interval=float(g.group(4)), delay=float(g.group(5))))
        waves.append(dict(type=wave_type, groups=groups))
    return waves


def load_layout():
    with open(os.path.join(DATA, 'MapLayout.json'), encoding='utf-8') as f:
        d = json.load(f)['defense']
    return [(p['x'], p['y']) for p in d['path']], [(s['x'], s['y']) for s in d['slots']]


def scaled(group, scale):
    """게임 코드(WaveDefinition.ScaledCount)와 같은 반올림(짝수 쪽)."""
    return group['count'] if group['kind'] == BOSS else max(1, round(group['count'] * scale))


# ---------------------------------------------------------------- 시뮬레이션

class Route:
    def __init__(self, points):
        self.points = points
        self.cum = [0.0]
        for i in range(1, len(points)):
            self.cum.append(self.cum[-1] + math.dist(points[i - 1], points[i]))
        self.length = self.cum[-1]

    def at(self, d):
        if d <= 0:
            return self.points[0]
        for i in range(1, len(self.points)):
            if d <= self.cum[i]:
                seg = self.cum[i] - self.cum[i - 1]
                t = (d - self.cum[i - 1]) / seg if seg else 0
                (ax, ay), (bx, by) = self.points[i - 1], self.points[i]
                return (ax + (bx - ax) * t, ay + (by - ay) * t)
        return self.points[-1]


def slot_value(slot, route, reach=3.2):
    covered, d = 0.0, 0.0
    while d < route.length:
        if math.dist(route.at(d), slot) <= reach:
            covered += 0.1
        d += 0.1
    return covered


def tier_of(level):
    return 0 if level <= 0 else 1 if level < 3 else 2


def simulate(cook_per_min=4.0, rush_cooks=2, smart=0.7, skills=True, verbose=True, seed=1):
    rnd = random.Random(seed)
    allies_def = load_allies()
    enemies_def = load_enemies()
    bal = load_balance()
    o = OVERRIDES
    for key in ('growth', 'count', 'prep'):
        if key in o:
            bal[key] = o[key]
    if 'costs' in o:
        bal['costs'] = [int(v) for v in o['costs']]
    if 'ldmg' in o:
        bal['level_damage'] = list(o['ldmg'])
    for kind, key in ((NORMAL, 'normal_hp'), (RUSHER, 'rusher_hp'), (TANK, 'tank_hp'), (BOSS, 'boss_hp')):
        if key in o:
            enemies_def[kind]['hp'] = o[key]
    if 'dmg' in o:
        for a in allies_def.values():
            a['damage'] *= o['dmg']
    waves = load_waves()
    path, slots = load_layout()
    route = Route(path)
    order = sorted(range(len(slots)), key=lambda i: -slot_value(slots[i], route))
    coverage = {i: slot_value(slots[i], route) for i in range(len(slots))}

    food = list(bal['start'])
    placed = {}  # 칸 -> [속성, 레벨]
    hp = bal['hp']
    kills = leaks = 0
    total_time = 0.0
    earned = 0.0
    want = FIRE
    spent_total = 0

    def stats(i):
        element, level = placed[i]
        a = allies_def[(element, tier_of(level))]
        return a, a['damage'] * bal['level_damage'][level - 1], a['range'] * bal['level_range'][level - 1]

    def summon_choices():
        # 다음 웨이브를 이기는 속성을 먼저, 한 속성은 3칸까지만(속성을 고루 갖춘다)
        have = [sum(1 for v in placed.values() if v[0] == e) for e in range(3)]
        return [e for e in sorted(range(3), key=lambda e: (e != want, have[e])) if have[e] < 3]

    def needed():
        """요리사가 만들 음식: 다음에 살 것(빈 칸 소환 → 가장 낮은 레벨 강화)의 속성"""
        if any(i not in placed for i in order) and summon_choices():
            return summon_choices()[0]
        open_slots = [i for i in order if i in placed and placed[i][1] < 5]
        if open_slots:
            return placed[min(open_slots, key=lambda k: (placed[k][1], order.index(k)))][0]
        return want

    def spend():
        nonlocal spent_total
        while True:
            empty = [i for i in order if i not in placed]
            if empty:
                pick = next((e for e in summon_choices() if food[e] >= bal['costs'][0]), None)
                if pick is not None:
                    food[pick] -= bal['costs'][0]
                    spent_total += bal['costs'][0]
                    placed[empty[0]] = [pick, 1]
                    continue
            upgradable = [i for i in order if i in placed and placed[i][1] < 5
                          and food[placed[i][0]] >= bal['costs'][placed[i][1]]]
            if upgradable:
                i = min(upgradable, key=lambda k: (placed[k][1], order.index(k)))
                cost = bal['costs'][placed[i][1]]
                food[placed[i][0]] -= cost
                spent_total += cost
                placed[i][1] += 1
                continue
            break

    log = []
    for number, wave in enumerate(waves, start=1):
        counts = [sum(scaled(g, bal['count']) for g in wave['groups'] if g['element'] == e and g['kind'] != BOSS) for e in range(3)]
        want = counter_of(max(range(3), key=lambda e: counts[e]))
        rush = wave['type'] == WAVE_RUSH
        prep = bal['first_prep'] if number == 1 else bal['prep']

        def cook(seconds, during_rush):
            nonlocal earned
            cooks = rush_cooks if during_rush else 1
            per = cook_per_min / 60.0 * cooks * (bal['rush_mult'] if during_rush else 1)
            earned += per * seconds
            while earned >= 1:
                earned -= 1
                element = needed() if rnd.random() < smart else rnd.randrange(3)
                food[element] += 1

        cook(prep, False)
        spend()

        schedule = []
        for g in wave['groups']:
            for k in range(scaled(g, bal['count'])):
                schedule.append((g['delay'] + k * g['interval'], g['kind'], g['element']))
        schedule.sort()
        hp_mult = 1 + bal['growth'] * (number - 1)
        defender = not (rush and rush_cooks >= 2)
        enemies, pending = [], []
        cooldown = {i: 0.4 for i in placed}
        focus_until = rally_until = 0.0
        focus_ready = rally_ready = 0.0
        focus_slot = None
        rallied = set()
        t, si = 0.0, 0
        wave_kills = wave_leaks = 0
        next_spend = 5.0
        dt = 0.05
        while si < len(schedule) or enemies or pending:
            t += dt
            cook(dt, rush)
            if defender and t >= next_spend:
                spend()
                for i in placed:
                    cooldown.setdefault(i, 0.4)
                next_spend = t + 5.0
            # 스킬(방어 맵에 사람이 있을 때만)
            if skills and defender and placed and enemies:
                if t >= focus_ready:
                    focus_slot = max(placed, key=lambda i: stats(i)[1] * coverage[i])
                    focus_until, focus_ready = t + bal['focus_s'], t + bal['focus_cd']
                if t >= rally_ready:
                    center = max(slots, key=lambda c: sum(1 for i in placed if math.dist(slots[i], c) <= bal['rally_r']))
                    rallied = {i for i in placed if math.dist(slots[i], center) <= bal['rally_r']}
                    rally_until, rally_ready = t + bal['rally_s'], t + bal['rally_cd']
            while si < len(schedule) and schedule[si][0] <= t:
                _, kind, element = schedule[si]
                d = enemies_def[kind]
                enemies.append(dict(kind=kind, element=element, hp=d['hp'] * hp_mult, d=0.0, speed=d['speed'], slow_until=0,
                                    slow=0, root_until=0, resist=d['resist'], cycle=d['cycle'], ctime=0, dmg=d['damage']))
                si += 1
            for e in enemies:
                if e['cycle'] > 0:
                    e['ctime'] += dt
                    if e['ctime'] >= e['cycle']:
                        e['ctime'] = 0
                        e['element'] = (e['element'] + 1) % 3
                if t < e['root_until']:
                    continue
                e['d'] += e['speed'] * (1 - e['slow'] if t < e['slow_until'] else 1) * dt
            for e in [e for e in enemies if e['d'] >= route.length]:
                enemies.remove(e)
                hp -= e['dmg']
                wave_leaks += 1
            for i in list(placed):
                a, damage, reach = stats(i)
                cooldown[i] = cooldown.get(i, 0.4) - dt
                if cooldown[i] > 0:
                    continue
                pos = slots[i]
                best = None
                for e in enemies:
                    if math.dist(route.at(e['d']), pos) <= reach and (best is None or e['d'] > best['d']):
                        best = e
                if best is None:
                    cooldown[i] = 0.1
                    continue
                if i == focus_slot and t < focus_until:
                    damage *= bal['focus_mult']
                interval = a['interval'] / (1 + bal['rally_bonus'] if i in rallied and t < rally_until else 1)
                flight = min(0.6, max(0.06, math.dist(route.at(best['d']), pos) / a['speed']))
                pending.append((t + flight, a, damage, best))
                cooldown[i] = interval
            for hit in [h for h in pending if h[0] <= t]:
                pending.remove(hit)
                _, a, damage, target = hit
                point = route.at(target['d'])
                if a['style'] == 1 and a['splash'] > 0:
                    victims = [e for e in enemies if math.dist(route.at(e['d']), point) <= a['splash']]
                else:
                    victims = [target] if target in enemies else []
                for e in victims:
                    if a['slow_s'] > 0:
                        e['slow'] = max(e['slow'], a['slow'] * (1 - e['resist']))
                        e['slow_until'] = max(e['slow_until'], t + a['slow_s'])
                    e['hp'] -= damage * mult(a['element'], e['element'])
                if a['root_s'] > 0:
                    rooted = [e for e in enemies if math.dist(route.at(e['d']), point) <= a['root_r']] if a['root_r'] > 0 else victims
                    for e in rooted:
                        e['root_until'] = max(e['root_until'], t + a['root_s'] * (1 - e['resist']))
                for e in [e for e in victims if e['hp'] <= 0 and e in enemies]:
                    enemies.remove(e)
                    wave_kills += 1
            if hp <= 0:
                break
        kills += wave_kills
        leaks += wave_leaks
        total_time += t + prep
        layout = ''.join('-' if i not in placed else 'FWG'[placed[i][0]] + str(placed[i][1]) for i in range(len(slots)))
        tag = 'RUSH' if rush else 'BOSS' if wave['type'] == WAVE_BOSS else ''
        log.append((number, hp))
        if verbose:
            print(f"wave {number:2d} {tag:4s} hp={max(hp, 0):2d} kills={wave_kills:2d} leaks={wave_leaks:2d} {round(t):3d}s food={sum(food):3d} slots={layout}")
        if hp <= 0:
            break
    if verbose:
        result = 'CLEAR' if hp > 0 else f'GAME OVER at wave {log[-1][0]}'
        print(f"=> {result}  (총 {total_time / 60:.1f}분, 처치 {kills}, 통과 {leaks}, 사용한 음식 {spent_total}, 남은 음식 {sum(food)})")
    return hp > 0, log[-1][0], max(hp, 0), total_time


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--cook', type=float, default=4.0, help='요리사 1명이 분당 만드는 요리 수')
    parser.add_argument('--rush-cooks', type=int, default=2, help='러시 웨이브 때 요리하는 사람 수')
    parser.add_argument('--smart', type=float, default=0.7, help='다음 웨이브에 맞는 요리를 고르는 비율(0~1)')
    parser.add_argument('--no-skills', action='store_true')
    parser.add_argument('--sweep', action='store_true')
    parser.add_argument('--seeds', type=int, default=3, help='--sweep 때 칸마다 돌리는 횟수')
    parser.add_argument('--set', nargs='*', default=[], help='조정값 예) growth=0.2 count=1.3 normal_hp=60')
    args = parser.parse_args()
    for pair in args.set:
        k, v = pair.split('=')
        OVERRIDES[k] = [float(x) for x in v.split(',')] if ',' in v else float(v)
    if args.sweep:
        for cook in (3, 4, 5, 6):
            row = []
            for rush in (1, 2):
                results = [simulate(cook, rush, args.smart, not args.no_skills, verbose=False, seed=s) for s in range(1, args.seeds + 1)]
                wins = sum(1 for r in results if r[0])
                avg_wave = sum(r[1] for r in results) / len(results)
                avg_hp = sum(r[2] for r in results) / len(results)
                row.append(f"러시 요리사 {rush}명: 클리어 {wins}/{len(results)}, 평균 도달 {avg_wave:4.1f}웨이브, 남은 체력 {avg_hp:4.1f}")
            print(f"분당 {cook}개 | " + " | ".join(row))
    else:
        simulate(args.cook, args.rush_cooks, args.smart, not args.no_skills)
