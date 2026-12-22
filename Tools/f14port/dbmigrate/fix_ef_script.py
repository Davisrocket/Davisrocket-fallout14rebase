import sys
p = sys.argv[1]
b = open(p, 'rb').read()
if b.startswith(b'\xef\xbb\xbf'): b = b[3:]
lines = b.decode('utf-8').replace('\r\n', '\n').split('\n')
out, fixed = [], 0
for line in lines:
    if line.startswith('INSERT INTO "__EFMigrationsHistory"'):
        j = len(out) - 1
        while j >= 0 and out[j].strip() == '':
            j -= 1
        if j >= 0 and not out[j].rstrip().endswith(';') and out[j].strip() not in ('START TRANSACTION;',):
            out[j] = out[j].rstrip() + ';'
            fixed += 1
    out.append(line)
open(p.replace('.sql', '.fixed.sql'), 'w', encoding='utf-8', newline='\n').write('\n'.join(out))
print('fixed', fixed)
