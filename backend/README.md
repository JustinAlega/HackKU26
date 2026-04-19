---

## 🟢 Node.js Backend (Primary)
The Node.js server (`index.js`) is the main engine for the hybrid economy. It handles:
- **XRPL Transaction Verification**: Verifies CHD payments and MPT issuances.
- **Conversion Rates**: Dynamic CHD/USD rates.
- **MongoDB Integration**: Stores player history and economy logs.

### Running the Node.js Server:
```bash
cd backend
npm install
npm start
```

### Key Scripts:
- `index.js`: Main Express server.
- `issue_mpt.js`: Utility to create a new MPToken Issuance on the ledger.

---

## 🟡 Python FastAPI (Legacy Save API)
The original save API remains for legacy support of SQLite-based anonymous cloud saves.

## Why DigitalOcean + Cloudflare Tunnel

Running the API on a **DigitalOcean droplet** gives you a small Linux VM that is always reachable from the internet without keeping your laptop on. You *could* expose port8000 directly on the droplet’s public IP and terminate TLS with nginx and Let’s Encrypt, but that means managing certificates and inbound firewall rules yourself.

**Cloudflare Tunnel** (`cloudflared`) flips that model: the droplet **outbound**-connects to Cloudflare, and you map a public hostname (e.g. **`https://pgp.hackku.work.gd`**) to **`http://127.0.0.1:8000`** on the same machine. Clients get HTTPS at Cloudflare’s edge; your app only speaks plain HTTP on localhost. DNS for your hostname must be a **CNAME** to **`{tunnel-uuid}.cfargotunnel.com`**, and the **Published application route** hostname in Zero Trust must match that DNS name.

---

## DigitalOcean: full save-API + Cloudflare Tunnel setup

End state: **FastAPI** on a droplet at **`http://127.0.0.1:8000`**, **`cloudflared`** as a systemd service, public URL like **`https://pgp.hackku.work.gd`** (your hostname will differ).

### 1. Create the droplet

1. [DigitalOcean](https://www.digitalocean.com/) → **Create** → **Droplets**.
2. **Image:** Ubuntu **22.04** or **24.04** LTS.
3. **Plan:** smallest is fine for this API (e.g. **Basic**).
4. **Authentication:** SSH key (recommended) or root password.
5. **Hostname:** optional (e.g. `hackku-api`).
6. Create droplet; note the **public IPv4** (e.g. `143.244.144.10`).

### 2. First SSH session (one-time server prep)

From your PC:

```bash
ssh root@YOUR_DROPLET_IP
```

Update packages and install tools:

```bash
apt update && apt upgrade -y
apt install -y python3 python3-venv python3-pip git
```

### 3. Put the code on the server

```bash
cd ~
git clone https://github.com/JustinAlega/HackKU26.git
```

If the repo is **private**, use a [GitHub PAT](https://github.com/settings/tokens) as the HTTPS password, or **SSH** deploy keys.

### 4. Python venv + dependencies (first time only)

```bash
cd ~/HackKU26/backend
python3 -m venv .venv
source .venv/bin/activate
pip install -r requirements.txt
deactivate
```

### 5. Optional: API key on the server

If you set **`SAVE_API_KEY`** in the environment, all `/api/...` routes require header **`X-API-Key`** (see `main.py`). Example for a manual uvicorn session:

```bash
export SAVE_API_KEY='your-long-random-secret'
```

Match **`HACKKU_SAVE_API_KEY`** in the game to the same value.

### 6. Cloudflare Tunnel on the droplet (one-time)

In **Cloudflare Zero Trust** → **Networks** → **Tunnels** → create or open your tunnel (e.g. **`pgp`**) → **Install connector** → choose **Debian/Ubuntu** and copy the command that looks like:

```bash
sudo cloudflared service install eyJhIjoi...
```

On the **droplet**:

```bash
sudo cloudflared service install YOUR_TOKEN_FROM_CLOUDFLARE
sudo systemctl start cloudflared
sudo systemctl enable cloudflared
sudo systemctl status cloudflared
```

### 7. Cloudflare: route + DNS (one-time)

1. **Published application routes** for that tunnel: add a route whose **hostname** matches what you will use in DNS (e.g. **`pgp.hackku.work.gd`**), path **`*`**, service **`http://127.0.0.1:8000`**.
2. At your DNS host (e.g. FreeDNS): **CNAME** that hostname → **`YOUR_TUNNEL_ID.cfargotunnel.com`** (exact value from Cloudflare; often **`{tunnel-uuid}.cfargotunnel.com`** from the tunnel **Overview**).
3. Wait for DNS TTL, then from your PC:

```bash
curl -sS https://pgp.hackku.work.gd/health
```

Expect JSON like `{"status":"ok"}`.

### 8. Every boot / daily run (two terminals)

**Terminal A — tunnel (usually already running)**

SSH to the droplet:

```bash
sudo systemctl status cloudflared
sudo systemctl start cloudflared
```

No Python venv. If **`active (running)`**, you can close this SSH session.

**Terminal B — API (needs venv)**

```bash
cd ~/HackKU26/backend
source .venv/bin/activate
# optional: export SAVE_API_KEY='...'
uvicorn main:app --host 127.0.0.1 --port 8000
```

Leave this running while you want the API up (or use **tmux** / **screen**).

**Quick checks**

On the droplet:

```bash
curl -sS http://127.0.0.1:8000/health
```

From your PC:

```bash
curl -sS https://YOUR_PUBLIC_HOSTNAME/health
```

### 9. Game / clients

Set:

- **`HACKKU_SAVE_API=https://YOUR_PUBLIC_HOSTNAME`** (no trailing slash)
- **`HACKKU_SAVE_API_KEY`** if the server uses **`SAVE_API_KEY`**

### 10. Optional: keep uvicorn running without an open terminal

Create **`/etc/systemd/system/hackku-save-api.service`**:

```ini
[Unit]
Description=HackKU26 save API (uvicorn)
After=network.target

[Service]
Type=simple
User=root
WorkingDirectory=/root/HackKU26/backend
Environment=SAVE_API_KEY=your-secret-if-used
ExecStart=/root/HackKU26/backend/.venv/bin/uvicorn main:app --host 127.0.0.1 --port 8000
Restart=on-failure

[Install]
WantedBy=multi-user.target
```

Then:

```bash
sudo systemctl daemon-reload
sudo systemctl enable hackku-save-api
sudo systemctl start hackku-save-api
sudo systemctl status hackku-save-api
```

Adjust **`WorkingDirectory`**, **`ExecStart`**, and **`User`** if your install path is not `/root/HackKU26`. Prefer **`EnvironmentFile=/etc/hackku-save-api.env`** instead of inline secrets for production.
