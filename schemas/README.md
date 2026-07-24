# Schemas

`pet-manifest.schema.json` defines the M2 application-side Live2D resource
manifest. It permits only bounded visual metadata, Cubism parameter IDs,
Motion/Expression mappings, model HitArea mappings, and locomotion tuning.

The manifest never contains an absolute model path, credentials, AI prompts,
or executable behavior. Its resource paths are resolved relative to the
external model root and validated before the native runtime loads anything.
Later AI, action, memory, and settings protocols are not defined here yet.
