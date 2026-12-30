# Changelog

## [7.0.5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v7.0.4...v7.0.5) (2026-12-30)


### Performance Improvements

* skip the async state machine in Send and Publish when nothing listens ([#497](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/497)) ([fa11a0c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/fa11a0c3f6824520370dfe1746ea5a2c26a4213a))

## [7.0.4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v7.0.3...v7.0.4) (2026-12-18)


### Bug Fixes

* generate the resilience and cache settings instead of reading attributes at run time ([d0f0d06](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/d0f0d0654f8251025ba58486606a6103d71cac4f))

## [7.0.3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v7.0.2...v7.0.3) (2026-12-12)


### Bug Fixes

* **deps:** split .NET runtime packages per target framework ([975d1e1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/975d1e1aba59b8bea923b49d7a54ddbbb84cf37c))

## [7.0.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v7.0.1...v7.0.2) (2026-11-28)


### Bug Fixes

* raise the bridge packages to sibling releases built against Roslyn 5.0 ([#476](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/476)) ([334c242](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/334c24241a8fd272cf7f443f5e19506295a8d351))

## [7.0.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v7.0.0...v7.0.1) (2026-11-22)


### Bug Fixes

* build the generator against Roslyn 5.0 so every .NET 10 SDK loads it ([#469](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/469)) ([63c8f56](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/63c8f56690c88599a3851f233fc2c9223e20bc19))

## [7.0.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.7.2...v7.0.0) (2026-11-22)


### ⚠ BREAKING CHANGES

* every pipeline behavior's Handle now takes the pipeline state as its last type parameter and second argument, the Handle overload that took an IServiceProvider, PipelineBehaviorServices and PipelineBehaviorAttribute.UsesPipelineBehaviorServices are removed because the state carries the provider, and a behavior with the old Handle shape, including one in a referenced package built for 6.x, is now reported as ZAM005 and left out of the pipeline. See the Behaviour change section of the PR for the migration steps.
* net8.0 assets are no longer shipped; RegisterHandlersFromAssembly, RegisterHandlersFromAssemblies and MediatorBuilderExtensions are removed; failed dispatch spans no longer carry the exception message unless MediatorTracing ExceptionDescription = true is set; ZAM009 is now an error. See the Behaviour change section of the pull request for the migration steps.

### Features

* default MediatorTracing ExceptionDescription to false so exception messages stay out of spans ([ad45740](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ad457406b21c595c4495a9ae33199852cf859d2b))
* drop ZeroAlloc.Pipeline.dll from the generator package and move to ZeroAlloc.Pipeline.Generators 2.0.0 ([3e4c41b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/3e4c41b32a4ebf370fd3045621db4694ccd7f658))
* IMediator.Send through pipeline behaviors allocates no delegate per behavior ([3e4c41b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/3e4c41b32a4ebf370fd3045621db4694ccd7f658))
* pass the service provider as pipeline state so the DI dispatch chain is static ([3e4c41b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/3e4c41b32a4ebf370fd3045621db4694ccd7f658))
* remove RegisterHandlersFromAssembly and RegisterHandlersFromAssemblies in favour of the generated AddMediator ([ad45740](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ad457406b21c595c4495a9ae33199852cf859d2b))
* report a referenced behavior with another Handle shape as ZAM005 instead of skipping it ([3e4c41b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/3e4c41b32a4ebf370fd3045621db4694ccd7f658))
* target net10.0 and net11.0, drop net8.0 ([ad45740](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ad457406b21c595c4495a9ae33199852cf859d2b))


### Bug Fixes

* report ZAM009 as an error when a PipelineBehavior class does not implement IPipelineBehavior ([ad45740](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ad457406b21c595c4495a9ae33199852cf859d2b))

## [6.7.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.7.1...v6.7.2) (2026-11-16)


### Bug Fixes

* embed PDBs so Go to Definition shows the package source ([#448](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/448)) ([9793670](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/9793670c489d0ee5bbe971b24648ce73a5e1c845))

## [6.7.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.7.0...v6.7.1) (2026-11-15)


### Documentation

* add AGENTS.md for coding agents and reviewers ([5585063](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/5585063a548e932e8ce935721e3ca82dc3b4fc57))

## [6.7.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.6.5...v6.7.0) (2026-11-11)


### Features

* add net11.0 target ([#421](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/421)) ([70d6e98](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/70d6e980db49ebdd9cf93760c2cdfacab5bc51fa))


### Documentation

* add context7.json to claim the library on Context7 ([#420](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/420)) ([7ddab55](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/7ddab552465ee622c0561ed2f1b45cfddab204e0))

## [6.6.5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.6.4...v6.6.5) (2026-10-29)


### Bug Fixes

* detect AddZeroAllocAuthorization by its marker, not by AuthorizerFor ([#396](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/396)) ([89a9d4c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/89a9d4c251b8716c08cc9f95f7c8832b15b489cd))

## [6.6.4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.6.3...v6.6.4) (2026-10-28)


### Bug Fixes

* run authorization and validation before the stream handler in CreateStream ([#389](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/389)) ([380f588](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/380f588719c5c00760205cbd20a9107fc7cda710)), closes [#387](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/387)

## [6.6.3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.6.2...v6.6.3) (2026-10-18)


### Documentation

* re-run the benchmarks pinned, with three launches ([#366](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/366)) ([00f3a74](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/00f3a74464c18a0f3d470a03ee5da2cfae5d4fa6))


### Tests

* keep the allocation gate self-test objects on the heap ([#360](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/360)) ([339ed91](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/339ed9196d743e578ae036dcf8397ab43065c0a0))

## [6.6.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.6.1...v6.6.2) (2026-10-16)


### Documentation

* rewrite the readme as a product page ([#345](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/345)) ([d34e157](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/d34e157f662f8ced727d2cc8c3dd2802f99d5c4a))

## [6.6.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.6.0...v6.6.1) (2026-10-15)


### Bug Fixes

* dispatch every handler interface a class implements ([#335](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/335)) ([a4c5a9d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a4c5a9d39b4a3d3da46299974703855c9bc4c339)), closes [#334](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/334)


### Performance Improvements

* cache stateless handlers on the static mediator's fallback ([#333](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/333)) ([e8006ff](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/e8006ff378178e8e00004eebe332c27af5413d8d)), closes [#328](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/328)


### Documentation

* correct README benchmark rows, sample and package list ([#329](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/329)) ([a3ac9c8](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a3ac9c86d123e42f9bca6871ff5a6048e5c568b4))


### Tests

* pin patched system.security.cryptography.pkcs for cve-2026-84008 ([#331](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/331)) ([db5f664](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/db5f664adaa52f9a4db2e44465bc2a92c2d5a5a2))

## [6.6.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.5.0...v6.6.0) (2026-10-12)


### Features

* let an assembly keep exception messages out of mediator spans ([#318](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/318)) ([fda38a5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/fda38a522afd02df716d29bb934fdd7350baf650)), closes [#292](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/292)

## [6.5.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.4.3...v6.5.0) (2026-10-11)


### Features

* report a cached record member that prints as its type name as ZAM011 ([#312](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/312)) ([4c14385](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/4c143855c13c93d27460412fb14662436d0407b2)), closes [#309](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/309)
* report a cached request whose cache key is its type name as ZAM010 ([#310](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/310)) ([2c893ee](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/2c893eec518cea5f28df73756c23e560b1a1da05)), closes [#305](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/305)


### Performance Improvements

* drop per-call allocations from cache hits and synchronous parallel publish ([#306](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/306)) ([800595f](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/800595f9d0e2ce0b6de5c5feab27cd7f0c17f122)), closes [#298](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/298)

## [6.4.3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.4.2...v6.4.3) (2026-10-11)


### Performance Improvements

* skip the PipelineBehaviorServices.Current write when no behavior reads it ([#299](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/299)) ([43d3db5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/43d3db50ef5eb1969538ae7b91eb92f13771be07)), closes [#297](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/297)

## [6.4.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.4.1...v6.4.2) (2026-10-11)


### Bug Fixes

* resolve pipeline behavior services from the request scope, not the root provider ([#295](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/295)) ([718fd32](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/718fd322ee6ca05207cc8b83197f07ba38b6303a))

## [6.4.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.4.0...v6.4.1) (2026-10-11)


### Tests

* run MediatorBuilderTests outside the parallel test collections ([#293](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/293)) ([b0ec16d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/b0ec16dd27ec88be86dd588e9cb161ad27907513)), closes [#276](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/276)

## [6.4.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.3.0...v6.4.0) (2026-10-10)


### Features

* return a failed UnitResult from the validation and authorization behaviours ([429f956](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/429f956374be2bce1213e37ba22281b113b0bbf7))


### Bug Fixes

* build validation and authorization failures without reflection ([429f956](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/429f956374be2bce1213e37ba22281b113b0bbf7))

## [6.3.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.2.0...v6.3.0) (2026-10-10)


### Features

* mark the Mediator bridge packages as AOT-compatible ([#281](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/281)) ([2806c31](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/2806c31ec14cfd158c710eb35a7d7681a3b1b94c))

## [6.2.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.1.1...v6.2.0) (2026-10-09)


### Features

* honour ZeroAlloc.Inject lifetime attributes in generated handler registrations ([c15456c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/c15456c91b7021425cb7461c4d8ca06cb307808c))
* register handlers from the generated AddMediator ([c15456c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/c15456c91b7021425cb7461c4d8ca06cb307808c))

## [6.1.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.1.0...v6.1.1) (2026-10-02)


### Bug Fixes

* **deps:** update dependency zeroalloc.validation to 2.1.0 ([#257](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/257)) ([aaaa923](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/aaaa9237082119df7d5645264893b199ebf79b11))

## [6.1.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.0.3...v6.1.0) (2026-09-30)


### Features

* report a [PipelineBehavior] type without IPipelineBehavior as ZAM009 ([#251](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/251)) ([94ab0d3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/94ab0d310ab36034788b9f3aefea72019c8ae24a)), closes [#250](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/250)

## [6.0.3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.0.2...v6.0.3) (2026-09-30)


### Documentation

* show pipeline behaviors as classes that implement IPipelineBehavior ([#248](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/248)) ([d82147e](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/d82147ef73699ae3443b25e760c872f81e445bff)), closes [#235](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/235)

## [6.0.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.0.1...v6.0.2) (2026-09-28)


### Bug Fixes

* count failed requests in mediator.requests_total, tagged error.type ([c34054c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/c34054c47a8fa3d3e66ea4935e195e26c3fc16c4))
* open the mediator.stream span on IMediator.CreateStream and mark it on failure ([c34054c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/c34054c47a8fa3d3e66ea4935e195e26c3fc16c4))
* tag error.type on mediator spans that end in error ([c34054c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/c34054c47a8fa3d3e66ea4935e195e26c3fc16c4))

## [6.0.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v6.0.0...v6.0.1) (2026-09-28)


### Bug Fixes

* **cache:** stop WithCache from handing CacheBehavior a disposed MemoryCache ([ef494f0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ef494f0a8304a55c3d644ba81ddec2393df6b377))
* **generator:** run pipeline behaviors that live in referenced assemblies ([ef494f0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ef494f0a8304a55c3d644ba81ddec2393df6b377))
* mark released analyzer rules and public api as shipped and automate the move ([#232](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/232)) ([27170b5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/27170b5c50e9810c78ff92f450a53dcefdea3e45))
* open one mediator.send span per Send when the Telemetry package is referenced ([#240](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/240)) ([d1cab86](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/d1cab86bf47c64912f73fc67f3ec42c070a85b7b)), closes [#236](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/236)
* report ZAM diagnostics at the type or attribute they are about ([#239](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/239)) ([52fac6b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/52fac6b1abe326e1c0a636007ee9cdb4b7e00825))

## [6.0.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v5.1.5...v6.0.0) (2026-09-27)


### ⚠ BREAKING CHANGES

* AddMediatorCache, AddMediatorValidation and AddMediatorResilience on IServiceCollection are removed. Use services.AddMediator().WithCache(), .WithValidation() and .WithResilience() instead. The unused diagnostic IDs ZAM004 and ZAM007 are retired; the compiler reports those mistakes as CS0535 or CS0738. See docs/migrating-to-v6.md.
* **deps:** ZeroAlloc.Mediator.Validation requires ZeroAlloc.Validation 2.x. Projects that reference ZeroAlloc.Validation 1.x directly must upgrade to 2.x together with this package.

### Features

* **deps:** move Mediator.Validation to ZeroAlloc.Validation 2 ([#223](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/223)) ([87dd308](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/87dd30882e1b472203066a10d6c84fe5ce3e23a5))
* remove the obsolete v1 registration shims and dead diagnostics ([#227](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/227)) ([6d7fc3a](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/6d7fc3ab14551d205319d093c3b30c29a42b3d9e))

## [5.1.5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v5.1.4...v5.1.5) (2026-09-21)


### Documentation

* AddMediator is internal, so registration lives with the handlers ([#196](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/196)) ([fb7eead](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/fb7eeadaf943a92493a3e0e240f05d1bc61a1d7f))

## [5.1.4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v5.1.3...v5.1.4) (2026-09-20)


### Bug Fixes

* build against a correctly stamped ZeroAlloc.Authorization ([#192](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/192)) ([c9ead43](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/c9ead43d7545112cb6534ec7f0a271feeb6fe012))

## [5.1.3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v5.1.2...v5.1.3) (2026-09-20)


### Bug Fixes

* pack every src package instead of a hardcoded list ([#190](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/190)) ([b4c073a](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/b4c073a06ac1078bad393be5b95d45334bb40c68))

## [5.1.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v5.1.1...v5.1.2) (2026-09-20)


### Bug Fixes

* **ci:** pin the SDK floor at the .NET 10 GA band, not the newest patch ([#187](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/187)) ([0eeab68](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/0eeab6860a61bb02959fb0e0242cb4a0dfe638dc))

## [5.1.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v5.1.0...v5.1.1) (2026-09-20)


### Bug Fixes

* declare current sibling package versions ([#185](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/185)) ([57784d0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/57784d03d381fba655a5bdd725e05c4aee8f2aef))

## [5.1.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v5.0.2...v5.1.0) (2026-09-19)


### Features

* reach notification handlers registered as INotificationHandler&lt;T&gt; ([#180](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/180)) ([b1ac30d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/b1ac30d07674fa20468006be3647a479e365f63f))

## [5.0.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v5.0.1...v5.0.2) (2026-09-19)


### Bug Fixes

* **ci:** stamp the assembly version when publishing from a manifest ([#178](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/178)) ([d0a20f5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/d0a20f515949e64535da8fcfe61b6bad6edf56eb))

## [5.0.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v5.0.0...v5.0.1) (2026-08-12)


### Bug Fixes

* stop the generator emitting code that trips EPC12 in every consumer ([#121](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/121)) ([67d215f](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/67d215f989dede4a358d4b4b52c5234fd9740c14))

## [5.0.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v4.1.4...v5.0.0) (2026-08-07)


### ⚠ BREAKING CHANGES

* **generator:** IMediator can no longer appear in a public signature — `public sealed class OrderService(IMediator mediator)` now reports CS0051. Make the consuming type internal, or expose your own abstraction and take IMediator behind it. This is a constraint of the design rather than a regression: each assembly's IMediator is a distinct type with different members, so a signature sharing one across an assembly boundary never had a coherent meaning — it compiled only until a second generated copy appeared, which is the CS0436 this fixes. Lambdas and internal types are unaffected.
* **authorization:** AuthorizationBehavior no longer reads policies via the static MediatorAuthorizationGeneratedHooks delegate plumbing. It now resolves AuthorizerFor<TRequest> from the IServiceProvider — the source generator in ZeroAlloc.Authorization v2.0.0 emits one per [RequirePolicy]-decorated request type.

### Features

* **authorization:** light up IResourceSecurityContext&lt;TResource&gt; in Mediator dispatch ([#98](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/98)) ([fdadae8](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/fdadae8d02a49de8576b544c74ad18ce9509d727))
* **authorization:** v2.0.0 - split versioning + consume AuthorizerFor&lt;T&gt; via DI ([#87](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/87)) ([a5a50f6](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a5a50f6fc4fe85111a2bfa3a9c0b6de6051f284e))


### Bug Fixes

* **generator:** emit the generated mediator types as internal ([#101](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/101)) ([04db7b3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/04db7b3eb1636103591c0708bd033b4b0e405722)), closes [#100](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/100)


### Documentation

* **backlog:** mark item [#10](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/10) (AllocationGate factor-out) as shipped ([#97](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/97)) ([1363e91](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/1363e911b2a3c2c95b79ce7fdda03b428546da1c))
* fix examples broken by the internal-visibility change ([#102](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/102)) ([36a3e70](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/36a3e70ff8c2ccc527df2bd665f988dabe0bb304))
* **plans:** design + impl plan for AllocationGate factor-out (backlog [#10](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/10)) ([#95](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/95)) ([edc8fdb](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/edc8fdb40cd0af3b65a68558bd836b4bdebc1cce))


### Tests

* Mediator.Authorization integration tests + AOT smoke restructure (backlog [#4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/4)-[#7](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/7)) ([#93](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/93)) ([caeb7a5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/caeb7a529de2f5f009f3400ff73c80b2f08936c9))

## [4.1.4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v4.1.4...v4.1.4) (2026-05-20)


### ⚠ BREAKING CHANGES

* **authorization:** AuthorizationBehavior no longer reads policies via the static MediatorAuthorizationGeneratedHooks delegate plumbing. It now resolves AuthorizerFor<TRequest> from the IServiceProvider — the source generator in ZeroAlloc.Authorization v2.0.0 emits one per [RequirePolicy]-decorated request type.

### Features

* **authorization:** v2.0.0 - split versioning + consume AuthorizerFor&lt;T&gt; via DI ([#87](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/87)) ([a5a50f6](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a5a50f6fc4fe85111a2bfa3a9c0b6de6051f284e))

## [4.1.4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v4.1.3...v4.1.4) (2026-05-18)


### Documentation

* **perf:** clarify Stream 104 B is compiler state machine, not ZA overhead ([#85](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/85)) ([fff0ec0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/fff0ec0b3f23d6294569bff255fbb88f7bcb126d))

## [4.1.3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v4.1.2...v4.1.3) (2026-05-12)


### Documentation

* **performance:** add BENCH sentinels for template aggregator import ([#82](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/82)) ([a3980e8](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a3980e80d511adae5788a9fe9000310976a25950))

## [4.1.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v4.1.1...v4.1.2) (2026-05-12)


### Bug Fixes

* **readme:** absolute GitHub URLs so nuget.org links resolve ([#80](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/80)) ([145e247](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/145e247298063d28b7eb5761338a29b35f273d14))

## [4.1.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v4.1.0...v4.1.1) (2026-05-07)


### Bug Fixes

* **ci:** include Mediator.Authorization in release publish + add manifest-driven rescue ([#76](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/76)) ([8972fad](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/8972fad8bac74aa43ab2e3cb9d155bf87aebf028))


### Documentation

* seed backlog with deferred items from Mediator.Authorization v1 reviews ([#78](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/78)) ([57f2097](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/57f2097b847d90be1a81f3b15c4fec654371abd1))

## [4.1.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v4.0.0...v4.1.0) (2026-05-06)


### Features

* **mediator.authorization:** new sub-package — request-handler authorization ([#74](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/74)) ([c06a653](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/c06a653ddf43c18397b7635b0f44dfe988e56d44))

## [4.0.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v3.0.0...v4.0.0) (2026-05-03)


### ⚠ BREAKING CHANGES

* IMediator registration is Transient instead of Singleton; the static Mediator dispatch path no longer emits '?? new T()' for handlers without an accessible parameterless constructor (throws InvalidOperationException with remediation guidance instead); IMediatorBuilder.Create static interface method removed (use the now-public MediatorBuilder class directly). See

### Features

* 3.0 di integration ([#63](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/63)) ([06ee609](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/06ee609fad48b75a898749b22d9e9c268b9f8320))
* bump to 4.0.0 for [#63](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/63) breaking changes ([#70](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/70)) ([d27cec2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/d27cec25226defab4021c55eff82e45c45744cd2))
* lock public API surface (PublicApiAnalyzers + api-compat gate) ([a09a680](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a09a6806f2dde844acb69aee4933423736f1ef8c))


### Bug Fixes

* **release-please:** drop pre-major flags and align manifest with nuget reality ([#65](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/65)) ([83bba31](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/83bba310db15122cd5813d45d74f2f26f382b02a))


### Documentation

* **readme:** standardize 5-badge set ([efc3697](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/efc36977b2136289830607f618e2cfb9a3f09338))
* **readme:** standardize 5-badge set (NuGet/Build/License/AOT/Sponsors) ([a6d3435](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a6d3435c503396a4443f6be4facf915aec0c6213))

## [2.1.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v2.0.1...v2.1.0) (2026-05-01)


### Features

* lock public API surface (PublicApiAnalyzers + api-compat gate) ([a09a680](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a09a6806f2dde844acb69aee4933423736f1ef8c))

## [2.0.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v2.1.0...v2.0.1) (2026-04-29)


### ⚠ BREAKING CHANGES

* **mediator.generator:** ship analyzer DLL under analyzers/dotnet/cs/

### Bug Fixes

* **mediator.generator:** ship analyzer DLL under analyzers/dotnet/cs/ ([48eab4c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/48eab4c6a79fc9c54ce646c52a1f7e49037fa1d9))

## [2.1.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v2.0.0...v2.1.0) (2026-04-28)


### Features

* **mediator.telemetry:** add TelemetryBehavior pipeline behavior ([8e5a686](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/8e5a6864ad8d28092fde01975db0b81687cf1cc0))
* **mediator.telemetry:** add WithTelemetry() builder extension (fluent marker) ([8020da2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/8020da29dfde5e33d95d113e9b720d7bf6f2393e))
* **mediator.telemetry:** pipeline-behavior bridge for OpenTelemetry ([#42](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/42)) ([cd7f1d2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/cd7f1d21d4dc198d04ba3122ada9dbbffe45174c))

## [2.0.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v1.2.0...v2.0.0) (2026-04-28)


### ⚠ BREAKING CHANGES

* **mediator.resilience:** rename AddMediatorResilience to WithResilience on IMediatorBuilder
* **mediator.validation:** rename AddMediatorValidation to WithValidation on IMediatorBuilder
* **mediator.cache:** rename AddMediatorCache to WithCache on IMediatorBuilder

### Features

* **mediator.cache:** rename AddMediatorCache to WithCache on IMediatorBuilder ([a40968f](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a40968f8c5ab31a8909800e5b908c698967c449e))
* **mediator.generator:** emit MediatorServiceCollectionExtensions.AddMediator() ([3d7ce20](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/3d7ce20222b2565d8a2a1ecd5e488468f665b4af))
* **mediator.resilience:** rename AddMediatorResilience to WithResilience on IMediatorBuilder ([4a41bb8](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/4a41bb8583033583fbab6bf398d49d7c64bc7f7e))
* **mediator.validation:** rename AddMediatorValidation to WithValidation on IMediatorBuilder ([bd4220c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/bd4220c608e25b30ad04ae113a6a4aebc50cdfc8))
* **mediator:** add IMediatorBuilder interface and internal MediatorBuilder implementation ([a78de5a](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a78de5aef4ae13a1b0b883469a2001bb7cb6283d))

## [1.2.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v1.1.7...v1.2.0) (2026-04-24)


### Features

* telemetry spans + Cache/Validation/Resilience bridge packages + NuGet isolation ([#44](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/44)) ([3adbe2b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/3adbe2bf8ab6a4761b2e11c94a60832c8c50bf76))

## [1.1.7](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v1.1.6...v1.1.7) (2026-03-19)


### Bug Fixes

* update PackageProjectUrl and trigger CI on release-please branches ([#30](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/30)) ([2786196](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/2786196e1df8102ea10f7d02931264ac873050aa))

## [1.1.6](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v1.1.5...v1.1.6) (2026-03-19)


### Bug Fixes

* update PackageProjectUrl to docs site ([#28](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/28)) ([324aca6](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/324aca60ccc1361fb269348135532ccb46fca1a4))

## [1.1.5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v1.1.4...v1.1.5) (2026-03-17)


### Refactoring

* extract pipeline infrastructure to ZeroAlloc.Pipeline NuGet package ([#25](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/25)) ([5319e07](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/5319e07e38b44837663c95bf1a6f543aadb6174b))


### Documentation

* update README performance table with actual benchmark numbers ([#27](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/27)) ([4519c8b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/4519c8bac45d591d55121c5118cf993958899c67))

## [1.1.4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v1.1.3...v1.1.4) (2026-03-17)


### Documentation

* fix code accuracy issues in advanced.md, testing.md, and README ([#23](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/23)) ([d4a8f9c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/d4a8f9c71cfb067feba64b9aefe4f984d3d14c1d))

## [1.1.3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v1.1.2...v1.1.3) (2026-03-17)


### Documentation

* uniformize documentation structure and frontmatter ([fca2398](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/fca239846e50cc5f9fb2fd27da7494f2c25beded))

## [1.1.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v1.1.1...v1.1.2) (2026-03-17)


### Documentation

* improve README ([fc77a20](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/fc77a20c3e3a7b6ae0a974a64d1a09364cf8e271))
* improve README benchmark table and fix NuGet version ([ce373f5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ce373f5201b442fa05ae5048d367fbc4a711b42b))

## [1.1.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v1.1.0...v1.1.1) (2026-03-16)


### Documentation

* add slug: / to getting-started for Docusaurus routeBasePath ([fe162b4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/fe162b4eccd104966f27f015a557c00ba51a8c89))
* make getting-started.md the root page ([e2809f6](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/e2809f6debb98fa4a9e4bdf77b3c5ad82dc57ebf))

## [1.1.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v1.0.0...v1.1.0) (2026-03-16)


### Features

* add .NET 8 LTS support and use PAT for release-please ([afdee05](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/afdee05bc560cfdd3e01023ebf15bd5ca77aa7d9))
* add .NET 8 LTS support via multi-targeting ([9402802](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/940280215bda8668acc00117e4ec4b8ee06c03a2))
* add DI support, polymorphic notifications, MediatR benchmarks, and project scaffolding ([e30a48b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/e30a48b199a73d32ebd391696f9f5cb53b312d62))
* add notification interfaces and ParallelNotification attribute ([1cbca4c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/1cbca4c9734f751953a5ff544937239a5889582a))
* add pipeline behavior marker interface and attribute ([490f408](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/490f408856eb0fc3d603d524afdf3b7360ff54ba))
* add streaming request interfaces ([6bd480f](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/6bd480ff1bb63550952ffb6ccf92ca301d05ddf6))
* add Unit type and request/handler interfaces ([f0abc16](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/f0abc1693c59670503a6803f3aacbcb5a4d128ea))
* DI support, polymorphic notifications, and MediatR benchmarks ([e02858d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/e02858d2cf826caebfd796f3acf6ff5e4db65371))
* rebrand to ZeroAlloc.Mediator ([8dad6e8](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/8dad6e8339fc55880b79799decea987b0de739dc))
* scaffold solution with core, generator, tests, benchmarks, and sample projects ([26b2456](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/26b245629b91d530f78b336333a522e6334d363b))
* ZeroAlloc.Mediator rebrand, .NET 8 support, and Native AOT ([64b4935](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/64b49353177ef6ea36ca14e936d29e1652e40e0b))


### Bug Fixes

* add explicit PackageId to packable projects ([71c40df](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/71c40dff6741d07214abd52d032ea0a2de3b9c70))
* add explicit PackageId to packable projects ([94a587d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/94a587df56ba3b3cb863500837cf38a23d080186))
* add package icon for NuGet listings ([361ccdd](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/361ccdd1bb255e539e0314e63537f5594c3b5b29))
* revert generated namespace to ZeroAlloc, move test namespace to ZeroAlloc.MediatorTests ([059a3c4](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/059a3c4ca0f058018b76618294b4f88590677336))
* update NuGet package metadata for all packable projects ([da33e91](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/da33e91b1955eb1b841679eb89f17e7aa1ee8a29))


### Refactoring

* move all types to namespace ZeroAlloc.Mediator ([f8f7f37](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/f8f7f37c39e69e3e0b979d7c3e12f705a3725b29))
* remove old ZMediator paths from git tracking ([f43ca96](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/f43ca96c2efd25352eb4cec9b87fb4d4609a4fa3))
* rename all project folders and files to ZeroAlloc.Mediator ([deffc18](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/deffc18dcdc9f425b21ac6b0a7cc44ad1586ef74))
* rename core library namespace ZMediator -&gt; ZeroAlloc ([610ddc8](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/610ddc8deebd51fade0d84559849a4c000689a60))
* rename diagnostic IDs ZM00x -&gt; ZAM00x and update category to ZeroAlloc.Mediator ([ff6a02c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ff6a02c040eb9853609b8a14d23ada8087d913ea))
* rename generator info record namespaces ([a6f8e69](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a6f8e693d90a94d15d4649de713d0c7e45c4fe94))
* rename MediatorGenerator class and update ZMediator string literals ([476450b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/476450b0ccf56e2d500aecf5beaf45942b6e24f4))
* update all csproj PackageId, RootNamespace, and ProjectReference paths ([652137e](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/652137e0e379f7ae07ab353c29b5ba69facea413))
* update sample and benchmark namespaces and using directives ([ba893e6](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ba893e6d535b48e8133ca4847d001ebdba78ad63))
* update solution file for ZeroAlloc.Mediator ([75bd489](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/75bd4894376e6f0db570879c619afc89cfcc03e3))
* update stale ZM00x comment labels to ZAM00x in ReportDiagnostics ([52e7e42](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/52e7e423657e317d83514ab22edf4b226a0fc568))
* update test namespaces, diagnostic IDs, and generated type name assertions ([caf85bc](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/caf85bc4e17a7c145dc346f9bc133ef1b0a57545))


### Documentation

* add analyzer packages to implementation plan ([a689865](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a689865d2fcd6ac0a3df2303a0704aa19e86eafd))
* add compiler diagnostics reference ([ecb0215](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ecb0215c185f9425ff894e31a1d888bc5dad6b81))
* add CQRS web API cookbook ([12be9b6](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/12be9b6327e4a26639a6ad95b51e145f4a84f302))
* add dependency injection guide ([a2deb6d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a2deb6d0418080c245b0a935cc4aec56be1e622a))
* add documentation index ([ead6667](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ead66670c53c4250a39df2370bc0e3c47a64b2c8))
* add event-driven cookbook ([c7acc88](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/c7acc883f24dfdb2f14567ace5c4242943e7a63e))
* add extensive consumer documentation with real-world examples ([62bc934](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/62bc93486b4e784cbe468b9ca0fc9f9045d782a5))
* add getting started guide ([77903e5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/77903e5d3d886d539944c34045831b108fe7cb3f))
* add notifications guide ([bf58e66](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/bf58e6631391df8e69e7d8aaba34384df61d0759))
* add performance guide ([a487aa2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a487aa28011d062eb9e96b9f12b22ba300779ada))
* add pipeline behaviors guide ([9dcf802](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/9dcf802028d09464a776c496cb08ee30596c7e19))
* add pre-push review report ([41a1204](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/41a12044a50ed43aee8238618959fdde4cb0bc26))
* add rebrand design doc for ZeroAlloc.Mediator ([8de34ae](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/8de34aef45ddaba1ada4945ec77d5bcb8e0df58b))
* add requests and handlers guide ([52cf18d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/52cf18d2728fe4a8639a167bf4fe0ca513321d95))
* add streaming guide ([4a554b8](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/4a554b8c4330e0dc82beb46b4514b7717f8c191b))
* add streaming pagination cookbook ([a497f56](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a497f563903c2a81a835c90a4dc94d43aa2464dc))
* add testing handlers cookbook ([720d4ac](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/720d4ac7a2a15f78e20385eca9d6e702755973bd))
* add transactional pipeline cookbook ([d3f0c18](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/d3f0c184a7e0a3aea25162d002e833f92a3c1076))
* add validation pipeline cookbook ([555c3fc](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/555c3fcc2616a5d7aaf64caf3f60ede206d639c2))
* add ZeroAlloc.Mediator rebrand implementation plan ([03aa46f](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/03aa46fa1b1b58069a4f89e69e871a9cf51529f3))
* add ZMediator implementation plan ([5ac0eca](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/5ac0ecae5672435d924a8b4e40dd26fe5364f037))
* document Native AOT compatibility in README and csproj ([85a850f](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/85a850f4f5a8584ce9bf76f86184574b000d8742))
* fix step numbering and remove duplicate properties in plan ([c8f5461](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/c8f5461661979d5694995cb4ac3088f48f56fff5))
* update GitHub issue templates and PR template for ZeroAlloc.Mediator rebrand ([2fe9f94](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/2fe9f941d9a989ceac87c4e98cf96a9d80379760))
* update README for ZeroAlloc.Mediator rebrand ([44ffa26](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/44ffa263928225701f1d9954c30a9748787bf905))


### Tests

* add combined generator test verifying all dispatch methods ([40c507d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/40c507d875a673a072bd129328a0e6db32b4e817))

## [1.0.0](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v0.1.5...v1.0.0) (2026-03-16)

First stable release. API is considered production-ready.

### Features

* stable public API: `IRequest<T>`, `INotification`, `IStreamRequest<T>`, `IPipelineBehavior`, `IMediator`, `MediatorService`, `Unit`
* Native AOT compatibility confirmed
* Targets net8.0 (LTS) and net10.0

### Documentation

* extensive consumer documentation with real-world examples, Mermaid diagrams, and cookbook recipes

---

## [0.1.5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v0.1.4...v0.1.5) (2026-03-16)


### Documentation

* add compiler diagnostics reference ([ecb0215](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ecb0215c185f9425ff894e31a1d888bc5dad6b81))
* add CQRS web API cookbook ([12be9b6](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/12be9b6327e4a26639a6ad95b51e145f4a84f302))
* add dependency injection guide ([a2deb6d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a2deb6d0418080c245b0a935cc4aec56be1e622a))
* add documentation index ([ead6667](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/ead66670c53c4250a39df2370bc0e3c47a64b2c8))
* add event-driven cookbook ([c7acc88](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/c7acc883f24dfdb2f14567ace5c4242943e7a63e))
* add extensive consumer documentation with real-world examples ([62bc934](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/62bc93486b4e784cbe468b9ca0fc9f9045d782a5))
* add getting started guide ([77903e5](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/77903e5d3d886d539944c34045831b108fe7cb3f))
* add notifications guide ([bf58e66](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/bf58e6631391df8e69e7d8aaba34384df61d0759))
* add performance guide ([a487aa2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a487aa28011d062eb9e96b9f12b22ba300779ada))
* add pipeline behaviors guide ([9dcf802](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/9dcf802028d09464a776c496cb08ee30596c7e19))
* add pre-push review report ([41a1204](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/41a12044a50ed43aee8238618959fdde4cb0bc26))
* add requests and handlers guide ([52cf18d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/52cf18d2728fe4a8639a167bf4fe0ca513321d95))
* add streaming guide ([4a554b8](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/4a554b8c4330e0dc82beb46b4514b7717f8c191b))
* add streaming pagination cookbook ([a497f56](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a497f563903c2a81a835c90a4dc94d43aa2464dc))
* add testing handlers cookbook ([720d4ac](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/720d4ac7a2a15f78e20385eca9d6e702755973bd))
* add transactional pipeline cookbook ([d3f0c18](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/d3f0c184a7e0a3aea25162d002e833f92a3c1076))
* add validation pipeline cookbook ([555c3fc](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/555c3fcc2616a5d7aaf64caf3f60ede206d639c2))

## [0.1.4](https://github.com/MarcelRoozekrans/ZMediator/compare/v0.1.3...v0.1.4) (2026-03-15)


### Features

* rebrand to ZeroAlloc.Mediator ([8dad6e8](https://github.com/MarcelRoozekrans/ZMediator/commit/8dad6e8339fc55880b79799decea987b0de739dc))
* ZeroAlloc.Mediator rebrand, .NET 8 support, and Native AOT ([64b4935](https://github.com/MarcelRoozekrans/ZMediator/commit/64b49353177ef6ea36ca14e936d29e1652e40e0b))


### Bug Fixes

* revert generated namespace to ZeroAlloc, move test namespace to ZeroAlloc.MediatorTests ([059a3c4](https://github.com/MarcelRoozekrans/ZMediator/commit/059a3c4ca0f058018b76618294b4f88590677336))


### Refactoring

* move all types to namespace ZeroAlloc.Mediator ([f8f7f37](https://github.com/MarcelRoozekrans/ZMediator/commit/f8f7f37c39e69e3e0b979d7c3e12f705a3725b29))
* remove old ZMediator paths from git tracking ([f43ca96](https://github.com/MarcelRoozekrans/ZMediator/commit/f43ca96c2efd25352eb4cec9b87fb4d4609a4fa3))
* rename all project folders and files to ZeroAlloc.Mediator ([deffc18](https://github.com/MarcelRoozekrans/ZMediator/commit/deffc18dcdc9f425b21ac6b0a7cc44ad1586ef74))
* rename core library namespace ZMediator -&gt; ZeroAlloc ([610ddc8](https://github.com/MarcelRoozekrans/ZMediator/commit/610ddc8deebd51fade0d84559849a4c000689a60))
* rename diagnostic IDs ZM00x -&gt; ZAM00x and update category to ZeroAlloc.Mediator ([ff6a02c](https://github.com/MarcelRoozekrans/ZMediator/commit/ff6a02c040eb9853609b8a14d23ada8087d913ea))
* rename generator info record namespaces ([a6f8e69](https://github.com/MarcelRoozekrans/ZMediator/commit/a6f8e693d90a94d15d4649de713d0c7e45c4fe94))
* rename MediatorGenerator class and update ZMediator string literals ([476450b](https://github.com/MarcelRoozekrans/ZMediator/commit/476450b0ccf56e2d500aecf5beaf45942b6e24f4))
* update all csproj PackageId, RootNamespace, and ProjectReference paths ([652137e](https://github.com/MarcelRoozekrans/ZMediator/commit/652137e0e379f7ae07ab353c29b5ba69facea413))
* update sample and benchmark namespaces and using directives ([ba893e6](https://github.com/MarcelRoozekrans/ZMediator/commit/ba893e6d535b48e8133ca4847d001ebdba78ad63))
* update solution file for ZeroAlloc.Mediator ([75bd489](https://github.com/MarcelRoozekrans/ZMediator/commit/75bd4894376e6f0db570879c619afc89cfcc03e3))
* update stale ZM00x comment labels to ZAM00x in ReportDiagnostics ([52e7e42](https://github.com/MarcelRoozekrans/ZMediator/commit/52e7e423657e317d83514ab22edf4b226a0fc568))
* update test namespaces, diagnostic IDs, and generated type name assertions ([caf85bc](https://github.com/MarcelRoozekrans/ZMediator/commit/caf85bc4e17a7c145dc346f9bc133ef1b0a57545))


### Documentation

* add rebrand design doc for ZeroAlloc.Mediator ([8de34ae](https://github.com/MarcelRoozekrans/ZMediator/commit/8de34aef45ddaba1ada4945ec77d5bcb8e0df58b))
* add ZeroAlloc.Mediator rebrand implementation plan ([03aa46f](https://github.com/MarcelRoozekrans/ZMediator/commit/03aa46fa1b1b58069a4f89e69e871a9cf51529f3))
* document Native AOT compatibility in README and csproj ([85a850f](https://github.com/MarcelRoozekrans/ZMediator/commit/85a850f4f5a8584ce9bf76f86184574b000d8742))
* update GitHub issue templates and PR template for ZeroAlloc.Mediator rebrand ([2fe9f94](https://github.com/MarcelRoozekrans/ZMediator/commit/2fe9f941d9a989ceac87c4e98cf96a9d80379760))
* update README for ZeroAlloc.Mediator rebrand ([44ffa26](https://github.com/MarcelRoozekrans/ZMediator/commit/44ffa263928225701f1d9954c30a9748787bf905))

## [0.1.3](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v0.1.2...v0.1.3) (2026-03-10)


### Features

* add .NET 8 LTS support and use PAT for release-please ([afdee05](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/afdee05bc560cfdd3e01023ebf15bd5ca77aa7d9))
* add .NET 8 LTS support via multi-targeting ([9402802](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/940280215bda8668acc00117e4ec4b8ee06c03a2))

## [0.1.2](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v0.1.1...v0.1.2) (2026-03-10)


### Bug Fixes

* add explicit PackageId to packable projects ([71c40df](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/71c40dff6741d07214abd52d032ea0a2de3b9c70))
* add explicit PackageId to packable projects ([94a587d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/94a587df56ba3b3cb863500837cf38a23d080186))
* add package icon for NuGet listings ([361ccdd](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/361ccdd1bb255e539e0314e63537f5594c3b5b29))
* update NuGet package metadata for all packable projects ([da33e91](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/da33e91b1955eb1b841679eb89f17e7aa1ee8a29))

## [0.1.1](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/compare/v0.1.0...v0.1.1) (2026-03-09)


### Features

* add DI support, polymorphic notifications, MediatR benchmarks, and project scaffolding ([e30a48b](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/e30a48b199a73d32ebd391696f9f5cb53b312d62))
* add notification interfaces and ParallelNotification attribute ([1cbca4c](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/1cbca4c9734f751953a5ff544937239a5889582a))
* add pipeline behavior marker interface and attribute ([490f408](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/490f408856eb0fc3d603d524afdf3b7360ff54ba))
* add streaming request interfaces ([6bd480f](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/6bd480ff1bb63550952ffb6ccf92ca301d05ddf6))
* add Unit type and request/handler interfaces ([f0abc16](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/f0abc1693c59670503a6803f3aacbcb5a4d128ea))
* DI support, polymorphic notifications, and MediatR benchmarks ([e02858d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/e02858d2cf826caebfd796f3acf6ff5e4db65371))
* scaffold solution with core, generator, tests, benchmarks, and sample projects ([26b2456](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/26b245629b91d530f78b336333a522e6334d363b))


### Documentation

* add analyzer packages to implementation plan ([a689865](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/a689865d2fcd6ac0a3df2303a0704aa19e86eafd))
* add ZeroAlloc.Mediator implementation plan ([5ac0eca](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/5ac0ecae5672435d924a8b4e40dd26fe5364f037))
* fix step numbering and remove duplicate properties in plan ([c8f5461](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/c8f5461661979d5694995cb4ac3088f48f56fff5))


### Tests

* add combined generator test verifying all dispatch methods ([40c507d](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/commit/40c507d875a673a072bd129328a0e6db32b4e817))

## 0.1.0 (Unreleased)

### Features

- Request/response dispatch with compile-time generated `Send` overloads
- Notification dispatch (sequential and parallel via `[ParallelNotification]`)
- Polymorphic notification dispatch for base type handlers
- Streaming via `IAsyncEnumerable<T>` with `CreateStream`
- Pipeline behaviors inlined at compile time
- Factory delegate configuration for handler dependencies
- Analyzer diagnostics: ZM001-ZM007
