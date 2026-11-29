#!/usr/bin/env bash
set -euo pipefail

PROJECT="${GCP_PROJECT:-project-640b14f8-0334-452f-88f}"
ZONE="${GCP_ZONE:-us-west1-a}"
VM="${GCP_VM:-free-vm-01}"
ZIP_URL="https://github.com/PeterHung/aerofield-drone-simulator-unity-6-gemini-4-neon-high/releases/latest/download/aerofield-unity-webgl.zip"

echo "[1/3] Downloading Unity WebGL build..."
curl -fsSL "$ZIP_URL" -o /tmp/aerofield-unity-webgl.zip
ls -lh /tmp/aerofield-unity-webgl.zip

echo "[2/3] Copying bundle to ${VM} via IAP..."
gcloud compute scp /tmp/aerofield-unity-webgl.zip "${VM}:/tmp/aerofield-unity-webgl.zip" \
  --zone="$ZONE" --project="$PROJECT" --tunnel-through-iap --quiet

echo "[3/3] Extracting and starting aerofield-unity-web.service on 127.0.0.1:8082..."
gcloud compute ssh "$VM" --zone="$ZONE" --project="$PROJECT" --tunnel-through-iap --quiet --command='
set -euo pipefail
sudo rm -rf /var/www/aerofield-unity
sudo mkdir -p /var/www/aerofield-unity
sudo python3 -m zipfile -e /tmp/aerofield-unity-webgl.zip /var/www/aerofield-unity
sudo chmod -R a+rX /var/www/aerofield-unity
sudo rm -f /tmp/aerofield-unity-webgl.zip

sudo tee /usr/local/bin/aerofield-unity-web-server.py >/dev/null << "PYEOF"
#!/usr/bin/env python3
import http.server
import socketserver
import functools

class UnityWebHandler(http.server.SimpleHTTPRequestHandler):
    extensions_map = {
        **http.server.SimpleHTTPRequestHandler.extensions_map,
        ".wasm": "application/wasm",
        ".data": "application/octet-stream",
        ".js": "application/javascript; charset=utf-8",
        ".html": "text/html; charset=utf-8",
    }
    def end_headers(self):
        if self.path.endswith((".html", ".data", ".js")) or self.path == "/":
            self.send_header("Cache-Control", "no-cache, must-revalidate")
        elif self.path.endswith(".wasm"):
            self.send_header("Cache-Control", "public, max-age=86400")
        super().end_headers()

class ReuseTCPServer(socketserver.ThreadingTCPServer):
    allow_reuse_address = True

handler = functools.partial(UnityWebHandler, directory="/var/www/aerofield-unity")
with ReuseTCPServer(("127.0.0.1", 8082), handler) as httpd:
    httpd.serve_forever()
PYEOF
sudo chmod +x /usr/local/bin/aerofield-unity-web-server.py

sudo tee /etc/systemd/system/aerofield-unity-web.service >/dev/null << "UNITEOF"
[Unit]
Description=AEROFIELD Unity WebGL Simulator
After=network.target

[Service]
Type=simple
User=www-data
Group=www-data
WorkingDirectory=/var/www/aerofield-unity
ExecStart=/usr/bin/python3 /usr/local/bin/aerofield-unity-web-server.py
Restart=always
RestartSec=3

[Install]
WantedBy=multi-user.target
UNITEOF

sudo systemctl daemon-reload
sudo systemctl enable --now aerofield-unity-web.service
sudo systemctl restart aerofield-unity-web.service
sudo systemctl is-active aerofield-unity-web.service
curl -sI http://127.0.0.1:8082/ | head -n 6
'

echo "DONE! Live URL: https://aerofield-unity.peterswork.dpdns.org"
