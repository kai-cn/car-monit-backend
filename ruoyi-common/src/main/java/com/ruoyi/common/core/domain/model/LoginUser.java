package com.ruoyi.common.core.domain.model;

import com.fasterxml.jackson.annotation.JsonIgnore;
import com.ruoyi.common.core.domain.entity.SysUser;
import org.springframework.security.core.GrantedAuthority;
import org.springframework.security.core.userdetails.UserDetails;

import java.util.Collection;
import java.util.Set;

/**
 * Spring Security 认证主体及 Redis 会话缓存对象。
 *
 * <p>对象同时保存用户资料、菜单权限集合、随机登录标识和登录会话元数据。
 * UserDetails 的账户状态方法当前均返回 true；账号删除/停用校验由
 * UserDetailsServiceImpl 在加载用户时执行。</p>
 *
 * @author ruoyi
 */
public class LoginUser implements UserDetails
{
    private static final long serialVersionUID = 1L;

    /**
     * 用户唯一标识
     */
    private String token;

    /**
     * sessionId;
     */
    private String sessionId;
    /**
     * 登录时间
     */
    private Long loginTime;

    /**
     * 过期时间
     */
    private Long expireTime;

    /**
     * 登录IP地址
     */
    private String ipaddr;

    /**
     * 登录地点
     */
    private String loginLocation;

    /**
     * 浏览器类型
     */
    private String browser;

    /**
     * 操作系统
     */
    private String os;

    /**
     * 权限列表
     */
    private Set<String> permissions;

    /**
     * 用户信息
     */
    private SysUser user;

    public String getToken()
    {
        return token;
    }

    public void setToken(String token)
    {
        this.token = token;
    }
    public String getSessionId()
    {
        return sessionId;
    }

    public void setSessionId(String sessionId)
    {
        this.sessionId = sessionId;
    }

    public LoginUser()
    {
    }

    public LoginUser(SysUser user, Set<String> permissions)
    {
        this.user = user;
        this.permissions = permissions;
    }

    @JsonIgnore
    @Override
    public String getPassword()
    {
        return user.getPassword();
    }

    @Override
    public String getUsername()
    {
        return user.getUserName();
    }

    /**
     * 账户是否未过期,过期无法验证
     */
    /**
     * 当前实现不通过此标志表达账号过期状态；账号状态检查由用户详情加载服务执行。
     */
    @JsonIgnore
    @Override
    public boolean isAccountNonExpired()
    {
        return true;
    }

    /**
     * 指定用户是否解锁,锁定的用户无法进行身份验证
     * 
     * @return
     */
    /**
     * 当前实现固定返回未锁定，不代表系统已实现账号锁定策略。
     */
    @JsonIgnore
    @Override
    public boolean isAccountNonLocked()
    {
        return true;
    }

    /**
     * 指示是否已过期的用户的凭据(密码),过期的凭据防止认证
     * 
     * @return
     */
    /**
     * 当前实现固定返回凭据未过期，不代表系统已实现密码过期策略。
     */
    @JsonIgnore
    @Override
    public boolean isCredentialsNonExpired()
    {
        return true;
    }

    /**
     * 是否可用 ,禁用的用户不能身份验证
     * 
     * @return
     */
    /**
     * 当前实现固定返回启用；账号停用状态由用户详情加载服务在认证前检查。
     */
    @JsonIgnore
    @Override
    public boolean isEnabled()
    {
        return true;
    }

    public Long getLoginTime()
    {
        return loginTime;
    }

    public void setLoginTime(Long loginTime)
    {
        this.loginTime = loginTime;
    }

    public String getIpaddr()
    {
        return ipaddr;
    }

    public void setIpaddr(String ipaddr)
    {
        this.ipaddr = ipaddr;
    }

    public String getLoginLocation()
    {
        return loginLocation;
    }

    public void setLoginLocation(String loginLocation)
    {
        this.loginLocation = loginLocation;
    }

    public String getBrowser()
    {
        return browser;
    }

    public void setBrowser(String browser)
    {
        this.browser = browser;
    }

    public String getOs()
    {
        return os;
    }

    public void setOs(String os)
    {
        this.os = os;
    }

    public Long getExpireTime()
    {
        return expireTime;
    }

    public void setExpireTime(Long expireTime)
    {
        this.expireTime = expireTime;
    }

    public Set<String> getPermissions()
    {
        return permissions;
    }

    public void setPermissions(Set<String> permissions)
    {
        this.permissions = permissions;
    }

    public SysUser getUser()
    {
        return user;
    }

    public void setUser(SysUser user)
    {
        this.user = user;
    }

    /**
     * 返回 Spring Security GrantedAuthority 集合。
     *
     * <p>当前实现返回 null；业务菜单权限另存于 permissions，
     * 并由权限服务读取。若修改此返回值，需同步检查认证过滤器构造
     * UsernamePasswordAuthenticationToken 的行为及方法级权限表达式。</p>
     *
     * @return 当前实现为 null
     */
    @Override
    public Collection<? extends GrantedAuthority> getAuthorities()
    {
        // Spring Security 7 起 AbstractUserDetailsAuthenticationProvider#createSuccessAuthentication
        // 会 new LinkedHashSet<>(user.getAuthorities())，返回 null 会直接 NPE；
        // 这里把 RuoYi 的 permissions 字符串映射成 GrantedAuthority（空集合兜底）。
        if (permissions == null || permissions.isEmpty())
        {
            return java.util.Collections.emptyList();
        }
        // SimpleGrantedAuthority 会拒绝空串；菜单权限里可能混有 null/空白串，先清洗再映射
        return permissions.stream()
                .filter(p -> p != null && !p.isBlank())
                .map(String::trim)
                .distinct()
                .map(org.springframework.security.core.authority.SimpleGrantedAuthority::new)
                .collect(java.util.stream.Collectors.toList());
    }
}
