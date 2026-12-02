#!/bin/bash
# GERA CARGA — 8 clientes em paralelo contra o balanceador. Seguro: não inicia duas vezes.
source "$(dirname "$0")/env.sh"
if [ -f "$PIDFILE" ] && kill -0 "$(head -1 "$PIDFILE")" 2>/dev/null; then
  echo "A carga já está rodando (use ./05-load-stop.sh para parar)."; exit 1
fi
rm -f "$PIDFILE"
for i in $(seq 1 8); do
  ( while true; do curl -s "http://$ALB/api/articles/_load?iterations=5000000" >/dev/null; done ) &
  echo $! >> "$PIDFILE"
done
disown -a
echo "Carga iniciada às $(date +%T): 8 clientes -> http://$ALB"
echo "Para parar: ./05-load-stop.sh"
