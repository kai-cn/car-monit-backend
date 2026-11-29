"""Security regression tests for the Python global exception handlers."""

from fastapi import FastAPI
from fastapi.testclient import TestClient

from app.common.exception.exceptions import ServiceException
from app.config.exception_handlers import GENERIC_ERROR_MESSAGE, register_exception_handlers


def _client_with_routes() -> TestClient:
    app = FastAPI()
    register_exception_handlers(app)

    @app.get("/unexpected")
    def unexpected() -> None:
        raise RuntimeError("jdbc password=secret /srv/private/config.yml")

    @app.get("/business")
    def business() -> None:
        raise ServiceException("岗位名称已存在")

    return TestClient(app, raise_server_exceptions=False)


def test_unexpected_exception_details_are_not_returned_to_client() -> None:
    with _client_with_routes() as client:
        response = client.get("/unexpected")

    assert response.status_code == 200
    assert response.json()["msg"] == GENERIC_ERROR_MESSAGE
    assert "password" not in response.text
    assert "/srv/private" not in response.text


def test_business_exception_message_remains_user_facing() -> None:
    with _client_with_routes() as client:
        response = client.get("/business")

    assert response.status_code == 200
    assert response.json()["msg"] == "岗位名称已存在"
