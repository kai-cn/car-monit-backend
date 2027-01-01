/*
 * @description WSL Docker/Compose Flink 单机与 HA 实机测试用冒烟作业：持续产生编号流（限速）并丢弃输出，
 *              仅用于验证 Session 集群任务调度、checkpoint 落盘以及 JobManager 主备切换后的 checkpoint 恢复。
 * @author Tencent Hunyuan Hy
 * @date 2027-01-02 11:00:00
 * @usage 用 flink-trail-tools jar 作为 classpath 编译后打成 jar，由 CliFrontend run 提交到 Session 集群
 * @dependencies Flink 2.2.1 运行时（来自 /home/dev/kind-build/app-jars/flink/flink-trail-tools-1.0.0.jar）
 */
import org.apache.flink.api.common.eventtime.WatermarkStrategy;
import org.apache.flink.api.connector.source.lib.NumberSequenceSource;
import org.apache.flink.streaming.api.datastream.DataStream;
import org.apache.flink.streaming.api.environment.StreamExecutionEnvironment;
import org.apache.flink.streaming.api.functions.ProcessFunction;
import org.apache.flink.streaming.api.functions.sink.v2.DiscardingSink;
import org.apache.flink.util.Collector;

public class SmokeJob {

    /**
     * 限速算子：每 5 条休眠 20ms，避免 NoNumberSequenceSource 空转打满 CPU。
     */
    public static class Throttle extends ProcessFunction<Long, Long> {
        private static final long serialVersionUID = 1L;
        private transient long seen;

        @Override
        public void processElement(Long value, Context ctx, Collector<Long> out) throws Exception {
            if ((seen++ % 5L) == 0L) {
                Thread.sleep(20L);
            }
            out.collect(value);
        }
    }

    public static void main(String[] args) throws Exception {
        StreamExecutionEnvironment env = StreamExecutionEnvironment.getExecutionEnvironment();
        env.setParallelism(1);
        env.enableCheckpointing(5000L);

        DataStream<Long> seq = env.fromSource(
                new NumberSequenceSource(1L, Long.MAX_VALUE),
                WatermarkStrategy.noWatermarks(),
                "smoke-seq-source");
        seq.process(new Throttle()).name("throttle")
                .sinkTo(new DiscardingSink<Long>()).name("discard-sink");
        env.execute("smoke-checkpoint");
    }
}
