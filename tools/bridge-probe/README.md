# bridge-probe

A command-line check of a Hue Bridge's Entertainment API. It runs the same steps the
TV app performs, from a computer, so a bridge can be verified without a TV.

## Setup

Python 3.11 or later.

```bash
python3 -m venv .venv
.venv/bin/pip install -r requirements.txt
```

## Use

```bash
.venv/bin/python bridge_probe.py discover
.venv/bin/python bridge_probe.py --host <ip> check
.venv/bin/python bridge_probe.py --host <ip> --bridge-id <id> pair
.venv/bin/python bridge_probe.py areas
.venv/bin/python bridge_probe.py stream --area "<name or id>" --seconds 10
.venv/bin/python bridge_probe.py watch --seconds 60
```

| Command | What it does | Needs pairing |
| --- | --- | --- |
| `discover` | Lists bridges answering mDNS (`_hue._tcp`) | No |
| `check` | Prints the bridge id, model, software and TLS certificate, and whether the certificate still matches the one pinned at pairing | No |
| `pair` | Waits up to 60 s for the link button, then saves credentials | No |
| `areas` | Lists entertainment areas with each channel's position and lights | Yes |
| `stream` | Saves the lights' state, streams red, green, blue, white and a colour sweep at 25 Hz, stops, and restores the lights | Yes |
| `watch` | Reports which areas are streaming, and stops after `--seconds` | Yes |

> [!TIP]
> `check` prints the bridge id that `pair` asks for. Compare it with the id shown in the
> Hue app before pairing, so you know the bridge is yours.

## Configuration

| Setting | Flag | Environment variable |
| --- | --- | --- |
| Bridge address | `--host` | `HUE_BRIDGE_HOST` |
| Bridge id (16 characters) | `--bridge-id` | `HUE_BRIDGE_ID` |

After pairing, both are read from `.hue_credentials.json`, so the flags are optional.

> [!IMPORTANT]
> `.hue_credentials.json` also holds the application key, the stream key and the
> certificate fingerprint. It is created with mode 600, is gitignored, and its contents
> are never printed. Do not share or commit it.

## Safety checks

- Every authenticated request first checks that the certificate's subject CN is the
  expected bridge id and that its SHA-256 fingerprint is the one pinned at pairing.
  On a mismatch the tool stops before sending anything.
- `stream` refuses to start if the area is already streaming, and never stops another
  client's stream.
- `stream` restores the saved light state after stopping, including after an error or
  Ctrl-C.

## Limits

- A bridge that renews its certificate fails the fingerprint check until you pair again.
- Only one client can stream to an entertainment area at a time.
