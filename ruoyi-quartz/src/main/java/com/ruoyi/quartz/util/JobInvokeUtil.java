package com.ruoyi.quartz.util;

import java.lang.reflect.InvocationTargetException;
import java.lang.reflect.Method;
import java.lang.reflect.Modifier;
import java.util.LinkedList;
import java.util.List;
import com.ruoyi.common.utils.StringUtils;
import com.ruoyi.common.utils.spring.SpringUtils;
import com.ruoyi.quartz.domain.SysJob;

/**
 * 根据 SysJob.invokeTarget 解析目标对象、方法和参数，并通过 Java 反射执行任务方法。
 *
 * <p>目标字符串既可以指向 Spring Bean，也可以指向类名；类名分支会通过反射实例化对象。
 * 因此 invokeTarget 属于高权限调度配置，不应接受普通用户可控的任意输入；
 * 允许配置/修改任务的权限应按可执行代码权限审查。</p>
 *
 * @author ruoyi
 */
public class JobInvokeUtil
{
    /**
     * 允许通过类名反射执行的任务包前缀；Spring Bean 任务仍按 Bean 名称解析。
     */
    private static final String TASK_PACKAGE_PREFIX = "com.ruoyi.quartz.task.";
    /**
     * 解析调用目标并执行指定方法。
     *
     * <p>目标名称包含超过一个点号时按类名处理并反射创建实例，否则按 Spring Bean 名称查找对象。
     * 该判断只是字符串格式分支，不是包名白名单或安全沙箱。</p>
     *
     * @param sysJob 系统任务配置，invokeTarget 决定目标及参数
     * @throws Exception 目标解析、对象创建、方法查找或反射调用失败时抛出
     */
    public static void invokeMethod(SysJob sysJob) throws Exception
    {
        String invokeTarget = sysJob.getInvokeTarget();
        String beanName = getBeanName(invokeTarget);
        String methodName = getMethodName(invokeTarget);
        List<Object[]> methodParams = getMethodParams(invokeTarget);

        if (!isValidClassName(beanName))
        {
            Object bean = SpringUtils.getBean(beanName);
            invokeMethod(bean, methodName, methodParams);
        }
        else
        {
            if (!isAllowedTaskClass(beanName))
            {
                throw new SecurityException("定时任务类不在允许的包范围内: " + beanName);
            }
            Object bean = Class.forName(beanName).getDeclaredConstructor().newInstance();
            invokeMethod(bean, methodName, methodParams);
        }
    }

    /**
     * 调用任务方法
     *
     * @param bean 目标对象
     * @param methodName 方法名称
     * @param methodParams 方法参数
     */
    private static void invokeMethod(Object bean, String methodName, List<Object[]> methodParams)
            throws NoSuchMethodException, SecurityException, IllegalAccessException, IllegalArgumentException,
            InvocationTargetException
    {
        if (StringUtils.isNotNull(methodParams) && methodParams.size() > 0)
        {
            Method method = bean.getClass().getDeclaredMethod(methodName, getMethodParamsType(methodParams));
            assertInvocableTaskMethod(method);
            method.invoke(bean, getMethodParamsValue(methodParams));
        }
        else
        {
            Method method = bean.getClass().getDeclaredMethod(methodName);
            assertInvocableTaskMethod(method);
            method.invoke(bean);
        }
    }

    /**
     * 判断类名反射目标是否位于受信任的 Quartz 任务包内。
     *
     * <p>包名前缀是完整包段边界，避免 com.ruoyi.quartz.taskx 等相似名称绕过检查。</p>
     *
     * @param className 待检查的全限定类名
     * @return 位于 com.ruoyi.quartz.task 包或其子包时返回 true
     */
    static boolean isAllowedTaskClass(String className)
    {
        return StringUtils.isNotBlank(className)
                && className.startsWith(TASK_PACKAGE_PREFIX)
                && className.length() > TASK_PACKAGE_PREFIX.length()
                && !className.contains("..");
    }

