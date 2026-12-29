package com.ruoyi.common.xss;

import com.ruoyi.common.utils.StringUtils;
import jakarta.validation.ConstraintValidator;
import jakarta.validation.ConstraintValidatorContext;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/**
 * Xss Bean Validation 约束实现，通过正则判断字符串是否包含 HTML 标签形态的片段。
 *
 * <p>空白值直接通过校验；该实现只返回校验结果，不会清洗或编码输入内容，
 * 也不能替代按 HTML/JavaScript/URL 输出上下文进行的编码。</p>
 *
 * @author ruoyi
 */
public class XssValidator implements ConstraintValidator<Xss, String>
{
    private static final String HTML_PATTERN = "<(\\S*?)[^>]*>.*?|<.*? />";

    /**
     * 校验非空字符串是否匹配当前 HTML 片段检测规则。
     *
     * @param value 待校验字符串
     * @param constraintValidatorContext Bean Validation 上下文
     * @return 空白字符串或未检测到 HTML 片段时返回 true
     */
    @Override
    public boolean isValid(String value, ConstraintValidatorContext constraintValidatorContext)
    {
        if (StringUtils.isBlank(value))
        {
            return true;
        }
        return !containsHtml(value);
    }

    public static boolean containsHtml(String value)
    {
        StringBuilder sHtml = new StringBuilder();
        Pattern pattern = Pattern.compile(HTML_PATTERN);
        Matcher matcher = pattern.matcher(value);
        while (matcher.find())
        {
            sHtml.append(matcher.group());
        }
        return pattern.matcher(sHtml).matches();
    }
}