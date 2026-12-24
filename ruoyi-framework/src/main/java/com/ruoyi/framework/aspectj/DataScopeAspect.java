package com.ruoyi.framework.aspectj;

import com.ruoyi.common.annotation.DataScope;
import com.ruoyi.common.core.domain.BaseEntity;
import com.ruoyi.common.core.domain.entity.SysRole;
import com.ruoyi.common.core.domain.entity.SysUser;
import com.ruoyi.common.core.domain.model.LoginUser;
import com.ruoyi.common.utils.ServletUtils;
import com.ruoyi.common.utils.StringUtils;
import com.ruoyi.common.utils.spring.SpringUtils;
import com.ruoyi.framework.web.service.TokenService;
import org.aspectj.lang.JoinPoint;
import org.aspectj.lang.Signature;
import org.aspectj.lang.annotation.Aspect;
import org.aspectj.lang.annotation.Before;
import org.aspectj.lang.annotation.Pointcut;
import org.aspectj.lang.reflect.MethodSignature;
import org.springframework.stereotype.Component;

import java.lang.reflect.Method;

/**
 * 根据当前登录用户所拥有角色的数据范围，在被 @DataScope 标注的方法执行前生成 SQL 过滤片段。
 *
 * <p>过滤片段写入目标方法第一个参数的 BaseEntity.params.dataScope；
 * Mapper XML 必须显式使用 ${params.dataScope} 才会将该片段拼接到 SQL。
 * 如果 XML 中只有注释形式的占位文本，MyBatis 不会执行该过滤。</p>
 *
 * <p>执行权限计算前会先移除调用参数中预置的 params.dataScope，防止不可信 SQL 片段进入 Mapper。
 * 超级管理员和明确拥有全部数据权限的角色不生成限制片段；没有有效角色授权时生成恒假条件，
 * 其他角色仅由本切面写入计算后的 SQL 条件。</p>
 *
 * <p>实际数据范围仍取决于角色数据范围配置、注解别名及 Mapper SQL 的配合。</p>
 *
 * @author ruoyi
 */
@Aspect
@Component
public class DataScopeAspect
{
    /**
     * 全部数据权限
     */
    public static final String DATA_SCOPE_ALL = "1";

    /**
     * 自定数据权限
     */
    public static final String DATA_SCOPE_CUSTOM = "2";

    /**
     * 部门数据权限
     */
    public static final String DATA_SCOPE_DEPT = "3";

    /**
     * 部门及以下数据权限
     */
    public static final String DATA_SCOPE_DEPT_AND_CHILD = "4";

    /**
     * 仅本人数据权限
     */
    public static final String DATA_SCOPE_SELF = "5";

    /**
     * 数据权限过滤关键字
     */
    public static final String DATA_SCOPE = "dataScope";

    // 配置织入点
    @Pointcut("@annotation(com.ruoyi.common.annotation.DataScope)")
    public void dataScopePointCut()
    {
    }

    @Before("dataScopePointCut()")
    public void doBefore(JoinPoint point) throws Throwable
    {
        handleDataScope(point);
    }

    protected void handleDataScope(final JoinPoint joinPoint)
    {
        // dataScope 是供 Mapper XML 原样拼接的内部 SQL 片段，必须先清除请求参数中可能预置的同名值。
        // 该清理必须发生在管理员、未登录用户和全部数据权限等提前返回路径之前。
        clearDataScopeParameter(joinPoint);

        // 获得注解
        DataScope controllerDataScope = getAnnotationLog(joinPoint);
        if (controllerDataScope == null)
        {
            return;
        }
        // 获取当前的用户
        LoginUser loginUser = SpringUtils.getBean(TokenService.class).getLoginUser(ServletUtils.getRequest());
        if (StringUtils.isNotNull(loginUser))
        {
            SysUser currentUser = loginUser.getUser();
            // 如果是超级管理员，则不过滤数据
            if (StringUtils.isNotNull(currentUser) && !currentUser.isAdmin())
            {
                dataScopeFilter(joinPoint, currentUser, controllerDataScope.deptAlias(),
                        controllerDataScope.userAlias());
            }
        }
    }

