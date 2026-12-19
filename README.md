Build plumbing for RAHMA. Only plumbing belongs in this repository: the workflows and the small
scripts they run. No game code, no assets, no keys.

- `.github/workflows/build.yml` builds the game from the private repository blackout-fps-dev/rahma
  through a read-only deploy key, and publishes the APK as a release asset.
- `.github/workflows/emulator.yml` runs a released APK on an Android emulator (manual dispatch only)
  and keeps screenshots, logcat and the game's own diag file as artifacts. It needs KVM: the runner
  has /dev/kvm owned by root, so the workflow takes it with sudo before probing. The logic lives in
  `.github/emulator-run.sh` because the emulator action runs each inline script line separately.
