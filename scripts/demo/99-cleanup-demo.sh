#!/bin/bash
# DEPOIS DA GRAVAÇÃO — remove TODA a infraestrutura (RDS, ElastiCache, ALB, ASG...) para parar de gastar.
cd "$(dirname "$0")/../../infra" && FORCE=1 ./99-cleanup.sh
