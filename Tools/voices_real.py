"""Real people speak in the town: recordings from Tatoeba (T, number) and from RESD, acted Russian dialogues (R, split+row). python -I -X utf8 voices_real.py
Writes Assets/Sound/Voice and the list of authors voices_credits.txt. Only light cleaning; pitch is moved a little for two men."""
import os, subprocess, json, time, urllib.request, urllib.parse, sys
H = os.path.dirname(os.path.abspath(__file__)); OUT = f'{H}/../Assets/Sound/Voice'; RAW = f'{H}/voice/real'
PITCH = dict(Karim=.95, Timur=.88)
SAY = {
 'Karim': dict(hello=[727712, 726747], chat=[651193, 738455, 727840], angry=[678536], scared=[679233], thanks=[727737]),
 'Jack': dict(hello=[1278629, 1098785], chat=[1278627, 1091536, 1091560], angry=[1278631], scared=[1278630], thanks=[1091551]),
 'Samuel': dict(hello=[25296, 35722], chat=[928285, 1907, 31208], angry=[928130], scared=[928088], thanks=[29615]),
 'Boris': dict(hello=[1234049, 1234047], chat=[1234052, 1236499, 1236502], angry=[1234056], scared=[1236500], thanks=[1236501]),
 'Timur': dict(hello=[31823, 31867], chat=[33658, 33648, 168595], angry=[31755], scared=[31827], thanks=[33654]),
 'Hero': dict(shout=[1267554, 1274795, 1267517], got=[1283386, 1267434, 1283156], sorry=[1274701]),
 'Robot': dict(reveal=[1854, 1853, 29188]),
 'Anna': dict(hello=['r277', 'r822'], chat=['r689', 'r773', 'r839'], angry=['r2'], scared=['e96'], thanks=['r373']),
 'Leila': dict(hello=['r1105', 'r193'], chat=['r330', 'r805', 'r740'], angry=['r37'], scared=['e260'], thanks=['e264']),
 'Grace': dict(hello=['r476', 'r818'], chat=['r518', 'r1095', 'r126'], angry=['r213'], scared=['r545'], thanks=['r122']),
 'Vera': dict(hello=['e132', 'r834'], chat=['r1029', 'r921', 'e246'], angry=['r950'], scared=['r563'], thanks=['r370'])}
def get(u):
    for k in range(6):
        try: return urllib.request.urlopen(urllib.request.Request(u, headers={'User-Agent': 'Mozilla/5.0'}), timeout=90).read()
        except Exception as e: err = e; time.sleep(5 * (k + 1))
    sys.exit(f'{u[:120]} {err}')
T = {r[1]: r for r in (l.rstrip('\n').split('\t') for l in open(f'{H}/tatoeba/list.tsv', encoding='utf-8'))}; D = {r[0][1] + r[1]: r for r in (l.rstrip('\n').split('\t') for l in open(f'{H}/resd/list.tsv', encoding='utf-8'))}
os.makedirs(OUT, exist_ok=True); credit = []; names = []
for who, d in SAY.items():
    for kind, l in d.items():
        for i, c in enumerate(l):
            n = f'v_{who}_{kind}_{i}'; names.append(n); f = f'{RAW}/{c}.' + ('mp3' if isinstance(c, int) else 'wav')
            if not os.path.exists(f):
                if isinstance(c, int): b = get(f'https://tatoeba.org/audio/download/{c}')
                else:
                    r = json.loads(get('https://datasets-server.huggingface.co/rows?' + urllib.parse.urlencode(dict(dataset='Aniemore/resd_annotated', config='default', split='train' if c[0] == 'r' else 'test', offset=c[1:], length=1)))); b = get(r['rows'][0]['row']['speech'][0]['src'])
                open(f, 'wb').write(b)
            if isinstance(c, int): credit.append(f'{n}: "{T[str(c)][4]}" - {T[str(c)][2]}, Tatoeba, {T[str(c)][3]}, https://tatoeba.org/audio/download/{c}')
            else: credit.append(f'{n}: "{D[c][5]}" - RESD (Aniemore), MIT, https://huggingface.co/datasets/Aniemore/resd_annotated, {D[c][3]}')
            p = PITCH.get(who, 1); quiet = 'silenceremove=start_periods=1:start_threshold=-42dB:start_silence=0.04,areverse,silenceremove=start_periods=1:start_threshold=-42dB:start_silence=0.12,areverse'
            fx = f'aresample=44100,highpass=f=85,afftdn=nr=10:nf=-32,{quiet}' + (f',asetrate={int(44100 * p)},aresample=44100,atempo={1 / p:.4f}' if p != 1 else '')
            if who == 'Robot': fx += ',asetrate=39700,aresample=44100,aphaser=in_gain=0.6:delay=3:decay=0.5:speed=0.7,tremolo=f=38:d=0.4'
            fx += ',loudnorm=I=-17:TP=-2:LRA=9,aresample=44100'; subprocess.run(['ffmpeg', '-y', '-v', 'error', '-i', f, '-af', fx, '-ac', '1', '-c:a', 'libvorbis', '-q:a', '5', f'{OUT}/{n}.ogg'], check=True)
open(f'{H}/voices_credits.txt', 'w', encoding='utf-8').write('\n'.join(credit)); print('voices', len(names), 'extra files', [x for x in os.listdir(OUT) if x.endswith('.ogg') and x[:-4] not in names])
