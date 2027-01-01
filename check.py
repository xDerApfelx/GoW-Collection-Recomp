"""Finds what must never be published: keys, personal data, game files and anything made from them.
Runs before every push (hooks/pre-push) and on GitHub. Looks at every file of every commit, as deleted files stay in the history.
python check.py [commit]
shortcut: knows only common kinds of tokens, GitHub's own push protection knows the rest."""
import re, subprocess, sys

BINARY = {'launcher/icon.ico', 'launcher/Cinzel-Black.ttf'}   # every other file has to be text
LIMIT = 400_000                                              # generated code is far larger than ours
SECRETS = {
    'an access token': rb'gh[opusr]_\w{30}|github_pat_\w{20}|glpat-[\w-]{20}|sk-[\w-]{24}|AKIA[0-9A-Z]{16}|AIza[\w-]{35}|xox[abprs]-[\w-]{10}|hf_[A-Za-z]{30}',
    'a webhook': rb'(?:discord(?:app)?\.com/api/webhooks|hooks\.slack\.com/services)/\w+/\w+',
    'a private key': rb'-----BEGIN [A-Z ]*PRIVATE KEY-----',
    'a password': rb'(?i)(?:password|passwd|secret|api_?key|token)["\']?\s*[:=]\s*["\'][^\s"\'{}$]{12,}["\']',
    'a console key': rb'(?i)\b(?:erk|riv|klic\w*|rap|idps|psid|\w*key\w*)\b["\']?\s*[:=,]\s*b?["\']?(?:0x)?[0-9a-f]{32}',
    'an e-mail address': rb'(?i)\b(?!noreply@|git@)[\w.+-]+@(?!users\.noreply\.)(?:[a-z0-9-]+\.)+(?:com|de|net|org|eu|io|dev)\b',
    'a user folder': rb'(?i)\b[a-z]:[\\/]+users[\\/]+(?!public\b|name\b|you\b)\w+',
}


def problems(path, data):
    if path in BINARY:
        return []
    if b'\0' in data:
        return ['is not a text file']
    found = [f'line {data.count(10, 0, m.start()) + 1} looks like {what}'
             for what, pattern in SECRETS.items() if not (path.startswith('licenses/') and 'mail' in what) for m in re.finditer(pattern, data)]
    return found + (['is very large'] if len(data) > LIMIT else [])


def git(*args, **more):
    return subprocess.run(['git', *args], capture_output=True, **more).stdout


def main(commit):
    # The check itself first: it must find these and leave those alone.
    for bad in (b'ghp_' + b'a1' * 18, b'-----BEGIN RSA ' + b'PRIVATE KEY-----', b'erk = "' + b'0f' * 32 + b'"',
                b'C:\\Users\\' + b'someone\\x', b'someone@' + b'example.com', b'SCE\0'):
        assert problems('x', bad), bad
    assert not problems('x', b'"sha256": "' + b'0f' * 32 + b'" noreply@anthropic.com')

    objects = [line.split(' ', 1) for line in git('rev-list', '--objects', commit, text=True, encoding='utf8').splitlines() if ' ' in line]
    kinds = git('cat-file', '--batch-check=%(objecttype)', input='\n'.join(o for o, _ in objects), text=True).split()
    files = [(o, path) for (o, path), kind in zip(objects, kinds) if kind == 'blob']
    assert files, 'No files found, is this a full clone?'
    ignored = set(git('check-ignore', '--no-index', '--stdin', input='\n'.join(p for _, p in files), text=True, encoding='utf8').splitlines())
    bad = [f'{path} ({o[:8]}): {p}' for o, path in files
           for p in (['belongs to the ignored files'] if path in ignored else []) + problems(path, git('cat-file', 'blob', o))]
    for author in set(git('log', '--format=%ae%n%ce', commit, text=True).split()):
        if not author.endswith('noreply.github.com'):
            bad.append('A commit carries a real e-mail address')
    # Only the place is printed, never the find itself: the log on GitHub is public.
    print('\n'.join(bad) or f'{len(files)} files checked, nothing found.')
    return bool(bad)


if __name__ == '__main__':
    sys.exit(main(sys.argv[1] if len(sys.argv) > 1 else 'HEAD'))
