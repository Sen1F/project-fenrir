#!/usr/bin/env python3
"""Checks the skill pool in PROGRESSION.md and walks the path in every order of choices.

The document is the only source: this reads the skills from its text, applies the rules of its
section "How the next three doors are picked" and fails if any order of choices, for any element,
ever comes to fewer than three valid doors. Needs nothing but Python 3.

  tools/offline/check_progression.py                    the pool, then every order (1 path seed, about a minute)
  tools/offline/check_progression.py --seeds 10         the same with more path seeds
  tools/offline/check_progression.py --walk Fire --seed 3 --style Patience,Wisdom --pick "Swallow;Debt"
                                                        one path, with the doors seen and closed;
                                                        without --pick for a step, the first door
"""
import argparse
import itertools
import random
import re
import sys
from collections import Counter
from pathlib import Path

DOCUMENT = Path(__file__).resolve().parents[2] / "PROGRESSION.md"
ELEMENTS = ["Fire", "Water", "Earth", "Air"]
SEATS = {"hand", "guard", "breath", "blade", "ground", "blood", "echo"}
BLOCKS = {"now", "store", "echo", "debt", "floor", "foe", "body", "omen", "oath"}
TRAITS = ["Aggression", "Mercy", "Curiosity", "Sacrifice", "Dominance",
          "Loyalty", "Wisdom", "Exploration", "Recklessness", "Patience"]
DEPTHS = {"one": 1, "two": 2, "three": 3}
CHOICES, LATE_FROM = 9, 4


class Door:
    def __init__(self, name, seat, block):
        self.name, self.seat, self.block = name, seat, block
        self.element = self.trait = self.base = self.turn = self.move = None
        self.depth, self.late, self.vow = 0, False, False
        self.leads, self.lead_seats = [], []
        self.after, self.refused = [], None
        self.clashes = set()

    @property
    def strange(self):
        return bool(self.after)

    def __repr__(self):
        return self.name


# ── Reading ──────────────────────────────────────────────────────────────────

def read(text):
    doors, problems = {}, []
    element = depth = None
    head = re.compile(r"^\*\*(.+?)\*\* \((\w+), (\w+)(, vow)?(?:; (\w+), (early|late))?\)\. (.+)$")
    for line in text.splitlines():
        if line.startswith("#"):
            element = depth = None
            section = re.match(r"^#### (\w+), (?:depth (\w+)|behind a strange order)$", line)
            if section:
                element, depth = section[1], DEPTHS.get(section[2], 0)
            elif line.startswith("### The shared pool"):
                element = "Shared"
        found = head.match(line) if element else None
        if not found:
            continue
        door = Door(found[1], found[2], found[3])
        door.vow, door.trait, door.late = bool(found[4]), found[5], found[6] == "late"
        door.element, door.depth = (None if element == "Shared" else element), depth or 0
        parts = re.split(r" ?\*\*([A-Z][^*]*?):\*\* ", found[7])
        fields = dict(zip(parts[1::2], parts[2::2]))
        for needed in ("Price", "When"):
            if needed not in fields:
                problems.append(f"{door}: no {needed}")
        for key, value in fields.items():
            if key.startswith("Turn, "):
                turn = Door(key[6:], door.seat, door.block)
                turn.element, turn.depth, turn.base = door.element, door.depth, door
                door.turn = turn
            elif key == "Move":
                door.move = re.split(r"[;.]", value)[0]
            elif key == "Leads to":
                for lead in value.rstrip(". ").split(", "):
                    seat = re.match(r"anything of the (\w+)$", lead)
                    (door.lead_seats if seat else door.leads).append(seat[1] if seat else lead)
            elif key == "Opens":
                opens = re.match(r"(.+), then (.+), with (.+) refused\.$", value)
                if opens:
                    door.after, door.refused = [opens[1], opens[2]], opens[3]
                else:
                    problems.append(f"{door}: cannot read what opens it")
        for one in filter(None, (door, door.turn)):
            if one.name in doors:
                problems.append(f"{one}: the name is used twice")
            doors[one.name] = one
    for first, second in re.findall(r"^- \*\*(.+?)\*\* never meets \*\*(.+?)\*\*", text, re.M):
        if first not in doors or second not in doors:
            problems.append(f"clash {first} / {second}: unknown skill")
            continue
        doors[first].clashes.add(second)
        doors[second].clashes.add(first)
    for door in doors.values():
        if door.base:
            door.clashes = door.base.clashes
    return doors, problems


