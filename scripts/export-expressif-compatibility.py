"""Export pinned expression-source fixtures from the Expressif repository."""
import argparse
import io
import json
from pathlib import Path
import re
import subprocess
import tarfile

import yaml


def read_revision(repository, revision):
    def git(*args):
        return subprocess.check_output(["git", "-C", str(repository), *args])

    commit = git("rev-parse", revision).decode().strip()
    data = git(
        "archive", commit, "conformance", "Expressif.Library.Testing",
        "Expressif.Core.Testing/Syntax"
    )
    with tarfile.open(fileobj=io.BytesIO(data)) as archive:
        files = {
            member.name: archive.extractfile(member).read().decode("utf-8-sig")
            for member in archive.getmembers()
            if member.isfile() and member.name.endswith((".cs", ".yaml"))
        }
    return commit, files


def pascal_snake_case(identifier):
    return "_".join(
        "".join(word[0].upper() + word[1:] for word in part.split("-") if word)
        for part in identifier.split(".")
    )


def conformance_expressions(files):
    # The runtime maps a case's YAML value to the first argument of the test
    # method, and its parameter list to the subsequent arguments. Only select
    # tests explicitly receiving source code in the first case parameter.
    method_pattern = (
        r"\[(?:Conformance\.)?Conformance(?:Attribute)?\]\s*"
        r"public\s+void\s+(\w+)\([^,]+,\s*string\s+expression\b"
    )
    methods = set()
    for path, source in files.items():
        if path.startswith("Expressif.Library.Testing/"):
            scope = path.split("/")[1].lower()
            for method in re.findall(method_pattern, source):
                methods.add((scope, method))

    cases = []
    semantic_error_cases = []
    for path, source in files.items():
        if not path.startswith("conformance/") or path.endswith("template.yaml"):
            continue
        document = yaml.load(source, Loader=yaml.BaseLoader)
        if not isinstance(document, dict):
            continue
        scope = path.split("/")[-2]
        for test in document.get("tests", []):
            if (scope, pascal_snake_case(test["id"])) not in methods:
                continue
            for case in test.get("cases", []):
                parameters = case.get("parameters", [])
                if not parameters or not isinstance(parameters[0], str):
                    continue
                case_id = case["id"]
                if re.search(r"(^|[.])(invalid|error|malformed)([.]|$)", case_id, re.I):
                    semantic_error_cases.append(case_id)
                cases.append({"id": f"{path}:{case_id}", "source": parameters[0]})

    return cases, semantic_error_cases


def parser_expressions(files):
    string_literal = r'("(?:\\.|[^"\\])*")'
    parser_path = "Expressif.Core.Testing/Syntax/ExpressionParserTest.cs"
    parser = files[parser_path]
    cases = []
    patterns = (
        ("TestCase", r"\[TestCase\(" + string_literal),
        ("Parse", r"ExpressionParser\.Parse\(" + string_literal + r"\)"),
    )
    for kind, pattern in patterns:
        for index, match in enumerate(re.finditer(pattern, parser), start=1):
            cases.append({
                "id": f"ExpressionParserTest.cs:{kind}:{index}",
                "source": json.loads(match.group(1)),
            })

    # The new offset-bearing temporal expressions are exercised explicitly in
    # runtime tests rather than as source parameters in conformance YAML.
    for filename in ("ComparisonTest.cs", "TemporalFunctionsTest.cs",
                     "TimeZoneFunctionsTest.cs", "IntervalTest.cs"):
        path = f"Expressif.Library.Testing/Temporal/{filename}"
        for index, match in enumerate(
            re.finditer(r"\[TestCase\(" + string_literal, files[path]), start=1
        ):
            expression = json.loads(match.group(1))
            if expression.startswith('#"') and " | " in expression:
                cases.append({
                    "id": f"{path}:TestCase:{index}",
                    "source": expression,
                })

    return cases


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("repository", type=Path)
    parser.add_argument("revision")
    parser.add_argument("--output", type=Path, default=(
        Path(__file__).resolve().parents[1] /
        "test/compatibility/expressif-v3-expressions.json"
    ))
    args = parser.parse_args()
    revision, files = read_revision(args.repository, args.revision)
    cases, semantic_error_cases = conformance_expressions(files)
    cases.extend(parser_expressions(files))
    if not cases:
        raise ValueError(f"No expression fixtures found at {revision}")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    fixture = {
        "revision": revision,
        "cases": cases,
        "semanticErrorCases": semantic_error_cases,
    }
    args.output.write_text(json.dumps(fixture, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"{revision}: {len(cases)} expressions, including "
          f"{len(semantic_error_cases)} semantic-error-labeled conformance cases.")


if __name__ == "__main__":
    main()
