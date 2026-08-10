# Third-party artwork

The PNG files in this folder are from **Noto Emoji**, © Google, licensed under the
Apache License 2.0.

- Source: <https://github.com/googlefonts/noto-emoji> (`png/128/`)
- License: <https://www.apache.org/licenses/LICENSE-2.0>

They are cached here so `npm run icons` is reproducible without network access,
and are the input to the animated reaction frames embedded in
[`src/icons.ts`](../../src/icons.ts).

| File | Codepoint | Reaction |
| --- | --- | --- |
| `emoji_u1f44d.png` | U+1F44D thumbs up | `like` |
| `emoji_u2764.png` | U+2764 red heart | `love` |
| `emoji_u1f44f.png` | U+1F44F clapping hands | `applause` |
| `emoji_u1f602.png` | U+1F602 face with tears of joy | `laugh` |
| `emoji_u1f62e.png` | U+1F62E face with open mouth | `surprised` |

The microphone, camera, hand, door, and refresh glyphs are **not** from Noto —
they are drawn programmatically in [`generate-icons.mjs`](../generate-icons.mjs)
and carry this project's own license.
