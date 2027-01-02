<!--
@description car-monit WSL Kind 集群证据目录索引：由 187-capture-evidence.sh 生成的最新一次运行态快照（文件头含采集时间）
@author Tencent Hunyuan Hy
@date 2027-01-02 12:08:15
@usage 查看本目录文件；重跑 bash 187-capture-evidence.sh 可刷新为最新快照
@dependencies 187-capture-evidence.sh
-->

# evidence/ 证据目录

采集时间：2027-01-02 12:08:10 +0800（每次运行覆盖为最新快照，历史版本见 git log）

| 文件 | 内容 |
| :--- | :--- |
| nodes.txt / pods-all.txt | 节点与全部 Pod 运行态 |
| pdb-all.txt | PodDisruptionBudget 全量 |
| pvc-all.txt | 全部 PVC（StorageClass/大小/状态/绑定卷） |
| resourcequota.txt | car-monit ResourceQuota 用量 |
| cronjob-jobs.txt | CronJob TTL 与 Job 列表 |
| longhorn-volumes/nodes/replicas-count.txt | Longhorn 卷/节点/副本统计 |
| gateway-http.txt / gateway-https.txt | 入口 HTTP/HTTPS(CA 校验) 200 |
| redis-cluster-*.txt / redis-cluster-nodes.txt | Redis Cluster 分片状态与节点表 |
| cnpg-cluster.txt / cnpg-db-check.txt | CNPG 实例/参数与 traffic 库检查 |
| flink-jobs.txt / flink-pods.txt | Flink 作业与 JM/TM Pod |
| etcd-snapshot-status.txt | kind etcd snapshot save+status+sha256（不含 .db 文件） |
