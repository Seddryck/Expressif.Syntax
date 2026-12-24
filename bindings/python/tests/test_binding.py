from importlib.metadata import distribution
from unittest import TestCase

import expressif.syntax
from expressif.syntax import language
from tree_sitter import Language, Parser


class TestLanguage(TestCase):
    def test_installed_package(self):
        self.assertEqual(distribution("expressif-syntax").name, "expressif-syntax")
        self.assertIs(language, expressif.syntax.language)
        self.assertIn("function_name", expressif.syntax.HIGHLIGHTS_QUERY)

    def test_can_load_grammar(self):
        parser = Parser(Language(language()))
        self.assertFalse(parser.parse(b"select($-1)").root_node.has_error)
