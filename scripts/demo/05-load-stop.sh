#!/bin/bash
# PARA A CARGA — encerra os 8 clientes iniciados por 04-load-start.sh
source "$(dirname "$0")/env.sh"
if [ ! -f "$PIDFILE" ]; then echo "Nenhuma carga em execução."; exit 0; fi
while read -r pid; do
  pkill -P "$pid" 2>/dev/null   # curl em andamento
  kill "$pid" 2>/dev/null
done < "$PIDFILE"
rm -f "$PIDFILE"
echo "Carga parada às $(date +%T)."
