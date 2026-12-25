module.exports = {
    extends: ["@commitlint/config-conventional"],
    rules: {
      "type-enum": [
        2,
        "always",
        [
          "Feat", // feature (used in this project)
          "Fix", // fix (used in this project)
          "feat", // feature
          "fix", // fix
          "docs", // documentation
          "style", // style
          "refactor", // refactor
          "perf", // performance
          "test", // test
          "chore", // chore build, lint, etc.
          "ci", // continuous integration
          "build", // build
          "revert", // revert to previous state
        ],
      ],
      // Allow "Feat: ..." and descriptions that start with a capital letter
      "type-case": [0],
      "subject-case": [0],
    },
  };