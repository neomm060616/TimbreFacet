# TimbreFacet 0.1.3 连续推理实测

开始时间 2026-12-22T08:13:20。FCPE、90 ms 分块，循环回放本地 QA 语音，未开启音频设备。每分钟记录累计处理量、单块耗时、超时块和子进程工作集。

## 2 小时检查点

seconds=7200.05 gpu=1 hop=90 blocks=80001 mean_ms=32.9306 max_ms=165.101 late=41 peak=0.959933 working_set=178696192

## 8 小时结束

seconds=28800 gpu=1 hop=90 blocks=320001 mean_ms=32.7764 max_ms=177.295 late=46 peak=0.965179 working_set=200155136

累计超时块见 late，工作集单位为字节。仅覆盖推理进程，未验证声卡和监听。