    /**
     * 只允许公开、非静态、非编译器合成的实例方法作为任务入口。
     *
     * @param method 反射解析得到的方法
     */
    private static void assertInvocableTaskMethod(Method method)
    {
        int modifiers = method.getModifiers();
        if (!Modifier.isPublic(modifiers) || Modifier.isStatic(modifiers)
                || method.isSynthetic() || method.isBridge())
        {
            throw new SecurityException("定时任务只允许调用公开的实例方法: " + method.getName());
        }
    }

    /**
     * 根据调用目标中的点号数量判断是否走类名实例化分支。
     *
     * <p>该方法不验证类名是否属于可信包，也不构成调用目标的安全校验。</p>
     *
     * @param invokeTarget 调用目标字符串
     * @return 点号数量大于 1 时返回 true
     */
    public static boolean isValidClassName(String invokeTarget)
    {
        return StringUtils.countMatches(invokeTarget, ".") > 1;
    }

    /**
     * 获取bean名称
     * 
     * @param invokeTarget 目标字符串
     * @return bean名称
     */
    public static String getBeanName(String invokeTarget)
    {
        String beanName = StringUtils.substringBefore(invokeTarget, "(");
        return StringUtils.substringBeforeLast(beanName, ".");
    }

    /**
     * 获取bean方法
     * 
     * @param invokeTarget 目标字符串
     * @return method方法
     */
    public static String getMethodName(String invokeTarget)
    {
        String methodName = StringUtils.substringBefore(invokeTarget, "(");
        return StringUtils.substringAfterLast(methodName, ".");
    }

    /**
     * 获取method方法参数相关列表
     * 
     * @param invokeTarget 目标字符串
     * @return method方法相关参数列表
     */
    public static List<Object[]> getMethodParams(String invokeTarget)
    {
        String methodStr = StringUtils.substringBetween(invokeTarget, "(", ")");
        if (StringUtils.isEmpty(methodStr))
        {
            return null;
        }
        String[] methodParams = methodStr.split(",");
        List<Object[]> classs = new LinkedList<>();
        for (int i = 0; i < methodParams.length; i++)
        {
            String str = StringUtils.trimToEmpty(methodParams[i]);
            // String字符串类型，包含'
            if (StringUtils.contains(str, "'"))
            {
                classs.add(new Object[] { StringUtils.replace(str, "'", ""), String.class });
            }
            // boolean布尔类型，等于true或者false
            else if (StringUtils.equals(str, "true") || StringUtils.equalsIgnoreCase(str, "false"))
            {
                classs.add(new Object[] { Boolean.valueOf(str), Boolean.class });
            }
            // long长整形，包含L
            else if (StringUtils.containsIgnoreCase(str, "L"))
            {
                classs.add(new Object[] { Long.valueOf(StringUtils.replaceIgnoreCase(str, "L", "")), Long.class });
            }
            // double浮点类型，包含D
            else if (StringUtils.containsIgnoreCase(str, "D"))
            {
                classs.add(new Object[] { Double.valueOf(StringUtils.replaceIgnoreCase(str, "D", "")), Double.class });
            }
            // 其他类型归类为整形
            else
            {
                classs.add(new Object[] { Integer.valueOf(str), Integer.class });
            }
        }
        return classs;
    }

    /**
     * 获取参数类型
     * 
     * @param methodParams 参数相关列表
     * @return 参数类型列表
     */
    public static Class<?>[] getMethodParamsType(List<Object[]> methodParams)
    {
        Class<?>[] classs = new Class<?>[methodParams.size()];
        int index = 0;
        for (Object[] os : methodParams)
        {
            classs[index] = (Class<?>) os[1];
            index++;
        }
        return classs;
    }

    /**
     * 获取参数值
     * 
     * @param methodParams 参数相关列表
     * @return 参数值列表
     */
    public static Object[] getMethodParamsValue(List<Object[]> methodParams)
    {
        Object[] classs = new Object[methodParams.size()];
        int index = 0;
        for (Object[] os : methodParams)
        {
            classs[index] = (Object) os[0];
            index++;
        }
        return classs;
    }
}
