import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from check_comment_policy import lint_diff_text


class CommentPolicyTests(unittest.TestCase):
    def test_rejects_ai_author(self):
        diff = "+++ b/A.java\n+ * @author ChatGPT\n"
        self.assertTrue(any("@author" in item for item in lint_diff_text(diff)))

    def test_rejects_unregistered_side_effect_tag(self):
        diff = "+++ b/A.java\n+ * @sideEffect Redis write\n"
        self.assertTrue(any("@sideEffect" in item for item in lint_diff_text(diff)))

    def test_rejects_empty_param_return_and_throws(self):
        diff = (
            "+++ b/A.java\n"
            "+ * @param user\n"
            "+ * @return\n"
            "+ * @throws IOException\n"
        )
        errors = lint_diff_text(diff)
        self.assertEqual(3, len(errors))

    def test_accepts_descriptive_java_doc(self):
        diff = (
            "+++ b/A.java\n"
            "+ * @author ruoyi\n"
            "+ * @param user 当前登录用户\n"
            "+ * @return 查询结果\n"
            "+ * @throws IOException 文件读取失败时抛出\n"
        )
        self.assertEqual([], lint_diff_text(diff))

    def test_ignores_non_java_files(self):
        diff = "+++ b/mapper.xml\n+ <!-- @sideEffect -->\n"
        self.assertEqual([], lint_diff_text(diff))


if __name__ == "__main__":
    unittest.main()
