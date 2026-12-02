#!/bin/bash
# TELA 1 — instâncias do Auto Scaling Group (atualiza a cada 5 s)
source "$(dirname "$0")/env.sh"
while true; do
  clear
  echo "AUTO SCALING GROUP: $ASG_NAME        $(date +%T)"
  echo "---------------------------------------------------------------"
  aws autoscaling describe-auto-scaling-groups --auto-scaling-group-names "$ASG_NAME" \
    --query 'AutoScalingGroups[0].[MinSize,DesiredCapacity,MaxSize]' --output text |
    awk '{printf "Mínimo: %s    Desejado: %s    Máximo: %s\n", $1, $2, $3}'
  echo
  printf "%-22s %-14s %-10s\n" "INSTÂNCIA" "ESTADO" "SAÚDE"
  aws autoscaling describe-auto-scaling-groups --auto-scaling-group-names "$ASG_NAME" \
    --query 'AutoScalingGroups[0].Instances[].[InstanceId,LifecycleState,HealthStatus]' --output text |
    awk '{printf "%-22s %-14s %-10s\n", $1, $2, $3}'
  sleep 5
done
