#!/bin/bash
set -euo pipefail
HERE="$(cd "$(dirname "$0")/.." && pwd)"
BK="/root/backup-ibox-web-$(date +%Y%m%d-%H%M%S)"
mkdir -p "$BK"
for f in /opt/ibox-web /etc/nginx/sites-available/ibox-web /etc/systemd/system/ibox-web.service; do
    if [ -e "$f" ]; then cp -a --parents "$f" "$BK/"; fi
done
echo "Backup: $BK"
python3 -m py_compile "$HERE/server.py"
install -d -m 755 /opt/ibox-web
cp -a "$HERE/public" /opt/ibox-web/
install -m 644 "$HERE/server.py" /opt/ibox-web/server.py
install -m 644 "$HERE/deploy/ibox-web.service" /etc/systemd/system/ibox-web.service
if [ ! -f /etc/letsencrypt/live/ibox.jackidrive.ir/fullchain.pem ]; then
    cat > /etc/nginx/sites-available/ibox-web <<'NGINX'
server {
    listen 80;
    server_name ibox.jackidrive.ir;
    location ^~ /.well-known/acme-challenge/ { root /var/www/certbot; }
    location / { return 503; }
}
NGINX
    ln -sfn /etc/nginx/sites-available/ibox-web /etc/nginx/sites-enabled/ibox-web
    nginx -t
    systemctl reload nginx
    certbot certonly --webroot -w /var/www/certbot -d ibox.jackidrive.ir --non-interactive --agree-tos --register-unsafely-without-email
fi
install -m 644 "$HERE/deploy/nginx-ibox.conf" /etc/nginx/sites-available/ibox-web
ln -sfn /etc/nginx/sites-available/ibox-web /etc/nginx/sites-enabled/ibox-web
nginx -t
systemctl daemon-reload
systemctl enable --now ibox-web
systemctl restart ibox-web
systemctl reload nginx
curl --fail --silent http://127.0.0.1:8796/api/health
echo
systemctl is-active ibox-web
echo "Backup: $BK"
echo 'Rollback new site: systemctl disable --now ibox-web; unlink /etc/nginx/sites-enabled/ibox-web; nginx -t && systemctl reload nginx'
