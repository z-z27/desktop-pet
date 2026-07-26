# Schemas

`pet-manifest.schema.json` defines the M2 application-side Live2D resource
manifest. It permits only bounded visual metadata, Cubism parameter IDs,
Motion/Expression mappings, model HitArea mappings, and locomotion tuning.

The manifest never contains an absolute model path, credentials, AI prompts,
or executable behavior. Its resource paths are resolved relative to the
external model root and validated before the native runtime loads anything.
`pet-response.schema.json` defines the M4 response protocol 1.0. M4 consumes
only a bounded reply, emotion, and allowlisted high-level behavior intent.
Actions and memory candidates must be empty, while `animation_hint` is ignored;
Provider output never directly controls a Live2D model, window, storage, or
system capability.

Later real-Provider configuration, action, memory, and settings protocols are
not defined here yet.
