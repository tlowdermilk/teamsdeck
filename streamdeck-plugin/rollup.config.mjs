import resolve from "@rollup/plugin-node-resolve";
import typescript from "@rollup/plugin-typescript";
import commonjs from "@rollup/plugin-commonjs";

export default {
  input: "src/plugin.ts",
  output: {
    file: "com.milkplanet.teamsdeck.sdPlugin/bin/plugin.js",
    format: "cjs",
    sourcemap: true,
    inlineDynamicImports: true,
  },
  external: ["ws"],
  plugins: [
    resolve({
      preferBuiltins: true,
    }),
    commonjs(),
    typescript({
      tsconfig: "./tsconfig.json",
    }),
  ],
};