def check_pool(doors, problems, text):
    skills = [d for d in doors.values() if not d.base]
    names = {d.name for d in skills}
    led_to = {lead for d in skills for lead in d.leads}
    for d in skills:
        if d.seat not in SEATS or d.block not in BLOCKS:
            problems.append(f"{d}: unknown seat or building block")
        for other in d.leads + d.after + ([d.refused] if d.refused else []):
            if other not in names:
                problems.append(f"{d}: names {other}, which does not exist")
            elif doors[other].element not in (d.element, None):
                problems.append(f"{d}: names {other}, of another element")
        if not d.strange and not d.leads:
            problems.append(f"{d}: leads nowhere")
        if not d.strange and d.name not in led_to:
            problems.append(f"{d}: nothing leads to it")
        if d.element and d.depth in (1, 2) and not d.turn:
            problems.append(f"{d}: no turn")
    for element in ELEMENTS:
        for depth in (1, 2, 3):
            here = [d for d in skills if d.element == element and d.depth == depth]
            if len(here) != 6 or len({d.seat for d in here}) != 6:
                problems.append(f"{element} depth {depth}: needs six skills on six seats")
        if sum(d.element == element and d.strange for d in skills) != 2:
            problems.append(f"{element}: needs two skills behind a strange order")
    shared = Counter((d.trait, d.late) for d in skills if not d.element)
    if shared != Counter(itertools.product(TRAITS, (False, True))):
        problems.append("shared pool: needs one early and one late skill for each trait")
    moves = Counter(d.move for d in skills if d.move)
    problems += [f"move {m} is taught by {n} doors" for m, n in moves.items() if n > 1]
    if any(re.search(r"\d ?%|per ?cent", line) for line in text.splitlines() if re.match(r"\*\*.+\*\* \(", line)):
        problems.append("a bonus in percent")
    print(f"pool: {sum(1 for d in skills if d.element and not d.strange)} element skills, "
          f"{sum(1 for d in skills if d.turn)} turns, {sum(1 for d in skills if not d.element)} shared, "
          f"{sum(1 for d in skills if d.strange)} strange, {len(moves)} moves taught")
    blocks = Counter(d.block for d in skills)
    print("building blocks: " + ", ".join(f"{b} {n}" for b, n in blocks.most_common()))


# ── Picking the next three ───────────────────────────────────────────────────

