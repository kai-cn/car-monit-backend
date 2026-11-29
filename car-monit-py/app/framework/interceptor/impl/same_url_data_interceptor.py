"""``SameUrlDataInterceptor`` —— 判断"URL + 数据"是否与上一次相同.

# Migrated from: ruoyi-framework/src/main/java/com/ruoyi/framework/interceptor/impl/SameUrlDataInterceptor.java

Java 原文
---------
"请求地址 + 请求参数相同，且两次间隔小于 ``annotation.interval()`` 毫秒" 即视为重复提交。
判定结果缓存在 Redis::

    key   = CacheConstants.REPEAT_SUBMIT_KEY + SHA256(requestURI + identity + request content)
    value = "1"（仅作为原子预留标记）
    ttl   = max(annotation.interval(), 1) 毫秒
    write = Redis SET NX + PX，避免并发读-改-写竞态

``repeatParams`` 的取法（顺序不能改）

1. 请求被 :class:`~app.common.filter.repeatable.RepeatedlyRequestWrapper` 包装过
   （``RepeatableFilter`` 只包装 ``Content-Type: application/json``）-> 读**原始 body 字符串**；
2. body 为空 -> ``JSON.toJSONString(request.getParameterMap())``，即 query + 表单字段，
   值是**数组**（``String[]``），例如 ``{"a":["1"]}``。

请求内容仍使用原始 JSON body 或参数表的稳定序列化；Redis key 使用 SHA-256 摘要和原子 SET NX + TTL，不保存明文 token/body。
"""

from __future__ import annotations

import hashlib
import json
import logging
from typing import Any, Dict, List, Optional

from starlette.datastructures import UploadFile
from starlette.requests import Request

from app.common.annotation.repeat_submit import RepeatSubmit
from app.common.constant.cache_constants import REPEAT_SUBMIT_KEY
from app.common.core.redis.redis_cache import RedisCache, get_redis_cache
from app.common.utils.security_utils import get_login_user
from app.common.utils.time_unit import TimeUnit
from app.framework.interceptor.repeat_submit_interceptor import (
    RepeatSubmitInterceptor,
    _now_millis,
)
from app.settings import get_settings

logger = logging.getLogger("app.framework.interceptor.impl.same_url_data_interceptor")

#: Java: ``public final String REPEAT_PARAMS = "repeatParams"``
# 保留旧常量仅供迁移兼容；新 Redis 记录不再保存明文请求参数和时间戳。
REPEAT_PARAMS = "repeatParams"
REPEAT_TIME = "repeatTime"


class SameUrlDataInterceptor(RepeatSubmitInterceptor):
    """Java: ``@Component public class SameUrlDataInterceptor extends RepeatSubmitInterceptor``."""

    def __init__(
        self,
        redis_cache: Optional[RedisCache] = None,
        header: Optional[str] = None,
    ) -> None:
        # Java: @Autowired private RedisCache redisCache; @Value("${token.header}") private String header;
        self._redis_cache = redis_cache
        self._header = header

    @property
    def redis_cache(self) -> RedisCache:
        if self._redis_cache is None:
            self._redis_cache = get_redis_cache()
        return self._redis_cache

    @property
    def header(self) -> str:
        """Java: ``@Value("${token.header}")`` —— 默认 ``Authorization``."""
        return self._header or get_settings().token.header

    async def is_repeat_submit(self, request: Request, annotation: RepeatSubmit) -> bool:
        """Java: ``isRepeatSubmit(HttpServletRequest request, RepeatSubmit annotation)``."""
        now_params = await _body_string(request)
        # 请求参数为空，则从参数表里取（覆盖 query string 与 urlencoded / multipart 表单）
        if not now_params:
            now_params = await _param_map_json(request)

        url = _request_uri(request)
        identity = _request_identity(request, self.header)
        key_material = "\\0".join((url, identity, now_params)).encode("utf-8")
        digest = hashlib.sha256(key_material).hexdigest()
        cache_repeat_key = REPEAT_SUBMIT_KEY + digest

        # SET NX + PX 在 Redis 服务端原子执行；只有第一个并发请求能够预留成功。
        interval = max(1, int(annotation.interval))
        reserved = self.redis_cache.set_cache_object_if_absent(
            cache_repeat_key, "1", interval, TimeUnit.MILLISECONDS
        )
        if not reserved:
            logger.info("重复提交被拦截: url=%s", url)
        return not reserved


def _request_identity(request: Request, header: str) -> str:
    """使用令牌、登录用户、Session cookie 或客户端地址隔离重复提交身份。

    原始令牌只参与后续摘要计算，不会作为 Redis key 的明文片段。
    """
    token = (request.headers.get(header) or "").strip()
    if token:
        return "token:" + token

    try:
        login_user = get_login_user()
        user = getattr(login_user, "user", None)
        user_id = getattr(user, "user_id", None)
        if user_id is not None:
            return "user:" + str(user_id)
        username = getattr(login_user, "username", None)
        if username:
            return "login:" + str(username)
    except Exception:  # noqa: BLE001 - 未认证请求退回 Session/IP 身份
        pass

    session_cookie = request.cookies.get("session")
    if session_cookie:
        return "session:" + session_cookie
    client = request.client
    return "ip:" + (client.host if client is not None else "unknown")


async def _body_string(request: Request) -> str:
    """Java: ``HttpHelper.getBodyString(RepeatedlyRequestWrapper)``.

    ``RepeatableFilter`` 只对 ``Content-Type: application/json`` 的请求包 wrapper，
    其它请求在这里返回空串（于是走参数表分支）。
    """
    content_type = (request.headers.get("content-type") or "").lower()
    if not content_type.startswith("application/json"):
        return ""
    raw = await request.body()
    if not raw:
        return ""
    # Java 用 request 的字符编码读取（项目里是 UTF-8）；非法字节不应让请求 500。
    return raw.decode("utf-8", errors="replace")


async def _param_map_json(request: Request) -> str:
    """Java: ``JSON.toJSONString(request.getParameterMap())`` —— 值是数组，紧凑输出."""
    collected: Dict[str, List[str]] = {}
    for key, value in request.query_params.multi_items():
        collected.setdefault(key, []).append(value)

    content_type = (request.headers.get("content-type") or "").lower()
    if content_type.startswith(("application/x-www-form-urlencoded", "multipart/form-data")):
        form = await request.form()
        for key, value in form.multi_items():
            # Java 的 getParameter 对文件字段返回原始文件名
            text = value.filename if isinstance(value, UploadFile) else value
            collected.setdefault(key, []).append("" if text is None else str(text))

    return json.dumps(collected, ensure_ascii=False, separators=(",", ":"))


def _request_uri(request: Request) -> str:
    """Java: ``HttpServletRequest.getRequestURI()`` —— 不含 query，百分号编码保持原样."""
    raw_path = request.scope.get("raw_path")
    if raw_path:
        return raw_path.decode("latin-1")
    return request.url.path


__all__ = ["REPEAT_PARAMS", "REPEAT_TIME", "SameUrlDataInterceptor"]
