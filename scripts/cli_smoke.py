"""Optional Python 3 CLI checks after Release build; executes ONLY the fresh host."""
import json
import os
from pathlib import Path
import signal
import socket
import subprocess
import tempfile
import time

root = Path(__file__).resolve().parents[1]
server_host = Path(os.environ.get(
    'SERVER_HOST',
    root / 'src/ClassicEvolution.Server/bin/Release/net10.0/ClassicEvolution.Server.dll'))
command = ([os.environ.get('DOTNET_EXECUTABLE', 'dotnet'), str(server_host)]
           if server_host.suffix.lower() == '.dll' else [str(server_host)])
gmtest_host = Path(os.environ.get(
    'GMTEST_HOST',
    root / 'src/ClassicEvolution.GMTest/bin/Release/net10.0/ClassicEvolution.GMTest.dll'))
gmtest_command = ([os.environ.get('DOTNET_EXECUTABLE', 'dotnet'), str(gmtest_host)]
                  if gmtest_host.suffix.lower() == '.dll' else [str(gmtest_host)])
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

def unused_loopback_port():
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as listener:
        listener.bind(('127.0.0.1', 0))
        return listener.getsockname()[1]

def connect_until_ready(port, process, timeout_seconds=5):
    deadline = time.monotonic() + timeout_seconds
    while time.monotonic() < deadline:
        if process.poll() is not None:
            stdout, stderr = process.communicate()
            raise AssertionError(('process exited before bind', process.returncode,
                                  stdout, stderr))
        try:
            return socket.create_connection(('127.0.0.1', port), timeout=0.25)
        except OSError:
            time.sleep(0.025)
    raise AssertionError(('process did not bind loopback', port))

def receive_exact(connection, length):
    payload = bytearray()
    while len(payload) < length:
        chunk = connection.recv(length - len(payload))
        if not chunk:
            raise AssertionError(('unexpected gmtest EOF', len(payload), length))
        payload.extend(chunk)
    return bytes(payload)

def request_console_shutdown(process):
    if os.name == 'nt':
        process.send_signal(signal.CTRL_C_EVENT)
    else:
        os.kill(process.pid, signal.SIGINT)

def process_options():
    if os.name == 'nt':
        return {'creationflags': subprocess.CREATE_NEW_PROCESS_GROUP}
    return {'start_new_session': True}

