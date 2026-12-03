# Python reference client and mock bridge

The TV app captures and streams natively. This directory holds the Python reference
implementation of the same protocol, its tests and a mock Hue Bridge. They provide the
expected results for the engine's regression tests. Nothing here runs during normal
playback.

## Run the tests

Needs Python 3.9 or later and OpenSSL 3 on the `PATH`. From the repository root:

```bash
python3 -m venv .venv
.venv/bin/pip install -r hue/requirements-dev.txt
(cd hue && ../.venv/bin/python -m unittest discover -s tests -t .)
```

## What is here

| Path | What it is |
| --- | --- |
| `huesync/` | The reference client: pairing, areas, mapping, HueStream encoding, DTLS |
| `tests/` | Its tests |
| `tests/mock_bridge.py` | A mock bridge with real HTTPS and DTLS. The C# integration tests start it too |
| `tools/edge_sim.py` | Supplies synthetic TV frames to the integration tests |

All test credentials and responses are synthetic. OpenSSL provides an independent DTLS
peer, so the client is not tested against itself.

Fixture generators in `tv/core.tests` run the reference mapping, stream encoder, bridge
parsing and sender behaviour; keep those values when checking parity. The capture
sampler uses a separate
[frozen C# reference](../tv/core.tests/oracle/7.0.5/README.md).