class Path:
    """What a character has taken and seen, and the seed that settles every tie."""

    def __init__(self, doors, element, seed):
        self.doors, self.element = doors, element
        rng = random.Random(f"{element}/{seed}")
        own = [d for d in doors.values() if d.element == element and not d.base]
        self.pool = sorted((d for d in own if not d.strange), key=lambda d: d.name)
        rng.shuffle(self.pool)
        self.strange = [d for d in own if d.strange]
        self.shared = {(d.trait, d.late): d for d in doors.values() if d.trait}
        self.lead_first = [rng.random() < 0.5 for _ in range(CHOICES + 1)]
        self.taken, self.seen = [], set()

    def open(self, door):
        if door.name in self.seen or (door.base and door.base not in self.taken):
            return False
        return not any(held.name in door.clashes for held in self.taken)

    def is_strange_open(self, door):
        names = [d.name for d in self.taken]
        first, second = door.after
        return (first in names and second in names and names.index(first) < names.index(second)
                and door.refused in self.seen and door.refused not in names)

    def three(self, traits):
        """The next three doors: (deeper, truer, wider), and how far a rule had to be relaxed."""
        number = len(self.taken) + 1
        depth  = (number - 1) // 3 + 1
        ahead  = min(3, number // 3 + 1)
        held_seats = {d.seat for d in self.taken}

        # Wider: this depth, a seat the path does not have yet; what is left of other depths only if it must.
        wide  = [(0, d) for d in self.strange if self.is_strange_open(d)]
        here  = [d for d in self.pool if d.depth == depth]
        wide += [(0, d) for d in here if d.seat not in held_seats] + [(0, d) for d in here if d.seat in held_seats]
        wide += [(1, d) for d in self.pool if d.depth < depth] + [(2, d) for d in self.pool if d.depth == depth + 1]

        older = [(0, d.turn) for d in reversed(self.taken[:-1]) if d.turn]

        # Truer: the trait that stands out most, then the next.
        true = [(0, self.shared[t, late]) for t in traits
                for late in ((False, True) if number >= LATE_FROM else (False,))]

        # If nothing else is left: a turn of something carried, then a second shared skill.
        wide += [(3, d) for _, d in older] + [(4, d) for _, d in true]

        # Deeper: the turn of the last choice, or what it leads to; else the turn of something carried longer.
        deep = []
        if self.taken:
            last  = self.taken[-1]
            root  = last.base or last
            leads = [self.doors[n] for n in root.leads]
            leads = [d for d in leads if (d.depth <= ahead if d.element else (not d.late or number >= LATE_FROM))]
            leads += [d for s in root.lead_seats for d in self.pool if d.seat == s and d.depth <= depth]
            turn  = [last.turn] if last.turn else []
            deep  = [(0, d) for d in (leads + turn if self.lead_first[number] else turn + leads)]
            deep += older
        deep += [(1 if self.taken else 0, d) for _, d in wide]

        lists = [[(tier, d) for tier, d in part if self.open(d)] for part in (deep, true, wide)]
        best = None
        for dt, d in lists[0]:
            if best and dt >= best[0]:
                break
            for w_tier, w in lists[2]:
                if w is d or w.seat == d.seat or (w.vow and d.vow):
                    continue
                if best and dt + w_tier >= best[0]:
                    break
                t = next((t for _, t in lists[1] if t is not d and t is not w and t.seat not in (d.seat, w.seat)), None)
                if t:
                    best = (dt + w_tier, (d, t, w))
                    break
        return best

    def step(self, three, door):
        self.seen.update(d.name for d in three)
        self.taken.append(door)

    def back(self, three):
        self.seen.difference_update(d.name for d in three)
        self.taken.pop()


# ── Every order ──────────────────────────────────────────────────────────────

def walk_all(doors, element, seed, history, problems, tally):
    path, rng = Path(doors, element, seed), random.Random(f"{element}/{seed}/{history}")

    def go():
        number = len(path.taken) + 1
        if number > CHOICES:
            tally["ends"] += 1
            tally["own"] += sum(1 for n in path.seen if doors[n].element and not doors[n].base and not doors[n].strange)
            return
        traits = TRAITS[:]
        if history == "wandering":
            rng.shuffle(traits)
        else:
            traits.remove(history)
            traits.insert(0, history)
        found = path.three(traits)
        tally["steps"] += 1
        if not found:
            problems.append(f"{element}, seed {seed}, {history}: no three doors after {path.taken}")
            return
        tier, three = found
        tally[f"relaxed {min(tier, 1)}"] += 1
        assert len({d.name for d in three}) == 3 and len({d.seat for d in three}) == 3
        assert not any(d.name in path.seen for d in three) and sum(d.vow for d in three) <= 1
        assert not any(h.name in d.clashes for d in three for h in path.taken)
        for d in three:
            tally["shown", d.name] += 1
            path.step(three, d)
            go()
            path.back(three)
    go()


def strange_odds(doors, paths=20000):
    print("a strange door is shown to a player who picks blindly:")
    for element in ELEMENTS:
        met, rng = Counter(), random.Random(element)
        for n in range(paths):
            path = Path(doors, element, n)
            for _ in range(CHOICES):
                three = path.three(rng.sample(TRAITS, 10))[1]
                met.update(d.name for d in three if d.strange)
                path.step(three, rng.choice(three))
        print(f"  {element}: " + ", ".join(f"{n} 1 in {round(paths / c)}" for n, c in sorted(met.items())))


def show_walk(doors, args):
    path  = Path(doors, args.walk, args.seed)
    style = args.style.split(",") if args.style else []
    picks = [p.strip() for p in args.pick.split(";")] if args.pick else []
    for number in range(CHOICES):
        lead = style[number % len(style):] + style[:number % len(style)] if style else []
        three = path.three(lead + [t for t in TRAITS if t not in lead])[1]
        wanted = [d for d in three if d.name in picks]
        chosen = wanted[0] if wanted else three[0]
        print(f"{number + 1}. " + " | ".join(f"[{d}]" if d is chosen else f"{d}" for d in three))
        path.step(three, chosen)


def main():
    options = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    options.add_argument("--seeds", type=int, default=1)
    options.add_argument("--walk", choices=ELEMENTS)
    options.add_argument("--seed", type=int, default=1)
    options.add_argument("--style", default="")
    options.add_argument("--pick", default="")
    args = options.parse_args()

    text = DOCUMENT.read_text(encoding="utf-8")
    doors, problems = read(text)
    if args.walk:
        show_walk(doors, args)
        return 0
    check_pool(doors, problems, text)
    if not problems:
        for element in ELEMENTS:
            tally = Counter()
            for seed in range(args.seeds):
                for history in ["wandering"] + TRAITS:
                    walk_all(doors, element, seed, history, problems, tally)
            unseen = [d.name for d in doors.values() if d.element == element and not tally["shown", d.name]]
            if unseen:
                problems.append(f"{element}: never shown: {', '.join(unseen)}")
            print(f"{element}: {tally['ends']:,} finished paths, {tally['steps']:,} choices, "
                  f"a rule relaxed in {100 * tally['relaxed 1'] / max(1, tally['steps']):.1f} of 100, "
                  f"{tally['own'] / max(1, tally['ends']):.1f} of 18 skills seen in one path")
        strange_odds(doors)
    for problem in problems[:30]:
        print("PROBLEM  " + problem)
    print(f"{len(problems)} problems" if problems else "every order of choices came to three valid doors, nine times")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
