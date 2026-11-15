"""Optional Python 3 CLI checks after Release build; executes ONLY the fresh host."""
import json
import os
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parents[1]
host = root / 'src/ClassicEvolution.Server/bin/Release/net10.0/ClassicEvolution.Server.dll'
command = [os.environ.get('DOTNET_EXECUTABLE', 'dotnet'), str(host)]
fixture = (root / 'tests/Fixtures/synthetic-game-frame.hex').read_text().strip()
results = []

def check(name, args, expected, validate=None):
    result = subprocess.run(command + args, cwd=root, text=True, capture_output=True, timeout=15)
    assert result.returncode == expected, (name, result.returncode, result.stderr)
    if expected != 0:
        assert result.stderr.strip() and not result.stdout.strip(), name
    elif validate:
        validate(result.stdout)
    results.append({'case': name, 'exit_code': result.returncode, 'passed': True})

def equal(actual, expected):
    assert actual == expected, (actual, expected)

with tempfile.TemporaryDirectory(prefix='classic-evolution-smoke-') as temp:
    temp = Path(temp)
    config = {'gameplayProfile': 'classic-5165', 'candidateClientVersion': None, 'oldJumpStyle': '5065-style-pending-validation',
              'clientCompatibilityVerified': False}
    valid = temp / 'valid.json'
    valid.write_text(json.dumps(config))
    bad_version = temp / 'bad-version.json'
    bad_version.write_text(json.dumps(dict(config, candidateClientVersion=-1)))
    candidate_5518 = temp / 'candidate-5518.json'
    candidate_5518.write_text(json.dumps(dict(config, candidateClientVersion=5518)))
    bad_claim = temp / 'bad-claim.json'
    bad_claim.write_text(json.dumps(dict(config, clientCompatibilityVerified=True)))
    invalid_json = temp / 'invalid.json'
    invalid_json.write_text('{')
    stream = temp / 'stream.bin'
    stream.write_bytes(bytes.fromhex(fixture) * 2)
    truncated = temp / 'truncated.bin'
    truncated.write_bytes(bytes.fromhex(fixture)[:-1])
    empty = temp / 'empty.bin'
    empty.write_bytes(b'')
    check('help-offline', ['--help'], 0, lambda output: equal('offline' in output, True))
    check('default-config-unverified', ['--check-config'], 0,
          lambda output: equal(json.loads(output)['clientCompatibilityVerified'], False))
    check('show-six-class-rules', ['--show-rules'], 0,
          lambda output: equal((len(json.loads(output)['classes']), json.loads(output)['maximumRebirths'], json.loads(output)['firstWaterRebirthLevel'], json.loads(output)['secondRebirthLevel']), (6, 2, 110, 130)))
    check('explicit-classic-gameplay-profile', ['--check-config', str(valid)], 0,
          lambda output: equal(json.loads(output)['gameplayProfile'], 'classic-5165'))
    check('accept-5518-candidate-without-selecting-live-adapter', ['--check-config', str(candidate_5518)], 0,
          lambda output: equal((json.loads(output)['candidateClientVersion'], json.loads(output)['liveProtocolSelection'], json.loads(output)['implementedDiagnosticCodecs']), (5518, 'undecided', [5165])))
    check('reject-invalid-candidate-version', ['--check-config', str(bad_version)], 2)
    check('reject-verified-claim', ['--check-config', str(bad_claim)], 2)
    check('reject-malformed-json', ['--check-config', str(invalid_json)], 2)
    check('inspect-synthetic-envelope', ['--inspect-frame', fixture], 0,
          lambda output: equal(json.loads(output), {'candidateCodecVersion': 5165, 'packetType': 4660, 'declaredLength': 8,
              'payloadBytes': 4, 'wireBytes': 16, 'compatibility': 'unverified',
              'evidence': 'candidate-envelope-only'}))
    check('reject-trailing-bytes', ['--inspect-frame', fixture + '00'], 2)
    check('reject-invalid-length', ['--inspect-frame', '0000'], 2)
    check('reject-truncated-frame', ['--inspect-frame', fixture[:-2]], 2)
    check('reject-invalid-hex', ['--inspect-frame', 'nothex'], 2)
    check('replay-two-frames', ['--replay', str(stream)], 0,
          lambda output: equal(json.loads(output), {'frames': 2, 'bytes': 32, 'candidateCodecVersion': 5165, 'compatibility': 'unverified'}))
    check('reject-truncated-replay', ['--replay', str(truncated)], 2)
    check('empty-replay', ['--replay', str(empty)], 0,
          lambda output: equal(json.loads(output)['frames'], 0))
    check('reject-unknown-option', ['--listen'], 2)

print(json.dumps({'checks_passed': len(results), 'checks': results}, indent=2))
