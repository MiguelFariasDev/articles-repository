#!/bin/bash
# TELA 3 — o balanceador respondendo e QUAL instância atendeu cada requisição (1 por segundo)
source "$(dirname "$0")/env.sh"
echo "Balanceador: http://$ALB   (Ctrl+C para sair)"
echo "---------------------------------------------------------------"
while true; do
  out=$(curl -s -m 20 -w ' %{http_code} %{time_total}s' "http://$ALB/api/articles/_load?iterations=1000")
  inst=$(echo "$out" | grep -o '"instance":"[^"]*"' | cut -d'"' -f4)
  meta=$(echo "$out" | awk '{print $(NF-1), $NF}')
  printf "%s  HTTP %-4s  instância: %s\n" "$(date +%T)" "${meta%% *}" "${inst:-?}"
  sleep 1
done
