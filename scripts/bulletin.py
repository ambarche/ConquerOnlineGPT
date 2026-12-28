"""The bulletin board of the 5987 client: no page from the internet, and only events that this server really has.
ini\\info.ini: the white box and VIP Forums opened newgenerationco.com, which now belongs to somebody who sells the name.
ini\\Activity.ini: the times are those of Threads\\Floor.cs and of FlameLit (Handlers\\Npc.cs). A new event of the server gets its line here.
Usage: bulletin.py <client folder> <folder for the changed files>"""
import os, re, sys

def every(hours, minute, join, last=None):  # start of each round, minutes to join, minutes it lasts (none: until somebody wins)
    t = lambda h, m: b'%02d:%02d' % ((h + m // 60) % 24, m % 60)
    r = [(t(h, minute), t(h, minute + join), last and t(h, minute + last)) for h in hours]
    return [b'Times=%d' % len(r)] + [x for i, (a, b, c) in enumerate(r, 1) for x in (b'Enter%d=%s~%s' % (i, a, b), b'Last%d=' % i + (a + b'~' + c if c else a))]

ALL = b'1|2|3|4|5|6|7'
EVENTS = [  # number in the client, days, name, lowest level, picture, text, rounds
    (15, ALL, b'Capture the Flag', 1, b'Newactivities_ActivitiesBtn', b'Starts every even hour. Enter in the first minute.', every(range(0, 24, 2), 0, 1, 59)),
    (101, ALL, b'Team Deathmatch', 1, b'Newactivities_FightBtn', b'Starts every odd hour. Enter in the first minute.', every(range(1, 24, 2), 0, 1, 16)),
    (102, ALL, b'Freeze War', 1, b'Newactivities_FightBtn', b'Starts every hour at :20. Enter in the first minute.', every(range(24), 20, 1)),
    (103, ALL, b'Infection', 1, b'Newactivities_KillOgerBtn', b'Starts every hour at :40. Enter in the first minute.', every(range(24), 40, 1)),
    (16, b'7', b'Flame Lit', 110, b'Newactivities_ActivitiesBtn', b'Sunday from 22:00. EXP Ball', every([22], 0, 119, 119)),
]

def activity(b):
    parts = re.split(rb'(?m)^(?=\[)', b); head, first, rest = parts[0], parts[1], parts[2:]
    if not first.startswith(b'[tasktoday]') or len(rest) != 31: raise SystemExit('Not the untouched Activity.ini')
    keep = [re.sub(rb'^\[t\d+\]\s*', b'', p) for p in rest if not re.search(rb'(?m)^type=1\s*$', p)]
    new = [b'\r\n'.join([b'id=%d' % i, b'type=1', b'Date=' + days, b'Name=' + name, b'Level_min=%d' % low, b'Level_max=200'] + rounds +
                        [b'pic=' + pic, b'Explain=' + text, b'TipDesc=Go to ' + name]) + b'\r\n\r\n' for i, days, name, low, pic, text, rounds in EVENTS]
    # Preserve the client's four Friday windows and upper limits.
    elite = [re.sub(rb'^\[t\d+\]\s*', b'', p) for p in rest if b'Name=Elite PK\r\n' in p]
    if len(elite) != 4: raise SystemExit('Expected four Elite PK brackets')
    for p in elite:
        p = p.replace(b'Level_min=1\r', b'Level_min=70\r')
        p = re.sub(rb'(?m)^Explain=.*?\r', b'Explain=Waiting room only. Return at closing.\r', p)
        new.append(p.replace(b'Sign up for Elite PK', b'Sign up at Twin City (228,241)'))
    out = [b'[t%d]\r\n' % n + p for n, p in enumerate(new + keep, 1)]
    print('events', len(new), 'kept', len(keep))
    return head + re.sub(rb'Num=\d+', b'Num=%d' % len(out), first) + b''.join(out)

def info(b):
    for key in (b'ActivityUrl', b'Forum'):
        b, n = re.subn(rb'(?m)^' + key + rb'=http://newgenerationco\.com/', key + b'=about:blank', b)
        if n != 1: raise SystemExit('Not the untouched info.ini: ' + key.decode())
    return b

def clean_links(b):
    b = b.replace(b'http://newgenerationco.com/', b'about:blank')
    if b'newgenerationco.com' in b.lower():
        raise SystemExit('Unexpected old address in VIP resources')
    return b

def vip_help(b):
    b = clean_links(b)
    # PacketHandler.warehouseCities, named by StrRes 11258-11264.
    cities = (b'Twin City', b'Market', b'Desert City', b'Ape City',
              b'Bird Island', b'Phoenix Castle', b'Stone City')
    # StrRes has two six-page sets, including the old dollar purchase pitches.
    for tier, (friends, days, roses, bonus) in enumerate(
            ((55, 8, 2, 10), (60, 9, 3, 15), (70, 11, 5, 20),
             (80, 14, 10, 30), (90, 14, 15, 30), (100, 14, 30, 30)), 1):
        page = (b'Level %d VIP: %d friends, %d daily roses and %d lottery boxes per day. '
                b'Refinery and purification last %d days. Praying Stones give %d percent more Blessing. '
                b'Remote warehouses in %s.' % (tier, friends, roses, 10 + tier * 10,
                                                days, bonus, b', '.join(cities[:tier + 1])))
        if tier >= 2:
            page += b' Remote repair and City Teleport.'
        if tier >= 3:
            page += b' Portal Teleport and team City Teleport.'
        if tier >= 4:
            page += b' VIP avatars. Twin City Barber: VIP cut and dye (bring dye).'
        if tier == 6:
            page += b' Team Portal Teleport.'
        page += b' Labyrinth entry costs 2,000 Virtue Points from level 70.'
        for key in (11327 + tier, 11333 + tier):
            prefix = b'%d=Level %d VIP:' % (key, tier)
            b, n = re.subn(rb'(?m)^' + prefix + rb'[^\r\n]*', b'%d=' % key + page, b)
            if n != 1: raise SystemExit('Unexpected StrRes.ini VIP page %d' % key)
    return b

# CT1: 5987 Socket [425-2735] uses the text setter at vtable +0x54
# (47B41C). Match individual dialog strings, never whole tooltip families.
PLAIN_DIALOG_TEXT = (
    b'STR_WEAPON_OPEN_HOLE_TIP_NORMAL', b'STR_EQUIP_HAVE_TWO_HOLE',
    b'STR_OPEN_HOLE_SUC', b'STR_OPEN_HOLE_FAIL', b'STR_OPEN_HOLE_USE_DIM_FAIL',
    b'STR_WEAPON_USE_ONE_DRONG', b'STR_WEAPON_USE_FIVE_DRONG',
    b'STR_EQU_USE_12_DRONG', b'STR_EQU_USE_7_DIM', b'STR_EQU_USE_1_GORDEN',
    # Upgrade 484332/53DB8D, Blessed 5550C5 and steed composition.
    b'STR_DLGEQUIPUPGRADE_TIPS_CHANGE', b'STR_DLGQUALITYUPGRADE_TIPS_CHANGE',
    b'STR_REDUCEDMG_PROMPT_PUT_GEM_NOT_GIFT', b'STR_REDUCEDMG_PROMPT_PUT_GEM',
    b'STR_MOUNTAPPEND_EXP_ORG', b'STR_MOUNTAPPEND_EXP_AFTER_APPEND',
    # Mall inventory 46FD1A and Auto-Hunt 439AD6.
    b'STR_EMONEY_SHOP_REMAIN_SPACE', b'STR_EMONEY_SHOP_NO_REMAIN_SPACE',
    b'STR_AUTO_HANGUP_DESC', b'STR_AUTO_PICKUP_CONDITION',
)

def plain_dialog_text(b):
    pattern = rb'(?m)^(?:' + b'|'.join(PLAIN_DIALOG_TEXT) + rb')=[^\r\n]*'
    return re.sub(pattern, lambda m: re.sub(rb'<color=0x[0-9a-fA-F]{8}>|</color>', b'', m[0]), b)

def labyrinth(b):
    b = clean_links(b)
    for key in range(1, 8):
        prefix = b'STR_VIP_MINE_%d=' % key
        b, n = re.subn(rb'(?m)^' + prefix + rb'[^\r\n]*Labyrinth[^\r\n]*',
                       prefix + b'Labyrinth entry costs 2,000 Virtue Points from level 70.', b)
        if n != 1: raise SystemExit('Unexpected Cn_Res.ini Labyrinth tip %d' % key)
    return plain_dialog_text(b)

if __name__ == '__main__':
    for name, change in (('Activity.ini', activity), ('info.ini', info),
                         ('StrRes.ini', vip_help), ('Cn_Res.ini', labyrinth)):
        b = change(open(os.path.join(sys.argv[1], 'ini', name), 'rb').read()); os.makedirs(os.path.join(sys.argv[2], 'ini'), exist_ok=True)
        open(os.path.join(sys.argv[2], 'ini', name), 'wb').write(b); print('READY', name, len(b))
