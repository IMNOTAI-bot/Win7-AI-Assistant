"""Append aggregate development usage only. No network access or user telemetry."""
import argparse
from datetime import datetime
import json
import os
from pathlib import Path
import re


def totals(turns, start, end, snapshot):
    rows = [t for t in turns if start <= t['turn'] <= end]
    if start < 1 or end < start or [t['turn'] for t in rows] != list(range(start, end + 1)):
        raise ValueError('Select an existing, contiguous range of development turns.')
    for t in rows:
        if not t.get('endedAt') and not (snapshot and t == turns[-1]):
            raise ValueError('Unfinished turn. Wait for completion or use --snapshot for the current turn.')
        if t['input'] != t['cacheHit'] + t['cacheMiss']:
            raise ValueError('Incomplete cache breakdown.')
    counts = [sum(t[k] for t in rows) for k in ('input', 'cacheHit', 'cacheMiss', 'output')]
    return counts + [counts[0] + counts[3]]


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('update')
    p.add_argument('start', type=int)
    p.add_argument('end', type=int)
    p.add_argument('--snapshot', action='store_true')
    p.add_argument('--append', action='store_true')
    args = p.parse_args()
    if not re.fullmatch(r'v[0-9]+\.[0-9]+\.[0-9]+(?:-[A-Za-z0-9.-]+)?', args.update):
        p.error('Use a release ID such as v0.3.0.')
    log = Path(__file__).with_name('TOKEN_USAGE.md')
    text = log.read_text(encoding='utf-8')
    marker = '<!-- next-update -->'
    if text.count(marker) != 1 or f'| {args.update} |' in text:
        p.error('Missing marker or duplicate update. No changes made.')
    try:
        ledger = Path(os.environ['DSH_HOME']) / '.dsh-usage-ledger.json'
        session_id = os.environ['DSH_SESSION_ID']
        sessions = json.loads(ledger.read_bytes())['sessions']
        turns = next(s for s in sessions if s['id'] == session_id)['fold']['turns']
        counts = totals(turns, args.start, args.end, args.snapshot)
    except (KeyError, StopIteration, OSError, TypeError):
        p.error('Current local Harness session or usage counters are unavailable.')
    except ValueError as error:
        p.error(str(error))
    cutoff = turns[-1].get('endedAt') if args.end == turns[-1]['turn'] else next(t['endedAt'] for t in turns if t['turn'] == args.end)
    stamp = datetime.fromtimestamp(cutoff / 1000 if cutoff else ledger.stat().st_mtime).astimezone().isoformat(timespec='seconds')
    row = '| ' + ' | '.join([args.update, stamp] + [f'{n:,}' for n in counts]) + ' |'
    print(row)
    if args.append:
        log.write_text(text.replace(marker, row + '\n' + marker), encoding='utf-8')


if __name__ == '__main__':
    main()
