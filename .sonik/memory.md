# Project memory

Short facts about HostPanel that save the next person or agent time. Write one fact per line. Do not repeat what the
code or `rules/` already say. Keep secrets and private hosts out of this file.

- [setup] `backend/src/Hostpanel.Sdk` is a git submodule. After a clone, and after any pull that moves it, run
  `git submodule update --init`. Without it the backend has no SDK to build.
- [run] The integration tests use Testcontainers. Docker must be running. If you run the tests inside a container,
  mount `/var/run/docker.sock` and set `TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal`. Without these, every test
  fails with `DockerUnavailableException`.
- [run] In the development stack, the API runs under `dotnet watch` inside its container. Do not also start the
  host's own `dotnet` or `yarn dev` on the mounted source while the stack is up.
- [pitfall] The backend builds with `TreatWarningsAsErrors` and `GenerateDocumentationFile`. A public member without
  an XML doc comment breaks the build.
- [pitfall] When you add an error code, add its sentence in en, ru and hy. `ResourceCoverageTests` fails when a code
  has no sentence.
- [decision] Branch from `develop` and open pull requests against `develop`. `main` is the release branch.
- [release] Push the `vX.Y.Z` tag on the merge commit right after the release is merged into `main`.
  "Publish to Docker Hub" waits for CI on that commit and refuses when CI failed.
