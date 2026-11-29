"""Language-neutral generator path contract adapter tests."""

from __future__ import annotations

from pathlib import Path

import pytest

from app.common.exception.exceptions import CustomException
from app.generator.domain.gen_table import GenTable
from app.generator.service.gen_table_service import GenTableService


@pytest.fixture(autouse=True)
def allowed_root(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> Path:
    monkeypatch.setenv("RUOYI_GENERATOR_ALLOWED_ROOT", str(tmp_path))
    return tmp_path


def _table(gen_path: str | None) -> GenTable:
    return GenTable(
        gen_path=gen_path,
        package_name="com.example",
        module_name="vehicle",
        class_name="Vehicle",
        business_name="vehicle",
        tpl_category="crud",
    )


def test_default_output_resolves_under_allowed_root(allowed_root: Path) -> None:
    target = GenTableService.get_gen_path(_table("/"), "vm/java/domain.java.vm")

    assert Path(target) == allowed_root / "src/main/java/com/example/domain/Vehicle.java"


def test_relative_custom_output_is_allowed_under_root(allowed_root: Path) -> None:
    target = GenTableService.get_gen_path(_table("generated"), "vm/java/domain.java.vm")

    assert Path(target) == allowed_root / "generated/main/java/com/example/domain/Vehicle.java"


def test_blank_output_uses_default_source_directory(allowed_root: Path) -> None:
    target = GenTableService.get_gen_path(_table(None), "vm/java/domain.java.vm")

    assert Path(target).is_relative_to(allowed_root / "src")


def test_absolute_output_outside_root_is_rejected(allowed_root: Path) -> None:
    with pytest.raises(CustomException):
        GenTableService.get_gen_path(
            _table(str(allowed_root.parent / "outside-generator-root")),
            "vm/java/domain.java.vm",
        )


def test_class_name_traversal_is_rejected() -> None:
    table = _table("/")
    table.class_name = "../../../../../../outside"

    with pytest.raises(CustomException):
        GenTableService.get_gen_path(table, "vm/java/domain.java.vm")


def test_module_name_traversal_is_rejected() -> None:
    table = _table("/")
    table.module_name = "../../../../../../outside"

    with pytest.raises(CustomException):
        GenTableService.get_gen_path(table, "vm/xml/mapper.xml.vm")


def test_business_name_traversal_is_rejected() -> None:
    table = _table("/")
    table.business_name = "../../../../../../outside"

    with pytest.raises(CustomException):
        GenTableService.get_gen_path(table, "vm/vue/index.vue.vm")


def test_symlink_escape_is_rejected(allowed_root: Path, tmp_path: Path) -> None:
    outside = tmp_path.parent / "generator-outside"
    outside.mkdir(exist_ok=True)
    link = allowed_root / "outside-link"
    try:
        link.symlink_to(outside, target_is_directory=True)
    except (OSError, NotImplementedError):
        pytest.skip("symbolic links are not available in this environment")

    with pytest.raises(CustomException):
        GenTableService.get_gen_path(_table(str(link)), "vm/java/domain.java.vm")
