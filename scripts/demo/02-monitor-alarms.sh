#!/bin/bash
# TELA 2 — alarmes de CPU e CPU média do grupo (atualiza a cada 10 s)
source "$(dirname "$0")/env.sh"
while true; do
  clear
  echo "ALARMES DE CPU                                  $(date +%T)"
  echo "---------------------------------------------------------------"
  aws cloudwatch describe-alarms --alarm-name-prefix articles-repository-cpu \
    --query 'MetricAlarms[].[AlarmName,StateValue,ComparisonOperator,Threshold]' --output text |
    LC_ALL=C awk '{op=($3=="GreaterThanThreshold")?">":"<"; printf "%-34s %-18s CPU %s %s%%\n", $1, $2, op, $4}'
  echo
  cpu=$(aws cloudwatch get-metric-statistics --namespace AWS/EC2 --metric-name CPUUtilization \
    --dimensions Name=AutoScalingGroupName,Value="$ASG_NAME" \
    --start-time "$(date -u -d '-5 min' +%FT%TZ)" --end-time "$(date -u +%FT%TZ)" \
    --period 60 --statistics Average --query 'sort_by(Datapoints,&Timestamp)[-1].Average' --output text)
  echo "${cpu:-0}" | LC_ALL=C awk '{printf "CPU média do grupo (último ponto): %.0f%%\n", $1}'
  sleep 10
done