def parse_json_lines(output):
    return [json.loads(line) for line in output.splitlines() if line.strip()]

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
    public_realm = temp / 'public-gmtest.json'
    public_realm.write_text(json.dumps({
        'realmId': 'gmtest',
        'environment': 'Development',
        'isPublic': True,
        'accessAllowlistRequired': True,
        'resourceNamespace': 'classic-evolution-gmtest',
        'databaseCredentialReference': 'env:CLASSIC_EVOLUTION_GMTEST_DATABASE',
        'auditStore': 'gmtest-audit',
        'configurationStore': 'gmtest-configuration'}))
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

    unrelated_cwd = temp / 'unrelated-working-directory'
    unrelated_cwd.mkdir()
    missing_database_port = unused_loopback_port()
    missing_database_environment = os.environ.copy()
    missing_database_environment.pop('CLASSIC_EVOLUTION_GMTEST_DATABASE', None)
    missing_database = subprocess.run(
        command + ['--run', '--listen-port', str(missing_database_port)],
        cwd=unrelated_cwd, text=True, capture_output=True, timeout=5,
        env=missing_database_environment)
    equal(missing_database.returncode, 2)
    equal('Required secret reference' in missing_database.stderr, True)
    equal('server_bootstrap_started' in missing_database.stdout, False)
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as listener:
        listener.bind(('127.0.0.1', missing_database_port))
    results.append({'case': 'server-rejects-missing-database-secret-before-bind',
                    'exit_code': missing_database.returncode, 'passed': True})

    server_port = unused_loopback_port()
    server = subprocess.Popen(
        command + ['--run', '--listen-port', str(server_port)],
        cwd=unrelated_cwd, text=True, stdout=subprocess.PIPE,
        stderr=subprocess.PIPE, **process_options())
    with connect_until_ready(server_port, server) as connection:
        connection.settimeout(2)
        equal(connection.recv(1), b'')
    request_console_shutdown(server)
    server_stdout, server_stderr = server.communicate(timeout=7)
    equal(server.returncode, 0)
    equal(server_stderr, '')
    server_events = parse_json_lines(server_stdout)
    server_started = [event for event in server_events
                      if event['eventName'] == 'server_bootstrap_started']
    equal(len(server_started), 1)
    equal((server_started[0]['bindAddress'], server_started[0]['listenPort']),
          ('127.0.0.1', server_port))
    equal(server_started[0]['mode'], 'transport-bootstrap-only')
    equal(server_started[0]['accounts'], 'persistent-postgresql')
    equal(server_started[0]['authentication'], 'composed-no-packet-adapter')
    equal(server_started[0]['gameplayRuntime'], 'not-implemented')
    equal(server_events[-1]['eventName'], 'server_bootstrap_stopped')
    equal(server_events[-1]['acceptedConnections'], 1)
    try:
        socket.create_connection(('127.0.0.1', server_port), timeout=0.25)
        raise AssertionError(('server listener remained open', server_port))
    except OSError:
        pass
    results.append({'case': 'server-published-composition-loopback-and-shutdown',
                    'exit_code': server.returncode, 'passed': True})

    unsafe_server_port = unused_loopback_port()
    unsafe_server = subprocess.run(
        command + ['--run', '--server-config', str(bad_claim),
                   '--listen-port', str(unsafe_server_port)],
        cwd=unrelated_cwd, text=True, capture_output=True, timeout=5)
    equal(unsafe_server.returncode, 2)
    equal('compatibility has not been verified' in unsafe_server.stderr, True)
    equal('server_bootstrap_started' in unsafe_server.stdout, False)
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as listener:
        listener.bind(('127.0.0.1', unsafe_server_port))
    results.append({'case': 'server-rejects-unsafe-project-config-before-bind',
                    'exit_code': unsafe_server.returncode, 'passed': True})

    public_server_port = unused_loopback_port()
    public_server = subprocess.run(
        command + ['--run', '--realm-config', str(public_realm),
                   '--listen-port', str(public_server_port)],
        cwd=unrelated_cwd, text=True, capture_output=True, timeout=5)
    equal(public_server.returncode, 2)
    equal('GMTest must be private' in public_server.stderr, True)
    equal('server_bootstrap_started' in public_server.stdout, False)
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as listener:
        listener.bind(('127.0.0.1', public_server_port))
    results.append({'case': 'server-rejects-public-realm-before-bind',
                    'exit_code': public_server.returncode, 'passed': True})

    public_bind_port = unused_loopback_port()
    public_bind = subprocess.run(
        command + ['--run', '--listen-address', '0.0.0.0',
                   '--listen-port', str(public_bind_port)],
        cwd=unrelated_cwd, text=True, capture_output=True, timeout=5)
    equal(public_bind.returncode, 2)
    equal('Unsupported or invalid server option' in public_bind.stderr, True)
    equal('server_bootstrap_started' in public_bind.stdout, False)
    results.append({'case': 'server-rejects-public-bind-option',
                    'exit_code': public_bind.returncode, 'passed': True})

    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as occupied:
        occupied.bind(('127.0.0.1', 0))
        occupied.listen(1)
        occupied_server_port = occupied.getsockname()[1]
        server_collision = subprocess.run(
            command + ['--run', '--listen-port', str(occupied_server_port)],
            cwd=unrelated_cwd, text=True, capture_output=True, timeout=5)
    equal(server_collision.returncode, 2)
    equal('Server failed:' in server_collision.stderr, True)
    equal('server_bootstrap_started' in server_collision.stdout, False)
    results.append({'case': 'server-rejects-port-collision',
                    'exit_code': server_collision.returncode, 'passed': True})

    gmtest_port = unused_loopback_port()
    gmtest = subprocess.Popen(
        gmtest_command + ['--login-port', str(gmtest_port)],
        cwd=unrelated_cwd, text=True, stdout=subprocess.PIPE,
        stderr=subprocess.PIPE, **process_options())
    with connect_until_ready(gmtest_port, gmtest) as connection:
        connection.settimeout(2)
        seed = receive_exact(connection, 8)
        equal((int.from_bytes(seed[0:2], 'little'),
               int.from_bytes(seed[2:4], 'little')), (8, 1059))
        connection.shutdown(socket.SHUT_WR)
    time.sleep(0.1)
    request_console_shutdown(gmtest)
    gmtest_stdout, gmtest_stderr = gmtest.communicate(timeout=7)
    equal(gmtest.returncode, 0)
    equal(gmtest_stderr, '')
    events = parse_json_lines(gmtest_stdout)
    started = [event for event in events
               if event['eventName'] == 'gmtest_5517_probe_started']
    equal(len(started), 1)
    equal((started[0]['bindAddress'], started[0]['loginPort']),
          ('127.0.0.1', gmtest_port))
    event_names = [event['eventName'] for event in events]
    equal('transport_session' in event_names, True)
    equal('login_observation' in event_names, True)
    equal(events[-1]['eventName'], 'gmtest_5517_probe_stopped')
    equal(events[-1]['acceptedConnections'], 1)
    try:
        socket.create_connection(('127.0.0.1', gmtest_port), timeout=0.25)
        raise AssertionError(('gmtest listener remained open', gmtest_port))
    except OSError:
        pass
    results.append({'case': 'gmtest-published-default-config-loopback-and-shutdown',
                    'exit_code': gmtest.returncode, 'passed': True})

    rejected_port = unused_loopback_port()
    rejected = subprocess.run(
        gmtest_command + ['--realm-config', str(public_realm),
                          '--login-port', str(rejected_port)],
        cwd=unrelated_cwd, text=True, capture_output=True, timeout=5)
    equal(rejected.returncode, 2)
    equal('GMTest must be private' in rejected.stderr, True)
    equal('gmtest_5517_probe_started' in rejected.stdout, False)
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as listener:
        listener.bind(('127.0.0.1', rejected_port))
    results.append({'case': 'gmtest-rejects-public-realm-before-bind',
                    'exit_code': rejected.returncode, 'passed': True})

    invalid_realm = temp / 'invalid-gmtest.json'
    invalid_realm.write_text('{')
    invalid_port = unused_loopback_port()
    invalid = subprocess.run(
        gmtest_command + ['--realm-config', str(invalid_realm),
                          '--login-port', str(invalid_port)],
        cwd=unrelated_cwd, text=True, capture_output=True, timeout=5)
    equal(invalid.returncode, 2)
    equal('configuration JSON is invalid' in invalid.stderr, True)
    equal('gmtest_5517_probe_started' in invalid.stdout, False)
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as listener:
        listener.bind(('127.0.0.1', invalid_port))
    results.append({'case': 'gmtest-rejects-invalid-realm-before-bind',
                    'exit_code': invalid.returncode, 'passed': True})

    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as occupied:
        occupied.bind(('127.0.0.1', 0))
        occupied.listen(1)
        occupied_port = occupied.getsockname()[1]
        collision = subprocess.run(
            gmtest_command + ['--login-port', str(occupied_port)],
            cwd=unrelated_cwd, text=True, capture_output=True, timeout=5)
    equal(collision.returncode, 2)
    equal('GMTest probe failed:' in collision.stderr, True)
    equal('gmtest_5517_probe_started' in collision.stdout, False)
    results.append({'case': 'gmtest-rejects-port-collision',
                    'exit_code': collision.returncode, 'passed': True})

print(json.dumps({'checks_passed': len(results), 'checks': results}, indent=2))
