package com.ruoyi.framework.config;

import cn.afterturn.easypoi.cache.manager.IFileLoader;
import cn.afterturn.easypoi.cache.manager.POICacheManager;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.io.ClassPathResource;

import jakarta.annotation.PostConstruct;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.io.InputStream;

/**
 * 修复 easypoi 4.3.0 默认 FileLoaderImpl 在 Spring Boot 可执行 jar 下加载模板失败的问题。
 *
 * <p>默认实现先按相对路径 {@code new FileInputStream(path)} 读取（强依赖进程工作目录），
 * 失败后再用 {@code FileLoaderImpl.class.getClassLoader().getResourceAsStream(path)} 兜底；
 * 在 fat jar 中该兜底可能返回空字节流，导致 POI 抛出
 * {@code EmptyFileException: The supplied file was empty (zero bytes long)}，
 * easypoi 捕获后返回 null，进而使 Controller 的 {@code workbook.write(outs)} 触发 NPE，
 * 最终导出接口返回「导出文件生成失败」。
 *
 * <p>这里改为优先用 Spring 的 {@link ClassPathResource} 从 classpath（含 BOOT-INF/classes）读取，
 * 兼容源码运行与 fat jar 运行；再兜底文件系统相对路径与绝对路径。
 */
@Configuration
public class EasyPoiConfig
{
    @PostConstruct
    public void initEasyPoiFileLoader()
    {
        POICacheManager.setFileLoader(new ClassPathFileLoader());
    }

    public static class ClassPathFileLoader implements IFileLoader
    {
        @Override
        public byte[] getFile(String path)
        {
            InputStream in = null;
            try
            {
                ClassPathResource cpr = new ClassPathResource(path);
                if (cpr.exists())
                {
                    in = cpr.getInputStream();
                }
                if (in == null)
                {
                    File file = new File(path);
                    if (file.isFile())
                    {
                        in = new FileInputStream(file);
                    }
                }
                if (in == null)
                {
                    throw new IOException("easypoi 模板不存在: " + path);
                }
                ByteArrayOutputStream out = new ByteArrayOutputStream();
                byte[] buf = new byte[4096];
                int len;
                while ((len = in.read(buf)) != -1)
                {
                    out.write(buf, 0, len);
                }
                byte[] bytes = out.toByteArray();
                if (bytes.length == 0)
                {
                    throw new IOException("easypoi 模板为空: " + path);
                }
                return bytes;
            }
            catch (IOException e)
            {
                throw new IllegalStateException("读取 easypoi 模板失败: " + path, e);
            }
            finally
            {
                if (in != null)
                {
                    try
                    {
                        in.close();
                    }
                    catch (IOException ignored)
                    {
                    }
                }
            }
        }
    }
}