    /**
     * 汇总用户角色的数据范围规则，并将生成的 SQL 条件写入目标方法第一个 BaseEntity 参数。
     *
     * <p>本方法只负责生成并保存 SQL 片段，不直接执行 SQL；Mapper XML 是否引用
     * params.dataScope 决定过滤条件是否真正进入最终语句。</p>
     *
     * @param joinPoint 被拦截的方法调用及参数
     * @param user 当前登录用户
     * @param deptAlias Mapper 查询中部门表的别名
     * @param userAlias Mapper 查询中用户表的别名；为空时“仅本人”规则生成恒假条件
     */
    public static void dataScopeFilter(JoinPoint joinPoint, SysUser user, String deptAlias, String userAlias)
    {
        // 同时保护直接调用该静态方法的场景，确保 SQL 片段只能由本次权限计算生成。
        clearDataScopeParameter(joinPoint);

        StringBuilder sqlString = new StringBuilder();
        if (user == null || user.getRoles() == null || user.getRoles().isEmpty())
        {
            // 无登录用户或没有任何角色授权时默认拒绝，避免空过滤片段退化为全量查询。
            setDataScopeParameter(joinPoint, " AND 1=0");
            return;
        }

        boolean allDataScope = false;
        for (SysRole role : user.getRoles())
        {
            if (role == null)
            {
                continue;
            }
            String dataScope = role.getDataScope();
            if (DATA_SCOPE_ALL.equals(dataScope))
            {
                sqlString = new StringBuilder();
                allDataScope = true;
                break;
            }
            else if (DATA_SCOPE_CUSTOM.equals(dataScope))
            {
                sqlString.append(StringUtils.format(
                        " OR {}.dept_id IN ( SELECT dept_id FROM sys_role_dept WHERE role_id = {} ) ", deptAlias,
                        role.getRoleId()));
            }
            else if (DATA_SCOPE_DEPT.equals(dataScope))
            {
                sqlString.append(StringUtils.format(" OR {}.dept_id = {} ", deptAlias, user.getDeptId()));
            }
            else if (DATA_SCOPE_DEPT_AND_CHILD.equals(dataScope))
            {
                sqlString.append(StringUtils.format(
                        " OR {}.dept_id IN ( SELECT dept_id FROM sys_dept WHERE dept_id = {} or CAST({} AS text) = ANY (string_to_array(ancestors, ',')) )",
                        deptAlias, user.getDeptId(), user.getDeptId()));
            }
            else if (DATA_SCOPE_SELF.equals(dataScope))
            {
                if (StringUtils.isNotBlank(userAlias))
                {
                    sqlString.append(StringUtils.format(" OR {}.user_id = {} ", userAlias, user.getUserId()));
                }
                else
                {
                    // 数据权限为仅本人且没有userAlias别名不查询任何数据
                    sqlString.append(" OR 1=0 ");
                }
            }
        }

        if (!allDataScope)
        {
            String predicate = StringUtils.isNotBlank(sqlString.toString())
                    ? " AND (" + sqlString.substring(4) + ")"
                    : " AND 1=0";
            setDataScopeParameter(joinPoint, predicate);
        }
    }

    /**
     * 将服务端计算的 SQL 过滤条件写入第一个 BaseEntity 参数。
     *
     * @param joinPoint 被拦截的方法调用及参数
     * @param predicate 服务端生成的 SQL 条件
     */
    private static void setDataScopeParameter(JoinPoint joinPoint, String predicate)
    {
        if (joinPoint == null)
        {
            return;
        }
        Object[] args = joinPoint.getArgs();
        if (args != null && args.length > 0 && args[0] instanceof BaseEntity)
        {
            ((BaseEntity) args[0]).getParams().put(DATA_SCOPE, predicate);
        }
    }

    /**
     * 移除第一个 BaseEntity 参数中可能由请求绑定或其他调用方预置的 dataScope。
     *
     * <p>该字段会被 Mapper XML 通过 ${params.dataScope} 原样拼接，不能将调用方传入值
     * 当作可信 SQL。后续只有数据权限计算逻辑可以重新写入该字段。</p>
     *
     * @param joinPoint 被拦截的方法调用及参数
     */
    static void clearDataScopeParameter(JoinPoint joinPoint)
    {
        if (joinPoint == null)
        {
            return;
        }
        Object[] args = joinPoint.getArgs();
        if (args != null && args.length > 0 && args[0] instanceof BaseEntity)
        {
            ((BaseEntity) args[0]).getParams().remove(DATA_SCOPE);
        }
    }

    /**
     * 是否存在注解，如果存在就获取
     */
    private DataScope getAnnotationLog(JoinPoint joinPoint)
    {
        Signature signature = joinPoint.getSignature();
        MethodSignature methodSignature = (MethodSignature) signature;
        Method method = methodSignature.getMethod();

        if (method != null)
        {
            return method.getAnnotation(DataScope.class);
        }
        return null;
    }
}
