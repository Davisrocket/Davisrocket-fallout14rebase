#!/usr/bin/env python3
# #Cythisiax Added - local stand-in for the PaulRitter/yaml-schema-validator action used by
# validate-rgas.yml and validate_mapfiles.yml: yamale schema plus the schema's custom validators.
import argparse
import importlib.util
import inspect
import re
import subprocess
import sys

import yamale
import yaml
from yamale.validators import DefaultValidators, Validator


def load_validators(path: str) -> dict:
    validators = DefaultValidators.copy()
    if not path:
        return validators
    spec = importlib.util.spec_from_file_location("schema_validators", path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    for _, cls in inspect.getmembers(module, inspect.isclass):
        if issubclass(cls, Validator) and cls is not Validator and getattr(cls, "tag", None):
            validators[cls.tag] = cls
    return validators


class TaggedLoader(getattr(yaml, "CSafeLoader", yaml.SafeLoader)):
    """SafeLoader that reads SS14's `!type:X` tags as plain data, as the GitHub action's loader does."""


def _untag(loader, _suffix, node):
    if isinstance(node, yaml.MappingNode):
        return loader.construct_mapping(node, deep=True)
    if isinstance(node, yaml.SequenceNode):
        return loader.construct_sequence(node, deep=True)
    return loader.construct_scalar(node)


TaggedLoader.add_multi_constructor("!", _untag)


def load(path: str) -> list:
    with open(path, encoding="utf-8") as f:
        return [(doc, path) for doc in yaml.load_all(f, Loader=TaggedLoader)]


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--schema", required=True)
    ap.add_argument("--pattern", required=True)
    ap.add_argument("--validators", default="")
    args = ap.parse_args()

    schema = yamale.make_schema(args.schema, validators=load_validators(args.validators))
    pattern = re.compile(args.pattern)
    files = subprocess.run(["git", "ls-files"], check=True, capture_output=True, text=True).stdout.splitlines()
    files = [f for f in files if pattern.match(f) and f.endswith((".yml", ".yaml"))]

    failed = 0
    for f in files:
        try:
            yamale.validate(schema, load(f), strict=False)
        except yamale.YamaleError as e:
            failed += 1
            for result in e.results:
                for err in result.errors:
                    print(f"::error file={f}::{err}")
        except Exception as e:  # unparsable file
            failed += 1
            print(f"::error file={f}::{type(e).__name__}: {e}")
    print(f"{len(files)} files checked, {failed} failed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
